"""Validate and project an AI Revit action plan without opening Revit."""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from typing import Any


SCHEMA_VERSION = "1.0"
ARTIFACT_TYPE = "revit_execution_preview"
CREATE_ACTIONS = {"create_wall", "create_floor", "create_ceiling"}
NORMALIZED_ACTIONS = CREATE_ACTIONS | {
    "create_wall_opening",
    "create_column",
    "create_beam",
    "place_hosted_family",
}
ALLOWED_ACTIONS = CREATE_ACTIONS | {
    "merge_wall_fragments",
    "review",
    "ignore",
}
NON_EXECUTABLE_RULE_MARKERS = (
    "tiny",
    "disabled",
    "low_confidence",
    "below_export_threshold",
    "unsupported",
)


class PreviewValidationError(ValueError):
    """Raised when the action-plan envelope cannot be previewed."""


def build_preview(
    action_plan: dict[str, Any],
    *,
    source_action_plan: str,
) -> dict[str, Any]:
    _validate_envelope(action_plan)
    if action_plan.get("artifact_type") == "continuity_resolved_plan":
        return _build_continuity_preview(
            action_plan,
            source_action_plan=source_action_plan,
        )
    if action_plan.get("artifact_type") == "normalized_room_shell_plan":
        return _build_normalized_preview(
            action_plan,
            source_action_plan=source_action_plan,
        )
    coordinate_status = action_plan.get("coordinate_status", {})
    projected: list[dict[str, Any]] = []
    reviews: list[dict[str, Any]] = []
    ignored: list[dict[str, Any]] = []
    rejections: list[dict[str, Any]] = []
    warnings: list[dict[str, Any]] = []
    claimed_sources: set[str] = set()

    for index, raw_action in enumerate(action_plan.get("actions", []), start=1):
        action_id = (
            raw_action.get("action_id", f"action_{index:04d}")
            if isinstance(raw_action, dict)
            else f"action_{index:04d}"
        )
        if not isinstance(raw_action, dict):
            rejections.append(_rejection(action_id, "action_must_be_an_object"))
            continue

        action_name = raw_action.get("action")
        source_ids = raw_action.get("source_ids")
        if action_name not in ALLOWED_ACTIONS:
            rejections.append(_rejection(action_id, "unknown_action", action_name))
            continue
        if (
            not isinstance(source_ids, list)
            or not source_ids
            or any(not isinstance(item, str) or not item.strip() for item in source_ids)
        ):
            rejections.append(_rejection(action_id, "invalid_source_ids"))
            continue

        duplicates = sorted(set(source_ids) & claimed_sources)
        if duplicates:
            rejections.append(
                _rejection(action_id, "duplicate_source_id", duplicates)
            )
            continue
        claimed_sources.update(source_ids)

        if action_name == "review":
            reviews.append(_preserved_action(raw_action))
            continue
        if action_name == "ignore":
            ignored.append(_preserved_action(raw_action))
            continue
        if action_name == "merge_wall_fragments":
            reviews.append(_preserved_action(raw_action))
            warnings.append(
                {
                    "action_id": action_id,
                    "code": "merge_warning_only_v1",
                    "detail": "Wall-fragment merge is not executable in v1.",
                }
            )
            continue

        rejection = _validate_create_action(raw_action, coordinate_status)
        if rejection is not None:
            rejections.append(_rejection(action_id, rejection))
            continue

        try:
            projected_geometry = _project_create_action(raw_action)
        except PreviewValidationError as exc:
            rejections.append(_rejection(action_id, str(exc)))
            continue

        projected.append(
            {
                "action_id": action_id,
                "action": action_name,
                "source_ids": source_ids,
                "confidence": raw_action.get("confidence"),
                "reason": raw_action.get("reason"),
                "revit": raw_action["parameters"]["revit"],
                "original_geometry": raw_action["parameters"]["geometry_for_revit"],
                "projected_geometry": projected_geometry,
                "candidate_id": raw_action["parameters"].get("candidate_id"),
            }
        )

    counts = {
        "would_create_wall": sum(
            item["action"] == "create_wall" for item in projected
        ),
        "would_create_floor": sum(
            item["action"] == "create_floor" for item in projected
        ),
        "would_create_ceiling": sum(
            item["action"] == "create_ceiling" for item in projected
        ),
        "review": len(reviews),
        "ignore": len(ignored),
        "rejected": len(rejections),
    }
    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": ARTIFACT_TYPE,
        "source_action_plan": source_action_plan,
        "needs_user_confirmation": True,
        "counts": counts,
        "projected_actions": projected,
        "review_actions": reviews,
        "ignored_actions": ignored,
        "rejections": rejections,
        "warnings": warnings,
    }


def _build_normalized_preview(
    action_plan: dict[str, Any],
    *,
    source_action_plan: str,
) -> dict[str, Any]:
    actions = action_plan["actions"]
    required_walls = [
        action
        for action in actions
        if action.get("action") == "create_wall"
        and action.get("parameters", {}).get("required_for_closure") is True
    ]
    room_blocked = any(not _approval_is_approved(action) for action in required_walls)
    projected: list[dict[str, Any]] = []
    reviews: list[dict[str, Any]] = []
    rejected: list[dict[str, Any]] = []
    deferred: list[dict[str, Any]] = []
    coordinate_status = action_plan.get("coordinate_status", {})
    coordinate_rejection: str | None = None
    try:
        matrix = _coordinate_matrix(coordinate_status)
    except PreviewValidationError as exc:
        if str(exc) != "local_placement_forbidden":
            raise
        coordinate_rejection = str(exc)
        matrix = _identity_matrix()
    ready_family_openings = {
        action.get("parameters", {}).get("opening_action_id")
        for action in actions
        if action.get("action") == "place_hosted_family"
        and action.get("parameters", {}).get("execution_state") == "ready"
    }

    for index, action in enumerate(actions, start=1):
        action_id = action.get("action_id", f"action_{index:04d}")
        action_name = action.get("action")
        if action_name not in NORMALIZED_ACTIONS:
            rejected.append(_rejection(action_id, "unknown_action", action_name))
            continue
        approval = action.get("parameters", {}).get("approval", {})
        if approval.get("required") is True and approval.get("state") != "approved":
            reviews.append(_preserved_action(action))
            continue
        if coordinate_rejection is not None:
            if (
                action_name == "place_hosted_family"
                and action.get("parameters", {}).get("execution_state") != "ready"
            ):
                deferred.append(_preserved_action(action))
                continue
            if action_name == "create_wall_opening" and action_id in ready_family_openings:
                continue
            rejected.append(_rejection(action_id, coordinate_rejection))
            continue
        if room_blocked:
            continue
        if action_name == "place_hosted_family":
            if action.get("parameters", {}).get("execution_state") != "ready":
                deferred.append(_preserved_action(action))
                continue
            if coordinate_rejection is not None:
                rejected.append(_rejection(action_id, coordinate_rejection))
                continue
            projected.append(_normalized_projected_action(action))
            continue
        if action_name == "create_wall_opening":
            if action_id in ready_family_openings:
                continue
            fallback = action.get("parameters", {}).get("fallback", {})
            if not (
                fallback.get("allow_raw_opening") is True
                and (
                    fallback.get("raw_opening_approved") is True
                    or fallback.get("authorized_by_candidate_approval") is True
                )
            ):
                deferred.append(_preserved_action(action))
                continue
        if coordinate_rejection is not None:
            rejected.append(_rejection(action_id, coordinate_rejection))
            continue
        try:
            if action_name in CREATE_ACTIONS:
                geometry = _project_normalized_create_action(action, matrix)
            elif action_name == "create_column":
                geometry = _project_column(action, matrix)
            elif action_name == "create_beam":
                geometry = _project_beam(action, matrix)
            else:
                geometry = _project_opening(action, matrix)
        except (KeyError, PreviewValidationError) as exc:
            rejected.append(_rejection(action_id, str(exc)))
            continue
        projected.append(_normalized_projected_action(action, geometry))

    counts = {
        "would_create_wall": sum(
            item["action"] == "create_wall" for item in projected
        ),
        "would_create_floor": sum(
            item["action"] == "create_floor" for item in projected
        ),
        "would_create_ceiling": sum(
            item["action"] == "create_ceiling" for item in projected
        ),
        "would_create_opening": sum(
            item["action"] == "create_wall_opening" for item in projected
        ),
        "would_place_hosted_family": sum(
            item["action"] == "place_hosted_family" for item in projected
        ),
        "would_create_column": sum(
            item["action"] == "create_column" for item in projected
        ),
        "would_create_beam": sum(
            item["action"] == "create_beam" for item in projected
        ),
        "pending_or_rejected_approval": len(reviews),
        "deferred_family": sum(
            item["action"] == "place_hosted_family" for item in deferred
        ),
        "deferred_opening": sum(
            item["action"] == "create_wall_opening" for item in deferred
        ),
        "rejected": len(rejected),
    }
    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": ARTIFACT_TYPE,
        "source_action_plan": source_action_plan,
        "source_artifact_type": "normalized_room_shell_plan",
        "room_id": action_plan.get("room_id"),
        "shell_status": (
            "review_required_incomplete_shell"
            if room_blocked
            else "closed_host_ready"
        ),
        "room_blocked": room_blocked,
        "needs_user_confirmation": True,
        "counts": counts,
        "projected_actions": projected,
        "review_actions": reviews,
        "ignored_actions": [],
        "deferred_actions": deferred,
        "rejections": rejected,
        "warnings": action_plan.get("warnings", []),
        "coordinate_status": coordinate_status,
        "consolidations": action_plan.get("consolidations", []),
        "diagnostics": action_plan.get("diagnostics", []),
    }


def _build_continuity_preview(
    action_plan: dict[str, Any],
    *,
    source_action_plan: str,
) -> dict[str, Any]:
    normalized_like = {
        "schema_version": action_plan.get("schema_version"),
        "artifact_type": "normalized_room_shell_plan",
        "room_id": "continuity",
        "needs_user_confirmation": action_plan.get("needs_user_confirmation"),
        "coordinate_status": action_plan.get("coordinate_status", {}),
        "warnings": action_plan.get("warnings", []),
        "diagnostics": action_plan.get("diagnostics", []),
        "consolidations": action_plan.get("continuity_groups", []),
        "actions": action_plan.get("canonical_actions", []),
    }
    result = _build_normalized_preview(
        normalized_like,
        source_action_plan=source_action_plan,
    )
    result["source_artifact_type"] = "continuity_resolved_plan"
    result["continuity_summary"] = action_plan.get("summary", {})
    result["superseded_actions"] = action_plan.get("superseded_actions", [])
    result["non_merge_reasons"] = action_plan.get("non_merge_reasons", [])
    result["hosted_dependency_remaps"] = action_plan.get("hosted_dependency_remaps", [])
    return result


def _approval_is_approved(action: dict[str, Any]) -> bool:
    approval = action.get("parameters", {}).get("approval", {})
    return approval.get("required") is not True or approval.get("state") == "approved"


def _normalized_projected_action(
    action: dict[str, Any],
    geometry: dict[str, Any] | None = None,
) -> dict[str, Any]:
    parameters = action.get("parameters", {})
    return {
        "action_id": action.get("action_id"),
        "action": action.get("action"),
        "source_ids": action.get("source_ids"),
        "confidence": action.get("confidence"),
        "reason": action.get("reason"),
        "host_key": parameters.get("host_key"),
        "provenance": parameters.get("provenance"),
        "approval": parameters.get("approval"),
        "projected_geometry": geometry,
    }


def _project_normalized_create_action(
    action: dict[str, Any],
    matrix: list[float],
) -> dict[str, Any]:
    parameters = action.get("parameters")
    if not isinstance(parameters, dict):
        raise PreviewValidationError("missing_create_parameters")
    geometry = parameters.get("geometry_for_revit")
    if not isinstance(geometry, dict):
        raise PreviewValidationError("missing_geometry")
    if action["action"] == "create_wall":
        return _transform_projected_geometry(
            project_wall_centerline(geometry),
            matrix,
        )
    return _transform_projected_geometry(
        project_horizontal_profile(geometry),
        matrix,
    )


def _project_column(
    action: dict[str, Any],
    matrix: list[float],
) -> dict[str, Any]:
    geometry = action.get("parameters", {}).get("geometry_for_revit", {})
    center = geometry.get("center")
    if not _valid_point(center):
        raise PreviewValidationError("invalid_column_center")
    base = geometry.get("base_elevation_m")
    top = geometry.get("top_elevation_m")
    section = geometry.get("rounded_section_m")
    if (
        not _finite(base)
        or not _finite(top)
        or float(top) <= float(base)
        or not isinstance(section, list)
        or len(section) != 2
        or any(not _positive_finite(item) for item in section)
    ):
        raise PreviewValidationError("invalid_column_geometry")
    return {
        "kind": "projected_column",
        "center": _transform_point(center, matrix),
        "base_elevation_m": float(base),
        "top_elevation_m": float(top),
        "rounded_section_m": [float(item) for item in section],
    }


def _project_beam(
    action: dict[str, Any],
    matrix: list[float],
) -> dict[str, Any]:
    geometry = action.get("parameters", {}).get("geometry_for_revit", {})
    centerline = geometry.get("centerline")
    section = geometry.get("rounded_section_m")
    if (
        not isinstance(centerline, list)
        or len(centerline) != 2
        or any(not _valid_point(point) for point in centerline)
        or not isinstance(section, list)
        or len(section) != 2
        or any(not _positive_finite(item) for item in section)
    ):
        raise PreviewValidationError("invalid_beam_geometry")
    return {
        "kind": "projected_beam",
        "centerline": [
            _transform_point(point, matrix)
            for point in centerline
        ],
        "rounded_section_m": [float(item) for item in section],
    }


def _project_opening(
    action: dict[str, Any],
    matrix: list[float],
) -> dict[str, Any]:
    opening = json.loads(
        json.dumps(action.get("parameters", {}).get("opening", {}))
    )
    points = opening.get("corner_points")
    if (
        not isinstance(points, list)
        or len(points) != 2
        or any(not _valid_point(point) for point in points)
    ):
        raise PreviewValidationError("invalid_opening_geometry")
    opening["corner_points"] = [
        _transform_point(point, matrix)
        for point in points
    ]
    return opening


def _coordinate_matrix(status: Any) -> list[float]:
    if not isinstance(status, dict):
        raise PreviewValidationError("missing_coordinate_status")
    raw = status.get("local_to_project")
    if raw is None and status.get("source") == "project_transform_pending":
        if status.get("allow_local_placement_for_demo") is not True:
            raise PreviewValidationError("local_placement_forbidden")
        return _identity_matrix()
    if raw == "identity" or raw is None:
        return _identity_matrix()
    if (
        not isinstance(raw, list)
        or len(raw) != 16
        or any(not _finite(value) for value in raw)
    ):
        raise PreviewValidationError("invalid_local_to_project")
    matrix = [float(value) for value in raw]
    determinant = (
        matrix[0] * (matrix[5] * matrix[10] - matrix[6] * matrix[9])
        - matrix[1] * (matrix[4] * matrix[10] - matrix[6] * matrix[8])
        + matrix[2] * (matrix[4] * matrix[9] - matrix[5] * matrix[8])
    )
    if abs(determinant) <= 1e-9:
        raise PreviewValidationError("non_invertible_local_to_project")
    if status.get("status") == "missing" and (
        status.get("allow_local_placement_for_demo") is not True
    ):
        raise PreviewValidationError("local_placement_forbidden")
    return matrix


def _identity_matrix() -> list[float]:
    return [
        1.0, 0.0, 0.0, 0.0,
        0.0, 1.0, 0.0, 0.0,
        0.0, 0.0, 1.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
    ]


def _transform_point(point: list[Any], matrix: list[float]) -> list[float]:
    x, y, z = (float(value) for value in point)
    return [
        matrix[0] * x + matrix[1] * y + matrix[2] * z + matrix[3],
        matrix[4] * x + matrix[5] * y + matrix[6] * z + matrix[7],
        matrix[8] * x + matrix[9] * y + matrix[10] * z + matrix[11],
    ]


def _transform_projected_geometry(
    geometry: dict[str, Any],
    matrix: list[float],
) -> dict[str, Any]:
    transformed = json.loads(json.dumps(geometry))
    if "centerline" in transformed:
        transformed["centerline"] = [
            _transform_point(point, matrix)
            for point in transformed["centerline"]
        ]
    if "profile" in transformed:
        transformed["profile"] = [
            _transform_point(point, matrix)
            for point in transformed["profile"]
        ]
    return transformed


def write_preview(
    action_plan_path: Path,
    output_path: Path | None = None,
) -> Path:
    try:
        action_plan = json.loads(action_plan_path.read_text(encoding="utf-8-sig"))
    except FileNotFoundError as exc:
        raise PreviewValidationError(
            f"Action plan not found: {action_plan_path}"
        ) from exc
    except json.JSONDecodeError as exc:
        raise PreviewValidationError(f"Action plan JSON is invalid: {exc}") from exc
    if not isinstance(action_plan, dict):
        raise PreviewValidationError("Action plan JSON must be an object.")

    preview = build_preview(
        action_plan,
        source_action_plan=str(action_plan_path),
    )
    resolved_output = output_path or _default_preview_path(action_plan_path)
    resolved_output.parent.mkdir(parents=True, exist_ok=True)
    resolved_output.write_text(json.dumps(preview, indent=2), encoding="utf-8")
    return resolved_output


def project_wall_centerline(geometry: dict[str, Any]) -> dict[str, Any]:
    centerline = geometry.get("centerline")
    if (
        not isinstance(centerline, list)
        or len(centerline) != 2
        or any(not _valid_point(point) for point in centerline)
    ):
        raise PreviewValidationError("invalid_wall_centerline")
    height = geometry.get("height_m")
    thickness = geometry.get("thickness_m")
    if not _positive_finite(height):
        raise PreviewValidationError("invalid_wall_height")
    if not _positive_finite(thickness):
        raise PreviewValidationError("invalid_wall_thickness")

    base_z = float(centerline[0][2])
    projected = [
        [float(centerline[0][0]), float(centerline[0][1]), base_z],
        [float(centerline[1][0]), float(centerline[1][1]), base_z],
    ]
    if projected[0] == projected[1]:
        raise PreviewValidationError("degenerate_wall_centerline")
    return {
        "kind": "projected_wall_centerline",
        "centerline": projected,
        "height_m": float(height),
        "thickness_m": float(thickness),
    }


def project_horizontal_profile(geometry: dict[str, Any]) -> dict[str, Any]:
    bounds = geometry.get("profile_bounds")
    elevation = geometry.get("elevation_m")
    if not isinstance(bounds, dict):
        raise PreviewValidationError("missing_profile_bounds")
    minimum = bounds.get("min")
    maximum = bounds.get("max")
    if not _valid_point(minimum) or not _valid_point(maximum):
        raise PreviewValidationError("invalid_profile_bounds")
    if not _finite(elevation):
        raise PreviewValidationError("invalid_profile_elevation")
    min_x, min_y = float(minimum[0]), float(minimum[1])
    max_x, max_y = float(maximum[0]), float(maximum[1])
    if max_x <= min_x or max_y <= min_y:
        raise PreviewValidationError("degenerate_profile_bounds")
    z = float(elevation)
    return {
        "kind": "projected_horizontal_profile",
        "elevation_m": z,
        "profile": [
            [min_x, min_y, z],
            [max_x, min_y, z],
            [max_x, max_y, z],
            [min_x, max_y, z],
        ],
    }


def _validate_envelope(action_plan: dict[str, Any]) -> None:
    if action_plan.get("artifact_type") not in {
        "ai_revit_action_plan",
        "normalized_room_shell_plan",
        "continuity_resolved_plan",
    }:
        raise PreviewValidationError(
            "Expected an AI Revit action plan, normalized room-shell plan, or continuity-resolved plan."
        )
    if not action_plan.get("schema_version"):
        raise PreviewValidationError("Action plan is missing schema_version.")
    if action_plan.get("needs_user_confirmation") is not True:
        raise PreviewValidationError("Action plan must require user confirmation.")
    if action_plan.get("artifact_type") == "continuity_resolved_plan":
        if not isinstance(action_plan.get("canonical_actions"), list):
            raise PreviewValidationError(
                "Continuity plan must contain a canonical_actions array."
            )
    elif not isinstance(action_plan.get("actions"), list):
        raise PreviewValidationError("Action plan must contain an actions array.")


def _validate_create_action(
    action: dict[str, Any],
    top_level_coordinate_status: Any,
) -> str | None:
    parameters = action.get("parameters")
    if not isinstance(parameters, dict):
        return "missing_create_parameters"
    rule_status = str(parameters.get("rule_status", "")).lower()
    if any(marker in rule_status for marker in NON_EXECUTABLE_RULE_MARKERS):
        return "rule_status_not_executable"

    inference = parameters.get("inference", {})
    if isinstance(inference, dict):
        if (
            inference.get("has_inferred_geometry") is True
            and inference.get("inferred_geometry_allowed") is not True
        ):
            return "inferred_geometry_disabled"

    revit = parameters.get("revit")
    if not isinstance(revit, dict):
        return "missing_revit_metadata"
    if not revit.get("level") or not revit.get("target_type"):
        return "missing_revit_level_or_type"
    if not isinstance(parameters.get("geometry_for_revit"), dict):
        return "missing_geometry"
    projection = parameters.get("projection")
    if not isinstance(projection, dict) or not projection.get("mode"):
        return "missing_projection_policy"

    coordinate_status = parameters.get("coordinate_status", top_level_coordinate_status)
    if not isinstance(coordinate_status, dict):
        return "missing_coordinate_status"
    transform_pending = coordinate_status.get("source") == "project_transform_pending"
    local_allowed = coordinate_status.get("allow_local_placement_for_demo") is True
    if transform_pending and not local_allowed:
        return "local_placement_forbidden"
    if not _all_finite(parameters.get("geometry_for_revit")):
        return "non_finite_coordinate"
    return None


def _project_create_action(action: dict[str, Any]) -> dict[str, Any]:
    parameters = action["parameters"]
    geometry = parameters["geometry_for_revit"]
    mode = parameters["projection"]["mode"]
    if action["action"] == "create_wall":
        if mode != "project_centerline_to_wall_base_plane":
            raise PreviewValidationError("invalid_wall_projection_mode")
        return project_wall_centerline(geometry)
    if action["action"] in {"create_floor", "create_ceiling"}:
        if mode != "project_profile_to_horizontal_plane":
            raise PreviewValidationError("invalid_horizontal_projection_mode")
        return project_horizontal_profile(geometry)
    raise PreviewValidationError("unknown_create_action")


def _preserved_action(action: dict[str, Any]) -> dict[str, Any]:
    return {
        "action_id": action.get("action_id"),
        "action": action.get("action"),
        "source_ids": action.get("source_ids"),
        "confidence": action.get("confidence"),
        "reason": action.get("reason"),
    }


def _rejection(action_id: Any, code: str, detail: Any = None) -> dict[str, Any]:
    payload = {"action_id": action_id, "code": code}
    if detail is not None:
        payload["detail"] = detail
    return payload


def _valid_point(value: Any) -> bool:
    return (
        isinstance(value, list)
        and len(value) == 3
        and all(_finite(component) for component in value)
    )


def _finite(value: Any) -> bool:
    return (
        isinstance(value, (int, float))
        and not isinstance(value, bool)
        and math.isfinite(float(value))
    )


def _positive_finite(value: Any) -> bool:
    return _finite(value) and float(value) > 0


def _all_finite(value: Any) -> bool:
    if isinstance(value, dict):
        return all(_all_finite(item) for item in value.values())
    if isinstance(value, list):
        return all(_all_finite(item) for item in value)
    if isinstance(value, float):
        return math.isfinite(value)
    return True


def _default_preview_path(action_plan_path: Path) -> Path:
    suffix = "_ai_revit_action_plan.json"
    if action_plan_path.name.endswith(suffix):
        return action_plan_path.with_name(
            action_plan_path.name[: -len(suffix)] + "_revit_execution_preview.json"
        )
    return action_plan_path.with_name(
        f"{action_plan_path.stem}_revit_execution_preview.json"
    )


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--action-plan", required=True, type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    try:
        output = write_preview(args.action_plan, args.output)
    except PreviewValidationError as exc:
        parser.error(str(exc))
    print(output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
