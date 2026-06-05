"""
Local Ollama bridge for AI-assisted Revit action planning.

Run from the repository root:

    python -m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765

The sidecar consumes the compact *_ai_revit_review.json artifact emitted by the
integrated pipeline. It never creates Revit elements; it only returns a bounded
and revalidated action plan for the deterministic Revit layer to confirm/execute.
"""

from __future__ import annotations

import json
import os
import urllib.error
import urllib.request
from typing import Any, Literal

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field, ValidationError, field_validator


DEFAULT_OLLAMA_URL = "http://127.0.0.1:11434"
DEFAULT_MODEL = "qwen3:8b"
ALLOWED_ACTIONS = {
    "create_wall",
    "create_floor",
    "create_ceiling",
    "merge_wall_fragments",
    "ignore",
    "review",
}


class RevitAction(BaseModel):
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

    @field_validator("source_ids")
    @classmethod
    def source_ids_must_be_non_blank(cls, value: list[str]) -> list[str]:
        if any(not source_id.strip() for source_id in value):
            raise ValueError("source_ids cannot contain blanks")
        return value


class RevitActionPlan(BaseModel):
    message_to_user: str = Field(min_length=1)
    needs_user_confirmation: Literal[True] = True
    actions: list[RevitAction] = Field(default_factory=list)


app = FastAPI(title="Ollama Revit AI bridge")


@app.get("/health")
def health() -> dict[str, Any]:
    model = _ollama_model()
    try:
        version = _ollama_request("/api/version", {})
    except RuntimeError as exc:
        return {
            "sidecar": "ok",
            "ollama": "unavailable",
            "model": model,
            "error": str(exc),
        }

    return {
        "sidecar": "ok",
        "ollama": "ok",
        "model": model,
        "ollama_version": version.get("version"),
    }


@app.post("/ai/plan-from-compact", response_model=RevitActionPlan)
def plan_from_compact(compact_handoff: dict[str, Any]) -> RevitActionPlan:
    _validate_compact_handoff(compact_handoff)
    source_ids, candidate_source_ids = _known_source_ids(compact_handoff)
    plan = _request_ollama_plan(compact_handoff)
    _normalize_candidate_ids(plan, candidate_source_ids)
    _deduplicate_action_groups(plan)
    _validate_plan_against_handoff(plan, source_ids)
    return plan


@app.post("/ai/plan-from-handoff", response_model=RevitActionPlan)
def plan_from_handoff(handoff: dict[str, Any]) -> RevitActionPlan:
    artifact_type = handoff.get("artifact_type")
    if artifact_type == "ai_revit_review_handoff":
        return plan_from_compact(handoff)

    raise HTTPException(
        status_code=400,
        detail=(
            "This endpoint currently requires the compact *_ai_revit_review.json "
            "artifact. Run the integrated pipeline first, then call "
            "/ai/plan-from-compact."
        ),
    )


def _request_ollama_plan(compact_handoff: dict[str, Any]) -> RevitActionPlan:
    model_handoff = _model_handoff_view(compact_handoff)
    prompt = (
        "/no_think\n"
        "You are planning Revit actions from a compact scan-to-BIM handoff. "
        "Return only valid JSON matching the supplied schema. Use only the "
        "allowed actions and only source_ids present in the handoff. Do not "
        "invent geometry, levels, categories, family/type names, or source IDs. "
        "Use raw segment IDs such as segment_000001 in source_ids, not candidate "
        "IDs such as revit_segment_000001. "
        "For rule_status strong_wall_candidate, prefer create_wall. "
        "For strong_floor_candidate, prefer create_floor. "
        "For strong_ceiling_candidate, prefer create_ceiling. "
        "For tiny fragments, disabled categories, low confidence, or ambiguous "
        "geometry, choose one of review or ignore, not both. "
        "Do not repeat the same source_ids in multiple actions. "
        "Write message_to_user as a short concrete summary of the recommended "
        "wall, floor, ceiling, review, and ignore counts. "
        "The only valid value for needs_user_confirmation is true."
    )
    payload = {
        "model": _ollama_model(),
        "stream": False,
        "think": False,
        "format": RevitActionPlan.model_json_schema(),
        "options": {
            "temperature": 0,
        },
        "messages": [
            {"role": "system", "content": prompt},
            {
                "role": "user",
                "content": json.dumps(model_handoff, separators=(",", ":")),
            },
        ],
    }

    try:
        response = _ollama_request("/api/chat", payload)
    except RuntimeError as exc:
        raise HTTPException(status_code=502, detail=str(exc)) from exc

    content = response.get("message", {}).get("content")
    if not isinstance(content, str) or not content.strip():
        raise HTTPException(status_code=502, detail="Ollama returned an empty plan.")

    try:
        decoded = json.loads(content)
        return RevitActionPlan.model_validate(decoded)
    except (json.JSONDecodeError, ValidationError) as exc:
        raise HTTPException(
            status_code=502,
            detail=f"Ollama returned a malformed action plan: {exc}",
        ) from exc


def _validate_compact_handoff(compact_handoff: dict[str, Any]) -> None:
    artifact_type = compact_handoff.get("artifact_type")
    if artifact_type != "ai_revit_review_handoff":
        raise HTTPException(
            status_code=400,
            detail="Expected artifact_type 'ai_revit_review_handoff'.",
        )

    candidates = compact_handoff.get("candidates")
    if not isinstance(candidates, list):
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


def _model_handoff_view(compact_handoff: dict[str, Any]) -> dict[str, Any]:
    candidates: list[dict[str, Any]] = []
    valid_source_ids: list[str] = []
    for candidate in compact_handoff.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        candidate_source_ids = candidate.get("source_ids", [])
        if isinstance(candidate_source_ids, list):
            for source_id in candidate_source_ids:
                if isinstance(source_id, str) and source_id.strip():
                    valid_source_ids.append(source_id)
        candidates.append(
            {
                "source_ids": candidate_source_ids,
                "segment_id": candidate.get("segment_id"),
                "category": candidate.get("category"),
                "rule_status": candidate.get("rule_status"),
                "confidence": candidate.get("confidence"),
                "revit": candidate.get("revit", {}),
                "geometry_for_revit": candidate.get("geometry_for_revit", {}),
                "inference": candidate.get("inference", {}),
            }
        )

    return {
        "artifact_type": compact_handoff.get("artifact_type"),
        "run_id": compact_handoff.get("run_id"),
        "units": compact_handoff.get("units"),
        "project_context": compact_handoff.get("project_context", {}),
        "coordinate_status": compact_handoff.get("coordinate_status", {}),
        "allowed_actions": compact_handoff.get("allowed_actions", []),
        "valid_source_ids": sorted(set(valid_source_ids)),
        "candidate_count": compact_handoff.get("candidate_count"),
        "candidates": candidates,
        "skipped_summary": compact_handoff.get("skipped_summary", {}),
    }


def _known_source_ids(compact_handoff: dict[str, Any]) -> tuple[set[str], dict[str, list[str]]]:
    source_ids: set[str] = set()
    candidate_source_ids: dict[str, list[str]] = {}
    for candidate in compact_handoff.get("candidates", []):
        if not isinstance(candidate, dict):
            continue
        candidate_id = candidate.get("id")
        candidate_sources: list[str] = []
        for source_id in candidate.get("source_ids", []):
            if isinstance(source_id, str) and source_id.strip():
                source_ids.add(source_id)
                candidate_sources.append(source_id)
        segment_id = candidate.get("segment_id")
        if isinstance(segment_id, str) and segment_id.strip():
            source_ids.add(segment_id)
            if segment_id not in candidate_sources:
                candidate_sources.append(segment_id)
        if isinstance(candidate_id, str) and candidate_id.strip() and candidate_sources:
            candidate_source_ids[candidate_id] = candidate_sources
    return source_ids, candidate_source_ids


def _normalize_candidate_ids(
    plan: RevitActionPlan,
    candidate_source_ids: dict[str, list[str]],
) -> None:
    for action in plan.actions:
        normalized: list[str] = []
        for source_id in action.source_ids:
            if source_id in candidate_source_ids:
                normalized.extend(candidate_source_ids[source_id])
            else:
                normalized.append(source_id)
        action.source_ids = list(dict.fromkeys(normalized))


def _deduplicate_action_groups(plan: RevitActionPlan) -> None:
    by_source_group: dict[tuple[str, ...], RevitAction] = {}
    for action in plan.actions:
        key = tuple(sorted(action.source_ids))
        if key not in by_source_group:
            by_source_group[key] = action
            continue

        existing = by_source_group[key]
        if _action_priority(action.action) > _action_priority(existing.action):
            by_source_group[key] = action

    plan.actions = list(by_source_group.values())


def _action_priority(action: str) -> int:
    return {
        "create_wall": 6,
        "create_floor": 6,
        "create_ceiling": 6,
        "merge_wall_fragments": 5,
        "review": 4,
        "ignore": 3,
    }.get(action, 0)


def _validate_plan_against_handoff(plan: RevitActionPlan, source_ids: set[str]) -> None:
    if not plan.needs_user_confirmation:
        raise HTTPException(
            status_code=502,
            detail="Rejected AI plan because needs_user_confirmation was false.",
        )

    for action in plan.actions:
        unknown_source_ids = sorted(set(action.source_ids) - source_ids)
        if unknown_source_ids:
            raise HTTPException(
                status_code=502,
                detail=(
                    "Rejected AI plan because it referenced unknown source_ids: "
                    f"{unknown_source_ids}"
                ),
            )


def _ollama_model() -> str:
    return os.environ.get("OLLAMA_REVIT_MODEL", DEFAULT_MODEL).strip() or DEFAULT_MODEL


def _ollama_base_url() -> str:
    return os.environ.get("OLLAMA_URL", DEFAULT_OLLAMA_URL).rstrip("/")


def _ollama_request(path: str, payload: dict[str, Any]) -> dict[str, Any]:
    url = f"{_ollama_base_url()}{path}"
    data = json.dumps(payload).encode("utf-8")
    request = urllib.request.Request(
        url,
        data=data,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    if path == "/api/version":
        request = urllib.request.Request(url, method="GET")

    try:
        with urllib.request.urlopen(request, timeout=120) as response:
            response_body = response.read().decode("utf-8")
    except urllib.error.HTTPError as exc:
        error_body = exc.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"Ollama HTTP {exc.code}: {error_body}") from exc
    except urllib.error.URLError as exc:
        raise RuntimeError(f"Cannot reach Ollama at {url}: {exc.reason}") from exc
    except TimeoutError as exc:
        raise RuntimeError(f"Ollama request timed out at {url}") from exc

    try:
        decoded = json.loads(response_body)
    except json.JSONDecodeError as exc:
        raise RuntimeError(f"Ollama returned non-JSON response from {url}") from exc

    if not isinstance(decoded, dict):
        raise RuntimeError(f"Ollama returned unexpected response shape from {url}")

    return decoded
