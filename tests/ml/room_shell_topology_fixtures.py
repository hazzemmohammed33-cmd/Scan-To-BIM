from __future__ import annotations

from pathlib import Path
from typing import Any


def create_review_handoff() -> dict[str, Any]:
    return {
        "schema_version": "1.0",
        "artifact_type": "ai_revit_review_handoff",
        "project_context": {
            "default_level": "Level 1",
            "topology_tolerances": {},
        },
        "candidates": [
            _candidate("floor", "Floor", [0, 0, 0], [5, 4, 0.2]),
            _candidate("ceiling", "Ceiling", [0, 0, 3], [5, 4, 3.2]),
            _candidate("wall_s", "Wall", [0, 0, 0.2], [5, 0.2, 2.8]),
            _candidate("wall_e", "Wall", [4.8, 0, 0.1], [5, 4, 2.7]),
            _candidate("wall_n", "Wall", [0, 3.8, 0.3], [4.2, 4, 2.9]),
            _candidate(
                "door_1",
                "Door",
                [4.0, 0.7, 0],
                [4.9, 1.6, 2.1],
                rule_status="review_opening_candidate",
                evidence={"review_subtype": "opening_review", "opening_kind": "door"},
            ),
        ],
    }


def create_action_plan() -> dict[str, Any]:
    return {
        "schema_version": "1.0",
        "artifact_type": "ai_revit_action_plan",
        "message_to_user": "Review room shell.",
        "needs_user_confirmation": True,
        "coordinate_status": {
            "source": "project_transform_pending",
            "allow_local_placement_for_demo": True,
        },
        "actions": [
            _action("floor_action", "create_floor", "floor"),
            _action("ceiling_action", "create_ceiling", "ceiling"),
            _action("wall_s_action", "create_wall", "wall_s"),
            _action("wall_e_action", "create_wall", "wall_e"),
            _action("wall_n_action", "create_wall", "wall_n"),
            _action("door_review", "review", "door_1"),
        ],
    }


def create_schema_11_coordinate_status(
    *,
    translation: tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> dict[str, Any]:
    x, y, z = translation
    matrix = [
        1.0, 0.0, 0.0, x,
        0.0, 1.0, 0.0, y,
        0.0, 0.0, 1.0, z,
        0.0, 0.0, 0.0, 1.0,
    ]
    return {
        "status": "identity" if translation == (0.0, 0.0, 0.0) else "configured",
        "source_kind": "matrix",
        "source_metadata": "fixture.scan.metadata.json",
        "local_to_project": matrix,
        "matrix_identity": "fixture-matrix",
        "allow_local_placement_for_demo": False,
    }


def create_structural_review_handoff() -> dict[str, Any]:
    review = create_review_handoff()
    review["candidates"].extend(
        [
            _candidate("column_a", "Column", [1.0, 1.0, 0.0], [1.28, 1.30, 3.0]),
            _candidate("column_b", "Column", [1.04, 1.03, 0.2], [1.30, 1.32, 2.9]),
            _candidate("column_c", "Column", [1.02, 1.01, 0.1], [1.31, 1.29, 3.1]),
            _candidate("beam_a", "Beam", [0.5, 2.0, 2.75], [2.8, 2.20, 3.10]),
            _candidate("beam_b", "Beam", [2.6, 2.0, 2.75], [4.8, 2.20, 3.10]),
        ]
    )
    return review


def create_structural_action_plan() -> dict[str, Any]:
    plan = create_action_plan()
    plan["schema_version"] = "1.1"
    plan["coordinate_status"] = create_schema_11_coordinate_status()
    for candidate_id in ("column_a", "column_b", "column_c", "beam_a", "beam_b"):
        plan["actions"].append(
            _action(f"{candidate_id}_review", "review", candidate_id)
        )
    return plan


def create_consolidation_actions() -> list[dict[str, Any]]:
    return [
        {
            "action_id": "column_left_a",
            "action": "create_column",
            "source_ids": ["column_a"],
            "confidence": 0.8,
            "parameters": {
                "category": "StructuralColumn",
                "revit": {"level": "Level 1", "target_type": "Rectangular Column"},
                "geometry_for_revit": {
                    "kind": "column",
                    "center": [1.12, 1.14, 0.0],
                    "base_elevation_m": 0.0,
                    "top_elevation_m": 3.0,
                    "footprint_bounds": {
                        "min": [1.0, 1.0, 0.0],
                        "max": [1.28, 1.30, 3.0],
                    },
                    "rounded_section_m": [0.30, 0.30],
                },
            },
        },
        {
            "action_id": "column_left_b",
            "action": "create_column",
            "source_ids": ["column_b"],
            "confidence": 0.9,
            "parameters": {
                "category": "StructuralColumn",
                "revit": {"level": "Level 1", "target_type": "Rectangular Column"},
                "geometry_for_revit": {
                    "kind": "column",
                    "center": [1.17, 1.17, 0.2],
                    "base_elevation_m": 0.2,
                    "top_elevation_m": 2.9,
                    "footprint_bounds": {
                        "min": [1.04, 1.03, 0.2],
                        "max": [1.30, 1.32, 2.9],
                    },
                    "rounded_section_m": [0.30, 0.30],
                },
            },
        },
    ]


def discover_office1_pair(root: Path) -> tuple[Path, Path] | None:
    plans = sorted(root.rglob("office_1_ai_revit_action_plan.json"))
    for plan in plans:
        review = plan.with_name("office_1_ai_revit_review.json")
        if review.exists():
            return plan, review
    return None


def _candidate(
    candidate_id: str,
    category: str,
    minimum: list[float],
    maximum: list[float],
    *,
    rule_status: str | None = None,
    evidence: dict[str, Any] | None = None,
) -> dict[str, Any]:
    centerline = (
        [[minimum[0], (minimum[1] + maximum[1]) / 2, minimum[2]],
         [maximum[0], (minimum[1] + maximum[1]) / 2, minimum[2]]]
        if maximum[0] - minimum[0] >= maximum[1] - minimum[1]
        else [[(minimum[0] + maximum[0]) / 2, minimum[1], minimum[2]],
              [(minimum[0] + maximum[0]) / 2, maximum[1], minimum[2]]]
    )
    geometry: dict[str, Any]
    if category == "Wall":
        geometry = {
            "kind": "wall_centerline_from_box",
            "centerline": centerline,
            "height_m": maximum[2] - minimum[2],
            "thickness_m": min(maximum[0] - minimum[0], maximum[1] - minimum[1]),
        }
    else:
        geometry = {
            "kind": "review_axis_aligned_box" if category not in {"Floor", "Ceiling"} else f"{category.lower()}_profile_from_box",
            "profile_bounds": {"min": minimum, "max": maximum},
            "elevation_m": minimum[2],
        }
    return {
        "id": candidate_id,
        "source_ids": [candidate_id],
        "category": category,
        "rule_status": rule_status or f"strong_{category.lower()}_candidate",
        "confidence": 0.9,
        "revit": {
            "target_category": f"{category}s",
            "target_type": {
                "Wall": "Basic Wall",
                "Floor": "Generic Floor",
                "Ceiling": "Generic Ceiling",
            }.get(category, ""),
            "level": "Level 1",
            "base_offset_m": 0.0,
        },
        "geometry_for_revit": geometry,
        "evidence": {
            "source_bounds": {"min": minimum, "max": maximum},
            **(evidence or {}),
        },
    }


def _action(action_id: str, action: str, source_id: str) -> dict[str, Any]:
    return {
        "action_id": action_id,
        "action": action,
        "source_ids": [source_id],
        "confidence": 0.9,
        "reason": "fixture",
        "parameters": {},
    }
