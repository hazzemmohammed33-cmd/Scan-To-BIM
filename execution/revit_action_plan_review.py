"""Apply bounded review decisions to a current Revit action plan artifact."""

from __future__ import annotations

import argparse
import copy
import hashlib
import json
import os
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


SUPPORTED_ARTIFACT_TYPES = {"ai_revit_action_plan", "normalized_room_shell_plan"}
ALLOWED_REVIEW_STATES = {"approved", "rejected", "pending"}
ALLOWED_FAMILY_MATCH_MODES = {
    "nearest_compatible",
    "reuse_existing",
    "duplicate_and_resize",
}


class ReviewPlanError(ValueError):
    """Raised when a reviewed plan cannot be produced safely."""


def compute_file_identity(path: Path) -> str:
    if not path.exists() or not path.is_file():
        raise ReviewPlanError(f"Source plan not found: {path}")
    return hashlib.sha256(path.read_bytes()).hexdigest()


def build_reviewed_plan(
    source_plan: dict[str, Any],
    *,
    decisions: list[dict[str, Any]] | None = None,
    operations: list[dict[str, Any]] | None = None,
    source_identity: str | None = None,
) -> dict[str, Any]:
    _validate_plan(source_plan)
    reviewed = copy.deepcopy(source_plan)
    actions = _action_index(reviewed)

    for decision in decisions or []:
        _apply_decision(actions, decision)

    for operation in operations or []:
        _apply_operation(actions, operation)

    reviewed["reviewed_at_utc"] = datetime.now(timezone.utc).isoformat()
    if source_identity:
        reviewed["source_plan_identity"] = source_identity
    reviewed["review_summary"] = _review_summary(reviewed)
    reviewed["needs_user_confirmation"] = True
    return reviewed


def write_reviewed_plan(
    source_path: Path,
    *,
    output_path: Path | None = None,
    expected_source_identity: str | None = None,
    decisions: list[dict[str, Any]] | None = None,
    operations: list[dict[str, Any]] | None = None,
) -> Path:
    source_identity = compute_file_identity(source_path)
    if expected_source_identity and expected_source_identity != source_identity:
        raise ReviewPlanError("Source identity changed.")

    source_plan = _read_json(source_path)
    reviewed = build_reviewed_plan(
        source_plan,
        decisions=decisions,
        operations=operations,
        source_identity=source_identity,
    )
    destination = output_path or _default_output_path(source_path)
    _atomic_write_json(destination, reviewed)
    return destination


def _validate_plan(source_plan: dict[str, Any]) -> None:
    if source_plan.get("artifact_type") not in SUPPORTED_ARTIFACT_TYPES:
        raise ReviewPlanError(
            "Expected artifact_type 'ai_revit_action_plan' or "
            "'normalized_room_shell_plan'."
        )
    if not source_plan.get("schema_version"):
        raise ReviewPlanError("Plan is missing schema_version.")
    if source_plan.get("needs_user_confirmation") is not True:
        raise ReviewPlanError("Plan must require user confirmation.")
    if not isinstance(source_plan.get("actions"), list):
        raise ReviewPlanError("Plan must contain an actions array.")


def _action_index(plan: dict[str, Any]) -> dict[str, dict[str, Any]]:
    result: dict[str, dict[str, Any]] = {}
    for index, action in enumerate(plan.get("actions", []), start=1):
        if not isinstance(action, dict):
            raise ReviewPlanError(f"Action {index} must be an object.")
        action_id = action.get("action_id")
        if not isinstance(action_id, str) or not action_id.strip():
            raise ReviewPlanError(f"Action {index} is missing action_id.")
        if action_id in result:
            raise ReviewPlanError(f"Duplicate action_id: {action_id}")
        result[action_id] = action
    return result


def _apply_decision(actions: dict[str, dict[str, Any]], decision: dict[str, Any]) -> None:
    action = _require_action(actions, decision.get("action_id"))
    state = decision.get("state")
    if state not in ALLOWED_REVIEW_STATES:
        raise ReviewPlanError(f"Invalid review state: {state}")
    approval = _approval(action)
    approval["state"] = state


def _apply_operation(actions: dict[str, dict[str, Any]], operation: dict[str, Any]) -> None:
    name = operation.get("operation")
    if name == "set_approval":
        _apply_decision(
            actions,
            {
                "action_id": operation.get("action_id"),
                "state": operation.get("state"),
            },
        )
        return

    if name == "set_wall_thickness":
        action = _require_action(actions, operation.get("action_id"))
        thickness = _bounded_positive_float(operation.get("thickness_m"), "thickness_m")
        geometry = _geometry(action)
        geometry["thickness_m"] = thickness
        return

    if name == "set_fallback_opening":
        action = _require_action(actions, operation.get("action_id"))
        _parameters(action).setdefault("fallback_opening", {})["enabled"] = bool(
            operation.get("enabled")
        )
        return

    if name == "set_family_match_mode":
        action = _require_action(actions, operation.get("action_id"))
        mode = operation.get("mode")
        if mode not in ALLOWED_FAMILY_MATCH_MODES:
            raise ReviewPlanError(f"Invalid family match mode: {mode}")
        _parameters(action)["family_match_mode"] = mode
        return

    if name == "force_review":
        action = _require_action(actions, operation.get("action_id"))
        action["action"] = "review"
        _approval(action)["state"] = "pending"
        return

    if name == "ignore_action":
        action = _require_action(actions, operation.get("action_id"))
        action["action"] = "ignore"
        return

    if name == "persist_current_approvals":
        return

    raise ReviewPlanError(f"Unsupported patch operation: {name}")


def _require_action(actions: dict[str, dict[str, Any]], action_id: Any) -> dict[str, Any]:
    if not isinstance(action_id, str) or action_id not in actions:
        raise ReviewPlanError(f"Unknown action_id: {action_id}")
    return actions[action_id]


def _parameters(action: dict[str, Any]) -> dict[str, Any]:
    parameters = action.setdefault("parameters", {})
    if not isinstance(parameters, dict):
        raise ReviewPlanError(f"Action {action.get('action_id')} has invalid parameters.")
    return parameters


def _approval(action: dict[str, Any]) -> dict[str, Any]:
    approval = _parameters(action).setdefault("approval", {"required": True})
    if not isinstance(approval, dict):
        raise ReviewPlanError(f"Action {action.get('action_id')} has invalid approval.")
    return approval


def _geometry(action: dict[str, Any]) -> dict[str, Any]:
    geometry = _parameters(action).setdefault("geometry_for_revit", {})
    if not isinstance(geometry, dict):
        raise ReviewPlanError(f"Action {action.get('action_id')} has invalid geometry.")
    return geometry


def _bounded_positive_float(value: Any, name: str) -> float:
    try:
        parsed = float(value)
    except (TypeError, ValueError) as exc:
        raise ReviewPlanError(f"{name} must be numeric.") from exc
    if parsed <= 0 or parsed > 10:
        raise ReviewPlanError(f"{name} is outside the allowed range.")
    return parsed


def _review_summary(plan: dict[str, Any]) -> dict[str, int]:
    summary = {"approved": 0, "rejected": 0, "pending": 0, "unresolved_required": 0}
    for action in plan.get("actions", []):
        if not isinstance(action, dict):
            continue
        approval = action.get("parameters", {}).get("approval", {})
        if not isinstance(approval, dict):
            continue
        state = approval.get("state", "pending")
        if state in summary:
            summary[state] += 1
        if approval.get("required") is True and state != "approved":
            summary["unresolved_required"] += 1
    return summary


def _read_json(path: Path) -> dict[str, Any]:
    try:
        decoded = json.loads(path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise ReviewPlanError(f"Plan JSON is invalid: {exc}") from exc
    if not isinstance(decoded, dict):
        raise ReviewPlanError("Plan JSON must be an object.")
    return decoded


def _atomic_write_json(path: Path, payload: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(f".{path.name}.tmp")
    temporary.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    os.replace(temporary, path)


def _default_output_path(source_path: Path) -> Path:
    suffix = ".json"
    if source_path.name.endswith(suffix):
        return source_path.with_name(source_path.name[: -len(suffix)] + "_reviewed.json")
    return source_path.with_name(source_path.name + "_reviewed.json")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-plan", required=True, type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--expected-source-identity")
    parser.add_argument(
        "--decisions-json",
        default="[]",
        help="JSON array of {action_id,state} review decisions.",
    )
    parser.add_argument(
        "--operations-json",
        default="[]",
        help="JSON array of allowlisted patch operations.",
    )
    args = parser.parse_args()

    try:
        decisions = json.loads(args.decisions_json)
        operations = json.loads(args.operations_json)
        if not isinstance(decisions, list) or not isinstance(operations, list):
            raise ReviewPlanError("Decisions and operations must be JSON arrays.")
        output = write_reviewed_plan(
            args.source_plan,
            output_path=args.output,
            expected_source_identity=args.expected_source_identity,
            decisions=decisions,
            operations=operations,
        )
    except ReviewPlanError as exc:
        parser.error(str(exc))

    print(output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
