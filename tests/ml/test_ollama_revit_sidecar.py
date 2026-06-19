import json

import pytest
from fastapi import HTTPException
from pydantic import ValidationError

from ml import ollama_revit_sidecar as sidecar


def _candidate(
    source_id: str,
    category: str,
    rule_status: str,
    geometry: dict,
    *,
    inference: dict | None = None,
    evidence: dict | None = None,
) -> dict:
    return {
        "id": f"revit_{source_id}",
        "source_ids": [source_id],
        "segment_id": source_id,
        "category": category,
        "rule_status": rule_status,
        "confidence": 0.95,
        "revit": {
            "target_category": f"{category}s",
            "target_type": f"Generic {category}",
            "level": "Level 1",
            "base_offset_m": 0.0,
            "ask_before_drawing": True,
        },
        "geometry_for_revit": geometry,
        "evidence": evidence
        or {
            "point_count": 1000,
            "area_m2": 4.0,
            "source": "fusion",
        },
        "inference": inference
        or {
            "has_inferred_geometry": False,
            "inferred_spans": [],
            "inferred_geometry_allowed": False,
        },
    }


def _compact_handoff() -> dict:
    return {
        "schema_version": "1.0",
        "artifact_type": "ai_revit_review_handoff",
        "run_id": "unit",
        "units": "meters",
        "allowed_actions": sorted(sidecar.ALLOWED_ACTIONS),
        "coordinate_status": {
            "coordinate_system": "local_survey_origin",
            "local_to_project": "identity",
            "source": "project_transform_pending",
            "allow_local_placement_for_demo": True,
        },
        "candidate_count": 5,
        "candidates": [
            _candidate(
                "segment_000001",
                "Wall",
                "strong_wall_candidate",
                {
                    "kind": "wall_centerline_from_box",
                    "centerline": [[0, 0, 0], [4, 0, 0]],
                    "height_m": 3.0,
                    "thickness_m": 0.2,
                },
            ),
            _candidate(
                "segment_000002",
                "Floor",
                "strong_floor_candidate",
                {
                    "kind": "floor_profile_from_box",
                    "profile_bounds": {"min": [0, 0, 0], "max": [4, 3, 0.2]},
                    "elevation_m": 0.1,
                    "thickness_m": 0.2,
                },
            ),
            _candidate(
                "segment_000003",
                "Ceiling",
                "strong_ceiling_candidate",
                {
                    "kind": "ceiling_profile_from_box",
                    "profile_bounds": {"min": [0, 0, 2.8], "max": [4, 3, 3]},
                    "elevation_m": 2.9,
                    "thickness_m": 0.2,
                },
            ),
            _candidate(
                "segment_000004",
                "Wall",
                "tiny_wall_fragment",
                {"kind": "wall_centerline_from_box"},
            ),
            _candidate(
                "segment_000005",
                "Wall",
                "review_confidence_below_export_threshold",
                {"kind": "wall_centerline_from_box"},
            ),
            _candidate(
                "segment_000006",
                "Column",
                "review_structural_column_candidate",
                {"kind": "review_axis_aligned_box"},
            ),
            _candidate(
                "segment_000007",
                "Beam",
                "review_structural_beam_candidate",
                {"kind": "review_axis_aligned_box"},
            ),
        ],
    }


def _ready(monkeypatch) -> None:
    monkeypatch.setattr(sidecar, "_ollama_model", lambda: sidecar.DEFAULT_MODEL)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda: {"status": "ok", "detail": "ready"},
    )


def _valid_model_response() -> dict:
    return {
        "message": {
            "content": json.dumps(
                {
                    "message_to_user": "Review prepared.",
                    "needs_user_confirmation": True,
                    "actions": [
                        {
                            "action": "ignore",
                            "source_ids": ["segment_000004"],
                            "confidence": 0.8,
                            "reason": "tiny fragment",
                        },
                        {
                            "action": "review",
                            "source_ids": ["segment_000005"],
                            "confidence": 0.6,
                            "reason": "low confidence",
                        },
                    ],
                }
            )
        }
    }


def test_ai_decision_schema_forbids_nested_parameters():
    with pytest.raises(ValidationError):
        sidecar.AiActionDecision.model_validate(
            {
                "action": "create_wall",
                "source_ids": ["segment_000001"],
                "confidence": 0.9,
                "reason": "wall",
                "parameters": {"invented": True},
            }
        )


def test_model_handoff_view_excludes_execution_payloads():
    view = sidecar._model_handoff_view(_compact_handoff())
    serialized = json.dumps(view)
    assert "geometry_for_revit" not in serialized
    assert '"revit"' not in serialized
    assert "projection" not in serialized
    assert view["candidates"][0]["has_executable_geometry"] is True
    assert view["candidates"][0]["point_count"] == 1000
    assert view["candidates"][0]["area_m2"] == 4.0
    assert view["candidates"][0]["classification_source"] == "fusion"


def test_valid_decisions_are_hydrated_and_preserve_strong_candidates(monkeypatch):
    _ready(monkeypatch)
    monkeypatch.setattr(
        sidecar,
        "_ollama_request",
        lambda path, payload, **kwargs: _valid_model_response(),
    )

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert [action.action for action in plan.actions] == [
        "create_wall",
        "create_floor",
        "create_ceiling",
        "review",
        "review",
        "review",
        "ignore",
    ]
    wall = next(action for action in plan.actions if action.action == "create_wall")
    assert wall.parameters["revit"]["level"] == "Level 1"
    assert wall.parameters["geometry_for_revit"]["height_m"] == 3.0
    assert wall.parameters["projection"]["mode"] == "project_centerline_to_wall_base_plane"
    assert wall.parameters["coordinate_status"]["source"] == "project_transform_pending"
    assert wall.parameters["inference"]["has_inferred_geometry"] is False


def test_duplicate_source_conflicts_keep_higher_priority_action(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    payload = json.loads(response["message"]["content"])
    payload["actions"].extend(
        [
            {
                "action": "ignore",
                "source_ids": ["segment_000005"],
                "confidence": 0.7,
                "reason": "ignore duplicate",
            },
            {
                "action": "review",
                "source_ids": ["segment_000005"],
                "confidence": 0.7,
                "reason": "review duplicate",
            },
        ]
    )
    response["message"]["content"] = json.dumps(payload)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    plan = sidecar.plan_from_compact(_compact_handoff())

    matching = [
        action for action in plan.actions if "segment_000005" in action.source_ids
    ]
    assert len(matching) == 1
    assert matching[0].action == "review"


def test_model_can_promote_executable_non_strong_candidate_to_create(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    payload = json.loads(response["message"]["content"])
    payload["actions"][1]["action"] = "create_wall"
    payload["actions"][1]["confidence"] = 0.9
    response["message"]["content"] = json.dumps(payload)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    plan = sidecar.plan_from_compact(_compact_handoff())

    matching = [
        action for action in plan.actions if "segment_000005" in action.source_ids
    ]
    assert len(matching) == 1
    assert matching[0].action == "create_wall"
    assert matching[0].confidence == 0.9
    assert matching[0].parameters["category"] == "Wall"


def test_low_confidence_model_create_is_downgraded(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    payload = json.loads(response["message"]["content"])
    payload["actions"][1]["action"] = "create_wall"
    payload["actions"][1]["confidence"] = 0.79
    response["message"]["content"] = json.dumps(payload)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    plan = sidecar.plan_from_compact(_compact_handoff())

    matching = [
        action for action in plan.actions if "segment_000005" in action.source_ids
    ]
    assert len(matching) == 1
    assert matching[0].action == "review"
    assert matching[0].parameters == {}


@pytest.mark.parametrize(
    "response",
    [
        {"message": {"content": ""}},
        {"message": {"content": '{"message_to_user": "truncated"'}},
        {"message": {"content": json.dumps({"unexpected": True})}},
    ],
)
def test_invalid_model_output_saves_fallback_review_plan(monkeypatch, tmp_path, response):
    _ready(monkeypatch)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, payload, **kwargs: response)
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")
    output_path = tmp_path / "room_ai_revit_action_plan.json"

    result = sidecar.plan_file(sidecar.PlanFromFileRequest(input_path=str(input_path)))

    assert input_path.exists()
    assert output_path.exists()
    assert result.cache_hit is False
    saved = json.loads(output_path.read_text(encoding="utf-8"))
    assert [action["action"] for action in saved["actions"]] == [
        "create_wall",
        "create_floor",
        "create_ceiling",
        "review",
        "review",
        "review",
        "review",
    ]
    assert "invalid" in saved["actions"][3]["reason"] or "empty" in saved["actions"][3]["reason"]


def test_unavailable_model_saves_no_action_plan(monkeypatch, tmp_path):
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda: {"status": "not_ready", "detail": "model missing"},
    )
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")

    with pytest.raises(HTTPException) as exc:
        sidecar.plan_file(sidecar.PlanFromFileRequest(input_path=str(input_path)))

    assert exc.value.status_code == 503
    assert input_path.exists()
    assert not (tmp_path / "room_ai_revit_action_plan.json").exists()


def test_unknown_source_id_is_quarantined_without_discarding_plan(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    payload = json.loads(response["message"]["content"])
    payload["actions"][0]["source_ids"] = ["segment_999999"]
    response["message"]["content"] = json.dumps(payload)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert [action.action for action in plan.actions] == [
        "create_wall",
        "create_floor",
        "create_ceiling",
        "review",
        "review",
        "review",
        "review",
    ]
    assert plan.actions[3].reason.startswith("llm_decision_missing")


def test_plan_file_writes_default_path_and_artifact_metadata(monkeypatch, tmp_path):
    _ready(monkeypatch)
    monkeypatch.setattr(
        sidecar,
        "_ollama_request",
        lambda path, payload, **kwargs: _valid_model_response(),
    )
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")

    response = sidecar.plan_file(sidecar.PlanFromFileRequest(input_path=str(input_path)))

    output_path = tmp_path / "room_ai_revit_action_plan.json"
    assert response.output_path == str(output_path)
    saved = json.loads(output_path.read_text(encoding="utf-8"))
    assert saved["schema_version"] == sidecar.SCHEMA_VERSION
    assert saved["artifact_type"] == sidecar.ACTION_PLAN_ARTIFACT_TYPE
    assert saved["needs_user_confirmation"] is True
    assert len(saved["planning_input_identity"]) == 64
    assert saved["planning_model"] == sidecar.DEFAULT_MODEL
    assert response.cache_hit is False


def test_plan_file_uses_preferred_model_for_this_request(monkeypatch, tmp_path):
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda model=None: {"status": "ok", "detail": f"{model} ready"},
    )
    requested_models = []

    def fake_request(path, payload, **kwargs):
        requested_models.append(payload["model"])
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fake_request)
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")

    response = sidecar.plan_file(
        sidecar.PlanFromFileRequest(
            input_path=str(input_path),
            preferred_model="qwen3:1.7b",
        )
    )

    assert requested_models == ["qwen3:1.7b"]
    assert response.plan.planning_model == "qwen3:1.7b"


def test_plan_file_reuses_matching_cached_plan(monkeypatch, tmp_path):
    _ready(monkeypatch)
    calls = 0

    def fake_request(path, payload, **kwargs):
        nonlocal calls
        calls += 1
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fake_request)
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")
    request = sidecar.PlanFromFileRequest(input_path=str(input_path))

    first = sidecar.plan_file(request)
    second = sidecar.plan_file(request)

    assert first.cache_hit is False
    assert second.cache_hit is True
    assert calls == 1


def test_plan_file_force_bypasses_matching_cache(monkeypatch, tmp_path):
    _ready(monkeypatch)
    calls = 0

    def fake_request(path, payload, **kwargs):
        nonlocal calls
        calls += 1
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fake_request)
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_compact_handoff()), encoding="utf-8")

    sidecar.plan_file(sidecar.PlanFromFileRequest(input_path=str(input_path)))
    forced = sidecar.plan_file(
        sidecar.PlanFromFileRequest(input_path=str(input_path), force=True)
    )

    assert forced.cache_hit is False
    assert calls == 2


def test_health_reports_runtime_model_selection(monkeypatch):
    monkeypatch.setattr(sidecar, "_ollama_model", lambda: sidecar.DEFAULT_MODEL)
    monkeypatch.setattr(sidecar, "_available_vram_mib", lambda: 8192)

    result = sidecar.health()

    assert result["status"] == "ok"
    assert result["configured_model"] == sidecar.DEFAULT_MODEL
    assert result["fallback_model"] == sidecar.DEFAULT_FALLBACK_MODEL
    assert result["final_fallback_model"] == sidecar.DEFAULT_FINAL_FALLBACK_MODEL
    assert result["vram_available_mib"] == 8192
    assert result["python_version"]
    assert result["module_path"].endswith("ollama_revit_sidecar.py")
    assert len(result["source_fingerprint"]) == 64


def test_selected_model_uses_gemma_primary_without_override(monkeypatch):
    monkeypatch.delenv(sidecar.MODEL_ENV_VAR, raising=False)
    monkeypatch.setattr(sidecar, "_available_vram_mib", lambda: 32768)

    assert sidecar._selected_model() == "gemma4:12b-it-qat"
    assert sidecar._fallback_model(sidecar._selected_model()) == "qwen3:8b"
    assert sidecar._planning_model_chain() == [
        "gemma4:12b-it-qat",
        "qwen3:8b",
        "qwen3:1.7b",
    ]


def test_selected_model_allows_explicit_operator_override(monkeypatch):
    monkeypatch.setenv(sidecar.MODEL_ENV_VAR, "custom-primary")
    monkeypatch.setenv(sidecar.FALLBACK_MODEL_ENV_VAR, "custom-fallback")

    assert sidecar._selected_model() == "custom-primary"
    assert sidecar._fallback_model("custom-primary") == "custom-fallback"


def test_chat_model_falls_back_from_26b_to_12b_for_available_vram(monkeypatch):
    monkeypatch.setattr(sidecar, "_total_vram_mib", lambda: 16376)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness_for",
        lambda model: {"status": "ok", "detail": f"{model} ready"},
    )

    assert sidecar._ready_chat_model("gemma4:26b-a4b-it-qat") == "gemma4:12b-it-qat"


def test_chat_model_honors_qwen_1_7b_selection(monkeypatch):
    monkeypatch.setattr(sidecar, "_total_vram_mib", lambda: 16376)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness_for",
        lambda model: {"status": "ok", "detail": f"{model} ready"},
    )

    assert sidecar._ready_chat_model("qwen3:1.7b") == "qwen3:1.7b"


def test_chat_status_distinguishes_selected_model_from_fallback():
    assert sidecar._chat_model_status("qwen3:1.7b", "qwen3:1.7b") == (
        "Using model: qwen3:1.7b"
    )
    assert sidecar._chat_model_status(
        "gemma4:26b-a4b-it-qat",
        "gemma4:12b-it-qat",
    ) == (
        "Using model: gemma4:12b-it-qat "
        "(fallback from gemma4:26b-a4b-it-qat)"
    )


def test_loaded_model_does_not_disqualify_itself_using_free_vram(monkeypatch):
    monkeypatch.setattr(sidecar, "_available_vram_mib", lambda: 4096)
    monkeypatch.setattr(sidecar, "_total_vram_mib", lambda: 16376)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness_for",
        lambda model: {"status": "ok", "detail": f"{model} ready"},
    )

    assert sidecar._ready_chat_model("gemma4:12b-it-qat") == "gemma4:12b-it-qat"


def test_primary_runtime_failure_retries_complete_plan_with_qwen(monkeypatch):
    monkeypatch.delenv(sidecar.MODEL_ENV_VAR, raising=False)
    monkeypatch.delenv(sidecar.FALLBACK_MODEL_ENV_VAR, raising=False)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda model=None: {"status": "ok", "detail": f"{model} ready"},
    )
    models = []

    def fail_primary(path, payload, **kwargs):
        models.append(payload["model"])
        if payload["model"] == sidecar.DEFAULT_MODEL:
            raise RuntimeError("primary model could not load")
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fail_primary)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert models == [sidecar.DEFAULT_MODEL, sidecar.DEFAULT_FALLBACK_MODEL]
    assert plan.planning_model == sidecar.DEFAULT_FALLBACK_MODEL


def test_qwen_8b_runtime_failure_uses_qwen_1_7b_final_fallback(monkeypatch):
    monkeypatch.delenv(sidecar.MODEL_ENV_VAR, raising=False)
    monkeypatch.delenv(sidecar.FALLBACK_MODEL_ENV_VAR, raising=False)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda model=None: {"status": "ok", "detail": f"{model} ready"},
    )
    models = []

    def fail_larger_models(path, payload, **kwargs):
        models.append(payload["model"])
        if payload["model"] != sidecar.DEFAULT_FINAL_FALLBACK_MODEL:
            raise RuntimeError("model could not load")
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fail_larger_models)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert models == [
        sidecar.DEFAULT_MODEL,
        sidecar.DEFAULT_FALLBACK_MODEL,
        sidecar.DEFAULT_FINAL_FALLBACK_MODEL,
    ]
    assert plan.planning_model == sidecar.DEFAULT_FINAL_FALLBACK_MODEL


def test_final_fallback_has_no_vram_threshold():
    thresholds = dict(sidecar.MODEL_PRIORITY)

    assert sidecar.DEFAULT_FINAL_FALLBACK_MODEL not in thresholds


def test_missing_primary_uses_ready_qwen_fallback(monkeypatch):
    monkeypatch.delenv(sidecar.MODEL_ENV_VAR, raising=False)
    monkeypatch.delenv(sidecar.FALLBACK_MODEL_ENV_VAR, raising=False)
    monkeypatch.setattr(
        sidecar,
        "_planning_readiness",
        lambda model=None: {
            "status": "ok" if model == sidecar.DEFAULT_FALLBACK_MODEL else "not_ready",
            "detail": f"{model} readiness",
        },
    )
    seen_models = []

    def fallback_request(path, payload, **kwargs):
        seen_models.append(payload["model"])
        return _valid_model_response()

    monkeypatch.setattr(sidecar, "_ollama_request", fallback_request)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert seen_models == [sidecar.DEFAULT_FALLBACK_MODEL]
    assert plan.planning_model == sidecar.DEFAULT_FALLBACK_MODEL


def test_model_payload_excludes_deterministic_strong_candidates_and_caps_output():
    payload = sidecar._ollama_plan_payload(_compact_handoff())
    model_view = json.loads(payload["messages"][1]["content"])

    assert payload["options"]["num_predict"] == sidecar.DEFAULT_MAX_OUTPUT_TOKENS
    assert all(
        candidate["rule_status"] not in sidecar.CREATE_ACTION_BY_RULE
        for candidate in model_view["candidates"]
    )


def test_excluded_structural_candidates_are_hidden_and_not_hydrated(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    payload = json.loads(response["message"]["content"])
    payload["actions"].extend(
        [
            {
                "action": "review",
                "source_ids": ["segment_000006"],
                "confidence": 0.8,
                "reason": "structural review",
            },
            {
                "action": "review",
                "source_ids": ["segment_000007"],
                "confidence": 0.8,
                "reason": "structural review",
            },
        ]
    )
    response["message"]["content"] = json.dumps(payload)
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    view = sidecar._model_handoff_view(_compact_handoff(), {"Column", "Beam"})
    plan = sidecar.plan_from_compact(
        _compact_handoff(),
        user_instructions="Do not draw structural elements",
        excluded_categories=["Column", "Beam"],
    )

    assert all(candidate["category"] not in {"Column", "Beam"} for candidate in view["candidates"])
    all_sources = {source for action in plan.actions for source in action.source_ids}
    assert "segment_000006" not in all_sources
    assert "segment_000007" not in all_sources
    assert plan.user_directives["excluded_categories"] == ["Beam", "Column"]


def test_fenced_model_json_is_accepted(monkeypatch):
    _ready(monkeypatch)
    response = _valid_model_response()
    response["message"]["content"] = (
        "```json\n" + response["message"]["content"] + "\n```"
    )
    monkeypatch.setattr(sidecar, "_ollama_request", lambda path, body, **kwargs: response)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert any(action.action == "ignore" for action in plan.actions)
    assert not any(
        action.reason.startswith("invalid_model_plan")
        for action in plan.actions
    )


def test_timeout_routes_unresolved_candidates_to_review(monkeypatch):
    _ready(monkeypatch)
    seen_timeouts = []

    def timeout_request(path, payload, *, timeout=None):
        seen_timeouts.append(timeout)
        raise RuntimeError("timed out")

    monkeypatch.setattr(sidecar, "_ollama_request", timeout_request)

    plan = sidecar.plan_from_compact(_compact_handoff())

    assert seen_timeouts == [
        sidecar.PRIMARY_PLANNING_TIMEOUT_SECONDS,
        sidecar.PLANNING_TIMEOUT_SECONDS,
        sidecar.PLANNING_TIMEOUT_SECONDS,
    ]
    ambiguous = plan.actions[3:]
    assert ambiguous
    assert all(action.action == "review" for action in ambiguous)
    assert sum(
        action.reason.startswith("llm_planning_timeout")
        for action in ambiguous
    ) == 2


def test_large_candidate_set_is_planned_in_complete_batches(monkeypatch):
    _ready(monkeypatch)
    handoff = _compact_handoff()
    handoff["candidates"] = [
        _candidate(
            f"segment_{index:06d}",
            "Wall",
            "review_confidence_below_export_threshold",
            {
                "kind": "wall_centerline_from_box",
                "centerline": [[0, 0, 0], [2, 0, 0]],
                "length_m": 2.0,
                "height_m": 3.0,
                "thickness_m": 0.2,
            },
        )
        for index in range(45)
    ]
    calls = []

    def batch_request(path, payload, *, timeout=None):
        model_view = json.loads(payload["messages"][1]["content"])
        calls.append((len(model_view["candidates"]), timeout))
        return {
            "message": {
                "content": json.dumps(
                    {
                        "message_to_user": "Batch reviewed.",
                        "needs_user_confirmation": True,
                        "actions": [
                            {
                                "action": "ignore",
                                "source_ids": candidate["source_ids"],
                                "confidence": 0.9,
                                "reason": "batch decision",
                            }
                            for candidate in model_view["candidates"]
                        ],
                    }
                )
            }
        }

    monkeypatch.setattr(sidecar, "_ollama_request", batch_request)

    plan = sidecar.plan_from_compact(handoff)

    assert [size for size, _ in calls] == [8, 8, 8, 8, 8, 5]
    assert all(
        timeout and timeout <= sidecar.PLANNING_TIMEOUT_SECONDS
        for _, timeout in calls
    )
    assert len(plan.actions) == 45
    assert all(action.action == "ignore" for action in plan.actions)


def test_invalid_batch_retries_candidates_individually(monkeypatch):
    _ready(monkeypatch)
    handoff = _compact_handoff()
    calls = []

    def adaptive_request(path, payload, *, timeout=None):
        model_view = json.loads(payload["messages"][1]["content"])
        candidates = model_view["candidates"]
        calls.append(len(candidates))
        if len(candidates) > 1:
            return {
                "message": {
                    "content": json.dumps(
                        {
                            "message_to_user": "Need smaller review scope.",
                            "needs_user_confirmation": True,
                        }
                    )
                }
            }
        candidate = candidates[0]
        return {
            "message": {
                "content": json.dumps(
                    {
                        "message_to_user": "Candidate reviewed.",
                        "needs_user_confirmation": True,
                        "actions": [
                            {
                                "action": "ignore",
                                "source_ids": candidate["source_ids"],
                                "confidence": 0.9,
                                "reason": "individual recovery",
                            }
                        ],
                    }
                )
            }
        }

    monkeypatch.setattr(sidecar, "_ollama_request", adaptive_request)

    plan = sidecar.plan_from_compact(handoff)

    assert calls == [2, 2, 2, 1, 1]
    assert sum(action.action == "ignore" for action in plan.actions) == 2
    assert not any(
        action.reason.startswith("invalid_model_plan")
        for action in plan.actions
    )


def test_deterministic_spatial_triage_removes_obvious_review_noise():
    handoff = _compact_handoff()
    handoff["candidates"] = [
        _candidate(
            "segment_wall_tiny",
            "Wall",
            "review_confidence_below_export_threshold",
            {"kind": "wall_centerline_from_box", "length_m": 0.3},
            evidence={"point_count": 80, "area_m2": 0.2, "source": "fusion"},
        ),
        _candidate(
            "segment_opening_tiny",
            "Door",
            "review_opening_candidate",
            {"kind": "review_axis_aligned_box"},
            evidence={
                "point_count": 120,
                "area_m2": 0.1,
                "source": "randla",
                "review_subtype": "opening_review",
            },
        ),
        _candidate(
            "segment_opening_plausible",
            "Window",
            "review_opening_candidate",
            {"kind": "review_axis_aligned_box"},
            evidence={
                "point_count": 1000,
                "area_m2": 1.2,
                "source": "randla",
                "review_subtype": "opening_review",
            },
        ),
        _candidate(
            "segment_column_tiny",
            "Column",
            "review_structural_column_candidate",
            {"kind": "review_axis_aligned_box"},
            evidence={"point_count": 200, "area_m2": 0.1, "source": "fusion"},
        ),
        _candidate(
            "segment_beam_plausible",
            "Beam",
            "review_structural_beam_candidate",
            {"kind": "review_axis_aligned_box"},
            evidence={"point_count": 2000, "area_m2": 1.0, "source": "fusion"},
        ),
    ]

    model_candidates, resolved = sidecar._partition_model_candidates(
        sidecar._model_handoff_view(handoff)
    )

    assert model_candidates == []
    assert [decision.action for decision in resolved] == [
        "ignore",
        "ignore",
        "review",
        "ignore",
        "review",
    ]
