"""
Local Ollama bridge for AI-assisted Revit action planning.

The model returns decisions only. This module validates those decisions, then
hydrates trusted Revit parameters from the deterministic compact handoff.

Planning model policy:
- Uses gemma4:12b-it-qat as the default primary model
- Retries the complete planning pass with qwen3:8b when the primary is
  unavailable, times out, or returns an invalid plan
- Uses qwen3:1.7b as the final fallback when qwen3:8b also cannot plan
- OLLAMA_REVIT_MODEL and OLLAMA_REVIT_FALLBACK_MODEL override the defaults
"""

from __future__ import annotations

import asyncio
import json
import hashlib
import math
import os
import subprocess
import sys
import time
from pathlib import Path
from typing import Any, Literal
import urllib.error
import urllib.request

from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, ConfigDict, Field, ValidationError, field_validator

# Optional imports for VRAM detection
try:
    import wmi
except ImportError:
    wmi = None  # type: ignore


DEFAULT_OLLAMA_URL = "http://127.0.0.1:11434"
DEFAULT_OLLAMA_TIMEOUT_SECONDS = 300
DEFAULT_MAX_OUTPUT_TOKENS = 1024
PLANNING_TIMEOUT_SECONDS = 60
PRIMARY_PLANNING_TIMEOUT_SECONDS = 45
PLANNING_BATCH_SIZE = 8
AUTO_APPROVE_MIN_CONFIDENCE = 0.8
AUTO_APPROVE_INFERRED_MIN_CONFIDENCE = 0.9
SCHEMA_VERSION = "1.0"
ACTION_PLAN_ARTIFACT_TYPE = "ai_revit_action_plan"

MODEL_PRIORITY = [
    ("gemma4:12b-it-qat", 10000),
    ("qwen3:8b", 9000),
]
CHAT_MODEL_PRIORITY = [
    ("gemma4:26b-a4b-it-qat", 17000),
    ("gemma4:12b-it-qat", 11000),
    ("qwen3:8b", 10000),
    ("qwen3:1.7b", 0),
]
DEFAULT_MODEL = MODEL_PRIORITY[0][0]
DEFAULT_FALLBACK_MODEL = MODEL_PRIORITY[1][0]
DEFAULT_FINAL_FALLBACK_MODEL = "qwen3:1.7b"

MODEL_ENV_VAR = "OLLAMA_REVIT_MODEL"
FALLBACK_MODEL_ENV_VAR = "OLLAMA_REVIT_FALLBACK_MODEL"
VRAM_THRESHOLD_ENV_VAR = "OLLAMA_REVIT_VRAM_THRESHOLD_MIB"
VRAM_MARGIN_MIB = 1000  # Keep 1GB headroom for other processes

ALLOWED_ACTIONS = {
    "create_wall",
    "create_floor",
    "create_ceiling",
    "merge_wall_fragments",
    "ignore",
    "review",
}
CREATE_ACTION_BY_RULE = {
    "strong_wall_candidate": "create_wall",
    "strong_floor_candidate": "create_floor",
    "strong_ceiling_candidate": "create_ceiling",
}
CATEGORY_BY_CREATE_ACTION = {
    "create_wall": "Wall",
    "create_floor": "Floor",
    "create_ceiling": "Ceiling",
}


class AiActionDecision(BaseModel):
    model_config = ConfigDict(extra="forbid")

    action: Literal[
        "create_wall",
        "create_floor",
        "create_ceiling",
        "merge_wall_fragments",
        "ignore",
        "review",
    ]
    source_ids: list[str] = Field(min_length=1)
    confidence: float = Field(ge=0.0, le=1.0)
    reason: str = Field(min_length=1)

    @field_validator("source_ids")
    @classmethod
    def source_ids_must_be_non_blank(cls, value: list[str]) -> list[str]:
        if any(not source_id.strip() for source_id in value):
            raise ValueError("source_ids cannot contain blanks")
        return list(dict.fromkeys(value))


class AiDecisionPlan(BaseModel):
    model_config = ConfigDict(extra="forbid")

    message_to_user: str = Field(min_length=1)
    needs_user_confirmation: Literal[True] = True
    actions: list[AiActionDecision] = Field(default_factory=list)


class RevitAction(BaseModel):
    action_id: str = Field(min_length=1)
    action: Literal[
        "create_wall",
        "create_floor",
        "create_ceiling",
        "merge_wall_fragments",
        "ignore",
        "review",
    ]
    source_ids: list[str] = Field(min_length=1)
    confidence: float = Field(ge=0.0, le=1.0)
    reason: str = Field(min_length=1)
    parameters: dict[str, Any] = Field(default_factory=dict)


class RevitActionPlan(BaseModel):
    schema_version: str = SCHEMA_VERSION
    artifact_type: Literal["ai_revit_action_plan"] = ACTION_PLAN_ARTIFACT_TYPE
    message_to_user: str = Field(min_length=1)
    needs_user_confirmation: Literal[True] = True
    actions: list[RevitAction] = Field(default_factory=list)
    coordinate_status: dict[str, Any] = Field(default_factory=dict)
    planning_input_identity: str = Field(min_length=64, max_length=64)
    planning_model: str = Field(min_length=1)
    user_directives: dict[str, Any] = Field(default_factory=dict)


class PlanFromFileRequest(BaseModel):
    input_path: str = Field(min_length=1)
    output_path: str | None = None
    force: bool = False
    user_instructions: str = ""
    excluded_categories: list[str] = Field(default_factory=list)
    preferred_model: str = ""


class PlanFromFileResponse(BaseModel):
    output_path: str
    plan: RevitActionPlan
    cache_hit: bool = False


class ModelPlanningFailure(RuntimeError):
    pass


app = FastAPI(title="Ollama Revit AI bridge")
CHAT_REQUEST_LOCK = asyncio.Lock()

# Enable CORS for browser UI
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)


class ChatRequest(BaseModel):
    message: str = Field(min_length=1)
    preferred_model: str = ""


class ChatResponse(BaseModel):
    assistant_message: str
    in_scope: bool
    intent: str
    requires_confirmation: bool
    command: dict[str, Any] | None = None
    confirmation_action: dict[str, Any] | None = None


def _chat_exclusions(lower_message: str) -> list[str]:
    exclusions: list[str] = []
    exclusion_requested = any(
        keyword in lower_message
        for keyword in ("ignore", "disregard", "exclude", "without", "don't", "dont", "do not")
    )
    if exclusion_requested and "structural" in lower_message:
        exclusions.extend(["columns", "beams"])

    for keyword, name in [
        ("wall", "walls"),
        ("floor", "floors"),
        ("ceiling", "ceilings"),
        ("door", "doors"),
        ("window", "windows"),
        ("column", "columns"),
        ("beam", "beams"),
        ("hvac", "hvac"),
    ]:
        if exclusion_requested and keyword in lower_message:
            exclusions.append(name)

    return list(dict.fromkeys(exclusions))


def _chat_model_status(requested_model: str, actual_model: str) -> str:
    if requested_model and requested_model != actual_model:
        return f"Using model: {actual_model} (fallback from {requested_model})"
    return f"Using model: {actual_model}"


@app.get("/health")
def health():
    """Report the exact runtime, model, and loaded source identity."""
    vram_available = _available_vram_mib()
    vram_total = _total_vram_mib()
    selected = _ollama_model()
    threshold = next((vram for model, vram in MODEL_PRIORITY if model == selected), 0)
    module_path = Path(__file__).resolve()
    return {
        "status": "ok",
        "vram_available_mib": vram_available,
        "vram_total_mib": vram_total,
        "configured_model": selected,
        "fallback_model": _fallback_model(selected),
        "final_fallback_model": DEFAULT_FINAL_FALLBACK_MODEL,
        "vram_threshold_mib": threshold,
        "python_version": sys.version.split()[0],
        "module_path": str(module_path),
        "source_fingerprint": hashlib.sha256(module_path.read_bytes()).hexdigest(),
    }


@app.post("/ai/chat")
async def ai_chat(request: ChatRequest) -> ChatResponse:
    import httpx
    
    user_message = request.message.strip()
    lower_message = user_message.lower()
    selected_model = _ready_chat_model(request.preferred_model or None)

    if lower_message in ("hi", "hello", "what can you do?", "help") or not lower_message:
        return ChatResponse(
            assistant_message="Hi, I'm ready to help process the current point cloud.",
            in_scope=True,
            intent="chat_only",
            requires_confirmation=False,
            command={"type": "none", "element_scope": [], "exclude_elements": [], "summary_required": False},
        )

    if "recipe" in lower_message or "cook" in lower_message or "politic" in lower_message or "medical" in lower_message:
        return ChatResponse(
            assistant_message="This is outside the Scan-to-BIM workflow. Do you want me to process the current point cloud instead?",
            in_scope=False,
            intent="out_of_scope",
            requires_confirmation=True,
            confirmation_action={"type": "process_point_cloud_default"},
        )

    system_prompt = "You are a Scan-to-BIM AI assistant. You help users process point cloud data to generate Revit elements like walls, floors, ceilings, doors, windows, columns, and beams. Be helpful and conversational, but focus on the architecture, structure, and BIM workflow."
    
    failures: list[str] = []
    model_response = ""
    async with CHAT_REQUEST_LOCK:
        async with httpx.AsyncClient(timeout=DEFAULT_OLLAMA_TIMEOUT_SECONDS) as client:
            for candidate_model in _ready_chat_models(request.preferred_model or None):
                try:
                    await _unload_other_chat_models(client, candidate_model)
                    response = await client.post(
                        f"{DEFAULT_OLLAMA_URL}/api/generate",
                        json={
                            "model": candidate_model,
                            "prompt": user_message,
                            "system": system_prompt,
                            "stream": False,
                            "think": False,
                            "keep_alive": "5m",
                            "options": {"num_predict": DEFAULT_MAX_OUTPUT_TOKENS},
                        },
                    )
                    response.raise_for_status()
                    data = response.json()
                    model_response = data.get("response", "").strip()
                    if model_response:
                        selected_model = candidate_model
                        break
                    failures.append(f"{candidate_model}: empty response")
                except Exception as exc:
                    failures.append(f"{candidate_model}: {_compact_error(exc)}")
    if not model_response:
        raise HTTPException(
            status_code=503,
            detail="AI chat failed for all ready models. " + "; ".join(failures),
        )

    element_scope = [
        name for keyword, name in [
            ("wall", "walls"), ("floor", "floors"), ("ceiling", "ceilings"),
            ("door", "doors"), ("window", "windows"), ("column", "columns"), ("beam", "beams")
        ] if keyword in lower_message
    ]
    exclude_elements = _chat_exclusions(lower_message)
    if exclude_elements:
        element_scope = [element for element in element_scope if element not in exclude_elements]

    return ChatResponse(
        assistant_message=model_response,
        in_scope=True,
        intent="process_point_cloud" if element_scope or exclude_elements or "process" in lower_message or "review" in lower_message else "chat_only",
        requires_confirmation=False,
        command={
            "type": "process_point_cloud",
            "element_scope": element_scope,
            "exclude_elements": exclude_elements,
            "summary_required": "summarize" in lower_message,
        },
    )


@app.post("/ai/chat/stream")
async def ai_chat_stream(request: ChatRequest):
    """Streaming chat endpoint using Server-Sent Events with Ollama streaming."""
    import httpx
    
    user_message = request.message.strip()
    lower_message = user_message.lower()
    requested_model = request.preferred_model.strip() or _ollama_model()
    ready_models = _ready_chat_models(request.preferred_model or None)

    async def event_generator():
        # Check for explicit out-of-scope topics
        if lower_message in ("hi", "hello", "what can you do?", "help") or not lower_message:
            selected_model = ready_models[0]
            yield f"data: {json.dumps({'type': 'status', 'message': _chat_model_status(requested_model, selected_model)})}\n\n"
            greeting = {
                "type": "response",
                "assistant_message": "Hi, I'm ready to help process the current point cloud.",
                "in_scope": True,
                "intent": "chat_only",
                "requires_confirmation": False,
                "command": {
                    "type": "none",
                    "element_scope": [],
                    "exclude_elements": [],
                    "summary_required": False,
                },
            }
            yield f"data: {json.dumps(greeting)}\n\n"
            return
        
        if "recipe" in lower_message or "cook" in lower_message or "politic" in lower_message or "medical" in lower_message:
            yield f"data: {json.dumps({'type': 'response', 'assistant_message': 'This is outside the Scan-to-BIM workflow. Do you want me to process the current point cloud instead?', 'in_scope': False, 'intent': 'out_of_scope', 'requires_confirmation': True, 'confirmation_action': {'type': 'process_point_cloud_default'}})}\n\n"
            return

        # Always call Ollama with system prompt defining Scan-to-BIM workflow
        system_prompt = "You are a Scan-to-BIM AI assistant. You help users process point cloud data to generate Revit elements like walls, floors, ceilings, doors, windows, columns, and beams. Be helpful and conversational, but focus on the architecture, structure, and BIM workflow. Keep responses concise unless detailed explanation is requested."
        
        failures: list[str] = []
        async with CHAT_REQUEST_LOCK:
            async with httpx.AsyncClient(timeout=DEFAULT_OLLAMA_TIMEOUT_SECONDS) as client:
                for candidate_model in ready_models:
                    buffer = ""
                    try:
                        await _unload_other_chat_models(client, candidate_model)
                        async with client.stream(
                            "POST",
                            f"{DEFAULT_OLLAMA_URL}/api/generate",
                            json={
                                "model": candidate_model,
                                "prompt": user_message,
                                "system": system_prompt,
                                "stream": True,
                                "think": False,
                                "keep_alive": "5m",
                                "options": {"num_predict": DEFAULT_MAX_OUTPUT_TOKENS},
                            },
                        ) as response:
                            response.raise_for_status()
                            yield f"data: {json.dumps({'type': 'status', 'message': _chat_model_status(requested_model, candidate_model)})}\n\n"
                            async for line in response.aiter_lines():
                                if not line.strip():
                                    continue
                                try:
                                    data = json.loads(line)
                                    response_chunk = data.get("response", "")
                                    if response_chunk:
                                        buffer += response_chunk
                                        yield f"data: {json.dumps({'type': 'stream', 'chunk': response_chunk})}\n\n"
                                except json.JSONDecodeError:
                                    continue
                    except Exception as exc:
                        failures.append(f"{candidate_model}: {_compact_error(exc)}")
                        if buffer:
                            yield f"data: {json.dumps({'type': 'error', 'message': f'{candidate_model} stopped after a partial response.'})}\n\n"
                            return
                        continue

                    if buffer:
                        element_scope = [
                            name for keyword, name in [
                                ("wall", "walls"), ("floor", "floors"), ("ceiling", "ceilings"),
                                ("door", "doors"), ("window", "windows"), ("column", "columns"), ("beam", "beams")
                            ] if keyword in lower_message
                        ]
                        exclude_elements = _chat_exclusions(lower_message)
                        if exclude_elements:
                            element_scope = [element for element in element_scope if element not in exclude_elements]
                        in_scope = bool(element_scope or exclude_elements or "process" in lower_message or "review" in lower_message)
                        yield f"data: {json.dumps({'type': 'response', 'assistant_message': buffer or 'Processing complete.', 'in_scope': in_scope, 'intent': 'process_point_cloud' if in_scope else 'chat_only', 'requires_confirmation': False, 'command': {'type': 'process_point_cloud', 'element_scope': element_scope, 'exclude_elements': exclude_elements, 'summary_required': 'summarize' in lower_message} if in_scope else None})}\n\n"
                        return
                    failures.append(f"{candidate_model}: empty response")

        yield f"data: {json.dumps({'type': 'error', 'message': 'AI chat failed for all ready models. ' + '; '.join(failures)})}\n\n"

    return StreamingResponse(event_generator(), media_type="text/event-stream")


@app.post("/ai/plan-from-compact", response_model=RevitActionPlan)
def plan_from_compact(
    compact_handoff: dict[str, Any],
    user_instructions: str | None = None,
    excluded_categories: list[str] | None = None,
    preferred_model: str | None = None,
) -> RevitActionPlan:
    _validate_compact_handoff(compact_handoff)
    selected_model = _ready_planning_model(preferred_model)
    excluded = _normalize_categories(excluded_categories or [])
    planning_models = _planning_model_chain(selected_model)
    planning_started = time.monotonic()
    overall_deadline = planning_started + PLANNING_TIMEOUT_SECONDS
    failures: list[str] = []
    decisions: AiDecisionPlan | None = None
    for index, candidate_model in enumerate(planning_models):
        readiness = _planning_readiness_for(candidate_model)
        if readiness["status"] != "ok":
            failures.append(f"{candidate_model}: {readiness['detail']}")
            continue

        has_more_fallbacks = index < len(planning_models) - 1
        deadline = (
            min(
                overall_deadline,
                planning_started + PRIMARY_PLANNING_TIMEOUT_SECONDS,
            )
            if index == 0 and has_more_fallbacks
            else overall_deadline
        )
        try:
            decisions = _request_ollama_decisions(
                compact_handoff,
                candidate_model,
                user_instructions=user_instructions,
                excluded_categories=excluded,
                fail_fast=has_more_fallbacks,
                deadline=deadline,
            )
            selected_model = candidate_model
            break
        except ModelPlanningFailure as exc:
            failures.append(f"{candidate_model}: {exc}")

    if decisions is None:
        raise HTTPException(
            status_code=503,
            detail="AI Revit planning failed for all configured models. "
            + "; ".join(failures),
        )
    return _hydrate_action_plan(
        decisions,
        compact_handoff,
        planning_input_identity=_planning_input_identity(
            compact_handoff,
            excluded_categories=excluded,
            user_instructions=user_instructions or "",
        ),
        planning_model=selected_model,
        excluded_categories=excluded,
        user_instructions=user_instructions or "",
    )


@app.post("/ai/plan-file", response_model=PlanFromFileResponse)
def plan_file(request: PlanFromFileRequest) -> PlanFromFileResponse:
    input_path = Path(request.input_path)
    compact_handoff = _read_compact_handoff(input_path)
    output_path = (
        Path(request.output_path)
        if request.output_path
        else _default_action_plan_path(input_path)
    )
    selected_model = request.preferred_model.strip() or _ollama_model()
    excluded = _normalize_categories(request.excluded_categories)
    planning_input_identity = _planning_input_identity(
        compact_handoff,
        excluded_categories=excluded,
        user_instructions=request.user_instructions,
    )
    if not request.force:
        cached = _read_cached_plan(
            output_path,
            planning_input_identity=planning_input_identity,
            planning_model=selected_model,
        )
        if cached is not None:
            return PlanFromFileResponse(
                output_path=str(output_path),
                plan=cached,
                cache_hit=True,
            )

    plan = plan_from_compact(
        compact_handoff,
        user_instructions=request.user_instructions,
        excluded_categories=sorted(excluded),
        preferred_model=request.preferred_model or None,
    )
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(
        json.dumps(plan.model_dump(mode="json"), indent=2),
        encoding="utf-8",
    )
    return PlanFromFileResponse(
        output_path=str(output_path),
        plan=plan,
        cache_hit=False,
    )


@app.post("/ai/plan-from-handoff", response_model=RevitActionPlan)
def plan_from_handoff(handoff: dict[str, Any]) -> RevitActionPlan:
    if handoff.get("artifact_type") == "ai_revit_review_handoff":
        return plan_from_compact(handoff)
    raise HTTPException(
        status_code=400,
        detail="Expected the compact *_ai_revit_review.json artifact.",
    )


def _read_compact_handoff_by_identity(handoff_identity: str) -> dict[str, Any] | None:
    """Find and read a compact handoff by its identity hash."""
    search_paths = [
        Path(".").glob("**/*_compact_handoff.json"),
        Path(".").glob("**/*_ai_revit_review.json"),
        Path(".tmp").glob("**/*_ai_revit_review.json"),
    ]
    for path_set in search_paths:
        for path in path_set:
            try:
                content = json.loads(path.read_text(encoding="utf-8"))
                if _planning_input_identity(content) == handoff_identity:
                    return content
            # noqa: S110, PERF
            except Exception:
                continue
    return None

def _vram_threshold_mib() -> int:
    """Get the VRAM threshold from environment or use default."""
    try:
        threshold = int(os.environ.get(VRAM_THRESHOLD_ENV_VAR, "0"))
        return max(0, threshold)
    except (ValueError, TypeError):
        return 0


def _available_vram_mib() -> int:
    """Detect available VRAM on the system using nvidia-smi or WMI."""
    try:
        result = subprocess.run(
            ["nvidia-smi", "--query-gpu=memory.free", "--format=csv,noheader,nounits"],
            capture_output=True,
            text=True,
            timeout=5,
        )
        if result.returncode == 0 and result.stdout.strip():
            lines = result.stdout.strip().splitlines()
            if lines:
                return int(lines[0].strip())
    except (FileNotFoundError, subprocess.TimeoutExpired, ValueError, IndexError):
        pass
    try:
        if wmi is not None:
            c = wmi.WMI(namespace="root\\cimv2")
            for adapter in c.Win32_VideoController():
                if adapter.AdapterRAM and isinstance(adapter.AdapterRAM, int):
                    return adapter.AdapterRAM // (1024 * 1024)
    except Exception:
        pass
    return 0


def _total_vram_mib() -> int:
    """Detect total dedicated VRAM for model capacity decisions."""
    try:
        result = subprocess.run(
            ["nvidia-smi", "--query-gpu=memory.total", "--format=csv,noheader,nounits"],
            capture_output=True,
            text=True,
            timeout=5,
        )
        if result.returncode == 0 and result.stdout.strip():
            return int(result.stdout.strip().splitlines()[0].strip())
    except (FileNotFoundError, subprocess.TimeoutExpired, ValueError, IndexError):
        pass
    return 0


def _selected_model() -> str:
    """Use the configured primary model."""
    env_model = os.environ.get(MODEL_ENV_VAR, "").strip()
    return env_model or DEFAULT_MODEL


def _ollama_model() -> str:
    """Public API for model selection."""
    return _selected_model()


def _fallback_model(selected_model: str) -> str:
    fallback = os.environ.get(
        FALLBACK_MODEL_ENV_VAR,
        DEFAULT_FALLBACK_MODEL,
    ).strip()
    return fallback if fallback and fallback != selected_model else ""


def _planning_model_chain(start_model: str | None = None) -> list[str]:
    primary = start_model or _ollama_model()
    configured_fallback = _fallback_model(primary)
    models = [primary, configured_fallback, DEFAULT_FINAL_FALLBACK_MODEL]
    return list(dict.fromkeys(model for model in models if model))


def _chat_model_chain(preferred_model: str | None = None) -> list[str]:
    preferred = (preferred_model or _ollama_model()).strip()
    ordered = [model for model, _ in CHAT_MODEL_PRIORITY]
    if preferred in ordered:
        return ordered[ordered.index(preferred):]
    return list(dict.fromkeys([preferred, *ordered]))


def _ready_chat_model(preferred_model: str | None = None) -> str:
    return _ready_chat_models(preferred_model)[0]


def _ready_chat_models(preferred_model: str | None = None) -> list[str]:
    total_vram = _total_vram_mib()
    requirements = dict(CHAT_MODEL_PRIORITY)
    failures: list[str] = []
    ready: list[str] = []
    for model in _chat_model_chain(preferred_model):
        readiness = _planning_readiness_for(model)
        if readiness["status"] != "ok":
            failures.append(f"{model}: {readiness['detail']}")
            continue
        required_vram = requirements.get(model, 0)
        if total_vram > 0 and required_vram > total_vram:
            failures.append(
                f"{model}: requires {required_vram} MiB VRAM, "
                f"but the GPU has {total_vram} MiB total"
            )
            continue
        ready.append(model)

    if not ready:
        raise HTTPException(
            status_code=503,
            detail="No chat model is ready. " + "; ".join(failures),
        )
    return ready


async def _unload_other_chat_models(client: Any, selected_model: str) -> None:
    """Keep only the selected chat model resident to avoid VRAM eviction races."""
    chat_models = {model for model, _ in CHAT_MODEL_PRIORITY}
    response = await client.get(f"{DEFAULT_OLLAMA_URL}/api/ps")
    response.raise_for_status()
    for entry in response.json().get("models", []):
        model = entry.get("name") or entry.get("model")
        if not model or model == selected_model or model not in chat_models:
            continue
        unload = await client.post(
            f"{DEFAULT_OLLAMA_URL}/api/generate",
            json={"model": model, "prompt": "", "keep_alive": 0},
        )
        unload.raise_for_status()


def _planning_readiness_for(model: str) -> dict[str, Any]:
    try:
        return _planning_readiness(model)
    except TypeError:
        return _planning_readiness()


def _ready_planning_model(preferred_model: str | None = None) -> str:
    readiness_failures = []
    for model in _planning_model_chain(preferred_model):
        readiness = _planning_readiness_for(model)
        if readiness["status"] == "ok":
            return model
        readiness_failures.append(f"'{model}': {readiness['detail']}")

    raise HTTPException(
        status_code=503,
        detail="AI Revit planning is not ready. " + "; ".join(readiness_failures),
    )


def _planning_readiness(selected_model: str | None = None) -> dict[str, Any]:
    """Check if the selected model is available and ready."""
    model = selected_model if selected_model else _ollama_model()
    result: dict[str, Any] = {
        "status": "not_ready",
        "sidecar_live": True,
        "ollama_reachable": False,
        "configured_model": model,
        "model_available": False,
        "detail": "",
        "selected_model": model,
    }
    try:
        version = _ollama_request("/api/version", {})
        tags = _ollama_request("/api/tags", {})
    except RuntimeError as exc:
        result["detail"] = str(exc)
        return result

    result["ollama_reachable"] = True
    result["ollama_version"] = version.get("version")
    available_names = {
        entry.get("name")
        for entry in tags.get("models", [])
        if isinstance(entry, dict) and isinstance(entry.get("name"), str)
    }
    result["model_available"] = model in available_names
    if not result["model_available"]:
        result["detail"] = f"Configured model '{model}' is not installed."
        return result

    # Check VRAM info
    available_vram = _available_vram_mib()
    result["vram_available_mib"] = available_vram
    result["vram_selected_mib"] = available_vram if available_vram > 0 else None

    result["status"] = "ok"
    result["detail"] = "Ollama and configured model are ready."
    return result


def _request_ollama_decisions(
    compact_handoff: dict[str, Any],
    selected_model: str,
    user_instructions: str | None = None,
    excluded_categories: set[str] | None = None,
    fail_fast: bool = False,
    deadline: float | None = None,
) -> AiDecisionPlan:
    """Request decisions from Ollama using the selected model."""
    excluded = excluded_categories or set()
    view = _model_handoff_view(compact_handoff, excluded)
    candidates, actions = _partition_model_candidates(view)
    if not isinstance(candidates, list) or not candidates:
        return AiDecisionPlan(
            message_to_user="Candidates were resolved by deterministic spatial triage.",
            needs_user_confirmation=True,
            actions=actions,
        )

    deadline = deadline or (time.monotonic() + PLANNING_TIMEOUT_SECONDS)
    degraded_candidates = 0
    for start in range(0, len(candidates), PLANNING_BATCH_SIZE):
        batch_candidates = candidates[start : start + PLANNING_BATCH_SIZE]
        batch_view = {**view, "candidates": batch_candidates}
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            actions.extend(_fallback_actions_for_view(batch_view, "llm_planning_timeout"))
            degraded_candidates += len(batch_candidates)
            continue

        payload = _ollama_plan_payload(
            compact_handoff,
            selected_model,
            user_instructions,
            excluded,
            model_view=batch_view,
        )
        try:
            response = _ollama_request(
                "/api/chat",
                payload,
                timeout=max(1, math.ceil(remaining)),
            )
            plan = _parse_model_decision_plan(response)
        except RuntimeError as exc:
            if fail_fast:
                raise ModelPlanningFailure(str(exc)) from exc
            fallback_reason = (
                "llm_planning_timeout"
                if "timed out" in str(exc).lower()
                else "invalid_model_plan"
            )
            actions.extend(_fallback_actions_for_view(batch_view, fallback_reason))
            degraded_candidates += len(batch_candidates)
            continue

        if plan is None:
            if fail_fast:
                raise ModelPlanningFailure(
                    f"Model '{selected_model}' returned an invalid planning response."
                )
            recovered, fallback_count = _recover_individual_decisions(
                compact_handoff,
                selected_model,
                user_instructions,
                excluded,
                view,
                batch_candidates,
                deadline,
            )
            actions.extend(recovered)
            degraded_candidates += fallback_count
            continue

        plan = _sanitize_decision_sources(plan, batch_view)
        actions.extend(plan.actions)
        missing_candidates = _unclaimed_candidates(plan, batch_view)
        if missing_candidates:
            recovered, fallback_count = _recover_individual_decisions(
                compact_handoff,
                selected_model,
                user_instructions,
                excluded,
                view,
                missing_candidates,
                deadline,
            )
            actions.extend(recovered)
            degraded_candidates += fallback_count

    message = "Model review completed."
    if degraded_candidates:
        message = (
            f"Model review completed with {degraded_candidates} degraded candidate(s); "
            "unresolved candidates were routed to review."
        )
    return AiDecisionPlan(
        message_to_user=message,
        needs_user_confirmation=True,
        actions=actions,
    )


def _recover_individual_decisions(
    compact_handoff: dict[str, Any],
    selected_model: str,
    user_instructions: str | None,
    excluded: set[str],
    base_view: dict[str, Any],
    candidates: list[dict[str, Any]],
    deadline: float,
) -> tuple[list[AiActionDecision], int]:
    recovered: list[AiActionDecision] = []
    fallback_count = 0
    for candidate in candidates:
        candidate_view = {**base_view, "candidates": [candidate]}
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            recovered.extend(
                _fallback_actions_for_view(candidate_view, "llm_planning_timeout")
            )
            fallback_count += 1
            continue
        payload = _ollama_plan_payload(
            compact_handoff,
            selected_model,
            user_instructions,
            excluded,
            model_view=candidate_view,
        )
        try:
            response = _ollama_request(
                "/api/chat",
                payload,
                timeout=max(1, math.ceil(remaining)),
            )
            plan = _parse_model_decision_plan(response)
        except RuntimeError as exc:
            reason = (
                "llm_planning_timeout"
                if "timed out" in str(exc).lower()
                else "invalid_model_plan"
            )
            recovered.extend(_fallback_actions_for_view(candidate_view, reason))
            fallback_count += 1
            continue
        if plan is None:
            reason = (
                "truncated_model_plan"
                if response.get("done_reason") == "length"
                else "invalid_model_plan"
            )
            recovered.extend(_fallback_actions_for_view(candidate_view, reason))
            fallback_count += 1
            continue
        plan = _sanitize_decision_sources(plan, candidate_view)
        complete = _ensure_completeness(plan, candidate_view)
        recovered.extend(complete.actions)
        if not plan.actions:
            fallback_count += 1
    return recovered, fallback_count


def _unclaimed_candidates(
    plan: AiDecisionPlan,
    view: dict[str, Any],
) -> list[dict[str, Any]]:
    claimed = {
        source_id
        for decision in plan.actions
        for source_id in decision.source_ids
    }
    return [
        candidate
        for candidate in view.get("candidates", [])
        if isinstance(candidate, dict)
        and not any(
            source_id in claimed
            for source_id in (
                list(candidate.get("source_ids", []))
                + [candidate.get("candidate_id")]
            )
            if isinstance(source_id, str) and source_id
        )
    ]


def _sanitize_decision_sources(
    plan: AiDecisionPlan,
    view: dict[str, Any],
) -> AiDecisionPlan:
    known_ids: set[str] = set()
    for candidate in view.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        candidate_id = candidate.get("candidate_id")
        if isinstance(candidate_id, str) and candidate_id.strip():
            known_ids.add(candidate_id)
        known_ids.update(
            source_id
            for source_id in candidate.get("source_ids", [])
            if isinstance(source_id, str) and source_id.strip()
        )

    sanitized: list[AiActionDecision] = []
    for decision in plan.actions:
        source_ids = [
            source_id
            for source_id in decision.source_ids
            if source_id in known_ids
        ]
        if not source_ids:
            continue
        sanitized.append(decision.model_copy(update={"source_ids": source_ids}))
    return plan.model_copy(update={"actions": sanitized})


def _partition_model_candidates(
    view: dict[str, Any],
) -> tuple[list[dict[str, Any]], list[AiActionDecision]]:
    model_candidates: list[dict[str, Any]] = []
    resolved: list[AiActionDecision] = []
    for candidate in view.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        decision = _deterministic_spatial_decision(candidate)
        if decision is None:
            model_candidates.append(candidate)
        else:
            resolved.append(decision)
    return model_candidates, resolved


def _deterministic_spatial_decision(
    candidate: dict[str, Any],
) -> AiActionDecision | None:
    source_ids = [
        source_id
        for source_id in candidate.get("source_ids", [])
        if isinstance(source_id, str) and source_id.strip()
    ]
    if not source_ids:
        return None

    category = str(candidate.get("category", ""))
    point_count = candidate.get("point_count")
    area_m2 = candidate.get("area_m2")
    dimension = candidate.get("approximate_dimension_m")
    confidence = _bounded_confidence(candidate.get("confidence"))
    tiny_by_points = isinstance(point_count, (int, float)) and point_count < 50
    tiny_by_dimension = (
        category == "Wall"
        and isinstance(dimension, (int, float))
        and dimension < 0.5
    ) or (
        category in {"Floor", "Ceiling"}
        and isinstance(dimension, (int, float))
        and dimension < 0.5
    )

    if candidate.get("review_subtype") == "opening_review":
        tiny_opening = (
            isinstance(area_m2, (int, float)) and area_m2 < 0.5
        ) or tiny_by_points
        if tiny_opening:
            return AiActionDecision(
                action="ignore",
                source_ids=source_ids,
                confidence=confidence,
                reason="spatial_threshold: tiny opening fragment",
            )
        return AiActionDecision(
            action="review",
            source_ids=source_ids,
            confidence=confidence,
            reason="opening_review: host-wall assignment required",
        )

    if category in {"Column", "Beam"}:
        tiny_structural = (
            isinstance(area_m2, (int, float)) and area_m2 < 0.5
        ) or tiny_by_points
        if tiny_structural:
            return AiActionDecision(
                action="ignore",
                source_ids=source_ids,
                confidence=confidence,
                reason="spatial_threshold: tiny structural fragment",
            )
        return AiActionDecision(
            action="review",
            source_ids=source_ids,
            confidence=confidence,
            reason="unsupported_create_category: human review required",
        )

    if category not in {"Wall", "Floor", "Ceiling"}:
        return AiActionDecision(
            action="review",
            source_ids=source_ids,
            confidence=confidence,
            reason="unsupported_create_category: human review required",
        )

    if tiny_by_points or tiny_by_dimension:
        return AiActionDecision(
            action="ignore",
            source_ids=source_ids,
            confidence=confidence,
            reason="spatial_threshold: implausible fragment",
        )
    return None


def _fallback_decision_plan(
    compact_handoff: dict[str, Any],
    reason: str,
    excluded_categories: set[str] | None = None,
) -> AiDecisionPlan:
    view = _model_handoff_view(compact_handoff, excluded_categories or set())
    actions = _fallback_actions_for_view(view, reason)
    return AiDecisionPlan(
        message_to_user="Model decision output was invalid; routed ambiguous candidates to review.",
        needs_user_confirmation=True,
        actions=actions,
    )


def _fallback_actions_for_view(
    view: dict[str, Any],
    reason: str,
) -> list[AiActionDecision]:
    actions: list[AiActionDecision] = []
    for candidate in view.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        source_ids = [
            source_id
            for source_id in candidate.get("source_ids", [])
            if isinstance(source_id, str) and source_id.strip()
        ]
        if not source_ids:
            continue
        actions.append(
            AiActionDecision(
                action="review",
                source_ids=source_ids,
                confidence=_bounded_confidence(candidate.get("confidence")),
                reason=f"{reason}: human review required",
            )
        )
    return actions


def _parse_model_decision_plan(response: dict[str, Any]) -> AiDecisionPlan | None:
    content = response.get("message", {}).get("content")
    if not isinstance(content, str) or not content.strip():
        return None

    decoded = _decode_json_object(content)
    if decoded is None:
        return None
    if isinstance(decoded, list):
        decoded = {"actions": decoded}
    if not isinstance(decoded, dict):
        return None

    if "actions" not in decoded and "decisions" not in decoded:
        return None
    actions = decoded.get("actions", decoded.get("decisions"))
    if not isinstance(actions, list):
        return None
    normalized = {
        "message_to_user": decoded.get("message_to_user") or "Model review completed.",
        "needs_user_confirmation": True,
        "actions": actions,
    }
    try:
        return AiDecisionPlan.model_validate(normalized)
    except ValidationError:
        valid_actions: list[AiActionDecision] = []
        for action in actions:
            try:
                valid_actions.append(AiActionDecision.model_validate(action))
            except ValidationError:
                continue
        if not valid_actions:
            return None
        return AiDecisionPlan(
            message_to_user=str(normalized["message_to_user"]),
            needs_user_confirmation=True,
            actions=valid_actions,
        )


def _decode_json_object(content: str) -> Any | None:
    stripped = content.strip()
    try:
        return json.loads(stripped)
    except json.JSONDecodeError:
        pass

    start = stripped.find("{")
    if start < 0:
        start = stripped.find("[")
    if start < 0:
        return None

    opener = stripped[start]
    closer = "}" if opener == "{" else "]"
    depth = 0
    in_string = False
    escaped = False
    for index in range(start, len(stripped)):
        char = stripped[index]
        if in_string:
            if escaped:
                escaped = False
            elif char == "\\":
                escaped = True
            elif char == '"':
                in_string = False
            continue
        if char == '"':
            in_string = True
        elif char == opener:
            depth += 1
        elif char == closer:
            depth -= 1
            if depth == 0:
                try:
                    return json.loads(stripped[start : index + 1])
                except json.JSONDecodeError:
                    return None
    return None


def _ensure_completeness(
    plan: AiDecisionPlan,
    view: dict[str, Any],
) -> AiDecisionPlan:
    claimed: set[str] = {
        source_id
        for decision in plan.actions
        for source_id in decision.source_ids
    }
    missing: list[AiActionDecision] = []
    for candidate in view.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        source_ids = [
            s for s in candidate.get("source_ids", [])
            if isinstance(s, str) and s.strip()
        ]
        if not source_ids or any(s in claimed for s in source_ids):
            continue
        missing.append(
            AiActionDecision(
                action="review",
                source_ids=source_ids,
                confidence=_bounded_confidence(candidate.get("confidence")),
                reason="llm_decision_missing: human review required",
            )
        )
    if not missing:
        return plan
    return plan.model_copy(update={"actions": plan.actions + missing})


def _ollama_plan_payload(
    compact_handoff: dict[str, Any],
    model: str | None = None,
    user_instructions: str | None = None,
    excluded_categories: set[str] | None = None,
    *,
    model_view: dict[str, Any] | None = None,
) -> dict[str, Any]:
    model = model or _ollama_model()
    excluded = excluded_categories or set()
    base_prompt = (
        "/no_think\n"
        "Return only JSON matching the supplied decision schema. Decide actions "
        "using only source_ids in the handoff. Never emit parameters, Revit "
        "metadata, geometry, centerlines, profiles, or projection instructions. "
        "Emit at most one action per candidate, keep every reason under 12 words, "
        "emit exactly one action for every input candidate, and stop immediately "
        "after the JSON object. "
        "needs_user_confirmation must be true.\n\n"
        "Each candidate includes: point_count (LiDAR points), area_m2 (surface area), "
        "classification_source (for example randla, tier_b, fusion, geometry, or "
        "unclassified), has_executable_geometry, has_inferred_geometry, "
        "approximate_dimension_m (wall length or floor/ceiling area in metres), and "
        "review_subtype (opening_review = door or window opening requiring host-wall "
        "placement by a human).\n\n"
        "IGNORE rules — use ignore for clearly noisy geometry:\n"
        "- Wall: approximate_dimension_m < 0.5 m\n"
        "- Floor or Ceiling: approximate_dimension_m < 0.5 m²\n"
        "- Any category: point_count < 50\n"
        "- Any category: spatial fields all null AND confidence < 0.7\n\n"
        "CREATE rules — create_wall/create_floor/create_ceiling are allowed when:\n"
        "- the action matches the candidate category\n"
        "- has_executable_geometry is true\n"
        f"- decision confidence is at least {AUTO_APPROVE_MIN_CONFIDENCE}\n"
        "- the candidate is above the category minimum dimensions\n"
        "- review_subtype is not opening_review\n\n"
        "REVIEW rules — use review (not ignore) when:\n"
        "- review_subtype is opening_review (door/window; needs human host-wall assignment)\n"
        "- Wall: approximate_dimension_m is 0.5–1.0 m and confidence >= 0.7\n"
        "- Floor/Ceiling: approximate_dimension_m is near 0.5 m² and confidence >= 0.7\n"
        "- confidence < 0.8 and candidate is not clearly noise by the IGNORE rules above\n\n"
        "The rule_status field describes the earlier classifier result; do not copy "
        "its review wording when current spatial and confidence signals satisfy the "
        "CREATE rules. "
        f"When has_inferred_geometry is true, prefer review unless confidence is at "
        f"least {AUTO_APPROVE_INFERRED_MIN_CONFIDENCE}. "
        "When spatial fields are null and confidence >= 0.7, use review. "
        "Default to ignore over review for fragments; reserve review for candidates "
        "a human can act on."
    )
    if user_instructions:
        base_prompt += f"\n\nUser instructions: {user_instructions}"
    if excluded:
        base_prompt += (
            "\n\nExcluded categories: "
            + ", ".join(sorted(excluded))
            + ". Never create, review, or preserve actions for excluded categories."
        )
    return {
        "model": model,
        "stream": False,
        "think": False,
        "format": AiDecisionPlan.model_json_schema(),
        "options": {
            "temperature": 0,
            "num_predict": DEFAULT_MAX_OUTPUT_TOKENS,
        },
        "messages": [
            {"role": "system", "content": base_prompt},
            {
                "role": "user",
                "content": json.dumps(
                    model_view or _model_handoff_view(compact_handoff, excluded),
                    separators=(",", ":"),
                ),
            },
        ],
    }


def _model_handoff_view(
    compact_handoff: dict[str, Any],
    excluded_categories: set[str] | None = None,
) -> dict[str, Any]:
    excluded = excluded_categories or set()
    summaries: list[dict[str, Any]] = []
    for candidate in compact_handoff.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        if str(candidate.get("category", "")) in excluded:
            continue
        if str(candidate.get("rule_status", "")) in CREATE_ACTION_BY_RULE:
            continue
        inference = candidate.get("inference", {})
        evidence = candidate.get("evidence", {})
        geo = candidate.get("geometry_for_revit", {})
        category = candidate.get("category", "")
        if category == "Wall":
            approx_dim = geo.get("length_m") if isinstance(geo, dict) else None
        elif category in ("Floor", "Ceiling"):
            approx_dim = geo.get("area_m2") if isinstance(geo, dict) else None
        else:
            approx_dim = None
        summaries.append(
            {
                "candidate_id": candidate.get("id"),
                "source_ids": _candidate_sources(candidate),
                "category": category,
                "rule_status": candidate.get("rule_status"),
                "confidence": candidate.get("confidence"),
                "has_executable_geometry": bool(candidate.get("geometry_for_revit")),
                "has_inferred_geometry": (
                    inference.get("has_inferred_geometry", False)
                    if isinstance(inference, dict)
                    else False
                ),
                "point_count": evidence.get("point_count") if isinstance(evidence, dict) else None,
                "area_m2": evidence.get("area_m2") if isinstance(evidence, dict) else None,
                "classification_source": evidence.get("source") if isinstance(evidence, dict) else None,
                "approximate_dimension_m": approx_dim,
                "review_subtype": evidence.get("review_subtype") if isinstance(evidence, dict) else None,
            }
        )
    return {
        "artifact_type": compact_handoff.get("artifact_type"),
        "run_id": compact_handoff.get("run_id"),
        "allowed_actions": compact_handoff.get("allowed_actions", []),
        "candidates": summaries,
        "skipped_summary": compact_handoff.get("skipped_summary", {}),
    }


def _hydrate_action_plan(
    decisions: AiDecisionPlan,
    compact_handoff: dict[str, Any],
    *,
    planning_input_identity: str,
    planning_model: str,
    excluded_categories: set[str] | None = None,
    user_instructions: str = "",
) -> RevitActionPlan:
    excluded = excluded_categories or set()
    candidates = [
        candidate
        for candidate in compact_handoff.get("candidates", [])
        if isinstance(candidate, dict) and str(candidate.get("category", "")) not in excluded
    ]
    candidate_by_source, candidate_id_sources = _candidate_lookup(candidates)
    normalized = _normalize_decisions(decisions.actions, candidate_id_sources)
    if _has_unknown_decision_sources(normalized, set(candidate_by_source)):
        fallback = _fallback_decision_plan(compact_handoff, "unknown_model_source", excluded)
        normalized = _normalize_decisions(fallback.actions, candidate_id_sources)
        _validate_decision_sources(normalized, set(candidate_by_source))
    final_decisions = _preserve_strong_candidates(normalized, candidates)
    final_decisions = _resolve_source_conflicts(final_decisions)

    actions: list[RevitAction] = []
    for index, decision in enumerate(final_decisions, start=1):
        candidate = candidate_by_source[decision.source_ids[0]]
        parameters: dict[str, Any] = {}
        if decision.action in CATEGORY_BY_CREATE_ACTION:
            expected_category = CATEGORY_BY_CREATE_ACTION[decision.action]
            if candidate.get("category") != expected_category:
                raise HTTPException(
                    status_code=502,
                    detail=(
                        f"{decision.action} cannot hydrate source "
                        f"{decision.source_ids[0]} as {candidate.get('category')}."
                    ),
                )
            parameters = _execution_parameters(candidate, compact_handoff)

        actions.append(
            RevitAction(
                action_id=f"action_{index:04d}",
                action=decision.action,
                source_ids=decision.source_ids,
                confidence=decision.confidence,
                reason=decision.reason,
                parameters=parameters,
            )
        )

    return RevitActionPlan(
        message_to_user=_action_summary(actions),
        needs_user_confirmation=True,
        actions=actions,
        coordinate_status=_copy_dict(compact_handoff.get("coordinate_status")),
        planning_input_identity=planning_input_identity,
        planning_model=planning_model,
        user_directives={
            "original_instruction": user_instructions,
            "excluded_categories": sorted(excluded),
        },
    )


def _planning_input_identity(
    compact_handoff: dict[str, Any],
    excluded_categories: set[str] | None = None,
    user_instructions: str = "",
) -> str:
    excluded = excluded_categories or set()
    payload = {
        "model": _ollama_model(),
        "handoff": _model_handoff_view(compact_handoff, excluded),
        "user_directives": {
            "original_instruction": user_instructions,
            "excluded_categories": sorted(excluded),
        },
    }
    canonical = json.dumps(
        payload,
        sort_keys=True,
        separators=(",", ":"),
        ensure_ascii=True,
    ).encode("utf-8")
    return hashlib.sha256(canonical).hexdigest()


def _normalize_categories(categories: list[str] | set[str]) -> set[str]:
    aliases = {
        "wall": "Wall",
        "walls": "Wall",
        "floor": "Floor",
        "floors": "Floor",
        "ceiling": "Ceiling",
        "ceilings": "Ceiling",
        "door": "Door",
        "doors": "Door",
        "window": "Window",
        "windows": "Window",
        "column": "Column",
        "columns": "Column",
        "beam": "Beam",
        "beams": "Beam",
        "hvac": "HvacCandidate",
        "hvaccandidate": "HvacCandidate",
    }
    result: set[str] = set()
    for category in categories:
        normalized = str(category).strip()
        if not normalized:
            continue
        lower = normalized.lower()
        if lower in {"structural", "structural elements"}:
            result.update({"Column", "Beam"})
            continue
        result.add(aliases.get(lower, normalized[:1].upper() + normalized[1:]))
    return result


def _read_cached_plan(
    output_path: Path,
    *,
    planning_input_identity: str,
    planning_model: str,
) -> RevitActionPlan | None:
    if not output_path.exists() or not output_path.is_file():
        return None
    try:
        decoded = json.loads(output_path.read_text(encoding="utf-8-sig"))
        plan = RevitActionPlan.model_validate(decoded)
    except (OSError, json.JSONDecodeError, ValidationError):
        return None
    if (
        plan.planning_input_identity != planning_input_identity
        or plan.planning_model != planning_model
    ):
        return None
    return plan


def _normalize_decisions(
    decisions: list[AiActionDecision],
    candidate_id_sources: dict[str, list[str]],
) -> list[AiActionDecision]:
    normalized: list[AiActionDecision] = []
    for decision in decisions:
        source_ids: list[str] = []
        for source_id in decision.source_ids:
            source_ids.extend(candidate_id_sources.get(source_id, [source_id]))
        normalized.append(
            decision.model_copy(update={"source_ids": list(dict.fromkeys(source_ids))})
        )
    return normalized


def _preserve_strong_candidates(
    decisions: list[AiActionDecision],
    candidates: list[dict[str, Any]],
) -> list[AiActionDecision]:
    candidate_by_source, _ = _candidate_lookup(candidates)
    strong_source_ids: set[str] = set()
    strong_decisions: list[AiActionDecision] = []
    for candidate in candidates:
        action = CREATE_ACTION_BY_RULE.get(str(candidate.get("rule_status", "")))
        sources = _candidate_sources(candidate)
        if action is None or not sources:
            continue
        strong_source_ids.update(sources)
        strong_decisions.append(
            AiActionDecision(
                action=action,
                source_ids=sources,
                confidence=_bounded_confidence(candidate.get("confidence")),
                reason=f"{candidate.get('rule_status')}: deterministic create candidate",
            )
        )

    retained: list[AiActionDecision] = []
    for decision in decisions:
        if any(source_id in strong_source_ids for source_id in decision.source_ids):
            continue
        if decision.action in CATEGORY_BY_CREATE_ACTION:
            expected_category = CATEGORY_BY_CREATE_ACTION[decision.action]
            decision_candidates = [
                candidate_by_source.get(source_id)
                for source_id in decision.source_ids
            ]
            decision_candidates = [
                candidate for candidate in decision_candidates if candidate is not None
            ]
            inferred = any(
                bool(_copy_dict(candidate.get("inference")).get("has_inferred_geometry"))
                for candidate in decision_candidates
            )
            minimum_confidence = (
                AUTO_APPROVE_INFERRED_MIN_CONFIDENCE
                if inferred
                else AUTO_APPROVE_MIN_CONFIDENCE
            )
            can_auto_approve = bool(decision_candidates) and all(
                candidate.get("category") == expected_category
                and bool(candidate.get("geometry_for_revit"))
                for candidate in decision_candidates
            )
            if can_auto_approve and decision.confidence >= minimum_confidence:
                retained.append(decision)
                continue
            retained.append(
                decision.model_copy(
                    update={
                        "action": "review",
                        "reason": (
                            "Model create recommendation failed deterministic "
                            f"approval gates: {decision.reason}"
                        ),
                    }
                )
            )
            continue
        retained.append(decision)
    return strong_decisions + retained


def _resolve_source_conflicts(
    decisions: list[AiActionDecision],
) -> list[AiActionDecision]:
    claimed: set[str] = set()
    resolved: list[AiActionDecision] = []
    for decision in sorted(
        decisions,
        key=lambda item: (-_action_priority(item.action), item.source_ids[0]),
    ):
        available = [source_id for source_id in decision.source_ids if source_id not in claimed]
        if not available:
            continue
        claimed.update(available)
        resolved.append(decision.model_copy(update={"source_ids": available}))
    return resolved


def _execution_parameters(
    candidate: dict[str, Any],
    compact_handoff: dict[str, Any],
) -> dict[str, Any]:
    category = candidate.get("category")
    geometry = _copy_dict(candidate.get("geometry_for_revit"))
    if not geometry:
        raise HTTPException(
            status_code=502,
            detail=f"Create candidate {candidate.get('id')} has no executable geometry.",
        )
    return {
        "candidate_id": candidate.get("id"),
        "category": category,
        "rule_status": candidate.get("rule_status"),
        "revit": _copy_dict(candidate.get("revit")),
        "geometry_for_revit": geometry,
        "projection": _projection_policy(category, geometry),
        "inference": _copy_dict(candidate.get("inference")),
        "coordinate_status": _copy_dict(compact_handoff.get("coordinate_status")),
    }


def _projection_policy(category: Any, geometry: dict[str, Any]) -> dict[str, Any]:
    if category == "Wall":
        return {
            "mode": "project_centerline_to_wall_base_plane",
            "status": "ready_for_revit_execution_projection",
        }
    if category in {"Floor", "Ceiling"}:
        return {
            "mode": "project_profile_to_horizontal_plane",
            "plane_elevation_m": geometry.get("elevation_m"),
            "status": "ready_for_revit_execution_projection",
        }
    raise HTTPException(status_code=502, detail=f"Unsupported create category: {category}")


def _validate_compact_handoff(compact_handoff: dict[str, Any]) -> None:
    if compact_handoff.get("artifact_type") != "ai_revit_review_handoff":
        raise HTTPException(
            status_code=400,
            detail="Expected artifact_type 'ai_revit_review_handoff'.",
        )
    if not isinstance(compact_handoff.get("candidates"), list):
        raise HTTPException(status_code=400, detail="Expected candidates array.")
    allowed_actions = compact_handoff.get("allowed_actions")
    if not isinstance(allowed_actions, list):
        raise HTTPException(status_code=400, detail="Expected allowed_actions array.")
    unknown_actions = sorted(set(allowed_actions) - ALLOWED_ACTIONS)
    if unknown_actions:
        raise HTTPException(
            status_code=400,
            detail=f"Handoff contains unsupported allowed actions: {unknown_actions}",
        )


def _candidate_lookup(
    candidates: list[dict[str, Any]],
) -> tuple[dict[str, dict[str, Any]], dict[str, list[str]]]:
    by_source: dict[str, dict[str, Any]] = {}
    by_candidate_id: dict[str, list[str]] = {}
    for candidate in candidates:
        sources = _candidate_sources(candidate)
        for source_id in sources:
            by_source[source_id] = candidate
        candidate_id = candidate.get("id")
        if isinstance(candidate_id, str) and candidate_id.strip() and sources:
            by_candidate_id[candidate_id] = sources
    return by_source, by_candidate_id


def _candidate_sources(candidate: dict[str, Any]) -> list[str]:
    result = [
        source_id
        for source_id in candidate.get("source_ids", [])
        if isinstance(source_id, str) and source_id.strip()
    ]
    segment_id = candidate.get("segment_id")
    if isinstance(segment_id, str) and segment_id.strip() and segment_id not in result:
        result.append(segment_id)
    return result


def _validate_decision_sources(
    decisions: list[AiActionDecision],
    known_source_ids: set[str],
) -> None:
    for decision in decisions:
        unknown = sorted(set(decision.source_ids) - known_source_ids)
        if unknown:
            raise HTTPException(
                status_code=502,
                detail=f"Ollama decision referenced unknown source_ids: {unknown}",
            )


def _has_unknown_decision_sources(
    decisions: list[AiActionDecision],
    known_source_ids: set[str],
) -> bool:
    return any(
        bool(set(decision.source_ids) - known_source_ids)
        for decision in decisions
    )


def _action_summary(actions: list[RevitAction]) -> str:
    counts: dict[str, int] = {}
    for action in actions:
        counts[action.action] = counts.get(action.action, 0) + 1
    parts = [
        f"{counts[name]} {label}"
        for name, label in (
            ("create_wall", "wall create"),
            ("create_floor", "floor create"),
            ("create_ceiling", "ceiling create"),
            ("review", "review"),
            ("ignore", "ignore"),
            ("merge_wall_fragments", "merge warning"),
        )
        if counts.get(name)
    ]
    summary = ", ".join(parts) if parts else "no actions proposed"
    return f"Prepared Revit action plan: {summary}. Confirm before drawing."


def _action_priority(action: str) -> int:
    return {
        "create_wall": 6,
        "create_floor": 6,
        "create_ceiling": 6,
        "merge_wall_fragments": 5,
        "review": 4,
        "ignore": 3,
    }.get(action, 0)


def _read_compact_handoff(input_path: Path) -> dict[str, Any]:
    if not input_path.exists() or not input_path.is_file():
        raise HTTPException(status_code=400, detail=f"Input file not found: {input_path}")
    try:
        decoded = json.loads(input_path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=400, detail=f"Input JSON is invalid: {exc}") from exc
    if not isinstance(decoded, dict):
        raise HTTPException(status_code=400, detail="Input JSON must be an object.")
    return decoded


def _copy_dict(value: Any) -> dict[str, Any]:
    return dict(value) if isinstance(value, dict) else {}


def _bounded_confidence(value: Any) -> float:
    try:
        return min(1.0, max(0.0, float(value)))
    except (TypeError, ValueError):
        return 0.0


def _ollama_base_url() -> str:
    return os.environ.get("OLLAMA_URL", DEFAULT_OLLAMA_URL).rstrip("/")


def _ollama_timeout_seconds() -> int:
    try:
        return max(1, int(os.environ.get("OLLAMA_TIMEOUT_SECONDS", DEFAULT_OLLAMA_TIMEOUT_SECONDS)))
    except ValueError:
        return DEFAULT_OLLAMA_TIMEOUT_SECONDS


def _default_action_plan_path(input_path: Path) -> Path:
    suffix = "_ai_revit_review.json"
    if input_path.name.endswith(suffix):
        return input_path.with_name(
            input_path.name[: -len(suffix)] + "_ai_revit_action_plan.json"
        )
    return input_path.with_name(f"{input_path.stem}_ai_revit_action_plan.json")


def _compact_error(exc: Exception) -> str:
    return str(exc).replace("\n", " ")[:240]


def _ollama_request(path: str, payload: dict[str, Any], *, timeout: int | None = None) -> dict[str, Any]:
    url = f"{_ollama_base_url()}{path}"
    if path in {"/api/version", "/api/tags"}:
        request = urllib.request.Request(url, method="GET")
    else:
        request = urllib.request.Request(
            url,
            data=json.dumps(payload).encode("utf-8"),
            headers={"Content-Type": "application/json"},
            method="POST",
        )
    effective_timeout = timeout if timeout is not None else _ollama_timeout_seconds()
    try:
        with urllib.request.urlopen(request, timeout=effective_timeout) as response:
            body = response.read().decode("utf-8")
    except urllib.error.HTTPError as exc:
        error_body = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"Ollama HTTP {exc.code}: {error_body}") from exc
    except urllib.error.URLError as exc:
        raise RuntimeError(f"Cannot reach Ollama at {url}: {exc.reason}") from exc
    except TimeoutError as exc:
        raise RuntimeError(f"Ollama request timed out at {url}") from exc
    try:
        decoded = json.loads(body)
    except json.JSONDecodeError as exc:
        raise RuntimeError(f"Ollama returned non-JSON response from {url}") from exc
    if not isinstance(decoded, dict):
        raise RuntimeError(f"Ollama returned unexpected response shape from {url}")
    return decoded
