import json

import pytest

from execution import revit_execution_preview as preview


def _create_action(action: str, source_id: str, geometry: dict) -> dict:
    category = {
        "create_wall": "Wall",
        "create_floor": "Floor",
        "create_ceiling": "Ceiling",
    }[action]
    projection = (
        "project_centerline_to_wall_base_plane"
        if action == "create_wall"
        else "project_profile_to_horizontal_plane"
    )
    return {
        "action_id": f"action_{source_id}",
        "action": action,
        "source_ids": [source_id],
        "confidence": 0.95,
        "reason": "strong candidate",
        "parameters": {
            "candidate_id": f"revit_{source_id}",
            "category": category,
            "rule_status": f"strong_{category.lower()}_candidate",
            "revit": {
                "target_category": f"{category}s",
                "target_type": f"Generic {category}",
                "level": "Level 1",
                "base_offset_m": 0.0,
            },
            "geometry_for_revit": geometry,
            "projection": {"mode": projection},
            "inference": {
                "has_inferred_geometry": False,
                "inferred_geometry_allowed": False,
            },
            "coordinate_status": {
                "source": "project_transform_pending",
                "allow_local_placement_for_demo": True,
            },
        },
    }


def _plan(actions: list[dict]) -> dict:
    return {
        "schema_version": "1.0",
        "artifact_type": "ai_revit_action_plan",
        "message_to_user": "Confirm.",
        "needs_user_confirmation": True,
        "coordinate_status": {
            "source": "project_transform_pending",
            "allow_local_placement_for_demo": True,
        },
        "actions": actions,
    }


def test_review_ignore_and_merge_are_not_projected():
    actions = [
        {
            "action_id": "review",
            "action": "review",
            "source_ids": ["segment_1"],
            "confidence": 0.5,
            "reason": "ambiguous",
            "parameters": {},
        },
        {
            "action_id": "ignore",
            "action": "ignore",
            "source_ids": ["segment_2"],
            "confidence": 0.5,
            "reason": "tiny",
            "parameters": {},
        },
        {
            "action_id": "merge",
            "action": "merge_wall_fragments",
            "source_ids": ["segment_3", "segment_4"],
            "confidence": 0.5,
            "reason": "possible merge",
            "parameters": {},
        },
    ]

    result = preview.build_preview(_plan(actions), source_action_plan="plan.json")

    assert result["projected_actions"] == []
    assert result["counts"]["review"] == 2
    assert result["counts"]["ignore"] == 1
    assert result["warnings"][0]["code"] == "merge_warning_only_v1"


def test_inferred_geometry_disabled_is_rejected():
    action = _create_action(
        "create_wall",
        "segment_1",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 0], [3, 0, 0]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )
    action["parameters"]["inference"]["has_inferred_geometry"] = True

    result = preview.build_preview(_plan([action]), source_action_plan="plan.json")

    assert result["counts"]["rejected"] == 1
    assert result["rejections"][0]["code"] == "inferred_geometry_disabled"


def test_non_executable_rule_status_is_rejected():
    action = _create_action(
        "create_wall",
        "segment_1",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 0], [3, 0, 0]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )
    action["parameters"]["rule_status"] = "tiny_wall_fragment"

    result = preview.build_preview(_plan([action]), source_action_plan="plan.json")

    assert result["rejections"][0]["code"] == "rule_status_not_executable"


def test_wall_centerline_is_flattened_to_base_plane():
    action = _create_action(
        "create_wall",
        "segment_1",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 1], [3, 0, 1.2]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )

    result = preview.build_preview(_plan([action]), source_action_plan="plan.json")

    geometry = result["projected_actions"][0]["projected_geometry"]
    assert geometry["centerline"] == [[0.0, 0.0, 1.0], [3.0, 0.0, 1.0]]
    assert result["counts"]["would_create_wall"] == 1


@pytest.mark.parametrize(
    ("action_name", "kind", "expected_count"),
    [
        ("create_floor", "floor_profile_from_box", "would_create_floor"),
        ("create_ceiling", "ceiling_profile_from_box", "would_create_ceiling"),
    ],
)
def test_horizontal_profiles_are_flattened(
    action_name, kind, expected_count
):
    action = _create_action(
        action_name,
        "segment_1",
        {
            "kind": kind,
            "profile_bounds": {"min": [0, 0, 0], "max": [4, 3, 0.3]},
            "elevation_m": 0.15,
            "thickness_m": 0.3,
        },
    )

    result = preview.build_preview(_plan([action]), source_action_plan="plan.json")

    geometry = result["projected_actions"][0]["projected_geometry"]
    assert all(point[2] == 0.15 for point in geometry["profile"])
    assert result["counts"][expected_count] == 1


def test_duplicate_sources_and_non_finite_geometry_are_rejected():
    first = _create_action(
        "create_wall",
        "segment_1",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 0], [3, 0, 0]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )
    duplicate = {
        "action_id": "review",
        "action": "review",
        "source_ids": ["segment_1"],
        "confidence": 0.5,
        "reason": "duplicate",
        "parameters": {},
    }
    invalid = _create_action(
        "create_wall",
        "segment_2",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 0], [float("nan"), 0, 0]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )

    result = preview.build_preview(
        _plan([first, duplicate, invalid]),
        source_action_plan="plan.json",
    )

    assert {item["code"] for item in result["rejections"]} == {
        "duplicate_source_id",
        "non_finite_coordinate",
    }


def test_local_coordinates_require_explicit_demo_permission():
    action = _create_action(
        "create_wall",
        "segment_1",
        {
            "kind": "wall_centerline_from_box",
            "centerline": [[0, 0, 0], [3, 0, 0]],
            "height_m": 3,
            "thickness_m": 0.2,
        },
    )
    action["parameters"]["coordinate_status"]["allow_local_placement_for_demo"] = False

    result = preview.build_preview(_plan([action]), source_action_plan="plan.json")

    assert result["rejections"][0]["code"] == "local_placement_forbidden"


def test_writer_stamps_artifact_metadata_and_default_name(tmp_path):
    source = tmp_path / "room_ai_revit_action_plan.json"
    source.write_text(json.dumps(_plan([])), encoding="utf-8")

    output = preview.write_preview(source)

    assert output.name == "room_revit_execution_preview.json"
    saved = json.loads(output.read_text(encoding="utf-8"))
    assert saved["schema_version"] == "1.0"
    assert saved["artifact_type"] == "revit_execution_preview"


def test_missing_confirmation_rejects_entire_preview():
    plan = _plan([])
    plan["needs_user_confirmation"] = False

    with pytest.raises(preview.PreviewValidationError, match="confirmation"):
        preview.build_preview(plan, source_action_plan="plan.json")


def test_unknown_action_is_recorded_as_rejection():
    result = preview.build_preview(
        _plan(
            [
                {
                    "action_id": "unknown",
                    "action": "create_door",
                    "source_ids": ["segment_1"],
                    "confidence": 0.9,
                    "reason": "unsupported",
                    "parameters": {},
                }
            ]
        ),
        source_action_plan="plan.json",
    )

    assert result["rejections"][0]["code"] == "unknown_action"
