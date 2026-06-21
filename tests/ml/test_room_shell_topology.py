from __future__ import annotations

import importlib.util
import json
import math
from pathlib import Path
import sys
import time

import pytest

from tests.ml import room_shell_topology_fixtures as fixtures
from tests.ml.room_shell_topology_fixtures import (
    create_action_plan,
    create_review_handoff,
)


MODULE_PATH = Path(__file__).parents[2] / "execution" / "room_shell_topology.py"
BENCHMARK_ROOT = (
    Path(__file__).parents[1] / "evaluation" / "fixtures" / "room_shell"
)
SPEC = importlib.util.spec_from_file_location("room_shell_topology", MODULE_PATH)
assert SPEC and SPEC.loader
topology = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = topology
SPEC.loader.exec_module(topology)


def _build(**kwargs):
    return topology.build_normalized_plan(
        create_action_plan(),
        create_review_handoff(),
        action_plan_path="office_1_ai_revit_action_plan.json",
        review_handoff_path="office_1_ai_revit_review.json",
        action_plan_identity="a" * 64,
        review_handoff_identity="b" * 64,
        **kwargs,
    )


def test_builds_closed_floor_to_ceiling_shell_with_inferred_side():
    result = _build()
    walls = [item for item in result["actions"] if item["action"] == "create_wall"]
    assert len(walls) == 4
    assert result["footprint"]["closure_gap_m"] == 0
    assert all(
        item["parameters"]["geometry_for_revit"]["height_m"] == pytest.approx(2.8)
        for item in walls
    )
    inferred = [item for item in walls if item["parameters"]["provenance"] == "inferred"]
    assert len(inferred) == 1
    assert inferred[0]["parameters"]["approval"] == {
        "required": True,
        "state": "pending",
    }
    floor = next(item for item in result["actions"] if item["action"] == "create_floor")
    ceiling = next(
        item for item in result["actions"] if item["action"] == "create_ceiling"
    )
    assert [item["parameters"]["host_key"] for item in walls] == [
        "wall:west",
        "wall:north",
        "wall:east",
        "wall:south",
    ]
    for wall in walls:
        geometry = wall["parameters"]["geometry_for_revit"]
        assert geometry["location_line"] == "finish_face_interior"
        assert geometry["observed_face"] == "interior_finish"
    assert walls[0]["parameters"]["geometry_for_revit"]["centerline"] == [
        [0.0, 0.0, 0.2],
        [0.0, 4.0, 0.2],
    ]
    assert floor["parameters"]["geometry_for_revit"]["profile_bounds"] == {
        "min": [0.0, 0.0, 0.2],
        "max": [5.0, 4.0, 0.2],
    }
    assert floor["parameters"]["geometry_for_revit"]["observed_face"] == "top"
    assert ceiling["parameters"]["geometry_for_revit"]["profile_bounds"] == {
        "min": [0.0, 0.0, 3.0],
        "max": [5.0, 4.0, 3.0],
    }
    assert ceiling["parameters"]["geometry_for_revit"]["observed_face"] == "lower"
    assert floor["parameters"]["revit"]["base_offset_m"] == 0.2
    assert ceiling["parameters"]["revit"]["base_offset_m"] == 3


def test_scanner_visible_floor_top_and_ceiling_lower_faces_define_room_height():
    review = create_review_handoff()
    floor = next(item for item in review["candidates"] if item["id"] == "floor")
    ceiling = next(item for item in review["candidates"] if item["id"] == "ceiling")
    floor["geometry_for_revit"]["profile_bounds"]["max"][2] = 0.12
    floor["geometry_for_revit"]["elevation_m"] = 0.06
    floor["evidence"]["source_bounds"]["max"][2] = 0.12
    ceiling["geometry_for_revit"]["profile_bounds"]["min"][2] = 2.90
    ceiling["geometry_for_revit"]["profile_bounds"]["max"][2] = 3.10
    ceiling["geometry_for_revit"]["elevation_m"] = 3.00
    ceiling["evidence"]["source_bounds"]["min"][2] = 2.90
    ceiling["evidence"]["source_bounds"]["max"][2] = 3.10

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    floor_action = next(
        item for item in result["actions"] if item["action"] == "create_floor"
    )
    ceiling_action = next(
        item for item in result["actions"] if item["action"] == "create_ceiling"
    )
    wall = next(item for item in result["actions"] if item["action"] == "create_wall")

    assert floor_action["parameters"]["geometry_for_revit"]["elevation_m"] == 0.12
    assert ceiling_action["parameters"]["geometry_for_revit"]["elevation_m"] == 2.90
    assert result["dominant_surfaces"]["floor_elevation_m"] == 0.12
    assert result["dominant_surfaces"]["ceiling_elevation_m"] == 2.90
    assert wall["parameters"]["geometry_for_revit"]["height_m"] == pytest.approx(2.78)


def test_beam_along_missing_side_anchors_wall_room_face():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "wall_s"
    ]
    review["candidates"].append(
        fixtures._candidate(
            "south_edge_beam",
            "Beam",
            [0.0, 0.25, 2.70],
            [5.0, 0.55, 3.10],
        )
    )
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "wall_s" not in item["source_ids"]
    ]

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    south = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall"
        and item["parameters"]["host_key"] == "wall:south"
    )
    geometry = south["parameters"]["geometry_for_revit"]

    assert south["source_ids"] == ["south_edge_beam"]
    assert south["parameters"]["provenance"] == "beam_supported"
    assert south["parameters"]["rule_status"] == "beam_supported_shell_wall"
    assert south["parameters"]["approval"] == {
        "required": False,
        "state": "approved",
    }
    assert geometry["centerline"][0] == pytest.approx([5.0, 0.55, 0.2])
    assert geometry["centerline"][1] == pytest.approx([0.0, 0.55, 0.2])
    assert geometry["location_line"] == "finish_face_interior"


def test_observed_stepped_wall_profile_replaces_straight_boundary():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "wall_n"
    ]
    review["candidates"].extend(
        [
            fixtures._candidate(
                "wall_n_left",
                "Wall",
                [0.0, 3.8, 0.2],
                [1.0, 4.0, 2.9],
            ),
            fixtures._candidate(
                "wall_n_recess",
                "Wall",
                [1.0, 3.0, 0.2],
                [4.2, 3.2, 2.9],
            ),
            fixtures._candidate(
                "wall_n_right",
                "Wall",
                [4.2, 3.8, 0.2],
                [5.0, 4.0, 2.9],
            ),
        ]
    )
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "wall_n" not in item["source_ids"]
    ]
    plan["actions"].extend(
        [
            fixtures._action("wall_n_left_action", "create_wall", "wall_n_left"),
            fixtures._action(
                "wall_n_recess_action",
                "create_wall",
                "wall_n_recess",
            ),
            fixtures._action("wall_n_right_action", "create_wall", "wall_n_right"),
        ]
    )

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    north_segments = [
        item
        for item in result["actions"]
        if item["action"] == "create_wall"
        and item["parameters"]["host_key"].startswith("wall:north:")
    ]
    assert [item["parameters"]["host_key"] for item in north_segments] == [
        "wall:north:01",
        "wall:north:02",
        "wall:north:03",
    ]
    assert not any(
        item["parameters"].get("host_key") == "wall:north"
        for item in result["actions"]
        if item["action"] == "create_wall"
    )
    assert north_segments[1]["parameters"]["provenance"] == "observed_profile"
    assert north_segments[1]["parameters"]["geometry_for_revit"]["centerline"] == [
        [1.0, 3.0, 0.2],
        [4.2, 3.0, 0.2],
    ]


def test_internal_beam_does_not_anchor_missing_wall_side():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "wall_s"
    ]
    review["candidates"].append(
        fixtures._candidate("wall_w", "Wall", [0, 0, 0.1], [0.2, 4, 2.9])
    )
    review["candidates"].append(
        fixtures._candidate(
            "internal_beam",
            "Beam",
            [0.0, 1.8, 2.70],
            [5.0, 2.1, 3.10],
        )
    )
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "wall_s" not in item["source_ids"]
    ]
    plan["actions"].append(fixtures._action("wall_w_action", "create_wall", "wall_w"))

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    south = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall"
        and item["parameters"]["host_key"] == "wall:south"
    )
    geometry = south["parameters"]["geometry_for_revit"]

    assert south["parameters"]["provenance"] == "inferred"
    assert south["parameters"]["approval"] == {
        "required": True,
        "state": "pending",
    }
    assert geometry["centerline"][0] == pytest.approx([5.0, 0.0, 0.2])
    assert geometry["centerline"][1] == pytest.approx([0.0, 0.0, 0.2])


def test_preserves_observed_geometry_separately():
    result = _build()
    observed = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall"
        and item["parameters"]["observed_geometry"]
    )
    assert observed["parameters"]["geometry_for_revit"]["height_m"] == 2.8
    source_bounds = observed["parameters"]["observed_geometry"][0]["bounds"]
    assert source_bounds["max"][2] - source_bounds["min"][2] < 3.0


def test_uses_review_handoff_for_opening_evidence():
    result = _build()
    opening = next(
        item for item in result["actions"] if item["action"] == "create_wall_opening"
    )
    family = next(
        item for item in result["actions"] if item["action"] == "place_hosted_family"
    )
    assert opening["source_ids"] == ["door_1"]
    assert opening["parameters"]["approval"]["state"] == "pending"
    assert family["parameters"]["opening_action_id"] == opening["action_id"]
    assert family["source_ids"] == opening["source_ids"]
    assert opening["parameters"]["host_key"] == "wall:east"


def test_rejects_opening_too_far_from_every_host():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [2.0, 1.5, 0],
        "max": [3.0, 2.5, 2.1],
    }
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )
    assert not any(
        item["action"] == "create_wall_opening"
        for item in result["actions"]
    )
    assert any(
        "not close enough" in item["reason"]
        for item in result["diagnostics"]
    )


def test_window_can_snap_to_parallel_shell_face_with_relationship_tolerance():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "window_rectangle",
            "Window",
            [-0.65, 1.0, 0.9],
            [-0.55, 2.2, 2.8],
            rule_status="review_opening_candidate",
            evidence={"review_subtype": "opening_review", "opening_kind": "window"},
        )
    )

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    opening = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall_opening"
        and item["source_ids"] == ["window_rectangle"]
    )
    assert opening["parameters"]["host_key"] == "wall:west"
    assert opening["parameters"]["opening"]["height_m"] == pytest.approx(1.9)


def test_overlap_validation_uses_metric_host_intervals():
    first = {
        "action_id": "opening_1",
        "action": "create_wall_opening",
        "parameters": {
            "host_key": "wall:south",
            "opening": {"corner_points": [[1.0, 0, 0], [2.0, 0, 2.1]]},
        },
    }
    second = {
        "action_id": "opening_2",
        "action": "create_wall_opening",
        "parameters": {
            "host_key": "wall:south",
            "opening": {"corner_points": [[1.8, 0, 0], [2.8, 0, 2.1]]},
        },
    }
    with pytest.raises(topology.TopologyValidationError, match="overlap"):
        topology._validate_opening_overlaps([first, second], 0.05)


def test_overlap_resolution_retains_strongest_candidate():
    first = {
        "action_id": "opening_1",
        "action": "create_wall_opening",
        "confidence": 0.7,
        "parameters": {
            "host_key": "wall:south",
            "opening": {"corner_points": [[1.0, 0, 0], [2.0, 0, 2.1]]},
        },
    }
    second = {
        "action_id": "opening_2",
        "action": "create_wall_opening",
        "confidence": 0.95,
        "parameters": {
            "host_key": "wall:south",
            "opening": {"corner_points": [[1.8, 0, 0], [2.8, 0, 2.1]]},
        },
    }

    assert topology._overlapping_opening_losers(
        [first, second],
        0.05,
    ) == {"opening_1": "opening_2"}


def test_rejects_missing_or_ambiguous_dominant_surfaces():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["category"] != "Ceiling"
    ]
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "ceiling" not in item["source_ids"]
    ]
    with pytest.raises(topology.TopologyValidationError, match="required"):
        topology.build_normalized_plan(
            plan,
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )

    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "floor_competing",
            "Floor",
            [6, 0, 0.5],
            [11, 4, 0.7],
        )
    )
    with pytest.raises(topology.TopologyValidationError, match="ambiguous"):
        topology.build_normalized_plan(
            create_action_plan(),
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )


def test_partial_height_partition_is_preserved_but_not_promoted():
    review = create_review_handoff()
    south = next(item for item in review["candidates"] if item["id"] == "wall_s")
    south["rule_status"] = "partial_height_partition"
    review["candidates"].append(
        fixtures._candidate("wall_w", "Wall", [0, 0, 0.1], [0.2, 4, 2.9])
    )
    plan = create_action_plan()
    plan["actions"].append(fixtures._action("wall_w_action", "create_wall", "wall_w"))

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    south_action = next(
        item
        for item in result["actions"]
        if item.get("parameters", {}).get("host_key") == "wall:south"
    )
    assert south_action["parameters"]["provenance"] == "inferred"
    assert all(
        "wall_s" not in item["source_ids"]
        for item in result["actions"]
        if item["action"] == "create_wall"
    )
    assert any(
        item["item_kind"] == "partial_height_partition"
        for item in result["diagnostics"]
    )


def test_rejects_more_than_one_unsupported_boundary():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "wall_n"
    ]
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "wall_n" not in item["source_ids"]
    ]

    with pytest.raises(topology.TopologyValidationError, match="more than one"):
        topology.build_normalized_plan(
            plan,
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )


def test_rejects_non_orthogonal_dominant_surface():
    review = create_review_handoff()
    floor = next(item for item in review["candidates"] if item["id"] == "floor")
    floor["evidence"]["orientation_deg"] = 12.0

    with pytest.raises(topology.TopologyValidationError, match="orthogonality"):
        topology.build_normalized_plan(
            create_action_plan(),
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )


def test_generated_topology_validator_rejects_duplicate_gap_and_crossing():
    result = _build()
    walls = [item for item in result["actions"] if item["action"] == "create_wall"]
    tolerances = result["effective_tolerances"]

    duplicate = json.loads(json.dumps(walls))
    duplicate[1]["parameters"]["host_key"] = "wall:south"
    with pytest.raises(topology.TopologyValidationError, match="Duplicate"):
        topology._validate_shell_topology(duplicate, tolerances)

    gap = json.loads(json.dumps(walls))
    gap[0]["parameters"]["geometry_for_revit"]["centerline"][1][0] -= 0.2
    with pytest.raises(topology.TopologyValidationError, match="corner gap"):
        topology._validate_shell_topology(gap, tolerances)

    crossing = json.loads(json.dumps(walls))
    crossing[0]["parameters"]["geometry_for_revit"]["centerline"] = [
        [0, 0, 0],
        [5, 4, 0],
    ]
    with pytest.raises(topology.TopologyValidationError, match="non-orthogonal"):
        topology._validate_shell_topology(crossing, tolerances)


def test_open_door_prefers_host_gap_and_requires_floor_contact():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [2.0, 1.0, 0],
        "max": [4.8, 1.15, 2.1],
    }
    door["evidence"]["host_gap_bounds"] = {
        "min": [4.9, 0.7, 0],
        "max": [5.0, 1.6, 2.1],
    }
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )
    opening = next(
        item for item in result["actions"] if item["action"] == "create_wall_opening"
    )
    assert opening["parameters"]["host_key"] == "wall:east"
    assert opening["parameters"]["opening"]["width_m"] == pytest.approx(0.9)
    family = next(
        item for item in result["actions"] if item["action"] == "place_hosted_family"
    )
    assert family["parameters"]["family_match"][
        "rounded_target_dimensions_m"
    ] == pytest.approx([0.9, 2.1])
    assert family["parameters"]["family_match"]["generated_type_name"].startswith(
        "ScanToBIM_Door_900x"
    )

    door["evidence"]["source_bounds"]["min"][2] = 0.8
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )
    assert any(
        "floor contact" in item["reason"]
        for item in result["diagnostics"]
    )


def test_negative_space_door_gap_uses_exact_gap_and_preserves_provenance():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "door_1"
    ]
    review["candidates"].append(
        fixtures._candidate(
            "door_gap_east_1",
            "Door",
            [4.9, 1.0, 0.2],
            [5.0, 1.9, 2.2],
            rule_status="review_opening_candidate",
            evidence={
                "review_subtype": "opening_review",
                "opening_kind": "door",
                "host_gap_bounds": {
                    "min": [4.9, 1.0, 0.2],
                    "max": [5.0, 1.9, 2.2],
                },
                "door_gap_status": "resolved",
                "opening_provenance": "wall_gap_negative_space",
            },
        )
    )
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "door_1" not in item["source_ids"]
    ]
    plan["actions"].append(
        fixtures._action("door_gap_review", "review", "door_gap_east_1")
    )

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    opening = next(
        item for item in result["actions"] if item["action"] == "create_wall_opening"
    )
    assert opening["parameters"]["host_key"] == "wall:east"
    assert opening["parameters"]["provenance"] == "wall_gap_negative_space"
    assert opening["parameters"]["approval"] == {
        "required": True,
        "state": "pending",
    }
    assert opening["parameters"]["opening"]["corner_points"][0] == pytest.approx(
        [5.0, 1.0, 0.2]
    )
    assert opening["parameters"]["opening"]["corner_points"][1] == pytest.approx(
        [5.0, 1.9, 2.2]
    )


def test_ambiguous_open_door_leaf_is_review_only_without_host_gap():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["door_gap_status"] = "ambiguous"
    door["evidence"]["door_gap_reason"] = "swing_direction_ambiguous"

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    assert not any(
        item["action"] == "create_wall_opening"
        and "door_1" in item.get("source_ids", [])
        for item in result["actions"]
    )
    assert any(
        "ambiguous swing direction" in item["reason"]
        for item in result["diagnostics"]
    )


def test_door_family_height_is_capped_below_overlapping_beam_soffit():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [4.0, 0.7, 0.0],
        "max": [4.9, 1.6, 2.05],
    }
    review["candidates"].append(
        fixtures._candidate(
            "beam_over_door",
            "Beam",
            [4.75, 0.5, 2.28],
            [5.05, 2.0, 3.0],
        )
    )

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    family = next(
        item
        for item in result["actions"]
        if item["action"] == "place_hosted_family"
        and item["parameters"]["category"] == "Door"
    )
    match = family["parameters"]["family_match"]
    assert match["maximum_allowed_height_m"] == pytest.approx(2.065)
    assert match["rounded_target_dimensions_m"][1] == pytest.approx(2.0)
    assert match["generated_type_name"].endswith("x2000mm")
    assert match["height_constraint_status"] == "beam_head_clearance"
    assert match["height_constraint_source_ids"] == ["beam_over_door"]


def test_door_with_measured_head_inside_beam_is_review_only():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "low_beam_over_door",
            "Beam",
            [4.75, 0.5, 2.15],
            [5.05, 2.0, 3.0],
        )
    )

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    assert not any(
        item["action"] in {"create_wall_opening", "place_hosted_family"}
        and "door_1" in item.get("source_ids", [])
        for item in result["actions"]
    )
    diagnostic = next(
        item
        for item in result["diagnostics"]
        if item.get("action_id", "").endswith("beam_clearance")
    )
    assert "structural beam" in diagnostic["reason"]
    assert diagnostic["blocking_source_ids"] == ["low_beam_over_door"]


def test_door_shrunk_below_sanity_threshold_by_clearance_is_review_only():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [2.0, 1.0, 0],
        "max": [4.8, 1.15, 2.1],
    }
    door["evidence"]["host_gap_bounds"] = {
        "min": [4.9, 0.05, 0],
        "max": [5.0, 0.66, 2.1],
    }

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
        overrides={"opening_host_m": 0.04},
    )

    assert not any(
        item["action"] == "create_wall_opening"
        for item in result["actions"]
        if "door_1" in item.get("source_ids", [])
    )
    assert any(
        "below sanity thresholds" in item["reason"]
        for item in result["diagnostics"]
    )


def test_tiny_door_fragment_is_not_inflated_into_an_opening():
    bounds = topology.Bounds(
        minimum=(-1.0, 0.1, 0.0),
        maximum=(-0.95, 0.15, 0.55),
    )

    with pytest.raises(topology.TopologyValidationError, match="too narrow"):
        topology._validate_opening_observation(
            bounds,
            line=[[0, 0, 0], [5, 0, 0]],
            kind="door",
        )


def test_window_fragments_are_grouped_on_the_same_host_before_sizing():
    review = create_review_handoff()
    review["candidates"] = [
        item for item in review["candidates"] if item["id"] != "door_1"
    ]
    review["candidates"].extend(
        [
            fixtures._candidate(
                "window_left",
                "Window",
                [4.9, 1.0, 0.9],
                [5.0, 1.55, 2.3],
                evidence={"opening_kind": "window"},
            ),
            fixtures._candidate(
                "window_right",
                "Window",
                [4.9, 1.65, 0.9],
                [5.0, 2.2, 2.3],
                evidence={"opening_kind": "window"},
            ),
            fixtures._candidate(
                "window_top",
                "Window",
                [4.9, 1.0, 2.35],
                [5.0, 2.2, 2.6],
                evidence={"opening_kind": "window"},
            ),
        ]
    )
    plan = create_action_plan()
    plan["actions"] = [
        item for item in plan["actions"] if "door_1" not in item["source_ids"]
    ]
    plan["actions"].extend(
        [
            fixtures._action("window_left_review", "review", "window_left"),
            fixtures._action("window_right_review", "review", "window_right"),
            fixtures._action("window_top_review", "review", "window_top"),
        ]
    )

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    openings = [
        item
        for item in result["actions"]
        if item["action"] == "create_wall_opening"
    ]
    assert len(openings) == 1
    assert sorted(openings[0]["source_ids"]) == [
        "window_left",
        "window_right",
        "window_top",
    ]
    assert openings[0]["parameters"]["opening"]["width_m"] == pytest.approx(1.2)
    assert openings[0]["parameters"]["opening"]["height_m"] == pytest.approx(1.7)
    family = next(
        item
        for item in result["actions"]
        if item["action"] == "place_hosted_family"
    )
    assert family["parameters"]["family_match"]["estimated_width_m"] == pytest.approx(
        1.2
    )
    assert family["parameters"]["family_match"][
        "rounded_target_dimensions_m"
    ] == pytest.approx([1.2, 1.7])
    assert family["parameters"]["execution_state"] == "ready"
    opening = openings[0]["parameters"]["opening"]
    assert opening["estimated_width_m"] == pytest.approx(1.2)
    assert opening["rounded_width_m"] == pytest.approx(1.2)
    assert openings[0]["parameters"]["fallback"] == {
        "allow_raw_opening": True,
        "raw_opening_approved": False,
        "authorized_by_candidate_approval": True,
    }


def test_window_architectural_normalization_aligns_sill_and_preserves_scan_head():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "window_tall",
            "Window",
            [-0.10, 1.00, 0.78],
            [-0.02, 3.05, 3.13],
            rule_status="review_opening_candidate",
            evidence={"review_subtype": "opening_review", "opening_kind": "window"},
        )
    )
    plan = create_action_plan()
    plan["actions"].append(fixtures._action("window_review", "review", "window_tall"))

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    opening = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall_opening"
        and item["parameters"]["opening"]["kind"] == "window"
    )
    family = next(
        item
        for item in result["actions"]
        if item["action"] == "place_hosted_family"
        and item["parameters"]["category"] == "Window"
    )
    geometry = opening["parameters"]["opening"]
    match = family["parameters"]["family_match"]

    assert geometry["estimated_sill_m"] == pytest.approx(0.58)
    assert geometry["base_or_sill_m"] == pytest.approx(0.60)
    assert geometry["rounded_base_or_sill_m"] == pytest.approx(0.60)
    assert geometry["height_m"] == pytest.approx(2.20)
    assert geometry["corner_points"][0][2] == pytest.approx(0.80)
    assert geometry["corner_points"][1][2] == pytest.approx(3.00)
    assert geometry["maximum_allowed_height_m"] == pytest.approx(2.20)
    assert geometry["head_clearance_m"] == pytest.approx(0.00)
    assert geometry["sill_alignment_status"] == "average_observed_sill"
    assert geometry["height_constraint_status"] == "scan_head_preserved"
    assert match["rounded_target_dimensions_m"] == pytest.approx([2.05, 2.20])
    assert match["maximum_allowed_height_m"] == pytest.approx(2.20)
    assert match["height_constraint_status"] == "scan_head_preserved"


def test_window_host_selection_prefers_parallel_wall_at_corner():
    def host(host_key, centerline):
        return {
            "parameters": {
                "host_key": host_key,
                "geometry_for_revit": {"centerline": centerline},
            }
        }

    hosts = {
        "wall:south": host("wall:south", [[0, 0, 0], [5, 0, 0]]),
        "wall:west": host("wall:west", [[0, 0, 0], [0, 4, 0]]),
    }
    top_window_band = topology.Bounds(
        minimum=(-0.10, 0.004, 2.75),
        maximum=(-0.01, 2.30, 3.10),
    )

    assert topology._nearest_host(
        top_window_band,
        hosts,
        0.35,
        prefer_parallel_extent=True,
    ) == "wall:west"


def test_rounds_window_and_door_targets_without_changing_estimates():
    assert topology._round_to_step(2.033, 0.05) == pytest.approx(2.05)
    assert topology._round_to_step(1.699, 0.05) == pytest.approx(1.70)
    assert topology._round_to_step(0.794, 0.10) == pytest.approx(0.80)
    assert topology._round_to_step(2.141, 0.10) == pytest.approx(2.10)


def test_aligned_window_sill_uses_average_observed_sill():
    host_key = "wall:west"
    hosts = {
        host_key: {
            "parameters": {
                "geometry_for_revit": {"centerline": [[0, 0, 0.2], [0, 6, 0.2]]}
            }
        }
    }
    groups = [
        [
            {
                "kind": "window",
                "host_key": host_key,
                "bounds": topology.Bounds(
                    minimum=(-0.05, 0.5, 1.65),
                    maximum=(0.05, 1.5, 2.8),
                ),
            }
        ],
        [
            {
                "kind": "window",
                "host_key": host_key,
                "bounds": topology.Bounds(
                    minimum=(-0.05, 2.0, 1.70),
                    maximum=(0.05, 3.0, 2.9),
                ),
            }
        ],
        [
            {
                "kind": "window",
                "host_key": host_key,
                "bounds": topology.Bounds(
                    minimum=(-0.05, 3.5, 1.75),
                    maximum=(0.05, 4.5, 3.0),
                ),
            }
        ],
    ]

    assert topology._aligned_window_sill(
        groups,
        wall_hosts=hosts,
        base=0.20,
        top=3.20,
        tolerances=topology.DEFAULT_TOLERANCES,
    ) == pytest.approx(1.50)


def test_open_door_uses_host_wall_span_not_leaf_swing_depth():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [3.2, 1.0, 0.0],
        "max": [5.0, 1.8, 2.1],
    }

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    opening = next(
        item for item in result["actions"] if item["action"] == "create_wall_opening"
    )
    geometry = opening["parameters"]["opening"]

    assert opening["parameters"]["host_key"] == "wall:east"
    assert geometry["width_m"] == pytest.approx(0.8)
    assert geometry["corner_points"][0] == pytest.approx([5.0, 1.0, 0.2])
    assert geometry["corner_points"][1] == pytest.approx([5.0, 1.8, 2.3])


def test_perpendicular_open_door_leaf_still_draws_from_major_span():
    review = create_review_handoff()
    door = next(item for item in review["candidates"] if item["id"] == "door_1")
    door["evidence"]["source_bounds"] = {
        "min": [4.1, 1.3, 0.0],
        "max": [5.0, 1.5, 2.1],
    }

    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    openings = [
        item for item in result["actions"] if item["action"] == "create_wall_opening"
    ]
    families = [
        item for item in result["actions"] if item["action"] == "place_hosted_family"
    ]

    assert len(openings) == 1
    assert len(families) == 1
    assert openings[0]["parameters"]["host_key"] == "wall:east"
    assert openings[0]["parameters"]["opening"]["width_m"] == pytest.approx(0.9)
    assert openings[0]["parameters"]["opening"]["corner_points"][0] == pytest.approx(
        [5.0, 0.95, 0.2]
    )
    assert openings[0]["parameters"]["opening"]["corner_points"][1] == pytest.approx(
        [5.0, 1.85, 2.3]
    )


def test_groups_columns_and_beams_into_native_actions():
    result = topology.build_normalized_plan(
        fixtures.create_structural_action_plan(),
        fixtures.create_structural_review_handoff(),
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )
    columns = [
        action for action in result["actions"]
        if action["action"] == "create_column"
    ]
    beams = [
        action for action in result["actions"]
        if action["action"] == "create_beam"
    ]
    assert len(columns) == 1
    assert columns[0]["source_ids"] == ["column_a", "column_b", "column_c"]
    assert len(beams) == 1
    assert beams[0]["source_ids"] == ["beam_a", "beam_b"]
    assert columns[0]["parameters"]["family_match"]["generated_type_name"].startswith(
        "ScanToBIM_Column_"
    )
    assert columns[0]["parameters"]["family_match"][
        "preferred_family_name_contains"
    ] == "M_Rectangular Column"
    assert (
        columns[0]["parameters"]["revit"]["target_type"]
        == "M_Rectangular Column"
    )


def test_thin_beam_extends_from_detected_soffit_to_ceiling():
    review = create_review_handoff()
    review["candidates"] = [
        fixtures._candidate(
            "thin_beam",
            "Beam",
            [-15.825, 34.223667, 2.271],
            [-15.391, 36.633667, 2.286],
        )
    ]

    actions, diagnostics = topology._build_structural_actions(
        review["candidates"],
        ceiling_elevation=3.1519165,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
    )

    assert diagnostics == []
    assert len(actions) == 1
    beam = actions[0]
    assert beam["action"] == "create_beam"
    assert beam["parameters"]["approval"] == {
        "required": False,
        "state": "approved",
    }
    assert beam["parameters"]["geometry_for_revit"]["rounded_section_m"] == [
        0.45,
        0.90,
    ]
    assert beam["parameters"]["geometry_for_revit"]["section_depth_inferred"]
    assert beam["parameters"]["geometry_for_revit"]["elevation_m"] == (
        pytest.approx(3.1519165)
    )
    assert beam["parameters"]["geometry_for_revit"][
        "observed_soffit_elevation_m"
    ] == pytest.approx(2.271)
    assert beam["parameters"]["rule_status"] == "beam_soffit_to_ceiling"


def test_beam_with_vertical_face_still_uses_soffit_to_ceiling_depth():
    review = create_review_handoff()
    review["candidates"] = [
        fixtures._candidate(
            "observed_beam_face",
            "Beam",
            [0.5, 1.8, 2.70],
            [4.5, 2.2, 3.14],
        )
    ]

    actions, diagnostics = topology._build_structural_actions(
        review["candidates"],
        ceiling_elevation=3.15,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
    )

    assert diagnostics == []
    geometry = actions[0]["parameters"]["geometry_for_revit"]
    assert geometry["estimated_section_m"] == pytest.approx([0.4, 0.45])
    assert geometry["rounded_section_m"] == pytest.approx([0.4, 0.45])
    assert geometry["elevation_m"] == pytest.approx(3.15)


def test_beam_soffit_at_or_above_ceiling_is_review_only():
    review = create_review_handoff()
    review["candidates"] = [
        fixtures._candidate(
            "invalid_beam",
            "Beam",
            [0.5, 1.8, 3.15],
            [4.5, 2.2, 3.20],
        )
    ]

    actions, diagnostics = topology._build_structural_actions(
        review["candidates"],
        ceiling_elevation=3.15,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
    )

    assert actions == []
    assert len(diagnostics) == 1
    assert "soffit must be below" in diagnostics[0]["reason"]


def test_column_grouping_requires_substantial_vertical_overlap():
    review = fixtures.create_structural_review_handoff()
    column_b = next(
        item for item in review["candidates"] if item["id"] == "column_b"
    )
    column_b["evidence"]["source_bounds"] = {
        "min": [1.04, 1.03, 3.0],
        "max": [1.30, 1.32, 3.5],
    }
    groups = topology._group_column_candidates(
        [
            item for item in review["candidates"]
            if item["category"] == "Column"
        ],
        0.10,
        0.60,
    )
    assert len(groups) == 2


def test_consolidates_overlapping_columns_but_not_touching_beams():
    actions = fixtures.create_consolidation_actions()
    consolidated, records = topology._consolidate_actions(actions, 0.02)
    assert len(consolidated) == 1
    assert consolidated[0]["source_ids"] == ["column_a", "column_b"]
    assert records[0]["superseded_action_ids"]

    beams = [
        {
            "action_id": "beam_a",
            "action": "create_beam",
            "source_ids": ["a"],
            "parameters": {
                "category": "StructuralFraming",
                "revit": {"level": "Level 1"},
                "geometry_for_revit": {
                    "centerline": [[0, 0, 3], [2, 0, 3]]
                },
            },
        },
        {
            "action_id": "beam_b",
            "action": "create_beam",
            "source_ids": ["b"],
            "parameters": {
                "category": "StructuralFraming",
                "revit": {"level": "Level 1"},
                "geometry_for_revit": {
                    "centerline": [[2, 0, 3], [4, 0, 3]]
                },
            },
        },
    ]
    consolidated, records = topology._consolidate_actions(beams, 0.02)
    assert len(consolidated) == 2
    assert records == []


def test_consolidates_wall_and_surface_unions_but_not_touching_walls():
    def action(action_id, kind, category, geometry):
        return {
            "action_id": action_id,
            "action": kind,
            "source_ids": [action_id],
            "confidence": 0.8,
            "parameters": {
                "category": category,
                "rule_status": "normalized_shell_wall",
                "required_for_closure": True,
                "revit": {
                    "level": "Level 1",
                    "target_type": "Basic Wall"
                    if kind == "create_wall"
                    else "Generic Floor",
                },
                "geometry_for_revit": geometry,
            },
        }

    walls = [
        action(
            "wall_a",
            "create_wall",
            "Wall",
            {"centerline": [[0, 0, 0], [3, 0, 0]]},
        ),
        action(
            "wall_b",
            "create_wall",
            "Wall",
            {"centerline": [[2, 0, 0], [5, 0, 0]]},
        ),
        action(
            "wall_touching",
            "create_wall",
            "Wall",
            {"centerline": [[5, 0, 0], [7, 0, 0]]},
        ),
    ]
    consolidated, records = topology._consolidate_actions(walls, 0.02)
    assert len(consolidated) == 2
    merged_wall = next(item for item in consolidated if len(item["source_ids"]) == 2)
    assert merged_wall["parameters"]["geometry_for_revit"]["centerline"] == [
        [0, 0, 0],
        [5, 0, 0],
    ]
    assert len(records) == 1

    floors = [
        action(
            "floor_a",
            "create_floor",
            "Floor",
            {
                "elevation_m": 0,
                "profile_bounds": {"min": [0, 0, 0], "max": [3, 4, 0]},
            },
        ),
        action(
            "floor_b",
            "create_floor",
            "Floor",
            {
                "elevation_m": 0,
                "profile_bounds": {"min": [2, 0, 0], "max": [5, 4, 0]},
            },
        ),
    ]
    consolidated, _ = topology._consolidate_actions(floors, 0.02)
    assert len(consolidated) == 1
    assert consolidated[0]["parameters"]["geometry_for_revit"]["profile_bounds"] == {
        "min": [0.0, 0.0, 0.0],
        "max": [5.0, 4.0, 0.0],
    }


def test_consolidation_uses_transitive_overlap_components():
    beams = []
    for index, (start, end) in enumerate(((0, 2), (1, 3), (2.5, 4)), start=1):
        beams.append(
            {
                "action_id": f"beam_{index}",
                "action": "create_beam",
                "source_ids": [f"source_{index}"],
                "confidence": 0.8,
                "parameters": {
                    "category": "StructuralFraming",
                    "revit": {
                        "level": "Level 1",
                        "target_type": "Rectangular Beam",
                    },
                    "geometry_for_revit": {
                        "centerline": [[start, 0, 3], [end, 0, 3]],
                        "rounded_section_m": [0.2, 0.4],
                    },
                },
            }
        )

    consolidated, records = topology._consolidate_actions(beams, 0.02)
    assert len(consolidated) == 1
    assert consolidated[0]["source_ids"] == [
        "source_1",
        "source_2",
        "source_3",
    ]
    assert consolidated[0]["parameters"]["geometry_for_revit"]["centerline"] == [
        [0, 0, 3],
        [4, 0, 3],
    ]
    assert len(records) == 1


def test_relationship_cleanup_extends_corner_column_to_outer_faces():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "corner_column",
            "Column",
            [0.25, 3.55, 0.0],
            [0.55, 3.85, 3.0],
        )
    )
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    column = next(
        item for item in result["actions"]
        if item["action"] == "create_column"
    )
    geometry = column["parameters"]["geometry_for_revit"]

    assert geometry["footprint_bounds"]["min"][0] == pytest.approx(-0.20)
    assert geometry["footprint_bounds"]["max"][1] == pytest.approx(4.20)
    assert geometry["center"] == pytest.approx([0.175, 3.875, 1.5])
    assert geometry["estimated_section_m"] == pytest.approx([0.75, 0.65])
    assert geometry["rounded_section_m"] == pytest.approx([0.75, 0.65])
    assert column["parameters"]["family_match"][
        "generated_type_name"
    ] == "ScanToBIM_Column_750x650mm"
    assert column["parameters"]["relationship_adjustment"]["rule"] == (
        "column_footprint_to_two_outer_faces"
    )


def test_relationship_cleanup_keeps_ambiguous_column_review_only():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "wall_only_column",
            "Column",
            [0.25, 1.5, 0.0],
            [0.55, 1.8, 3.0],
        )
    )
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    column = next(
        item for item in result["actions"]
        if item["action"] == "create_column"
    )
    geometry = column["parameters"]["geometry_for_revit"]
    diagnostics = [
        item for item in result["diagnostics"]
        if item["action_id"] == "review_relationship_column_01"
    ]

    assert geometry["footprint_bounds"]["min"] == [0.25, 1.5, 0.0]
    assert geometry["footprint_bounds"]["max"] == [0.55, 1.8, 3.0]
    assert diagnostics
    assert "expected two perpendicular outer-face targets" in diagnostics[0]["reason"]


def test_relationship_cleanup_preserves_scanned_interior_wall_faces():
    result = _build()
    walls = {
        item["parameters"]["host_key"]: item
        for item in result["actions"]
        if item["action"] == "create_wall"
    }

    south = walls["wall:south"]["parameters"]["geometry_for_revit"]["centerline"]
    east = walls["wall:east"]["parameters"]["geometry_for_revit"]["centerline"]

    assert south[0] == pytest.approx([5.0, 0.0, 0.2])
    assert south[1] == pytest.approx([0.0, 0.0, 0.2])
    assert east[0] == pytest.approx([5.0, 4.0, 0.2])
    assert east[1] == pytest.approx([5.0, 0.0, 0.2])
    assert "relationship_adjustment" not in walls["wall:south"]["parameters"]


def test_relationship_cleanup_extends_beam_to_perpendicular_outer_faces():
    review = create_review_handoff()
    review["candidates"].append(
        fixtures._candidate(
            "edge_beam",
            "Beam",
            [0.05, 2.0, 2.75],
            [4.95, 2.20, 3.10],
        )
    )
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    beam = next(
        item for item in result["actions"]
        if item["action"] == "create_beam"
    )
    geometry = beam["parameters"]["geometry_for_revit"]

    assert geometry["centerline"][0] == pytest.approx([-0.20, 2.1, 3.00])
    assert geometry["centerline"][1] == pytest.approx([5.20, 2.1, 3.00])
    assert geometry["length_m"] == pytest.approx(5.40)
    assert beam["parameters"]["relationship_adjustment"]["rule"] == (
        "beam_centerline_to_two_outer_faces"
    )


def test_relationship_cleanup_fixes_office_1_column_and_beam_shape():
    footprint = {
        "min_x": -20.877,
        "min_y": 33.751,
        "max_x": -15.827,
        "max_y": 36.6452,
    }
    walls, _ = topology._build_walls(
        [
            fixtures._candidate(
                "wall_s",
                "Wall",
                [-20.877, 33.651, 0.10175],
                [-15.827, 33.851, 3.1519165],
            ),
            fixtures._candidate(
                "wall_e",
                "Wall",
                [-15.927, 33.751, 0.10175],
                [-15.727, 36.6452, 3.1519165],
            ),
            fixtures._candidate(
                "wall_n",
                "Wall",
                [-20.877, 36.5452, 0.10175],
                [-15.827, 36.7452, 3.1519165],
            ),
            fixtures._candidate(
                "wall_w",
                "Wall",
                [-20.977, 33.751, 0.10175],
                [-20.777, 36.6452, 3.1519165],
            ),
        ],
        footprint=footprint,
        base=0.10175,
        top=3.1519165,
        level="Level 1",
        level_elevation=0.0,
        tolerances=topology.DEFAULT_TOLERANCES,
    )
    structural, diagnostics = topology._build_structural_actions(
        [
            fixtures._candidate(
                "column_real",
                "Column",
                [-20.777, 36.4636, 0.1267],
                [-20.498, 36.5443, 3.134],
            ),
            fixtures._candidate(
                "beam_real",
                "Beam",
                [-15.825, 34.223667, 2.271],
                [-15.391, 36.633667, 2.286],
            ),
        ],
        ceiling_elevation=3.1519165,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
    )

    relationship_diagnostics = topology._apply_relationship_cleanup(
        walls,
        structural,
        topology.DEFAULT_TOLERANCES,
    )

    column = next(item for item in structural if item["action"] == "create_column")
    beam = next(item for item in structural if item["action"] == "create_beam")
    column_geometry = column["parameters"]["geometry_for_revit"]
    beam_geometry = beam["parameters"]["geometry_for_revit"]

    assert diagnostics == []
    assert relationship_diagnostics == []
    assert column_geometry["footprint_bounds"]["min"][0] == pytest.approx(-21.077)
    assert column_geometry["footprint_bounds"]["max"][1] == pytest.approx(36.8452)
    assert column_geometry["rounded_section_m"] == pytest.approx([0.6, 0.4])
    assert column["parameters"]["family_match"][
        "generated_type_name"
    ] == "ScanToBIM_Column_600x400mm"
    assert beam_geometry["centerline"][0] == pytest.approx(
        [-15.608, 33.551, 3.1519165]
    )
    assert beam_geometry["centerline"][1] == pytest.approx(
        [-15.608, 36.8452, 3.1519165]
    )
    assert beam_geometry["length_m"] == pytest.approx(3.2942)
    assert beam["parameters"]["relationship_adjustment"]["rule"] == (
        "beam_centerline_to_two_outer_faces"
    )


def test_beam_supported_facade_keeps_beam_position_and_moves_wall_outward():
    footprint = {
        "min_x": -20.877,
        "min_y": 33.751,
        "max_x": -15.827,
        "max_y": 36.6452,
    }
    walls, _ = topology._build_walls(
        [
            fixtures._candidate(
                "wall_s",
                "Wall",
                [-20.877, 33.651, 0.10175],
                [-15.827, 33.851, 3.1519165],
            ),
            fixtures._candidate(
                "wall_e",
                "Wall",
                [-15.927, 33.751, 0.10175],
                [-15.727, 36.6452, 3.1519165],
            ),
            fixtures._candidate(
                "wall_n",
                "Wall",
                [-20.877, 36.5452, 0.10175],
                [-15.827, 36.7452, 3.1519165],
            ),
            fixtures._candidate(
                "wall_w",
                "Wall",
                [-20.977, 33.751, 0.10175],
                [-20.777, 36.6452, 3.1519165],
            ),
            fixtures._candidate(
                "beam_real",
                "Beam",
                [-15.825, 34.223667, 2.271],
                [-15.391, 36.633667, 2.286],
            ),
        ],
        footprint=footprint,
        base=0.10175,
        top=3.1519165,
        level="Level 1",
        level_elevation=0.0,
        tolerances=topology.DEFAULT_TOLERANCES,
    )
    structural, diagnostics = topology._build_structural_actions(
        [
            fixtures._candidate(
                "beam_real",
                "Beam",
                [-15.825, 34.223667, 2.271],
                [-15.391, 36.633667, 2.286],
            ),
        ],
        ceiling_elevation=3.1519165,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
    )

    relationship_diagnostics = topology._apply_relationship_cleanup(
        walls,
        structural,
        topology.DEFAULT_TOLERANCES,
    )

    east_wall = next(item for item in walls if item["parameters"]["host_key"] == "wall:east")
    beam = next(item for item in structural if item["action"] == "create_beam")
    east_line = east_wall["parameters"]["geometry_for_revit"]["centerline"]
    beam_line = beam["parameters"]["geometry_for_revit"]["centerline"]

    assert diagnostics == []
    assert relationship_diagnostics == []
    assert east_line[0][0] == pytest.approx(-15.591)
    assert east_line[1][0] == pytest.approx(-15.591)
    assert beam_line[0] == pytest.approx([-15.608, 33.551, 3.1519165])
    assert beam_line[1] == pytest.approx([-15.608, 36.8452, 3.1519165])


def test_structural_columns_start_at_slab_level_below_finish_floor():
    structural, diagnostics = topology._build_structural_actions(
        [
            fixtures._candidate(
                "column_real",
                "Column",
                [1.0, 1.0, 0.2],
                [1.3, 1.3, 3.0],
            ),
        ],
        base_elevation=0.2,
        ceiling_elevation=3.0,
        level="Level 1",
        tolerances=topology.DEFAULT_TOLERANCES,
        project_context={
            "category_rules": {
                "Floor": {"default_thickness_m": 0.1},
            },
        },
    )

    column = next(item for item in structural if item["action"] == "create_column")
    geometry = column["parameters"]["geometry_for_revit"]

    assert diagnostics == []
    assert geometry["base_elevation_m"] == pytest.approx(0.1)
    assert geometry["top_elevation_m"] == pytest.approx(3.0)
    assert geometry["height_m"] == pytest.approx(2.9)
    assert geometry["center"][2] == pytest.approx(1.55)
    assert geometry["footprint_bounds"]["min"][2] == pytest.approx(0.1)


def test_normalizes_metadata_matrix_and_rejects_non_invertible_transform():
    plan = create_action_plan()
    plan["coordinate_status"] = fixtures.create_schema_11_coordinate_status(
        translation=(12, -3, 0)
    )
    result = topology.build_normalized_plan(
        plan,
        create_review_handoff(),
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )
    assert result["coordinate_status"]["status"] == "configured"
    assert result["coordinate_status"]["local_to_project"][3] == 12
    assert len(result["coordinate_status"]["matrix_identity"]) == 64

    plan["coordinate_status"]["local_to_project"] = [0.0] * 16
    with pytest.raises(
        topology.TopologyValidationError,
        match="affine|invertible",
    ):
        topology.build_normalized_plan(
            plan,
            create_review_handoff(),
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )


def test_project_context_transform_repairs_missing_upstream_coordinate_status():
    plan = create_action_plan()
    plan["coordinate_status"] = {
        "status": "missing",
        "source": "project_transform_pending",
        "local_to_project": [
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1,
        ],
        "allow_local_placement_for_demo": False,
    }
    project_context = {
        "coordinates": {
            "source": "configured",
            "local_to_project": [
                [1, 0, 0, 12],
                [0, 1, 0, -3],
                [0, 0, 1, 0],
                [0, 0, 0, 1],
            ],
            "allow_local_placement_for_demo": False,
        }
    }

    result = topology.build_normalized_plan(
        plan,
        create_review_handoff(),
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
        project_context=project_context,
    )

    assert result["coordinate_status"]["status"] == "configured"
    assert result["coordinate_status"]["local_to_project"][3] == 12
    assert result["coordinate_status"]["local_to_project"][7] == -3


def test_normalized_plan_completes_within_ten_seconds():
    started = time.perf_counter()
    topology.build_normalized_plan(
        create_action_plan(),
        create_review_handoff(),
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    assert time.perf_counter() - started < 10.0


def test_window_uses_inferred_occluded_host_wall():
    review = create_review_handoff()
    review["candidates"] = [
        item
        for item in review["candidates"]
        if item["id"] not in {"wall_e", "door_1"}
    ]
    review["candidates"].append(
        fixtures._candidate("wall_w", "Wall", [0, 0, 0.1], [0.2, 4, 2.9])
    )
    review["candidates"].append(
        fixtures._candidate(
            "window_1",
            "Window",
            [4.85, 1.0, 1.0],
            [5.0, 3.0, 2.4],
            rule_status="review_opening_candidate",
            evidence={"opening_kind": "window"},
        )
    )
    plan = create_action_plan()
    plan["actions"] = [
        item
        for item in plan["actions"]
        if not set(item["source_ids"]) & {"wall_e", "door_1"}
    ]
    plan["actions"].extend(
        [
            fixtures._action("wall_w_action", "create_wall", "wall_w"),
            fixtures._action("window_review", "review", "window_1"),
        ]
    )

    result = topology.build_normalized_plan(
        plan,
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
    )

    east = next(
        item
        for item in result["actions"]
        if item.get("parameters", {}).get("host_key") == "wall:east"
        and item["action"] == "create_wall"
    )
    window = next(
        item
        for item in result["actions"]
        if item["action"] == "create_wall_opening"
        and item["parameters"]["opening"]["kind"] == "window"
    )
    assert east["parameters"]["provenance"] == "inferred"
    assert window["parameters"]["host_key"] == "wall:east"
    assert window["parameters"]["opening"]["base_or_sill_m"] == pytest.approx(0.8)


def test_cli_overrides_project_context_tolerances():
    review = create_review_handoff()
    review["project_context"]["topology_tolerances"] = {"closure_m": 0.08}
    result = topology.build_normalized_plan(
        create_action_plan(),
        review,
        action_plan_path="plan.json",
        review_handoff_path="review.json",
        action_plan_identity="a",
        review_handoff_identity="b",
        project_context={"topology_tolerances": {"closure_m": 0.07}},
        overrides={"closure_m": 0.06},
    )
    assert result["effective_tolerances"]["closure_m"] == 0.06
    assert result["effective_tolerances"]["vertical_bound_m"] == 0.02


def test_rejects_unknown_action_source():
    plan = create_action_plan()
    plan["actions"][0]["source_ids"] = ["missing"]
    with pytest.raises(topology.TopologyValidationError, match="absent"):
        topology.build_normalized_plan(
            plan,
            create_review_handoff(),
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )


def test_write_is_deterministic_and_records_exact_hashes(tmp_path):
    action_path = tmp_path / "office_1_ai_revit_action_plan.json"
    review_path = tmp_path / "office_1_ai_revit_review.json"
    action_path.write_text(json.dumps(create_action_plan()), encoding="utf-8")
    review_path.write_text(json.dumps(create_review_handoff()), encoding="utf-8")
    first = topology.write_normalized_plan(action_path, review_path)
    first_text = first.read_text(encoding="utf-8")
    second = topology.write_normalized_plan(action_path, review_path)
    assert second.read_text(encoding="utf-8") == first_text
    payload = json.loads(first_text)
    assert len(payload["source_action_plan_identity"]) == 64
    assert len(payload["source_review_handoff_identity"]) == 64


def test_no_output_on_invalid_input(tmp_path):
    action_path = tmp_path / "office_1_ai_revit_action_plan.json"
    review_path = tmp_path / "office_1_ai_revit_review.json"
    output = tmp_path / "output.json"
    action_path.write_text("{}", encoding="utf-8")
    review_path.write_text(json.dumps(create_review_handoff()), encoding="utf-8")
    with pytest.raises(topology.TopologyValidationError):
        topology.write_normalized_plan(
            action_path,
            review_path,
            output_path=output,
        )
    assert not output.exists()


def test_hidden_wall_benchmark_meets_threshold():
    manifest = json.loads(
        (BENCHMARK_ROOT / "hidden_wall_manifest.json").read_text(
            encoding="utf-8"
        )
    )
    successes = 0
    side_sources = {
        "south": "wall_s",
        "east": "wall_e",
        "north": "wall_n",
        "west": "wall_w",
    }
    for case in manifest["cases"]:
        review = create_review_handoff()
        review["candidates"].append(
            {
                "id": "wall_w",
                "source_ids": ["wall_w"],
                "category": "Wall",
                "rule_status": "strong_wall_candidate",
                "confidence": 0.9,
                "revit": {
                    "target_category": "Walls",
                    "target_type": "Basic Wall",
                    "level": "Level 1",
                    "base_offset_m": 0.0,
                },
                "geometry_for_revit": {
                    "kind": "wall_centerline_from_box",
                    "centerline": [[0.1, 0, 0], [0.1, 4, 0]],
                    "height_m": 2.8,
                    "thickness_m": 0.2,
                },
                "evidence": {
                    "source_bounds": {
                        "min": [0, 0, 0.1],
                        "max": [0.2, 4, 2.9],
                    }
                },
            }
        )
        plan = create_action_plan()
        plan["actions"].append(
            {
                "action_id": "wall_w_action",
                "action": "create_wall",
                "source_ids": ["wall_w"],
                "confidence": 0.9,
                "reason": "fixture",
                "parameters": {},
            }
        )
        missing_source = side_sources[case["missing_side"]]
        review["candidates"] = [
            item
            for item in review["candidates"]
            if missing_source not in item["source_ids"]
        ]
        plan["actions"] = [
            item
            for item in plan["actions"]
            if missing_source not in item["source_ids"]
        ]
        result = topology.build_normalized_plan(
            plan,
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )
        inferred = [
            item
            for item in result["actions"]
            if item["action"] == "create_wall"
            and item["parameters"]["provenance"] == "inferred"
        ]
        if (
            len(inferred) == 1
            and inferred[0]["parameters"]["host_key"]
            == f"wall:{case['missing_side']}"
        ):
            successes += 1
    assert successes / len(manifest["cases"]) * 100 >= manifest[
        "threshold_percent"
    ]


def test_open_door_benchmark_meets_threshold():
    manifest = json.loads(
        (BENCHMARK_ROOT / "open_door_manifest.json").read_text(encoding="utf-8")
    )
    successes = 0
    for case in manifest["cases"]:
        review = create_review_handoff()
        door = next(item for item in review["candidates"] if item["id"] == "door_1")
        door["evidence"]["source_bounds"] = {
            "min": case["bounds"][0],
            "max": case["bounds"][1],
        }
        result = topology.build_normalized_plan(
            create_action_plan(),
            review,
            action_plan_path="plan.json",
            review_handoff_path="review.json",
            action_plan_identity="a",
            review_handoff_identity="b",
        )
        opening = next(
            item
            for item in result["actions"]
            if item["action"] == "create_wall_opening"
        )
        if opening["parameters"]["host_key"] == case["expected_host"]:
            successes += 1
    assert successes / len(manifest["cases"]) * 100 >= manifest[
        "threshold_percent"
    ]


def test_adjacent_room_manifest_preserves_shared_boundary():
    manifest = json.loads(
        (BENCHMARK_ROOT / "adjacent_room_manifest.json").read_text(
            encoding="utf-8"
        )
    )
    threshold = manifest["threshold_m"]

    for case in manifest["cases"]:
        projected_a = [
            [value + offset for value, offset in zip(point, case["room_a_translation_m"])]
            for point in case["room_a_shared_edge"]
        ]
        projected_b = [
            [value + offset for value, offset in zip(point, case["room_b_translation_m"])]
            for point in case["room_b_shared_edge"]
        ]
        errors = [
            math.sqrt(sum((left - right) ** 2 for left, right in zip(a, b)))
            for a, b in zip(projected_a, projected_b)
        ]
        assert max(errors) <= threshold


def test_overlap_consolidation_manifest_documents_expected_outcomes():
    manifest = json.loads(
        (BENCHMARK_ROOT / "overlap_consolidation_manifest.json").read_text(
            encoding="utf-8"
        )
    )
    cases = {case["id"]: case for case in manifest["cases"]}

    assert cases["overlapping_columns_merge"]["should_merge"] is True
    assert cases["overlapping_columns_merge"]["expected_canonical_count"] == 1
    assert cases["touching_beams_remain_separate"]["should_merge"] is False
    assert cases["touching_beams_remain_separate"]["expected_canonical_count"] == 2
    assert cases["different_hosts_remain_separate"]["should_merge"] is False
    assert cases["different_hosts_remain_separate"]["expected_canonical_count"] == 2

