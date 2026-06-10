import json

import pytest

from execution import revit_action_plan_fallback as fallback


def _candidate(
    source_id: str,
    category: str,
    rule_status: str,
    geometry: dict | None = None,
) -> dict:
    return {
        "id": f"revit_{source_id}",
        "source_ids": [source_id],
        "segment_id": source_id,
        "category": category,
        "rule_status": rule_status,
        "confidence": 0.91,
        "revit": {"level": "Level 1", "target_type": f"Generic {category}"},
        "geometry_for_revit": geometry or {"kind": "review_axis_aligned_box"},
        "inference": {"has_inferred_geometry": False},
    }


def _review_handoff() -> dict:
    return {
        "schema_version": "1.0",
        "artifact_type": "ai_revit_review_handoff",
        "run_id": "fallback-fixture",
        "coordinate_status": {
            "source": "project_transform_pending",
            "allow_local_placement_for_demo": True,
        },
        "candidates": [
            _candidate(
                "wall_1",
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
                "floor_1",
                "Floor",
                "strong_floor_candidate",
                {
                    "kind": "floor_profile_from_box",
                    "profile_bounds": {"min": [0, 0, 0], "max": [4, 3, 0.2]},
                    "elevation_m": 0.0,
                },
            ),
            _candidate("door_1", "Door", "review_opening_candidate"),
            _candidate("column_1", "Column", "review_structural_column_candidate"),
            _candidate("beam_1", "Beam", "review_structural_beam_candidate"),
            _candidate("noise_1", "Furniture", "unsupported_category"),
        ],
    }


def test_fallback_preserves_strong_creates_and_reviews_ambiguous_candidates():
    plan = fallback.build_fallback_plan(_review_handoff())

    assert plan["artifact_type"] == "ai_revit_action_plan"
    assert plan["needs_user_confirmation"] is True
    assert plan["planning_model"] == "deterministic_fallback"
    assert plan["planning_degraded_reason"] == "ai_planner_unavailable"
    assert plan["coordinate_status"]["allow_local_placement_for_demo"] is True

    actions = {action["source_ids"][0]: action for action in plan["actions"]}
    assert actions["wall_1"]["action"] == "create_wall"
    assert actions["floor_1"]["action"] == "create_floor"
    assert actions["door_1"]["action"] == "review"
    assert actions["column_1"]["action"] == "review"
    assert actions["beam_1"]["action"] == "review"
    assert actions["noise_1"]["action"] == "ignore"
    assert actions["wall_1"]["parameters"]["geometry_for_revit"]["height_m"] == 3.0
    assert actions["door_1"]["parameters"]["candidate_id"] == "revit_door_1"


def test_fallback_writes_default_output_path(tmp_path):
    input_path = tmp_path / "room_ai_revit_review.json"
    input_path.write_text(json.dumps(_review_handoff()), encoding="utf-8")

    output = fallback.save_fallback_plan(input_path)

    assert output == tmp_path / "room_ai_revit_action_plan.json"
    saved = json.loads(output.read_text(encoding="utf-8"))
    assert saved["planning_model"] == "deterministic_fallback"


def test_fallback_excludes_structural_categories():
    plan = fallback.build_fallback_plan(
        _review_handoff(),
        excluded_categories={"Column", "Beam"},
        user_instructions="Do not draw structural elements",
    )

    sources = {action["source_ids"][0] for action in plan["actions"]}
    assert "column_1" not in sources
    assert "beam_1" not in sources
    assert plan["user_directives"]["excluded_categories"] == ["Beam", "Column"]


def test_fallback_rejects_wrong_handoff_type():
    with pytest.raises(fallback.FallbackPlanError, match="ai_revit_review_handoff"):
        fallback.build_fallback_plan({"artifact_type": "not_it", "candidates": []})
