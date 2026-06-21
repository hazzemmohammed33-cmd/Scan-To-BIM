"""Resolve cross-room element continuity before native Revit creation."""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


SCHEMA_VERSION = "1.0"
ARTIFACT_TYPE = "continuity_resolved_plan"
QUEUE_ARTIFACT_TYPE = "continuity_draw_queue"
SOURCE_ARTIFACT_TYPE = "normalized_room_shell_plan"
SUPPORTED_ACTIONS = {
    "create_wall": "wall",
    "create_floor": "floor",
    "create_ceiling": "ceiling",
    "create_column": "column",
    "create_beam": "beam",
}

DEFAULT_TOLERANCES = {
    "column_footprint_gap_m": 0.10,
    "column_vertical_overlap_ratio": 0.60,
    "column_section_delta_m": 0.05,
    "beam_axis_drift_m": 0.10,
    "beam_direction_delta_deg": 5.0,
    "beam_elevation_delta_m": 0.10,
    "beam_section_delta_m": 0.05,
    "beam_interval_gap_m": 0.15,
    "slab_elevation_delta_m": 0.03,
    "slab_boundary_gap_m": 0.10,
    "wall_axis_drift_m": 0.22,
    "wall_direction_delta_deg": 3.0,
    "wall_span_gap_m": 0.15,
    "wall_elevation_delta_m": 0.10,
    "wall_thickness_delta_m": 0.03,
    "evidence_strength_tie_delta": 0.05,
}


class ContinuityError(ValueError):
    """Raised when continuity resolution cannot produce a trusted artifact."""


@dataclass(frozen=True)
class ContinuityCandidate:
    candidate_id: str
    queue_entry_id: str | None
    source_plan_identity: str
    source_room_id: str
    action: dict[str, Any]
    action_id: str
    category: str
    level: str
    target_type: str
    host_key: str
    structural_role: str
    source_ids: tuple[str, ...]
    geometry: dict[str, Any]
    evidence_strength: float


def build_continuity_plan(
    source_plans: list[tuple[Any, ...]],
    *,
    project_context: dict[str, Any] | None = None,
    queue_manifest: dict[str, Any] | None = None,
    queue_identity: str | None = None,
) -> dict[str, Any]:
    if not source_plans:
        raise ContinuityError("At least one normalized room-shell plan is required.")

    tolerances = _effective_tolerances(project_context or {})
    coordinate_status = _shared_coordinate_status(source_plans)
    candidates = _extract_candidates(source_plans)
    groups, canonical_actions, superseded_actions, non_merge = _resolve_groups(
        candidates,
        tolerances,
    )
    remaps = _hosted_dependency_remaps(source_plans, canonical_actions)
    dependent_actions = _dependent_actions(source_plans, canonical_actions)
    executable_actions = canonical_actions + dependent_actions
    _align_queue_window_sills(executable_actions)
    source_set = {
        "run_scope": (
            "queued_proposed_candidates_only"
            if queue_manifest is not None
            else "proposed_candidates_only"
        ),
        "source_plans": [
            {
                "room_id": str(plan.get("room_id") or path.stem),
                "path": str(path),
                "identity": identity,
                **({"entry_id": entry_id} if entry_id else {}),
            }
            for path, plan, identity, entry_id in (_source_parts(item) for item in source_plans)
        ],
        "project_context_identity": _hash_json(project_context or {}),
        "coordinate_frame_identity": (
            coordinate_status.get("matrix_identity")
            or _hash_json(coordinate_status.get("local_to_project"))
        ),
    }
    queue_diagnostics = (
        list(queue_manifest.get("_diagnostics", []))
        if isinstance(queue_manifest, dict)
        else []
    )
    queue_summary = _queue_manifest_summary(queue_manifest, queue_identity)
    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": ARTIFACT_TYPE,
        "needs_user_confirmation": True,
        "source_set": source_set,
        "queue_manifest": queue_summary,
        "coordinate_status": coordinate_status,
        "effective_continuity_tolerances": tolerances,
        "canonical_actions": executable_actions,
        "superseded_actions": superseded_actions,
        "continuity_groups": groups,
        "hosted_dependency_remaps": remaps,
        "non_merge_reasons": non_merge,
        "summary": {
            "queued_room_count": (
                len(source_plans)
                if isinstance(queue_manifest, dict)
                else 0
            ),
            "original_candidate_count": len(candidates),
            "canonical_action_count": len(executable_actions),
            "merged_group_count": sum(
                1 for group in groups if group["merge_status"] == "accepted"
            ),
            "superseded_action_count": len(superseded_actions),
            "non_merge_reason_count": len(non_merge),
            "blocked_queue_entry_count": len(queue_diagnostics),
        },
        "review_items": [
            {
                "item_kind": "continuity_group",
                "group_id": group["group_id"],
                "reason": group["merge_rationale"],
                "member_candidate_ids": group["member_candidate_ids"],
            }
            for group in groups
            if group["merge_status"] == "review_required"
        ],
        "diagnostics": queue_diagnostics,
        "warnings": [],
    }


def load_plan(path: Path) -> tuple[dict[str, Any], str]:
    try:
        raw = path.read_bytes()
    except OSError as exc:
        raise ContinuityError(f"Normalized plan not found: {path}") from exc
    try:
        plan = json.loads(raw.decode("utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise ContinuityError(f"Normalized plan JSON is invalid: {exc}") from exc
    if not isinstance(plan, dict):
        raise ContinuityError("Normalized plan JSON must be an object.")
    if plan.get("artifact_type") != SOURCE_ARTIFACT_TYPE:
        raise ContinuityError(
            f"Expected artifact_type '{SOURCE_ARTIFACT_TYPE}'."
        )
    if not plan.get("schema_version"):
        raise ContinuityError("Normalized plan schema_version is required.")
    if not isinstance(plan.get("actions"), list):
        raise ContinuityError("Normalized plan actions array is required.")
    return plan, hashlib.sha256(raw).hexdigest()


def load_project_context(path: Path | None) -> dict[str, Any]:
    if path is None:
        return {}
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except FileNotFoundError as exc:
        raise ContinuityError(f"Project context not found: {path}") from exc
    except json.JSONDecodeError as exc:
        raise ContinuityError(f"Project context JSON is invalid: {exc}") from exc


def create_queue_manifest(
    normalized_plan_paths: list[Path],
    *,
    project_context_path: Path | None = None,
    queue_id: str | None = None,
) -> dict[str, Any]:
    if not normalized_plan_paths:
        raise ContinuityError("At least one normalized plan is required to create a queue.")
    entries = []
    diagnostics = []
    for index, path in enumerate(normalized_plan_paths, start=1):
        entry_id = f"entry_{index:04d}_{_short_hash(str(path))}"
        try:
            plan, identity = load_plan(path)
            summary = _approval_summary(plan)
            coordinate_status = plan.get("coordinate_status", {})
            eligibility = _queue_entry_eligibility(plan, summary)
            if eligibility != "eligible":
                diagnostics.append(
                    {
                        "entry_id": entry_id,
                        "severity": "error",
                        "code": eligibility,
                        "message": f"Queue entry is not eligible: {eligibility}",
                    }
                )
        except ContinuityError as exc:
            plan = {}
            identity = ""
            summary = {"approved": 0, "rejected": 0, "pending_required": 0}
            coordinate_status = {}
            eligibility = "missing_source"
            diagnostics.append(
                {
                    "entry_id": entry_id,
                    "severity": "error",
                    "code": eligibility,
                    "message": str(exc),
                }
            )
        entries.append(
            {
                "entry_id": entry_id,
                "room_id": str(plan.get("room_id") or path.stem),
                "source_plan_path": str(path),
                "source_plan_identity": identity,
                "review_state": "reviewed" if eligibility == "eligible" else "blocked",
                "approval_summary": summary,
                "coordinate_status": coordinate_status,
                "matrix_identity": (
                    coordinate_status.get("matrix_identity")
                    if isinstance(coordinate_status, dict)
                    else None
                ),
                "added_at_utc": _utc_now(),
                "last_validated_at_utc": _utc_now(),
                "eligibility_status": eligibility,
            }
        )
    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": QUEUE_ARTIFACT_TYPE,
        "queue_id": queue_id or f"queue_{_short_hash([str(path) for path in normalized_plan_paths])}",
        "project_context_path": str(project_context_path) if project_context_path else None,
        "project_context_identity": _file_identity(project_context_path) if project_context_path else None,
        "created_at_utc": _utc_now(),
        "updated_at_utc": _utc_now(),
        "entries": entries,
        "status": "blocked" if diagnostics else "ready",
        "diagnostics": diagnostics,
    }


def write_queue_manifest(
    normalized_plan_paths: list[Path],
    *,
    project_context_path: Path | None = None,
    output_path: Path,
) -> Path:
    queue = create_queue_manifest(
        normalized_plan_paths,
        project_context_path=project_context_path,
    )
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(queue, indent=2), encoding="utf-8")
    return output_path


def load_queue_manifest(path: Path) -> tuple[dict[str, Any], str]:
    try:
        raw = path.read_bytes()
    except FileNotFoundError as exc:
        raise ContinuityError(f"Draw queue not found: {path}") from exc
    try:
        queue = json.loads(raw.decode("utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise ContinuityError(f"Draw queue JSON is invalid: {exc}") from exc
    if not isinstance(queue, dict):
        raise ContinuityError("Draw queue JSON must be an object.")
    if queue.get("artifact_type") != QUEUE_ARTIFACT_TYPE:
        raise ContinuityError(f"Expected artifact_type '{QUEUE_ARTIFACT_TYPE}'.")
    if not isinstance(queue.get("entries"), list):
        raise ContinuityError("Draw queue entries array is required.")
    return queue, hashlib.sha256(raw).hexdigest()


def load_queue_sources(queue_path: Path) -> tuple[dict[str, Any], str, list[tuple[Path, dict[str, Any], str, str]]]:
    queue, queue_identity = load_queue_manifest(queue_path)
    loaded: list[tuple[Path, dict[str, Any], str, str]] = []
    blocking_diagnostics = []
    skipped_diagnostics = []
    for entry in queue["entries"]:
        if not isinstance(entry, dict):
            blocking_diagnostics.append(_queue_diagnostic(None, "malformed_entry", "Queue entry must be an object."))
            continue
        entry_id = str(entry.get("entry_id") or "")
        source_path = Path(str(entry.get("source_plan_path") or ""))
        expected_identity = str(entry.get("source_plan_identity") or "")
        try:
            plan, identity = load_plan(source_path)
        except ContinuityError as exc:
            skipped_diagnostics.append(_queue_diagnostic(entry_id, "missing_source", str(exc)))
            continue
        if identity != expected_identity:
            blocking_diagnostics.append(
                _queue_diagnostic(
                    entry_id,
                    "stale_source",
                    f"Queued source identity changed for {source_path}.",
                )
            )
            continue
        summary = _approval_summary(plan)
        eligibility = _queue_entry_eligibility(plan, summary)
        if eligibility != "eligible":
            blocking_diagnostics.append(_queue_diagnostic(entry_id, eligibility, f"Queue entry is not eligible: {eligibility}"))
            continue
        loaded.append((source_path, plan, identity, entry_id))
    if blocking_diagnostics:
        raise ContinuityError("queue_validation_failed: " + json.dumps(blocking_diagnostics, sort_keys=True))
    if not loaded and skipped_diagnostics:
        raise ContinuityError("queue_validation_failed: " + json.dumps(skipped_diagnostics, sort_keys=True))
    if skipped_diagnostics:
        queue["_diagnostics"] = skipped_diagnostics
    return queue, queue_identity, loaded


def write_continuity_plan(
    normalized_plan_paths: list[Path] | None = None,
    *,
    queue_path: Path | None = None,
    project_context_path: Path | None = None,
    output_path: Path | None = None,
    tolerance_overrides: dict[str, float] | None = None,
) -> Path:
    if queue_path is None and not normalized_plan_paths:
        raise ContinuityError("Either --queue or at least one --normalized-plan is required.")
    project_context = load_project_context(project_context_path)
    if tolerance_overrides:
        configured = dict(project_context.get("continuity_tolerances") or {})
        configured.update(tolerance_overrides)
        project_context["continuity_tolerances"] = configured
    queue = None
    queue_identity = None
    if queue_path is not None:
        queue, queue_identity, loaded = load_queue_sources(queue_path)
    else:
        loaded = []
        for path in normalized_plan_paths or []:
            plan, identity = load_plan(path)
            loaded.append((path, plan, identity, None))
    artifact = build_continuity_plan(
        loaded,
        project_context=project_context,
        queue_manifest=queue,
        queue_identity=queue_identity,
    )
    first_path = queue_path or (normalized_plan_paths or [Path("continuity")])[0]
    resolved = output_path or _default_output_path(first_path)
    resolved.parent.mkdir(parents=True, exist_ok=True)
    resolved.write_text(json.dumps(artifact, indent=2), encoding="utf-8")
    return resolved


def _effective_tolerances(project_context: dict[str, Any]) -> dict[str, float]:
    values = dict(DEFAULT_TOLERANCES)
    configured = project_context.get("continuity_tolerances", {})
    if isinstance(configured, dict):
        for key, value in configured.items():
            if key in values and isinstance(value, (int, float)) and not isinstance(value, bool):
                values[key] = float(value)
    for key, value in values.items():
        if not math.isfinite(value) or value < 0:
            raise ContinuityError(f"Continuity tolerance {key} must be finite and non-negative.")
    for key in ("column_vertical_overlap_ratio", "evidence_strength_tie_delta"):
        if values[key] > 1:
            raise ContinuityError(f"Continuity ratio {key} must be in [0, 1].")
    return values


def _parse_tolerance_overrides(raw_values: list[str] | None) -> dict[str, float]:
    overrides: dict[str, float] = {}
    for raw in raw_values or []:
        if "=" not in raw:
            raise ContinuityError("Tolerance overrides must use KEY=VALUE syntax.")
        key, value = raw.split("=", 1)
        key = key.strip()
        if key not in DEFAULT_TOLERANCES:
            raise ContinuityError(f"Unknown continuity tolerance: {key}")
        try:
            overrides[key] = float(value)
        except ValueError as exc:
            raise ContinuityError(f"Continuity tolerance {key} must be numeric.") from exc
    return overrides


def _shared_coordinate_status(
    source_plans: list[tuple[Any, ...]],
) -> dict[str, Any]:
    statuses = [plan.get("coordinate_status", {}) for _, plan, _, _ in (_source_parts(item) for item in source_plans)]
    first = statuses[0]
    if not isinstance(first, dict):
        raise ContinuityError("unsafe_coordinate_status: missing coordinate status.")
    if first.get("status") == "missing":
        raise ContinuityError("unsafe_coordinate_status: cross-room continuity requires configured coordinates.")
    matrix = first.get("local_to_project")
    if not _valid_matrix(matrix):
        raise ContinuityError("unsafe_coordinate_status: invalid local_to_project matrix.")
    identity = first.get("matrix_identity") or _hash_json(matrix)
    for status in statuses[1:]:
        if not isinstance(status, dict):
            raise ContinuityError("unsafe_coordinate_status: missing coordinate status.")
        other_identity = status.get("matrix_identity") or _hash_json(
            status.get("local_to_project")
        )
        if other_identity != identity:
            raise ContinuityError("unsafe_coordinate_status: coordinate frames differ.")
    return dict(first)


def _extract_candidates(
    source_plans: list[tuple[Any, ...]],
) -> list[ContinuityCandidate]:
    candidates: list[ContinuityCandidate] = []
    for _, plan, identity, entry_id in (_source_parts(item) for item in source_plans):
        room_id = str(plan.get("room_id") or "unknown_room")
        for index, action in enumerate(plan.get("actions", []), start=1):
            if not isinstance(action, dict):
                continue
            action_name = action.get("action")
            category = SUPPORTED_ACTIONS.get(str(action_name))
            if category is None:
                continue
            action_id = str(action.get("action_id") or f"action_{index:04d}")
            parameters = action.get("parameters", {})
            if not isinstance(parameters, dict):
                continue
            geometry = parameters.get("geometry_for_revit", {})
            if not isinstance(geometry, dict):
                continue
            revit = parameters.get("revit", {})
            if not isinstance(revit, dict):
                revit = {}
            source_ids = tuple(
                dict.fromkeys(
                    str(item)
                    for item in action.get("source_ids", [])
                    if isinstance(item, str) and item.strip()
                )
            )
            candidates.append(
                ContinuityCandidate(
                    candidate_id=f"{room_id}:{action_id}",
                    queue_entry_id=entry_id,
                    source_plan_identity=identity,
                    source_room_id=room_id,
                    action=action,
                    action_id=action_id,
                    category=category,
                    level=str(revit.get("level") or ""),
                    target_type=str(revit.get("target_type") or ""),
                    host_key=str(parameters.get("host_key") or ""),
                    structural_role=str(
                        parameters.get("structural_role")
                        or parameters.get("category")
                        or ""
                    ),
                    source_ids=source_ids,
                    geometry=geometry,
                    evidence_strength=_evidence_strength(action, geometry),
                )
            )
    return candidates


def _resolve_groups(
    candidates: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]], list[dict[str, Any]], list[dict[str, Any]]]:
    groups: list[dict[str, Any]] = []
    canonical: list[dict[str, Any]] = []
    superseded: list[dict[str, Any]] = []
    non_merge: list[dict[str, Any]] = []
    used: set[str] = set()
    by_category: dict[str, list[ContinuityCandidate]] = {}
    for candidate in candidates:
        by_category.setdefault(candidate.category, []).append(candidate)
    for category, category_candidates in sorted(by_category.items()):
        edges: dict[str, set[str]] = {candidate.candidate_id: set() for candidate in category_candidates}
        candidate_by_id = {candidate.candidate_id: candidate for candidate in category_candidates}
        for left_index, left in enumerate(category_candidates):
            for right in category_candidates[left_index + 1:]:
                compatible, checks, reasons = _compatible(left, right, tolerances)
                if compatible:
                    edges[left.candidate_id].add(right.candidate_id)
                    edges[right.candidate_id].add(left.candidate_id)
                else:
                    non_merge.extend(reasons)
        for component in _components(edges):
            members = [candidate_by_id[item] for item in sorted(component)]
            if len(members) == 1:
                candidate = members[0]
                if candidate.candidate_id not in used:
                    canonical.append(_independent_canonical_action(candidate))
                    used.add(candidate.candidate_id)
                continue
            group_id = f"continuity_group_{category}_{len(groups) + 1:02d}"
            if category == "column" and not _is_clique(component, edges):
                groups.append(
                    {
                        "group_id": group_id,
                        "category": category,
                        "member_candidate_ids": sorted(component),
                        "queue_entry_ids": sorted({item.queue_entry_id for item in members if item.queue_entry_id}),
                        "rooms_involved": sorted({item.source_room_id for item in members}),
                        "merge_status": "review_required",
                        "compatibility_checks": [],
                        "merge_rationale": "Chain ambiguity prevents automatic continuity merge.",
                    }
                )
                continue
            action = _canonical_action(group_id, members, tolerances)
            canonical.append(action)
            for member in members:
                used.add(member.candidate_id)
                superseded.append(
                    {
                        "superseded_action_id": member.candidate_id,
                        "canonical_action_id": action["action_id"],
                        "source_candidate_id": member.candidate_id,
                        "queue_entry_id": member.queue_entry_id,
                        "source_room_id": member.source_room_id,
                        "source_ids": list(member.source_ids),
                        "reason": f"Merged into canonical cross-room {category}.",
                    }
                )
            groups.append(
                {
                    "group_id": group_id,
                    "category": category,
                    "member_candidate_ids": [member.candidate_id for member in members],
                    "queue_entry_ids": sorted({member.queue_entry_id for member in members if member.queue_entry_id}),
                    "rooms_involved": sorted({member.source_room_id for member in members}),
                    "merge_status": "accepted",
                    "compatibility_checks": _group_checks(members, tolerances),
                    "merge_rationale": f"Compatible {category} candidates represent one physical element.",
                }
            )
    return groups, canonical, superseded, non_merge


def _compatible(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    tolerances: dict[str, float],
) -> tuple[bool, list[dict[str, Any]], list[dict[str, Any]]]:
    reasons: list[dict[str, Any]] = []
    if left.category != right.category:
        return False, [], []
    if left.level != right.level:
        return False, [], [_reason(left, right, "level_mismatch", 1, 0)]
    if left.target_type != right.target_type:
        return False, [], [_reason(left, right, "type_or_thickness_mismatch", 1, 0)]
    if left.category == "column":
        return _compatible_columns(left, right, tolerances)
    if left.category == "beam":
        return _compatible_beams(left, right, tolerances)
    if left.category in {"floor", "ceiling"}:
        return _compatible_slabs(left, right, tolerances)
    if left.category == "wall":
        return _compatible_walls(left, right, tolerances)
    return False, [], []


def _compatible_columns(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    tolerances: dict[str, float],
) -> tuple[bool, list[dict[str, Any]], list[dict[str, Any]]]:
    left_box = _column_box(left.geometry)
    right_box = _column_box(right.geometry)
    gap = _xy_gap(left_box, right_box)
    overlap = _vertical_overlap_ratio(left_box, right_box)
    section_delta = _section_delta(left.geometry, right.geometry)
    checks = [
        _check("footprint_gap_m", gap, tolerances["column_footprint_gap_m"]),
        _check("vertical_overlap_ratio", overlap, tolerances["column_vertical_overlap_ratio"], minimum=True),
        _check("section_delta_m", section_delta, tolerances["column_section_delta_m"]),
    ]
    reasons = [
        _reason(left, right, "gap_exceeds_tolerance", gap, tolerances["column_footprint_gap_m"])
        for check in checks[:1]
        if not check["passed"]
    ]
    if not checks[1]["passed"]:
        reasons.append(_reason(left, right, "insufficient_overlap", overlap, tolerances["column_vertical_overlap_ratio"]))
    if not checks[2]["passed"]:
        reasons.append(_reason(left, right, "section_mismatch", section_delta, tolerances["column_section_delta_m"]))
    return all(check["passed"] for check in checks), checks, reasons


def _compatible_beams(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    tolerances: dict[str, float],
) -> tuple[bool, list[dict[str, Any]], list[dict[str, Any]]]:
    if left.structural_role != right.structural_role:
        return False, [], [_reason(left, right, "type_or_thickness_mismatch", 1, 0)]
    direction_delta, drift, interval_gap, elevation_delta = _linear_pair_metrics(
        left.geometry,
        right.geometry,
    )
    section_delta = _section_delta(left.geometry, right.geometry)
    checks = [
        _check("direction_delta_deg", direction_delta, tolerances["beam_direction_delta_deg"]),
        _check("axis_drift_m", drift, tolerances["beam_axis_drift_m"]),
        _check("interval_gap_m", interval_gap, tolerances["beam_interval_gap_m"]),
        _check("elevation_delta_m", elevation_delta, tolerances["beam_elevation_delta_m"]),
        _check("section_delta_m", section_delta, tolerances["beam_section_delta_m"]),
    ]
    reasons: list[dict[str, Any]] = []
    if not checks[0]["passed"]:
        reasons.append(_reason(left, right, "direction_mismatch", direction_delta, tolerances["beam_direction_delta_deg"]))
    if not checks[1]["passed"] or not checks[2]["passed"]:
        reasons.append(_reason(left, right, "gap_exceeds_tolerance", max(drift, interval_gap), max(tolerances["beam_axis_drift_m"], tolerances["beam_interval_gap_m"])))
    if not checks[3]["passed"]:
        reasons.append(_reason(left, right, "elevation_mismatch", elevation_delta, tolerances["beam_elevation_delta_m"]))
    if not checks[4]["passed"]:
        reasons.append(_reason(left, right, "section_mismatch", section_delta, tolerances["beam_section_delta_m"]))
    return all(check["passed"] for check in checks), checks, reasons


def _compatible_slabs(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    tolerances: dict[str, float],
) -> tuple[bool, list[dict[str, Any]], list[dict[str, Any]]]:
    left_box = _profile_box(left.geometry)
    right_box = _profile_box(right.geometry)
    elevation_delta = abs(left_box[2] - right_box[2])
    boundary_gap = _xy_gap(left_box, right_box)
    checks = [
        _check("elevation_delta_m", elevation_delta, tolerances["slab_elevation_delta_m"]),
        _check("boundary_gap_m", boundary_gap, tolerances["slab_boundary_gap_m"]),
    ]
    reasons: list[dict[str, Any]] = []
    if not checks[0]["passed"]:
        reasons.append(_reason(left, right, "elevation_mismatch", elevation_delta, tolerances["slab_elevation_delta_m"]))
    if not checks[1]["passed"]:
        reasons.append(_reason(left, right, "gap_exceeds_tolerance", boundary_gap, tolerances["slab_boundary_gap_m"]))
    return all(check["passed"] for check in checks), checks, reasons


def _compatible_walls(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    tolerances: dict[str, float],
) -> tuple[bool, list[dict[str, Any]], list[dict[str, Any]]]:
    direction_delta, drift, span_gap, elevation_delta = _linear_pair_metrics(
        _wall_executable_geometry(left.geometry),
        _wall_executable_geometry(right.geometry),
    )
    thickness_delta = abs(
        _geometry_number(left.geometry, "thickness_m")
        - _geometry_number(right.geometry, "thickness_m")
    )
    checks = [
        _check("direction_delta_deg", direction_delta, tolerances["wall_direction_delta_deg"]),
        _check("axis_drift_m", drift, tolerances["wall_axis_drift_m"]),
        _check("span_gap_m", span_gap, tolerances["wall_span_gap_m"]),
        _check("thickness_delta_m", thickness_delta, tolerances["wall_thickness_delta_m"]),
    ]
    reasons: list[dict[str, Any]] = []
    if not checks[0]["passed"]:
        reasons.append(_reason(left, right, "direction_mismatch", direction_delta, tolerances["wall_direction_delta_deg"]))
    if not checks[1]["passed"] or not checks[2]["passed"]:
        reasons.append(_reason(left, right, "gap_exceeds_tolerance", max(drift, span_gap), max(tolerances["wall_axis_drift_m"], tolerances["wall_span_gap_m"])))
    if not checks[3]["passed"]:
        reasons.append(_reason(left, right, "type_or_thickness_mismatch", thickness_delta, tolerances["wall_thickness_delta_m"]))
    if elevation_delta > tolerances["wall_elevation_delta_m"]:
        reasons.append(_reason(left, right, "elevation_mismatch", elevation_delta, tolerances["wall_elevation_delta_m"]))
    return not reasons and all(check["passed"] for check in checks), checks, reasons


def _canonical_action(
    group_id: str,
    members: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> dict[str, Any]:
    if members[0].category == "column":
        return _canonical_column(group_id, members)
    if members[0].category == "beam":
        return _canonical_beam(group_id, members, tolerances)
    if members[0].category in {"floor", "ceiling"}:
        return _canonical_slab(group_id, members, tolerances)
    if members[0].category == "wall":
        return _canonical_wall(group_id, members, tolerances)
    return _canonical_copy(members[0], f"canonical_{members[0].action_id}")


def _independent_canonical_action(candidate: ContinuityCandidate) -> dict[str, Any]:
    action = _canonical_copy(candidate, _canonical_id(candidate.category, [candidate]))
    if candidate.category == "wall":
        action.setdefault("parameters", {})["host_key"] = action["action_id"]
        geometry = action.setdefault("parameters", {}).setdefault("geometry_for_revit", {})
        geometry.update(_wall_executable_geometry(candidate.geometry))
        geometry["location_line"] = "centerline"
    return action


def _canonical_column(group_id: str, members: list[ContinuityCandidate]) -> dict[str, Any]:
    boxes = [_column_box(member.geometry) for member in members]
    min_x = min(box[0] for box in boxes)
    min_y = min(box[1] for box in boxes)
    base = min(box[2] for box in boxes)
    max_x = max(box[3] for box in boxes)
    max_y = max(box[4] for box in boxes)
    top = max(box[5] for box in boxes)
    section = _max_section(member.geometry for member in members)
    action = _canonical_copy(members[0], f"canonical_{members[0].category}_{len(members)}_{_short_hash([m.candidate_id for m in members])}")
    geometry = action.setdefault("parameters", {}).setdefault("geometry_for_revit", {})
    geometry["center"] = [(min_x + max_x) / 2.0, (min_y + max_y) / 2.0, base]
    geometry["base_elevation_m"] = base
    geometry["top_elevation_m"] = top
    geometry["footprint_bounds"] = {"min": [min_x, min_y, base], "max": [max_x, max_y, top]}
    geometry["rounded_section_m"] = section
    action.setdefault("parameters", {})["observed_geometry"] = [
        member.geometry for member in members
    ]
    action["source_ids"] = sorted({source for member in members for source in member.source_ids})
    action["continuity"] = _continuity_payload(group_id, members, "union_profile")
    action["continuity"]["canonical_action_id"] = action["action_id"]
    action["canonical_action_id"] = action["action_id"]
    action["superseded_action_ids"] = [member.candidate_id for member in members]
    return action


def _canonical_beam(
    group_id: str,
    members: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> dict[str, Any]:
    axis_selection, centerline = _canonical_centerline(
        members,
        tolerances["evidence_strength_tie_delta"],
    )
    strongest = _strongest_member(members)
    action = _canonical_copy(strongest, _canonical_id("beam", members))
    geometry = action.setdefault("parameters", {}).setdefault("geometry_for_revit", {})
    geometry["centerline"] = centerline
    geometry["rounded_section_m"] = _max_section(member.geometry for member in members)
    action.setdefault("parameters", {})["observed_geometry"] = [
        member.geometry for member in members
    ]
    action["source_ids"] = sorted({source for member in members for source in member.source_ids})
    action["continuity"] = _continuity_payload(group_id, members, axis_selection)
    action["continuity"]["canonical_action_id"] = action["action_id"]
    action["canonical_action_id"] = action["action_id"]
    action["superseded_action_ids"] = [member.candidate_id for member in members]
    return action


def _canonical_slab(
    group_id: str,
    members: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> dict[str, Any]:
    boxes = [_profile_box(member.geometry) for member in members]
    min_x = min(box[0] for box in boxes)
    min_y = min(box[1] for box in boxes)
    elevation = _selected_elevation(members, tolerances["evidence_strength_tie_delta"])
    max_x = max(box[3] for box in boxes)
    max_y = max(box[4] for box in boxes)
    strongest = _strongest_member(members)
    action = _canonical_copy(strongest, _canonical_id(members[0].category, members))
    geometry = action.setdefault("parameters", {}).setdefault("geometry_for_revit", {})
    geometry["profile_bounds"] = {
        "min": [min_x, min_y, elevation],
        "max": [max_x, max_y, elevation],
    }
    geometry["elevation_m"] = elevation
    action.setdefault("parameters", {})["observed_geometry"] = [
        member.geometry for member in members
    ]
    action["source_ids"] = sorted({source for member in members for source in member.source_ids})
    action["continuity"] = _continuity_payload(group_id, members, "union_profile")
    action["continuity"]["canonical_action_id"] = action["action_id"]
    action["canonical_action_id"] = action["action_id"]
    action["superseded_action_ids"] = [member.candidate_id for member in members]
    return action


def _canonical_wall(
    group_id: str,
    members: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> dict[str, Any]:
    axis_selection, centerline = _canonical_centerline(
        members,
        tolerances["evidence_strength_tie_delta"],
        geometry_selector=_wall_executable_geometry,
    )
    strongest = _strongest_member(members)
    action = _canonical_copy(strongest, _canonical_id("wall", members))
    geometry = action.setdefault("parameters", {}).setdefault("geometry_for_revit", {})
    geometry["centerline"] = centerline
    geometry["thickness_m"] = max(_geometry_number(member.geometry, "thickness_m") for member in members)
    geometry["location_line"] = "centerline"
    action.setdefault("parameters", {})["host_key"] = action["action_id"]
    action.setdefault("parameters", {})["observed_geometry"] = [
        member.geometry for member in members
    ]
    action["source_ids"] = sorted({source for member in members for source in member.source_ids})
    action["continuity"] = _continuity_payload(group_id, members, axis_selection)
    action["continuity"]["canonical_action_id"] = action["action_id"]
    action["canonical_action_id"] = action["action_id"]
    action["superseded_action_ids"] = [member.candidate_id for member in members]
    return action


def _canonical_copy(candidate: ContinuityCandidate, action_id: str) -> dict[str, Any]:
    action = json.loads(json.dumps(candidate.action))
    action["action_id"] = action_id
    action["source_ids"] = list(candidate.source_ids)
    action["canonical_action_id"] = action_id
    action["superseded_action_ids"] = []
    action.setdefault("continuity", {
        "canonical_action_id": action_id,
        "group_id": None,
        "source_candidate_ids": [candidate.candidate_id],
        "superseded_action_ids": [],
        "rooms_involved": [candidate.source_room_id],
        "axis_selection": None,
        "merge_rationale": "Candidate remained independent after continuity resolution.",
    })
    return action


def _continuity_payload(
    group_id: str,
    members: list[ContinuityCandidate],
    axis_selection: str,
) -> dict[str, Any]:
    return {
        "canonical_action_id": "",
        "group_id": group_id,
        "queue_entry_ids": sorted({member.queue_entry_id for member in members if member.queue_entry_id}),
        "source_candidate_ids": [member.candidate_id for member in members],
        "superseded_action_ids": [member.candidate_id for member in members],
        "rooms_involved": sorted({member.source_room_id for member in members}),
        "axis_selection": axis_selection,
        "merge_rationale": f"Compatible {members[0].category} candidates represent one physical element.",
    }


def _hosted_dependency_remaps(
    source_plans: list[tuple[Any, ...]],
    canonical_actions: list[dict[str, Any]],
) -> list[dict[str, Any]]:
    wall_host_by_action: dict[str, str] = {}
    dependents: list[dict[str, Any]] = []
    for _, plan, _, _ in (_source_parts(item) for item in source_plans):
        room_id = str(plan.get("room_id") or "unknown_room")
        for action in plan.get("actions", []):
            if not isinstance(action, dict):
                continue
            parameters = action.get("parameters", {})
            if not isinstance(parameters, dict):
                parameters = {}
            action_id = str(action.get("action_id") or "")
            if action.get("action") == "create_wall":
                wall_host_by_action[f"{room_id}:{action_id}"] = str(parameters.get("host_key") or "")
            elif action.get("action") in {"create_wall_opening", "place_hosted_family"}:
                dependents.append(
                    {
                        "room_id": room_id,
                        "action": action,
                    }
                )

    remaps: list[dict[str, Any]] = []
    for canonical in canonical_actions:
        if canonical.get("action") != "create_wall":
            continue
        continuity = canonical.get("continuity", {})
        if not isinstance(continuity, dict):
            continue
        superseded_ids = [
            str(item)
            for item in continuity.get("superseded_action_ids", [])
            if isinstance(item, str)
        ]
        canonical_host = str(
            canonical.get("parameters", {}).get("host_key")
            or canonical.get("action_id")
        )
        for superseded_id in superseded_ids:
            original_host = wall_host_by_action.get(superseded_id)
            if not original_host:
                continue
            for dependent in dependents:
                original_room_id = superseded_id.split(":", 1)[0]
                if dependent.get("room_id") != original_room_id:
                    continue
                dependent_action = dependent["action"]
                parameters = dependent_action.get("parameters", {})
                if not isinstance(parameters, dict):
                    continue
                if parameters.get("host_key") != original_host:
                    continue
                remaps.append(
                    {
                        "dependent_action_id": dependent_action.get("action_id"),
                        "original_host_action_id": superseded_id,
                        "canonical_host_action_id": canonical.get("action_id"),
                        "status": "remapped",
                        "reason": (
                            f"Original host '{original_host}' was merged into "
                            f"canonical host '{canonical_host}'."
                        ),
                    }
                )
    return remaps


def _dependent_actions(
    source_plans: list[tuple[Any, ...]],
    canonical_actions: list[dict[str, Any]],
) -> list[dict[str, Any]]:
    host_by_room_key = _canonical_wall_hosts(source_plans, canonical_actions)
    openings: list[dict[str, Any]] = []
    families: list[dict[str, Any]] = []
    opening_id_by_room_action: dict[tuple[str, str], str] = {}

    for _, plan, _, _ in (_source_parts(item) for item in source_plans):
        room_id = str(plan.get("room_id") or "unknown_room")
        for action in plan.get("actions", []):
            if not isinstance(action, dict):
                continue
            action_name = action.get("action")
            if action_name == "create_wall_opening":
                copied = _copy_dependent_action(
                    action,
                    room_id,
                    "opening",
                    host_by_room_key)
                if copied is None:
                    continue
                openings.append(copied)
                opening_id_by_room_action[
                    (room_id, str(action.get("action_id") or ""))
                ] = str(copied.get("action_id") or "")

    for _, plan, _, _ in (_source_parts(item) for item in source_plans):
        room_id = str(plan.get("room_id") or "unknown_room")
        for action in plan.get("actions", []):
            if not isinstance(action, dict) or action.get("action") != "place_hosted_family":
                continue
            copied = _copy_dependent_action(
                action,
                room_id,
                "family",
                host_by_room_key)
            if copied is None:
                continue
            parameters = copied.setdefault("parameters", {})
            original_opening_id = str(parameters.get("opening_action_id") or "")
            remapped_opening_id = opening_id_by_room_action.get(
                (room_id, original_opening_id))
            if remapped_opening_id:
                parameters["opening_action_id"] = remapped_opening_id
                families.append(copied)

    return openings + families


def _align_queue_window_sills(actions: list[dict[str, Any]]) -> None:
    window_openings: list[dict[str, Any]] = []
    observed_sills: list[float] = []
    for action in actions:
        if action.get("action") != "create_wall_opening":
            continue
        opening = action.get("parameters", {}).get("opening", {})
        if not isinstance(opening, dict) or opening.get("kind") != "window":
            continue
        sill = opening.get("estimated_sill_m", opening.get("base_or_sill_m"))
        if isinstance(sill, (int, float)) and math.isfinite(float(sill)):
            observed_sills.append(float(sill))
            window_openings.append(action)

    if not observed_sills:
        return
    aligned_sill = _round_to_step(sum(observed_sills) / len(observed_sills), 0.05)
    family_by_opening_id: dict[str, dict[str, Any]] = {}
    for action in actions:
        if action.get("action") != "place_hosted_family":
            continue
        parameters = action.get("parameters", {})
        if not isinstance(parameters, dict) or parameters.get("category") != "Window":
            continue
        opening_id = str(parameters.get("opening_action_id") or "")
        if opening_id:
            family_by_opening_id[opening_id] = action

    for action in window_openings:
        parameters = action.get("parameters", {})
        opening = parameters.get("opening", {})
        if not isinstance(opening, dict):
            continue
        corners = opening.get("corner_points")
        if (
            not isinstance(corners, list)
            or len(corners) != 2
            or not all(isinstance(point, list) and len(point) >= 3 for point in corners)
        ):
            continue
        old_sill = opening.get("base_or_sill_m")
        if not isinstance(old_sill, (int, float)) or not math.isfinite(float(old_sill)):
            continue
        head_z = float(corners[1][2])
        floor_z = float(corners[0][2]) - float(old_sill)
        lower_z = floor_z + aligned_sill
        new_height = _floor_to_step(head_z - lower_z, 0.05)
        if new_height < 0.35:
            continue
        upper_z = lower_z + new_height
        corners[0][2] = lower_z
        corners[1][2] = upper_z
        opening["base_or_sill_m"] = aligned_sill
        opening["rounded_base_or_sill_m"] = aligned_sill
        opening["height_m"] = new_height
        opening["rounded_height_m"] = new_height
        opening["maximum_allowed_height_m"] = new_height
        opening["sill_alignment_status"] = "queue_average_sill"
        opening["height_constraint_status"] = "scan_head_preserved_after_queue_sill"

        family = family_by_opening_id.get(str(action.get("action_id") or ""))
        if family is None:
            continue
        match = family.get("parameters", {}).get("family_match", {})
        if not isinstance(match, dict):
            continue
        targets = match.get("rounded_target_dimensions_m")
        if isinstance(targets, list) and len(targets) >= 2:
            targets[1] = new_height
            width = float(targets[0])
            match["generated_type_name"] = _generated_type_name("window", width, new_height)
        match["estimated_sill_m"] = opening.get("estimated_sill_m", aligned_sill)
        match["maximum_allowed_height_m"] = new_height
        match["sill_alignment_status"] = "queue_average_sill"
        match["height_constraint_status"] = "scan_head_preserved_after_queue_sill"


def _round_to_step(value: float, step: float) -> float:
    return round(round(value / step) * step, 6)


def _floor_to_step(value: float, step: float) -> float:
    return math.floor((value / step) + 1e-9) * step


def _generated_type_name(kind: str, width_m: float, height_m: float) -> str:
    width_mm = int(round(width_m * 1000))
    height_mm = int(round(height_m * 1000))
    return f"ScanToBIM_{kind.title()}_{width_mm}x{height_mm}mm"


def _copy_dependent_action(
    action: dict[str, Any],
    room_id: str,
    kind: str,
    host_by_room_key: dict[tuple[str, str], tuple[str, str]],
) -> dict[str, Any] | None:
    parameters = action.get("parameters", {})
    if not isinstance(parameters, dict):
        return None
    original_host = str(parameters.get("host_key") or "")
    mapped = host_by_room_key.get((room_id, original_host))
    if mapped is None:
        return None
    canonical_action_id, canonical_host = mapped
    original_action_id = str(action.get("action_id") or kind)
    copied = json.loads(json.dumps(action))
    copied["action_id"] = _dependent_id(kind, room_id, original_action_id)
    copied["canonical_action_id"] = copied["action_id"]
    copied["superseded_action_ids"] = [f"{room_id}:{original_action_id}"]
    copied["source_ids"] = _dedupe_strings(copied.get("source_ids", []))
    copied_parameters = copied.setdefault("parameters", {})
    copied_parameters["host_key"] = canonical_host
    copied["continuity"] = {
        "canonical_action_id": copied["action_id"],
        "group_id": None,
        "source_candidate_ids": [f"{room_id}:{original_action_id}"],
        "superseded_action_ids": [f"{room_id}:{original_action_id}"],
        "rooms_involved": [room_id],
        "host_canonical_action_id": canonical_action_id,
        "axis_selection": None,
        "merge_rationale": "Dependent opening/family remapped to canonical wall host.",
    }
    return copied


def _canonical_wall_hosts(
    source_plans: list[tuple[Any, ...]],
    canonical_actions: list[dict[str, Any]],
) -> dict[tuple[str, str], tuple[str, str]]:
    original_host_by_candidate: dict[str, str] = {}
    for _, plan, _, _ in (_source_parts(item) for item in source_plans):
        room_id = str(plan.get("room_id") or "unknown_room")
        for action in plan.get("actions", []):
            if not isinstance(action, dict) or action.get("action") != "create_wall":
                continue
            parameters = action.get("parameters", {})
            if not isinstance(parameters, dict):
                parameters = {}
            action_id = str(action.get("action_id") or "")
            original_host_by_candidate[f"{room_id}:{action_id}"] = str(
                parameters.get("host_key") or action_id)

    mapping: dict[tuple[str, str], tuple[str, str]] = {}
    for canonical in canonical_actions:
        if canonical.get("action") != "create_wall":
            continue
        continuity = canonical.get("continuity", {})
        if not isinstance(continuity, dict):
            continue
        canonical_action_id = str(canonical.get("action_id") or "")
        canonical_host = str(
            canonical.get("parameters", {}).get("host_key")
            or canonical_action_id)
        candidate_ids = [
            str(item)
            for item in continuity.get("source_candidate_ids", [])
            if isinstance(item, str)
        ]
        for candidate_id in candidate_ids:
            if ":" not in candidate_id:
                continue
            room_id, _ = candidate_id.split(":", 1)
            original_host = original_host_by_candidate.get(candidate_id)
            if original_host:
                mapping[(room_id, original_host)] = (
                    canonical_action_id,
                    canonical_host)
    return mapping


def _components(edges: dict[str, set[str]]) -> list[set[str]]:
    seen: set[str] = set()
    components: list[set[str]] = []
    for node in sorted(edges):
        if node in seen:
            continue
        stack = [node]
        component: set[str] = set()
        while stack:
            current = stack.pop()
            if current in seen:
                continue
            seen.add(current)
            component.add(current)
            stack.extend(sorted(edges[current] - seen))
        components.append(component)
    return components


def _is_clique(component: set[str], edges: dict[str, set[str]]) -> bool:
    for node in component:
        if component - {node} - edges[node]:
            return False
    return True


def _group_checks(
    members: list[ContinuityCandidate],
    tolerances: dict[str, float],
) -> list[dict[str, Any]]:
    checks: list[dict[str, Any]] = []
    for index, left in enumerate(members):
        for right in members[index + 1:]:
            compatible, pair_checks, _ = _compatible(left, right, tolerances)
            checks.extend(pair_checks)
    return checks


def _evidence_strength(action: dict[str, Any], geometry: dict[str, Any]) -> float:
    confidence = action.get("confidence")
    if isinstance(confidence, (int, float)) and not isinstance(confidence, bool):
        return max(0.0, min(1.0, float(confidence)))
    evidence = action.get("parameters", {}).get("evidence", {})
    point_count = evidence.get("point_count") if isinstance(evidence, dict) else None
    if isinstance(point_count, (int, float)) and point_count > 0:
        return max(0.0, min(1.0, math.log10(float(point_count) + 1.0) / 5.0))
    return 0.5


def _canonical_id(category: str, members: list[ContinuityCandidate]) -> str:
    return f"canonical_{category}_{len(members)}_{_short_hash([m.candidate_id for m in members])}"


def _dependent_id(kind: str, room_id: str, action_id: str) -> str:
    safe_kind = "".join(ch if ch.isalnum() else "_" for ch in kind).strip("_") or "dependent"
    safe_room = "".join(ch if ch.isalnum() else "_" for ch in room_id).strip("_") or "room"
    safe_action = "".join(ch if ch.isalnum() else "_" for ch in action_id).strip("_") or "action"
    return f"canonical_{safe_kind}_{safe_room}_{safe_action}_{_short_hash([room_id, action_id, kind])}"


def _dedupe_strings(values: Any) -> list[str]:
    return list(
        dict.fromkeys(
            str(item)
            for item in values
            if isinstance(item, str) and item.strip()
        )
    )


def _strongest_member(members: list[ContinuityCandidate]) -> ContinuityCandidate:
    return sorted(
        members,
        key=lambda item: (-item.evidence_strength, item.candidate_id),
    )[0]


def _selected_elevation(
    members: list[ContinuityCandidate],
    tie_delta: float,
) -> float:
    elevations = [_profile_box(member.geometry)[2] for member in members]
    strengths = [member.evidence_strength for member in members]
    if max(strengths) - min(strengths) <= tie_delta:
        return sum(elevations) / len(elevations)
    return _profile_box(_strongest_member(members).geometry)[2]


def _canonical_centerline(
    members: list[ContinuityCandidate],
    tie_delta: float,
    geometry_selector=lambda geometry: geometry,
) -> tuple[str, list[list[float]]]:
    strongest = _strongest_member(members)
    ref = _line_data(geometry_selector(strongest.geometry))
    axis_selection = (
        "centered"
        if max(member.evidence_strength for member in members)
        - min(member.evidence_strength for member in members)
        <= tie_delta
        else "strongest_evidence"
    )
    origin = list(ref["origin"])
    if axis_selection == "centered":
        normal = ref["normal"]
        offsets = []
        for member in members:
            mid = _line_data(geometry_selector(member.geometry))["mid"]
            offsets.append(_dot2(_sub2(mid, ref["origin"]), normal))
        offset = sum(offsets) / len(offsets)
        origin[0] += normal[0] * offset
        origin[1] += normal[1] * offset

    intervals = []
    z_values = []
    for member in members:
        data = _line_data(geometry_selector(member.geometry))
        for point in (data["p0"], data["p1"]):
            intervals.append(_dot2(_sub2(point, origin), ref["dir"]))
            z_values.append(point[2])
    start = min(intervals)
    end = max(intervals)
    z = (
        sum(z_values) / len(z_values)
        if axis_selection == "centered"
        else (ref["p0"][2] + ref["p1"][2]) / 2.0
    )
    return axis_selection, [
        [origin[0] + ref["dir"][0] * start, origin[1] + ref["dir"][1] * start, z],
        [origin[0] + ref["dir"][0] * end, origin[1] + ref["dir"][1] * end, z],
    ]


def _linear_pair_metrics(
    left_geometry: dict[str, Any],
    right_geometry: dict[str, Any],
) -> tuple[float, float, float, float]:
    left = _line_data(left_geometry)
    right = _line_data(right_geometry)
    dot = abs(max(-1.0, min(1.0, _dot2(left["dir"], right["dir"]))))
    direction_delta = math.degrees(math.acos(dot))
    drift = abs(_dot2(_sub2(right["mid"], left["mid"]), left["normal"]))
    left_values = sorted(
        _dot2(_sub2(point, left["origin"]), left["dir"])
        for point in (left["p0"], left["p1"])
    )
    right_values = sorted(
        _dot2(_sub2(point, left["origin"]), left["dir"])
        for point in (right["p0"], right["p1"])
    )
    interval_gap = max(0.0, max(left_values[0], right_values[0]) - min(left_values[1], right_values[1]))
    left_z = (left["p0"][2] + left["p1"][2]) / 2.0
    right_z = (right["p0"][2] + right["p1"][2]) / 2.0
    return direction_delta, drift, interval_gap, abs(left_z - right_z)


def _wall_executable_geometry(geometry: dict[str, Any]) -> dict[str, Any]:
    location_line = str(geometry.get("location_line") or "").lower()
    if location_line != "finish_face_interior":
        return geometry

    thickness = geometry.get("thickness_m")
    if not _finite(thickness) or float(thickness) <= 0:
        return geometry

    centerline = geometry.get("centerline")
    if not (
        isinstance(centerline, list)
        and len(centerline) == 2
        and _valid_point(centerline[0])
        and _valid_point(centerline[1])
    ):
        return geometry

    interior_face_normal = geometry.get("interior_face_normal")
    if not (
        isinstance(interior_face_normal, list)
        and len(interior_face_normal) >= 2
        and _finite(interior_face_normal[0])
        and _finite(interior_face_normal[1])
    ):
        return geometry

    nx = float(interior_face_normal[0])
    ny = float(interior_face_normal[1])
    length = math.hypot(nx, ny)
    if length <= 1e-9:
        return geometry

    offset = float(thickness) / 2.0
    nx /= length
    ny /= length
    shifted = [
        [float(point[0]) - nx * offset, float(point[1]) - ny * offset, float(point[2])]
        for point in centerline
    ]
    executable = json.loads(json.dumps(geometry))
    executable["centerline"] = shifted
    executable["location_line"] = "centerline"
    return executable


def _line_data(geometry: dict[str, Any]) -> dict[str, Any]:
    centerline = geometry.get("centerline")
    if not (
        isinstance(centerline, list)
        and len(centerline) == 2
        and _valid_point(centerline[0])
        and _valid_point(centerline[1])
    ):
        raise ContinuityError("invalid_linear_geometry")
    p0 = [float(value) for value in centerline[0]]
    p1 = [float(value) for value in centerline[1]]
    dx = p1[0] - p0[0]
    dy = p1[1] - p0[1]
    length = math.hypot(dx, dy)
    if length <= 1e-9:
        raise ContinuityError("invalid_linear_geometry")
    direction = [dx / length, dy / length]
    if direction[0] < 0 or (abs(direction[0]) <= 1e-12 and direction[1] < 0):
        direction = [-direction[0], -direction[1]]
        p0, p1 = p1, p0
    return {
        "p0": p0,
        "p1": p1,
        "origin": [p0[0], p0[1]],
        "mid": [(p0[0] + p1[0]) / 2.0, (p0[1] + p1[1]) / 2.0],
        "dir": direction,
        "normal": [-direction[1], direction[0]],
    }


def _profile_box(geometry: dict[str, Any]) -> tuple[float, float, float, float, float, float]:
    bounds = geometry.get("profile_bounds")
    if not (
        isinstance(bounds, dict)
        and _valid_point(bounds.get("min"))
        and _valid_point(bounds.get("max"))
    ):
        raise ContinuityError("invalid_slab_geometry")
    mn = bounds["min"]
    mx = bounds["max"]
    elevation = geometry.get("elevation_m")
    z = float(elevation) if _finite(elevation) else float(mn[2])
    return (float(mn[0]), float(mn[1]), z, float(mx[0]), float(mx[1]), z)


def _geometry_number(geometry: dict[str, Any], key: str) -> float:
    value = geometry.get(key)
    if not _finite(value):
        return math.inf
    return float(value)


def _sub2(left: list[float], right: list[float]) -> list[float]:
    return [left[0] - right[0], left[1] - right[1]]


def _dot2(left: list[float], right: list[float]) -> float:
    return left[0] * right[0] + left[1] * right[1]


def _column_box(geometry: dict[str, Any]) -> tuple[float, float, float, float, float, float]:
    bounds = geometry.get("footprint_bounds")
    if isinstance(bounds, dict) and _valid_point(bounds.get("min")) and _valid_point(bounds.get("max")):
        mn = bounds["min"]
        mx = bounds["max"]
        return (float(mn[0]), float(mn[1]), float(mn[2]), float(mx[0]), float(mx[1]), float(mx[2]))
    center = geometry.get("center")
    section = geometry.get("rounded_section_m")
    base = geometry.get("base_elevation_m")
    top = geometry.get("top_elevation_m")
    if not (_valid_point(center) and isinstance(section, list) and len(section) == 2 and _finite(base) and _finite(top)):
        raise ContinuityError("invalid_column_geometry")
    half_x = float(section[0]) / 2.0
    half_y = float(section[1]) / 2.0
    return (
        float(center[0]) - half_x,
        float(center[1]) - half_y,
        float(base),
        float(center[0]) + half_x,
        float(center[1]) + half_y,
        float(top),
    )


def _xy_gap(
    left: tuple[float, float, float, float, float, float],
    right: tuple[float, float, float, float, float, float],
) -> float:
    dx = max(0.0, max(left[0], right[0]) - min(left[3], right[3]))
    dy = max(0.0, max(left[1], right[1]) - min(left[4], right[4]))
    return math.hypot(dx, dy)


def _vertical_overlap_ratio(
    left: tuple[float, float, float, float, float, float],
    right: tuple[float, float, float, float, float, float],
) -> float:
    overlap = max(0.0, min(left[5], right[5]) - max(left[2], right[2]))
    shorter = min(left[5] - left[2], right[5] - right[2])
    return 0.0 if shorter <= 0 else overlap / shorter


def _section_delta(left: dict[str, Any], right: dict[str, Any]) -> float:
    left_section = left.get("rounded_section_m")
    right_section = right.get("rounded_section_m")
    if not (
        isinstance(left_section, list)
        and isinstance(right_section, list)
        and len(left_section) == 2
        and len(right_section) == 2
    ):
        return math.inf
    return max(abs(float(left_section[0]) - float(right_section[0])), abs(float(left_section[1]) - float(right_section[1])))


def _max_section(geometries: Any) -> list[float]:
    sections = []
    for geometry in geometries:
        section = geometry.get("rounded_section_m")
        if isinstance(section, list) and len(section) == 2:
            sections.append([float(section[0]), float(section[1])])
    if not sections:
        return [0.0, 0.0]
    return [max(section[0] for section in sections), max(section[1] for section in sections)]


def _check(
    name: str,
    measured: float,
    threshold: float,
    *,
    minimum: bool = False,
) -> dict[str, Any]:
    passed = measured >= threshold if minimum else measured <= threshold
    return {
        "check": name,
        "measured": measured,
        "threshold": threshold,
        "passed": passed,
    }


def _reason(
    left: ContinuityCandidate,
    right: ContinuityCandidate,
    code: str,
    measured: float,
    threshold: float,
) -> dict[str, Any]:
    return {
        "candidate_ids": [left.candidate_id, right.candidate_id],
        "category": left.category,
        "reason_code": code,
        "reason": code.replace("_", " "),
        "measured_value": measured,
        "threshold_value": threshold,
    }


def _valid_matrix(value: Any) -> bool:
    return (
        isinstance(value, list)
        and len(value) == 16
        and all(_finite(item) for item in value)
        and abs(
            value[0] * (value[5] * value[10] - value[6] * value[9])
            - value[1] * (value[4] * value[10] - value[6] * value[8])
            + value[2] * (value[4] * value[9] - value[5] * value[8])
        ) > 1e-9
    )


def _valid_point(value: Any) -> bool:
    return isinstance(value, list) and len(value) == 3 and all(_finite(item) for item in value)


def _finite(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(float(value))


def _hash_json(value: Any) -> str:
    return hashlib.sha256(
        json.dumps(value, sort_keys=True, separators=(",", ":")).encode("utf-8")
    ).hexdigest()


def _short_hash(value: Any) -> str:
    return _hash_json(value)[:8]


def _source_parts(item: tuple[Any, ...]) -> tuple[Path, dict[str, Any], str, str | None]:
    if len(item) == 3:
        path, plan, identity = item
        return (Path(path) if path is not None else Path(str(plan.get("room_id") or "unknown_room")), plan, identity, None)
    if len(item) == 4:
        path, plan, identity, entry_id = item
        return (Path(path) if path is not None else Path(str(plan.get("room_id") or "unknown_room")), plan, identity, entry_id)
    raise ContinuityError("Source plan tuples must contain path, plan, identity, and optional entry_id.")


def _queue_manifest_summary(queue: dict[str, Any] | None, queue_identity: str | None) -> dict[str, Any] | None:
    if not isinstance(queue, dict):
        return None
    return {
        "queue_id": queue.get("queue_id"),
        "queue_identity": queue_identity,
        "entry_count": len(queue.get("entries", [])) if isinstance(queue.get("entries"), list) else 0,
    }


def _approval_summary(plan: dict[str, Any]) -> dict[str, int]:
    approved = 0
    rejected = 0
    pending_required = 0
    for action in plan.get("actions", []):
        if not isinstance(action, dict):
            continue
        approval = action.get("parameters", {}).get("approval", {})
        if not isinstance(approval, dict):
            continue
        state = approval.get("state")
        if state == "approved":
            approved += 1
        elif state == "rejected":
            rejected += 1
        elif approval.get("required") is True:
            pending_required += 1
    return {
        "approved": approved,
        "rejected": rejected,
        "pending_required": pending_required,
    }


def _queue_entry_eligibility(plan: dict[str, Any], approval_summary: dict[str, int]) -> str:
    if approval_summary["pending_required"] > 0:
        return "incomplete_review"
    coordinate_status = plan.get("coordinate_status", {})
    if not isinstance(coordinate_status, dict):
        return "unsafe_coordinates"
    if coordinate_status.get("status") == "missing":
        return "unsafe_coordinates"
    if not _valid_matrix(coordinate_status.get("local_to_project")):
        return "unsafe_coordinates"
    return "eligible"


def _queue_diagnostic(entry_id: str | None, code: str, message: str) -> dict[str, Any]:
    return {
        "entry_id": entry_id,
        "severity": "error",
        "code": code,
        "message": message,
    }


def _file_identity(path: Path | None) -> str | None:
    if path is None:
        return None
    try:
        return hashlib.sha256(path.read_bytes()).hexdigest()
    except OSError:
        return None


def _utc_now() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z")


def _default_output_path(first_plan: Path) -> Path:
    suffix = "_normalized_room_shell_plan.json"
    if first_plan.name.endswith(suffix):
        return first_plan.with_name(
            first_plan.name[: -len(suffix)] + "_continuity_resolved_plan.json"
        )
    queue_suffix = "_continuity_draw_queue.json"
    if first_plan.name.endswith(queue_suffix):
        return first_plan.with_name(
            first_plan.name[: -len(queue_suffix)] + "_continuity_resolved_plan.json"
        )
    return first_plan.with_name(f"{first_plan.stem}_continuity_resolved_plan.json")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--normalized-plan",
        action="append",
        type=Path,
        help="Path to a *_normalized_room_shell_plan.json artifact.",
    )
    parser.add_argument("--create-queue", type=Path, help="Write a continuity draw queue manifest to this path.")
    parser.add_argument("--queue", type=Path, help="Resolve continuity from an existing draw queue manifest.")
    parser.add_argument("--project-context", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument(
        "--tolerance",
        action="append",
        metavar="KEY=VALUE",
        help="Override a continuity tolerance; may be supplied multiple times.",
    )
    args = parser.parse_args()
    try:
        if args.create_queue is not None:
            output = write_queue_manifest(
                args.normalized_plan or [],
                project_context_path=args.project_context,
                output_path=args.create_queue,
            )
        else:
            output = write_continuity_plan(
                args.normalized_plan,
                queue_path=args.queue,
                project_context_path=args.project_context,
                output_path=args.output,
                tolerance_overrides=_parse_tolerance_overrides(args.tolerance),
            )
    except ContinuityError as exc:
        parser.error(str(exc))
    print(output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
