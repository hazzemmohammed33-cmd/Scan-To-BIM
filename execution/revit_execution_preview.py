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
    if action_plan.get("artifact_type") != "ai_revit_action_plan":
        raise PreviewValidationError("Expected artifact_type 'ai_revit_action_plan'.")
    if not action_plan.get("schema_version"):
        raise PreviewValidationError("Action plan is missing schema_version.")
    if action_plan.get("needs_user_confirmation") is not True:
        raise PreviewValidationError("Action plan must require user confirmation.")
    if not isinstance(action_plan.get("actions"), list):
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
