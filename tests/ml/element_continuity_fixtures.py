from __future__ import annotations

from copy import deepcopy
from typing import Any


IDENTITY_MATRIX = [
    1.0, 0.0, 0.0, 0.0,
    0.0, 1.0, 0.0, 0.0,
    0.0, 0.0, 1.0, 0.0,
    0.0, 0.0, 0.0, 1.0,
]


def coordinate_status(*, identity: str = "shared-frame") -> dict[str, Any]:
    return {
        "status": "identity",
        "source_kind": "matrix",
        "source_metadata": "fixture.metadata.json",
        "local_to_project": list(IDENTITY_MATRIX),
        "matrix_identity": identity,
        "allow_local_placement_for_demo": False,
    }


def normalized_plan(
    room_id: str,
    actions: list[dict[str, Any]],
    *,
    matrix_identity: str = "shared-frame",
    coordinate_override: dict[str, Any] | None = None,
) -> dict[str, Any]:
    return {
        "schema_version": "1.1",
        "artifact_type": "normalized_room_shell_plan",
        "room_id": room_id,
        "needs_user_confirmation": True,
        "coordinate_status": coordinate_override or coordinate_status(identity=matrix_identity),
        "effective_tolerances": {},
        "actions": deepcopy(actions),
        "review_items": [],
        "diagnostics": [],
        "consolidations": [],
        "warnings": [],
    }


def column_action(
    action_id: str,
    source_id: str,
    *,
    min_xy: tuple[float, float],
    max_xy: tuple[float, float],
    base: float = 0.0,
    top: float = 3.0,
    section: tuple[float, float] = (0.30, 0.30),
    confidence: float = 0.9,
    level: str = "Level 1",
    target_type: str = "Rectangular Column",
) -> dict[str, Any]:
    min_x, min_y = min_xy
    max_x, max_y = max_xy
    center = [(min_x + max_x) / 2.0, (min_y + max_y) / 2.0, base]
    return {
        "action_id": action_id,
        "action": "create_column",
        "source_ids": [source_id],
        "confidence": confidence,
        "reason": "fixture column",
        "parameters": {
            "category": "StructuralColumn",
            "revit": {"level": level, "target_type": target_type},
            "geometry_for_revit": {
                "kind": "column",
                "center": center,
                "base_elevation_m": base,
                "top_elevation_m": top,
                "footprint_bounds": {
                    "min": [min_x, min_y, base],
                    "max": [max_x, max_y, top],
                },
                "rounded_section_m": list(section),
            },
            "projection": {"mode": "project_column_to_level"},
            "family_match": {
                "rounded_target_dimensions_m": list(section),
                "generated_type_name": (
                    f"ScanToBIM_Column_{round(section[0] * 1000):.0f}x"
                    f"{round(section[1] * 1000):.0f}mm"
                ),
            },
        },
    }


def wall_action(
    action_id: str,
    source_id: str,
    start: tuple[float, float],
    end: tuple[float, float],
    *,
    offset_z: float = 0.0,
    thickness: float = 0.20,
    confidence: float = 0.9,
    location_line: str = "centerline",
    interior_face_normal: tuple[float, float, float] | None = None,
) -> dict[str, Any]:
    geometry_for_revit: dict[str, Any] = {
        "kind": "wall_centerline_from_box",
        "centerline": [
            [start[0], start[1], offset_z],
            [end[0], end[1], offset_z],
        ],
        "height_m": 3.0,
        "thickness_m": thickness,
        "location_line": location_line,
    }
    if interior_face_normal is not None:
        geometry_for_revit["interior_face_normal"] = list(interior_face_normal)

    return {
        "action_id": action_id,
        "action": "create_wall",
        "source_ids": [source_id],
        "confidence": confidence,
        "reason": "fixture wall",
        "parameters": {
            "category": "Wall",
            "host_key": action_id,
            "revit": {"level": "Level 1", "target_type": "Basic Wall"},
            "geometry_for_revit": geometry_for_revit,
            "projection": {"mode": "use_normalized_wall_centerline"},
        },
    }


def beam_action(
    action_id: str,
    source_id: str,
    start: tuple[float, float],
    end: tuple[float, float],
    *,
    z: float = 2.8,
    section: tuple[float, float] = (0.20, 0.35),
    confidence: float = 0.9,
    level: str = "Level 1",
    target_type: str = "Rectangular Beam",
) -> dict[str, Any]:
    return {
        "action_id": action_id,
        "action": "create_beam",
        "source_ids": [source_id],
        "confidence": confidence,
        "reason": "fixture beam",
        "parameters": {
            "category": "StructuralFraming",
            "revit": {"level": level, "target_type": target_type},
            "geometry_for_revit": {
                "kind": "beam",
                "centerline": [
                    [start[0], start[1], z],
                    [end[0], end[1], z],
                ],
                "rounded_section_m": list(section),
            },
            "projection": {"mode": "project_beam_centerline"},
            "family_match": {
                "rounded_target_dimensions_m": list(section),
                "generated_type_name": (
                    f"ScanToBIM_Beam_{round(section[0] * 1000):.0f}x"
                    f"{round(section[1] * 1000):.0f}mm"
                ),
            },
        },
    }


def slab_action(
    action_id: str,
    source_id: str,
    *,
    action: str,
    min_xy: tuple[float, float],
    max_xy: tuple[float, float],
    elevation: float,
    confidence: float = 0.9,
    level: str = "Level 1",
) -> dict[str, Any]:
    target_type = "Generic Floor" if action == "create_floor" else "Generic Ceiling"
    return {
        "action_id": action_id,
        "action": action,
        "source_ids": [source_id],
        "confidence": confidence,
        "reason": "fixture slab",
        "parameters": {
            "category": "Floor" if action == "create_floor" else "Ceiling",
            "revit": {"level": level, "target_type": target_type},
            "geometry_for_revit": {
                "kind": "normalized_horizontal_profile",
                "elevation_m": elevation,
                "profile_bounds": {
                    "min": [min_xy[0], min_xy[1], elevation],
                    "max": [max_xy[0], max_xy[1], elevation],
                },
            },
            "projection": {"mode": "project_profile_to_horizontal_plane"},
        },
    }


def opening_action(
    action_id: str,
    source_id: str,
    *,
    host_key: str,
) -> dict[str, Any]:
    return {
        "action_id": action_id,
        "action": "create_wall_opening",
        "source_ids": [source_id],
        "confidence": 0.8,
        "reason": "fixture opening",
        "parameters": {
            "host_key": host_key,
            "opening": {
                "kind": "door",
                "width_m": 0.9,
                "height_m": 2.1,
                "corner_points": [[1.0, 0.0, 0.0], [1.9, 0.0, 2.1]],
            },
        },
    }
