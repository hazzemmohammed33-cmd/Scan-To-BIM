from __future__ import annotations

import json

import pytest

from execution import revit_action_plan_review as review
from tests.ml.revit_action_plan_review_fixtures import cloned_normalized_plan_fixture


def test_review_editor_applies_decisions_without_touching_geometry_or_transform():
    source = cloned_normalized_plan_fixture()
    original_geometry = source["actions"][0]["parameters"]["geometry_for_revit"].copy()
    original_coordinate_status = source["coordinate_status"].copy()

    reviewed = review.build_reviewed_plan(
        source,
        decisions=[
            {"action_id": "wall_required_001", "state": "approved"},
            {"action_id": "opening_review_001", "state": "rejected"},
        ],
        source_identity="abc123",
    )

    actions = {action["action_id"]: action for action in reviewed["actions"]}
    assert reviewed["artifact_type"] == "normalized_room_shell_plan"
    assert reviewed["source_plan_identity"] == "abc123"
    assert reviewed["review_summary"]["approved"] == 1
    assert reviewed["review_summary"]["rejected"] == 1
    assert actions["wall_required_001"]["parameters"]["approval"]["state"] == "approved"
    assert actions["opening_review_001"]["parameters"]["approval"]["state"] == "rejected"
    assert actions["wall_required_001"]["parameters"]["geometry_for_revit"] == original_geometry
    assert reviewed["coordinate_status"] == original_coordinate_status


def test_review_editor_rejects_unknown_action_and_forbidden_operation():
    with pytest.raises(review.ReviewPlanError, match="Unknown action_id"):
        review.build_reviewed_plan(
            cloned_normalized_plan_fixture(),
            decisions=[{"action_id": "missing", "state": "approved"}],
        )

    with pytest.raises(review.ReviewPlanError, match="Unsupported patch operation"):
        review.build_reviewed_plan(
            cloned_normalized_plan_fixture(),
            operations=[{"operation": "replace_geometry", "action_id": "wall_required_001"}],
        )


def test_review_editor_applies_allowlisted_bounded_operations():
    reviewed = review.build_reviewed_plan(
        cloned_normalized_plan_fixture(),
        operations=[
            {
                "operation": "set_wall_thickness",
                "action_id": "wall_required_001",
                "thickness_m": 0.25,
            },
            {
                "operation": "set_fallback_opening",
                "action_id": "opening_review_001",
                "enabled": True,
            },
            {
                "operation": "set_family_match_mode",
                "action_id": "opening_review_001",
                "mode": "duplicate_and_resize",
            },
        ],
    )

    actions = {action["action_id"]: action for action in reviewed["actions"]}
    wall_geometry = actions["wall_required_001"]["parameters"]["geometry_for_revit"]
    opening = actions["opening_review_001"]["parameters"]
    assert wall_geometry["thickness_m"] == 0.25
    assert opening["fallback_opening"]["enabled"] is True
    assert opening["family_match_mode"] == "duplicate_and_resize"


def test_review_file_writer_checks_exact_identity_and_replaces_atomically(tmp_path):
    source_path = tmp_path / "room_normalized_room_shell_plan.json"
    output_path = tmp_path / "room_normalized_room_shell_plan_reviewed.json"
    source_path.write_text(
        json.dumps(cloned_normalized_plan_fixture(), indent=2),
        encoding="utf-8",
    )
    identity = review.compute_file_identity(source_path)

    written = review.write_reviewed_plan(
        source_path,
        output_path=output_path,
        expected_source_identity=identity,
        decisions=[{"action_id": "wall_required_001", "state": "approved"}],
    )

    assert written == output_path
    saved = json.loads(output_path.read_text(encoding="utf-8"))
    assert saved["actions"][0]["parameters"]["approval"]["state"] == "approved"

    source_path.write_text(
        json.dumps(cloned_normalized_plan_fixture(), indent=2) + "\n",
        encoding="utf-8",
    )
    with pytest.raises(review.ReviewPlanError, match="Source identity changed"):
        review.write_reviewed_plan(
            source_path,
            output_path=output_path,
            expected_source_identity=identity,
        )
