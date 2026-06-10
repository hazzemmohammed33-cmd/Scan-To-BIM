"""Generate a deterministic fallback AI Revit action plan from review handoff."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
from typing import Any


SCHEMA_VERSION = "1.0"
ARTIFACT_TYPE = "ai_revit_action_plan"
PLANNING_MODEL = "deterministic_fallback"
DEFAULT_REASON = "ai_planner_unavailable"

CREATE_ACTION_BY_RULE = {
    "strong_wall_candidate": "create_wall",
    "strong_floor_candidate": "create_floor",
    "strong_ceiling_candidate": "create_ceiling",
}

CATEGORY_BY_CREATE_ACTION = {
    "create_wall": "Wall",
    "create_floor": "Floor",
    "create_ceiling": "Ceiling",
}

REVIEW_CATEGORIES = {"Door", "Window", "Column", "Beam", "Wall", "Floor", "Ceiling"}


class FallbackPlanError(ValueError):
    """Raised when no deterministic fallback plan can be produced."""


def build_fallback_plan(
    review_handoff: dict[str, Any],
    *,
    planning_degraded_reason: str = DEFAULT_REASON,
    excluded_categories: set[str] | None = None,
    user_instructions: str = "",
) -> dict[str, Any]:
    _validate_review_handoff(review_handoff)
    actions: list[dict[str, Any]] = []
    excluded = _normalize_categories(excluded_categories or set())

    for candidate in _candidate_list(review_handoff):
        category = str(candidate.get("category", ""))
        if category in excluded:
            continue

        sources = _candidate_sources(candidate)
        if not sources:
            continue

        rule_status = str(candidate.get("rule_status", ""))
        create_action = CREATE_ACTION_BY_RULE.get(rule_status)
        if create_action is not None and _has_executable_geometry(candidate):
            actions.append(
                _create_action(
                    len(actions) + 1,
                    create_action,
                    candidate,
                    review_handoff,
                    sources,
                    planning_degraded_reason,
                )
            )
            continue

        if category in REVIEW_CATEGORIES:
            actions.append(
                _non_create_action(
                    len(actions) + 1,
                    "review",
                    candidate,
                    sources,
                    planning_degraded_reason,
                )
            )
            continue

        actions.append(
            _non_create_action(
                len(actions) + 1,
                "ignore",
                candidate,
                sources,
                planning_degraded_reason,
            )
        )

    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": ARTIFACT_TYPE,
        "message_to_user": _action_summary(actions, planning_degraded_reason),
        "needs_user_confirmation": True,
        "actions": actions,
        "coordinate_status": _copy_dict(review_handoff.get("coordinate_status")),
        "planning_input_identity": _planning_input_identity(review_handoff),
        "planning_model": PLANNING_MODEL,
        "planning_degraded_reason": planning_degraded_reason,
        "user_directives": {
            "original_instruction": user_instructions,
            "excluded_categories": sorted(excluded),
        },
    }


def save_fallback_plan(
    input_path: Path,
    output_path: Path | None = None,
    *,
    planning_degraded_reason: str = DEFAULT_REASON,
    excluded_categories: set[str] | None = None,
    user_instructions: str = "",
) -> Path:
    review_handoff = _read_json(input_path)
    plan = build_fallback_plan(
        review_handoff,
        planning_degraded_reason=planning_degraded_reason,
        excluded_categories=excluded_categories,
        user_instructions=user_instructions,
    )
    resolved_output = output_path or _default_output_path(input_path)
    resolved_output.parent.mkdir(parents=True, exist_ok=True)
    resolved_output.write_text(
        json.dumps(plan, indent=2, sort_keys=False),
        encoding="utf-8",
    )
    return resolved_output


def _validate_review_handoff(review_handoff: dict[str, Any]) -> None:
    if review_handoff.get("artifact_type") != "ai_revit_review_handoff":
        raise FallbackPlanError("Expected artifact_type 'ai_revit_review_handoff'.")
    if not isinstance(review_handoff.get("candidates"), list):
        raise FallbackPlanError("Expected candidates array.")


def _normalize_categories(categories: set[str]) -> set[str]:
    aliases = {
        "wall": "Wall",
        "walls": "Wall",
        "floor": "Floor",
        "floors": "Floor",
        "ceiling": "Ceiling",
        "ceilings": "Ceiling",
        "door": "Door",
        "doors": "Door",
        "window": "Window",
        "windows": "Window",
        "column": "Column",
        "columns": "Column",
        "beam": "Beam",
        "beams": "Beam",
        "structural": "Column",
        "structural elements": "Column",
        "hvac": "HvacCandidate",
        "hvaccandidate": "HvacCandidate",
    }
    result: set[str] = set()
    for category in categories:
        normalized = str(category).strip()
        if not normalized:
            continue
        lower = normalized.lower()
        if lower in {"structural", "structural elements"}:
            result.update({"Column", "Beam"})
            continue
        result.add(aliases.get(lower, normalized[:1].upper() + normalized[1:]))
    return result


def _candidate_list(review_handoff: dict[str, Any]) -> list[dict[str, Any]]:
    return [
        candidate
        for candidate in review_handoff.get("candidates", [])
        if isinstance(candidate, dict)
    ]


def _candidate_sources(candidate: dict[str, Any]) -> list[str]:
    result = [
        source
        for source in candidate.get("source_ids", [])
        if isinstance(source, str) and source.strip()
    ]
    segment_id = candidate.get("segment_id")
    if isinstance(segment_id, str) and segment_id.strip() and segment_id not in result:
        result.append(segment_id)
    return list(dict.fromkeys(result))


def _create_action(
    index: int,
    action: str,
    candidate: dict[str, Any],
    review_handoff: dict[str, Any],
    sources: list[str],
    planning_degraded_reason: str,
) -> dict[str, Any]:
    category = CATEGORY_BY_CREATE_ACTION[action]
    if candidate.get("category") != category:
        return _non_create_action(
            index,
            "review",
            candidate,
            sources,
            planning_degraded_reason,
        )

    geometry = _copy_dict(candidate.get("geometry_for_revit"))
    return {
        "action_id": f"fallback_action_{index:04d}",
        "action": action,
        "source_ids": sources,
        "confidence": _bounded_confidence(candidate.get("confidence")),
        "reason": _reason(candidate, planning_degraded_reason),
        "parameters": {
            "candidate_id": candidate.get("id"),
            "category": category,
            "rule_status": candidate.get("rule_status"),
            "revit": _copy_dict(candidate.get("revit")),
            "geometry_for_revit": geometry,
            "projection": _projection_policy(category, geometry),
            "inference": _copy_dict(candidate.get("inference")),
            "coordinate_status": _copy_dict(review_handoff.get("coordinate_status")),
            "planning_degraded_reason": planning_degraded_reason,
        },
    }


def _non_create_action(
    index: int,
    action: str,
    candidate: dict[str, Any],
    sources: list[str],
    planning_degraded_reason: str,
) -> dict[str, Any]:
    return {
        "action_id": f"fallback_action_{index:04d}",
        "action": action,
        "source_ids": sources,
        "confidence": _bounded_confidence(candidate.get("confidence")),
        "reason": _reason(candidate, planning_degraded_reason),
        "parameters": {
            "candidate_id": candidate.get("id"),
            "category": candidate.get("category"),
            "rule_status": candidate.get("rule_status"),
            "planning_degraded_reason": planning_degraded_reason,
        },
    }


def _projection_policy(category: str, geometry: dict[str, Any]) -> dict[str, Any]:
    if category == "Wall":
        return {
            "mode": "project_centerline_to_wall_base_plane",
            "status": "ready_for_revit_execution_projection",
        }
    if category in {"Floor", "Ceiling"}:
        return {
            "mode": "project_profile_to_horizontal_plane",
            "plane_elevation_m": geometry.get("elevation_m"),
            "status": "ready_for_revit_execution_projection",
        }
    raise FallbackPlanError(f"Unsupported fallback create category: {category}")


def _has_executable_geometry(candidate: dict[str, Any]) -> bool:
    geometry = candidate.get("geometry_for_revit")
    return isinstance(geometry, dict) and bool(geometry)


def _reason(candidate: dict[str, Any], planning_degraded_reason: str) -> str:
    rule_status = str(candidate.get("rule_status", "review_required")).strip()
    category = str(candidate.get("category", "candidate")).strip()
    return f"{planning_degraded_reason}: {category} {rule_status}"[:160]


def _action_summary(actions: list[dict[str, Any]], degraded_reason: str) -> str:
    counts: dict[str, int] = {}
    for action in actions:
        key = str(action.get("action", "unknown"))
        counts[key] = counts.get(key, 0) + 1
    parts = [
        f"{counts[name]} {label}"
        for name, label in (
            ("create_wall", "wall create"),
            ("create_floor", "floor create"),
            ("create_ceiling", "ceiling create"),
            ("review", "review"),
            ("ignore", "ignore"),
        )
        if counts.get(name)
    ]
    summary = ", ".join(parts) if parts else "no actions"
    return (
        "AI planner unavailable; prepared deterministic fallback action plan "
        f"({degraded_reason}): {summary}. Confirm before drawing."
    )


def _planning_input_identity(review_handoff: dict[str, Any]) -> str:
    payload = {
        "model": PLANNING_MODEL,
        "handoff": review_handoff,
    }
    canonical = json.dumps(
        payload,
        sort_keys=True,
        separators=(",", ":"),
        ensure_ascii=True,
    ).encode("utf-8")
    return hashlib.sha256(canonical).hexdigest()


def _bounded_confidence(value: Any) -> float:
    try:
        return min(1.0, max(0.0, float(value)))
    except (TypeError, ValueError):
        return 0.0


def _copy_dict(value: Any) -> dict[str, Any]:
    return dict(value) if isinstance(value, dict) else {}


def _read_json(path: Path) -> dict[str, Any]:
    if not path.exists() or not path.is_file():
        raise FallbackPlanError(f"Input file not found: {path}")
    try:
        decoded = json.loads(path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise FallbackPlanError(f"Input JSON is invalid: {exc}") from exc
    if not isinstance(decoded, dict):
        raise FallbackPlanError("Input JSON must be an object.")
    return decoded


def _default_output_path(input_path: Path) -> Path:
    suffix = "_ai_revit_review.json"
    if input_path.name.endswith(suffix):
        return input_path.with_name(
            input_path.name[: -len(suffix)] + "_ai_revit_action_plan.json"
        )
    return input_path.with_name(f"{input_path.stem}_ai_revit_action_plan.json")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True, help="Path to *_ai_revit_review.json")
    parser.add_argument("--output", help="Path for *_ai_revit_action_plan.json")
    parser.add_argument("--reason", default=DEFAULT_REASON)
    parser.add_argument("--user-instructions", default="")
    parser.add_argument("--exclude-category", action="append", default=[])
    args = parser.parse_args()

    output = save_fallback_plan(
        Path(args.input),
        Path(args.output) if args.output else None,
        planning_degraded_reason=args.reason,
        excluded_categories=set(args.exclude_category),
        user_instructions=args.user_instructions,
    )
    print(output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
