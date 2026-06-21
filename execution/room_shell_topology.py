"""Build a deterministic, approval-gated room shell from Revit handoff artifacts."""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Iterable


SCHEMA_VERSION = "1.1"
ARTIFACT_TYPE = "normalized_room_shell_plan"
DEFAULT_TOLERANCES = {
    "closure_m": 0.05,
    "vertical_bound_m": 0.02,
    "orthogonality_deg": 5.0,
    "side_assignment_m": 0.25,
    "minimum_wall_span_m": 0.80,
    "opening_host_m": 0.35,
    "opening_corner_clearance_m": 0.15,
    "opening_overlap_m": 0.05,
    "column_grouping_distance_m": 0.10,
    "column_vertical_overlap_ratio": 0.60,
    "window_rounding_m": 0.05,
    "window_sill_rounding_m": 0.05,
    "window_preferred_sill_m": 0.90,
    "window_preferred_height_m": 1.60,
    "window_min_sill_m": 0.60,
    "window_max_sill_m": 1.80,
    "window_head_clearance_m": 0.02,
    "door_rounding_m": 0.10,
    "door_frame_width_allowance_m": 0.075,
    "door_beam_head_clearance_m": 0.015,
    "door_beam_plan_clearance_m": 0.10,
    "structural_section_rounding_m": 0.05,
    "beam_unobserved_depth_m": 0.30,
    "type_dimension_verify_m": 0.005,
    "element_consolidation_overlap_m": 0.02,
    "relationship_face_snap_m": 0.75,
    "relationship_min_overlap_m": 0.05,
}


class TopologyValidationError(ValueError):
    """Raised when no trusted normalized room shell can be produced."""


@dataclass(frozen=True)
class Bounds:
    minimum: tuple[float, float, float]
    maximum: tuple[float, float, float]

    @property
    def width(self) -> float:
        return self.maximum[0] - self.minimum[0]

    @property
    def depth(self) -> float:
        return self.maximum[1] - self.minimum[1]

    @property
    def height(self) -> float:
        return self.maximum[2] - self.minimum[2]

    @property
    def center(self) -> tuple[float, float, float]:
        return tuple(
            (self.minimum[index] + self.maximum[index]) / 2.0
            for index in range(3)
        )


def build_normalized_plan(
    action_plan: dict[str, Any],
    review_handoff: dict[str, Any],
    *,
    action_plan_path: str,
    review_handoff_path: str,
    action_plan_identity: str,
    review_handoff_identity: str,
    overrides: dict[str, float | None] | None = None,
    project_context: dict[str, Any] | None = None,
) -> dict[str, Any]:
    _validate_envelopes(action_plan, review_handoff)
    candidates = review_handoff["candidates"]
    by_source = _candidate_index(candidates)
    _validate_action_sources(action_plan, by_source)
    tolerances = _effective_tolerances(
        review_handoff,
        project_context=project_context,
        overrides=overrides or {},
    )

    floors = _candidates_by_category(candidates, "Floor")
    ceilings = _candidates_by_category(candidates, "Ceiling")
    if not floors or not ceilings:
        raise TopologyValidationError(
            "One floor and one ceiling candidate are required."
        )
    floor = _select_dominant(
        floors,
        ambiguity_tolerance=tolerances["vertical_bound_m"],
        surface_name="floor",
    )
    ceiling = _select_dominant(
        ceilings,
        ambiguity_tolerance=tolerances["vertical_bound_m"],
        surface_name="ceiling",
    )
    floor_bounds = _candidate_bounds(floor)
    ceiling_bounds = _candidate_bounds(ceiling)
    _validate_surface_orientation(
        floor,
        tolerances["orthogonality_deg"],
        "floor",
    )
    _validate_surface_orientation(
        ceiling,
        tolerances["orthogonality_deg"],
        "ceiling",
    )
    base = _candidate_face_elevation(floor, "floor", floor_bounds)
    top = _candidate_face_elevation(ceiling, "ceiling", ceiling_bounds)
    if top - base <= tolerances["vertical_bound_m"]:
        raise TopologyValidationError(
            "Dominant ceiling must be above the dominant floor."
        )
    footprint = _shared_footprint(floor_bounds, ceiling_bounds)
    if (
        footprint["max_x"] - footprint["min_x"]
        < tolerances["minimum_wall_span_m"]
        or footprint["max_y"] - footprint["min_y"]
        < tolerances["minimum_wall_span_m"]
    ):
        raise TopologyValidationError("Shared floor/ceiling footprint is too small.")

    level = _candidate_revit(floor).get("level") or "Level 1"
    level_elevation = _resolve_level_elevation(
        review_handoff, project_context, level
    )
    wall_actions, wall_hosts = _build_walls(
        candidates,
        footprint=footprint,
        base=base,
        top=top,
        level=level,
        level_elevation=level_elevation,
        tolerances=tolerances,
    )
    _validate_shell_topology(wall_actions, tolerances)
    surface_actions = [
        _surface_action(
            floor,
            "create_floor",
            base,
            level,
            level_elevation,
            footprint,
            project_context,
        ),
        _surface_action(
            ceiling,
            "create_ceiling",
            top,
            level,
            level_elevation,
            footprint,
            project_context,
        ),
    ]
    opening_actions, opening_review_items = _build_openings(
        candidates,
        wall_hosts=wall_hosts,
        base=base,
        top=top,
        level=level,
        tolerances=tolerances,
    )
    structural_actions, structural_review_items = _build_structural_actions(
        candidates,
        base_elevation=base,
        ceiling_elevation=top,
        level=level,
        tolerances=tolerances,
        project_context=project_context,
    )
    opening_actions, door_beam_review_items = _apply_door_beam_constraints(
        opening_actions,
        structural_actions,
        tolerances,
    )
    relationship_review_items = _apply_relationship_cleanup(
        wall_actions,
        structural_actions,
        tolerances,
    )
    actions = [
        surface_actions[0],
        *wall_actions,
        *opening_actions,
        *structural_actions,
        surface_actions[1],
    ]
    actions, consolidations = _consolidate_actions(
        actions,
        tolerances["element_consolidation_overlap_m"],
    )
    review_items = [
        {
            "action_id": item["action_id"],
            "item_kind": (
                "wall" if item["action"] == "create_wall" else "opening"
            ),
            "reason": item["reason"],
            "source_ids": item.get("source_ids", []),
            "confidence": float(item.get("confidence", 0.0)),
            "provenance": item.get("parameters", {}).get("provenance"),
            "host_key": item.get("parameters", {}).get("host_key"),
            "approval": item["parameters"]["approval"],
        }
        for item in actions
        if item.get("parameters", {}).get("approval", {}).get("required")
    ]
    diagnostics = [
        *opening_review_items,
        *door_beam_review_items,
        *structural_review_items,
        *relationship_review_items,
        *_partial_partition_review_items(candidates),
    ]
    approval_count = sum(
        1
        for item in review_items
        if item.get("approval", {}).get("required")
    )
    review_only_count = len(diagnostics)
    room_id = _room_id(action_plan_path)
    coordinate_status = _canonical_coordinate_status(
        action_plan.get("coordinate_status"),
        review_handoff,
        project_context,
    )
    return {
        "schema_version": SCHEMA_VERSION,
        "artifact_type": ARTIFACT_TYPE,
        "source_action_plan": action_plan_path,
        "source_action_plan_identity": action_plan_identity,
        "source_review_handoff": review_handoff_path,
        "source_review_handoff_identity": review_handoff_identity,
        "room_id": room_id,
        "message_to_user": (
            f"Prepared an orthogonal floor-to-ceiling shell for {room_id}. "
            f"{approval_count} item(s) require approval and "
            f"{review_only_count} item(s) are review-only."
        ),
        "needs_user_confirmation": True,
        "coordinate_status": coordinate_status,
        "effective_tolerances": tolerances,
        "dominant_surfaces": {
            "floor_action_id": surface_actions[0]["action_id"],
            "ceiling_action_id": surface_actions[1]["action_id"],
            "floor_elevation_m": base,
            "ceiling_elevation_m": top,
            "resolved_level": level,
            "resolved_level_elevation_m": level_elevation,
            "height_m": top - base,
        },
        "footprint": _footprint_payload(footprint),
        "actions": actions,
        "review_items": review_items,
        "diagnostics": diagnostics,
        "consolidations": consolidations,
        "warnings": [],
    }


def write_normalized_plan(
    action_plan_path: Path,
    review_handoff_path: Path,
    *,
    output_path: Path | None = None,
    project_context_path: Path | None = None,
    overrides: dict[str, float | None] | None = None,
) -> Path:
    action_bytes = _read_bytes(action_plan_path, "Action plan")
    review_bytes = _read_bytes(review_handoff_path, "Review handoff")
    action_plan = _load_object(action_bytes, action_plan_path)
    review_handoff = _load_object(review_bytes, review_handoff_path)
    project_context = None
    if project_context_path is not None:
        project_context = _load_object(
            _read_bytes(project_context_path, "Project context"),
            project_context_path,
        )
    result = build_normalized_plan(
        action_plan,
        review_handoff,
        action_plan_path=str(action_plan_path),
        review_handoff_path=str(review_handoff_path),
        action_plan_identity=hashlib.sha256(action_bytes).hexdigest(),
        review_handoff_identity=hashlib.sha256(review_bytes).hexdigest(),
        overrides=overrides,
        project_context=project_context,
    )
    destination = output_path or _default_output(action_plan_path)
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(
        json.dumps(result, indent=2, sort_keys=True) + "\n",
        encoding="utf-8",
    )
    return destination


def _validate_envelopes(
    action_plan: dict[str, Any],
    review_handoff: dict[str, Any],
) -> None:
    if action_plan.get("artifact_type") != "ai_revit_action_plan":
        raise TopologyValidationError(
            "Expected artifact_type 'ai_revit_action_plan'."
        )
    if not action_plan.get("schema_version"):
        raise TopologyValidationError("Action plan schema_version is required.")
    if action_plan.get("needs_user_confirmation") is not True:
        raise TopologyValidationError("Action plan must require confirmation.")
    if not isinstance(action_plan.get("actions"), list):
        raise TopologyValidationError("Action plan actions must be an array.")
    if review_handoff.get("artifact_type") != "ai_revit_review_handoff":
        raise TopologyValidationError(
            "Expected artifact_type 'ai_revit_review_handoff'."
        )
    if not review_handoff.get("schema_version"):
        raise TopologyValidationError("Review handoff schema_version is required.")
    if not isinstance(review_handoff.get("candidates"), list):
        raise TopologyValidationError("Review handoff candidates must be an array.")


def _candidate_index(candidates: list[Any]) -> dict[str, dict[str, Any]]:
    result: dict[str, dict[str, Any]] = {}
    for candidate in candidates:
        if not isinstance(candidate, dict):
            raise TopologyValidationError("Every review candidate must be an object.")
        sources = _candidate_sources(candidate)
        if not sources:
            raise TopologyValidationError("Every review candidate needs source IDs.")
        for source in sources:
            if source in result:
                raise TopologyValidationError(
                    f"Review source ID '{source}' belongs to multiple candidates."
                )
            result[source] = candidate
    return result


def _validate_action_sources(
    action_plan: dict[str, Any],
    candidate_by_source: dict[str, dict[str, Any]],
) -> None:
    unknown = sorted(
        {
            source
            for action in action_plan["actions"]
            if isinstance(action, dict)
            for source in action.get("source_ids", [])
            if source not in candidate_by_source
        }
    )
    if unknown:
        raise TopologyValidationError(
            "Action plan contains source IDs absent from review handoff: "
            + ", ".join(unknown)
        )


def _effective_tolerances(
    review_handoff: dict[str, Any],
    *,
    project_context: dict[str, Any] | None,
    overrides: dict[str, float | None],
) -> dict[str, float]:
    values = dict(DEFAULT_TOLERANCES)
    embedded = review_handoff.get("project_context", {})
    if isinstance(embedded, dict):
        values.update(_numeric_values(embedded.get("topology_tolerances", {})))
    if isinstance(project_context, dict):
        values.update(_numeric_values(project_context.get("topology_tolerances", {})))
    values.update({key: value for key, value in overrides.items() if value is not None})
    for key, value in values.items():
        if not isinstance(value, (int, float)) or isinstance(value, bool):
            raise TopologyValidationError(f"{key} must be numeric.")
        value = float(value)
        if not math.isfinite(value) or value <= 0:
            raise TopologyValidationError(f"{key} must be finite and positive.")
        if key == "orthogonality_deg" and value > 45:
            raise TopologyValidationError(
                "orthogonality_deg must be in (0, 45]."
            )
        values[key] = value
    return values


def _numeric_values(value: Any) -> dict[str, float]:
    if not isinstance(value, dict):
        return {}
    return {
        key: float(item)
        for key, item in value.items()
        if key in DEFAULT_TOLERANCES and isinstance(item, (int, float))
    }


def _build_walls(
    candidates: list[dict[str, Any]],
    *,
    footprint: dict[str, float],
    base: float,
    top: float,
    level: str,
    level_elevation: float,
    tolerances: dict[str, float],
) -> tuple[list[dict[str, Any]], dict[str, dict[str, Any]]]:
    wall_candidates = _candidates_by_category(candidates, "Wall")
    wall_candidates = [
        candidate
        for candidate in wall_candidates
        if not _is_partial_height_partition(candidate)
    ]
    beam_candidates = _candidates_by_category(candidates, "Beam")
    sides = _side_definitions(footprint, base)
    assigned: dict[str, list[dict[str, Any]]] = {key: [] for key in sides}
    for candidate in wall_candidates:
        bounds = _candidate_bounds(candidate)
        side = _assign_side(bounds, sides, tolerances["side_assignment_m"])
        if side is not None:
            assigned[side].append(candidate)
    missing_sides = [
        side_name
        for side_name, supporting in assigned.items()
        if not supporting
    ]
    beam_support = _beam_supported_sides(
        beam_candidates,
        list(sides),
        sides,
        tolerances,
    )
    unsupported_sides = [
        side for side in missing_sides if side not in beam_support
    ]
    if len(unsupported_sides) > 1:
        raise TopologyValidationError(
            "Room shell has more than one unsupported boundary side: "
            + ", ".join(unsupported_sides)
        )
    if beam_support:
        footprint = _apply_beam_aligned_footprint(
            footprint,
            assigned,
            beam_support,
        )
        sides = _side_definitions(footprint, base)

    profile_replacements = _profile_shell_replacements(
        wall_candidates,
        sides,
        base=base,
        top=top,
        tolerances=tolerances,
    )

    actions: list[dict[str, Any]] = []
    hosts: dict[str, dict[str, Any]] = {}
    for side_name, line in sides.items():
        if side_name in profile_replacements:
            for index, segment in enumerate(profile_replacements[side_name], start=1):
                action = _profile_wall_action(
                    segment,
                    side_name=side_name,
                    index=index,
                    base=base,
                    top=top,
                    level=level,
                    level_elevation=level_elevation,
                )
                actions.append(action)
                hosts[action["parameters"]["host_key"]] = action
            continue
        wall_supporting = assigned[side_name]
        beam_supporting = beam_support.get(side_name, [])
        supporting = wall_supporting or beam_supporting
        inferred = len(wall_supporting) == 0 and len(beam_supporting) == 0
        beam_supported = len(wall_supporting) == 0 and len(beam_supporting) > 0
        source_ids = list(
            dict.fromkeys(
                source
                for candidate in supporting
                for source in _candidate_sources(candidate)
            )
        )
        if inferred:
            source_ids = list(
                dict.fromkeys(
                    _candidate_sources(_select_dominant(_candidates_by_category(candidates, "Floor")))
                    + _candidate_sources(_select_dominant(_candidates_by_category(candidates, "Ceiling")))
                )
            )
        if beam_supported:
            provenance = "beam_supported"
        else:
            provenance = "inferred" if inferred else _wall_provenance(wall_supporting, line)
        action_id = f"shell_wall_{side_name}"
        host_key = f"wall:{side_name}"
        confidence = (
            min(float(item.get("confidence", 0.0)) for item in supporting)
            if supporting
            else 0.65
        )
        thickness = _wall_thickness(wall_supporting)
        interior_normal = _interior_wall_normal(side_name)
        action = {
            "action_id": action_id,
            "action": "create_wall",
            "source_ids": source_ids,
            "confidence": confidence,
            "reason": (
                "Boundary side inferred from dominant surfaces and adjacent sides."
                if inferred
                else "Boundary side anchored by beam evidence along the room edge."
                if beam_supported
                else "Observed wall normalized to the closed room footprint."
            ),
            "parameters": {
                "candidate_id": action_id,
                "category": "Wall",
                "rule_status": (
                    "inferred_shell_wall"
                    if inferred
                    else "beam_supported_shell_wall"
                    if beam_supported
                    else "normalized_shell_wall"
                ),
                "host_key": host_key,
                "provenance": provenance,
                "required_for_closure": True,
                "approval": {
                    "required": inferred,
                    "state": "pending" if inferred else "approved",
                },
                "observed_geometry": [
                    _candidate_observed_geometry(item) for item in supporting
                ],
                "revit": {
                    "target_category": "Walls",
                    "target_type": _first_target_type(supporting, "Basic Wall"),
                    "level": level,
                    "base_offset_m": base - level_elevation,
                },
                "geometry_for_revit": {
                    "kind": "normalized_shell_wall",
                    "centerline": line,
                    "location_line": "finish_face_interior",
                    "observed_face": "interior_finish",
                    "interior_face_normal": list(interior_normal),
                    "height_m": top - base,
                    "thickness_m": thickness,
                },
                "projection": {"mode": "use_normalized_wall_centerline"},
            },
        }
        actions.append(action)
        hosts[host_key] = action
    return actions, hosts


def _build_openings(
    candidates: list[dict[str, Any]],
    *,
    wall_hosts: dict[str, dict[str, Any]],
    base: float,
    top: float,
    level: str,
    tolerances: dict[str, float],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    result: list[dict[str, Any]] = []
    review_items: list[dict[str, Any]] = []
    observations: list[dict[str, Any]] = []
    for candidate in candidates:
        category = str(candidate.get("category", "")).lower()
        evidence = candidate.get("evidence", {})
        opening_kind = str(
            evidence.get("opening_kind", category) if isinstance(evidence, dict) else category
        ).lower()
        if opening_kind not in {"door", "window"}:
            continue
        try:
            if (
                opening_kind == "door"
                and isinstance(evidence, dict)
                and evidence.get("door_gap_status") == "ambiguous"
            ):
                raise TopologyValidationError(
                    "Open door leaf has ambiguous swing direction; adjust the "
                    "opening in topology review."
                )
            bounds = _candidate_bounds(candidate)
            evidence_bounds = _opening_evidence_bounds(
                candidate,
                bounds,
                opening_kind,
            )
            host_tolerance = (
                max(
                    tolerances["opening_host_m"],
                    tolerances["relationship_face_snap_m"],
                )
                if opening_kind == "window"
                else tolerances["opening_host_m"]
            )
            host_key = _nearest_host(
                evidence_bounds,
                wall_hosts,
                host_tolerance,
                prefer_parallel_extent=opening_kind == "window",
            )
            if (
                opening_kind == "door"
                and bounds.minimum[2] - base > tolerances["opening_host_m"]
            ):
                raise TopologyValidationError(
                    "Door observation does not have credible floor contact."
                )
        except TopologyValidationError as exc:
            review_items.append(
                _opening_review_item(candidate, opening_kind, str(exc))
            )
            continue
        observations.append(
            {
                "candidate": candidate,
                "kind": opening_kind,
                "host_key": host_key,
                "bounds": evidence_bounds,
                "provenance": (
                    evidence.get("opening_provenance")
                    if isinstance(evidence, dict)
                    else None
                ),
            }
        )

    opening_groups = _group_opening_observations(
        observations,
        wall_hosts,
        tolerances["opening_host_m"],
    )
    aligned_window_sill = _aligned_window_sill(
        opening_groups,
        wall_hosts=wall_hosts,
        base=base,
        top=top,
        tolerances=tolerances,
    )

    for group in opening_groups:
        candidate = max(
            (item["candidate"] for item in group),
            key=lambda item: float(item.get("confidence", 0.0)),
        )
        opening_kind = group[0]["kind"]
        host_key = group[0]["host_key"]
        opening_provenance = next(
            (
                str(item["provenance"])
                for item in group
                if item.get("provenance")
            ),
            "projected_open_leaf" if opening_kind == "door" else "window_occlusion",
        )
        line = wall_hosts[host_key]["parameters"]["geometry_for_revit"]["centerline"]
        grouped_bounds = _bounds_envelope(item["bounds"] for item in group)
        sources = list(
            dict.fromkeys(
                source
                for item in group
                for source in _candidate_sources(item["candidate"])
            )
        )
        try:
            _validate_opening_observation(
                grouped_bounds,
                line=line,
                kind=opening_kind,
            )
            opening = _opening_rectangle(
                grouped_bounds,
                line=line,
                kind=opening_kind,
                base=base,
                top=top,
                corner_clearance=tolerances["opening_corner_clearance_m"],
            )
            _validate_opening_dimensions(opening, kind=opening_kind)
            estimated_width = opening["width_m"]
            estimated_height = opening["height_m"]
            estimated_sill = opening["base_or_sill_m"]
            rounding = tolerances[
                "door_rounding_m"
                if opening_kind == "door"
                else "window_rounding_m"
            ]
            rounded_width = _round_to_step(estimated_width, rounding)
            rounded_height = _round_to_step(estimated_height, rounding)
            if opening_kind == "window":
                _normalize_window_opening(
                    opening,
                    base=base,
                    top=top,
                    tolerances=tolerances,
                    aligned_sill_m=aligned_window_sill,
                )
                rounded_height = opening["rounded_height_m"]
            family_target_width = (
                rounded_width + tolerances["door_frame_width_allowance_m"]
                if opening_kind == "door"
                else rounded_width
            )
            opening.update(
                {
                    "estimated_width_m": estimated_width,
                    "estimated_height_m": estimated_height,
                    "estimated_sill_m": estimated_sill,
                    "rounded_width_m": rounded_width,
                    "rounded_height_m": rounded_height,
                }
            )
            if opening_kind == "window":
                opening["rounded_base_or_sill_m"] = opening["base_or_sill_m"]
        except TopologyValidationError as exc:
            review_item = _opening_review_item(candidate, opening_kind, str(exc))
            review_item["source_ids"] = sources
            review_item["host_key"] = host_key
            review_items.append(review_item)
            continue
        action_id = f"opening_{_safe_id(candidate)}"
        result.append(
            {
                "action_id": action_id,
                "action": "create_wall_opening",
                "source_ids": sources,
                "confidence": float(candidate.get("confidence", 0.0)),
                "reason": (
                    "Door opening resolved from wall-gap evidence."
                    if opening_kind == "door"
                    and opening_provenance != "projected_open_leaf"
                    else "Open door observation projected to a completed host wall."
                    if opening_kind == "door"
                    else "Window observation projected to a completed host wall."
                ),
                "parameters": {
                    "candidate_id": action_id,
                    "category": f"{opening_kind.title()}Opening",
                    "rule_status": "inferred_opening_candidate",
                    "host_key": host_key,
                    "provenance": opening_provenance,
                    "approval": {"required": True, "state": "pending"},
                    "opening": opening,
                    "fallback": {
                        "allow_raw_opening": True,
                        "raw_opening_approved": False,
                        "authorized_by_candidate_approval": True,
                    },
                    "revit": {"level": level},
                },
            }
        )
        result.append(
            {
                "action_id": f"family_{_safe_id(candidate)}",
                "action": "place_hosted_family",
                "source_ids": sources,
                "confidence": float(candidate.get("confidence", 0.0)),
                "reason": "Optional hosted family for approved opening.",
                "parameters": {
                    "candidate_id": f"family_{_safe_id(candidate)}",
                    "category": opening_kind.title(),
                    "opening_action_id": action_id,
                    "host_key": host_key,
                    "family_category": (
                        "Doors" if opening_kind == "door" else "Windows"
                    ),
                    "requested_family": None,
                    "requested_type": None,
                    "execution_state": "ready",
                    "realization": "hosted_family",
                    "family_match": {
                        "mode": "reuse_match_or_duplicate",
                        "estimated_width_m": opening["width_m"],
                        "estimated_height_m": opening["height_m"],
                        "estimated_sill_m": opening["base_or_sill_m"],
                        "estimated_dimensions_m": [
                            opening["estimated_width_m"],
                            opening["estimated_height_m"],
                        ],
                        "rounded_target_dimensions_m": [
                            family_target_width,
                            opening["rounded_height_m"],
                        ],
                        "generated_type_name": _generated_type_name(
                            opening_kind,
                            family_target_width,
                            opening["rounded_height_m"],
                        ),
                        "verification_tolerance_m": tolerances[
                            "type_dimension_verify_m"
                        ],
                        "selected_family": None,
                        "selected_type": None,
                        "selected_width_m": None,
                        "selected_height_m": None,
                        "match_score": None,
                        "status": "pending_revit_catalog",
                        **(
                            {
                                "maximum_allowed_height_m": opening[
                                    "maximum_allowed_height_m"
                                ],
                                "head_clearance_m": opening["head_clearance_m"],
                                "height_constraint_status": opening[
                                    "height_constraint_status"
                                ],
                                "sill_alignment_status": opening[
                                    "sill_alignment_status"
                                ],
                            }
                            if opening_kind == "window"
                            else {}
                        ),
                    },
                    "revit": {"level": level},
                },
            }
        )
    overlapping = _overlapping_opening_ids(
        result,
        tolerances["opening_overlap_m"],
    )
    if overlapping:
        opening_by_id = {
            action["action_id"]: action
            for action in result
            if action["action"] == "create_wall_opening"
        }
        losers = _overlapping_opening_losers(
            list(opening_by_id.values()),
            tolerances["opening_overlap_m"],
        )
        for action_id, winner_id in sorted(losers.items()):
            action = opening_by_id[action_id]
            review_items.append(
                {
                    "action_id": f"review_{action_id}",
                    "item_kind": "opening",
                    "reason": (
                        "Duplicate opening overlaps a stronger candidate on the "
                        f"same host wall; retained {winner_id}."
                    ),
                    "source_ids": action["source_ids"],
                    "confidence": float(action.get("confidence", 0.0)),
                    "provenance": action.get("parameters", {}).get("provenance"),
                    "host_key": action.get("parameters", {}).get("host_key"),
                    "approval": {
                        "required": False,
                        "state": "review_only",
                    },
                }
            )
        result = [
            action
            for action in result
            if (
                action["action_id"] not in losers
                and action.get("parameters", {}).get("opening_action_id")
                not in losers
            )
        ]
    return result, review_items


def _round_to_step(value: float, step: float) -> float:
    if not math.isfinite(value) or not math.isfinite(step) or step <= 0:
        raise TopologyValidationError("Rounding values must be finite and positive.")
    return round(math.floor(value / step + 0.5) * step, 9)


def _generated_type_name(
    category: str,
    first_dimension_m: float,
    second_dimension_m: float,
) -> str:
    label = {
        "door": "Door",
        "window": "Window",
        "column": "Column",
        "beam": "ConcreteRectBeam",
    }.get(category.lower(), category.title())
    return (
        f"ScanToBIM_{label}_"
        f"{int(round(first_dimension_m * 1000))}x"
        f"{int(round(second_dimension_m * 1000))}mm"
    )


def _build_structural_actions(
    candidates: list[dict[str, Any]],
    *,
    base_elevation: float | None = None,
    ceiling_elevation: float,
    level: str,
    tolerances: dict[str, float],
    project_context: dict[str, Any] | None = None,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    actions: list[dict[str, Any]] = []
    diagnostics: list[dict[str, Any]] = []
    columns = _candidates_by_category(candidates, "Column")
    beams = _candidates_by_category(candidates, "Beam")
    for index, group in enumerate(
        _group_column_candidates(
            columns,
            tolerances["column_grouping_distance_m"],
            tolerances["column_vertical_overlap_ratio"],
        ),
        start=1,
    ):
        bounds = _bounds_envelope(_candidate_bounds(item) for item in group)
        width = bounds.width
        depth = bounds.depth
        if width <= 0 or depth <= 0 or bounds.height <= 0:
            diagnostics.append(
                _structural_review_item(group, "column", "invalid grouped envelope")
            )
            continue
        rounded = [
            _round_to_step(width, tolerances["structural_section_rounding_m"]),
            _round_to_step(depth, tolerances["structural_section_rounding_m"]),
        ]
        if any(value <= 0 for value in rounded):
            diagnostics.append(
                _structural_review_item(
                    group,
                    "column",
                    "section is thinner than the configured rounding resolution",
                )
            )
            continue
        column_base_elevation = _column_base_elevation_m(
            base_elevation,
            project_context,
        )
        if column_base_elevation is None:
            column_base_elevation = bounds.minimum[2]
        column_center = [
            bounds.center[0],
            bounds.center[1],
            (column_base_elevation + bounds.maximum[2]) / 2.0,
        ]
        actions.append(
            _structural_action(
                group,
                action_id=f"column_{index:02d}",
                action="create_column",
                category="StructuralColumn",
                level=level,
                geometry={
                    "kind": "column",
                    "center": column_center,
                    "base_elevation_m": column_base_elevation,
                    "top_elevation_m": bounds.maximum[2],
                    "height_m": max(0.0, bounds.maximum[2] - column_base_elevation),
                    "footprint_bounds": {
                        "min": [bounds.minimum[0], bounds.minimum[1], column_base_elevation],
                        "max": list(bounds.maximum),
                    },
                    "estimated_section_m": [width, depth],
                    "rounded_section_m": rounded,
                },
                rounded=rounded,
                tolerances=tolerances,
                project_context=project_context,
            )
        )
    for index, group in enumerate(
        _group_beam_candidates(
            beams,
            tolerances["column_grouping_distance_m"],
        ),
        start=1,
    ):
        bounds = _bounds_envelope(_candidate_bounds(item) for item in group)
        horizontal_x = bounds.width >= bounds.depth
        length = bounds.width if horizontal_x else bounds.depth
        section_width = bounds.depth if horizontal_x else bounds.width
        soffit_elevation = bounds.minimum[2]
        section_depth = ceiling_elevation - soffit_elevation
        max_beam_depth = _configured_structural_max_depth_m(
            project_context,
            "Beam",
        )
        if max_beam_depth is not None and max_beam_depth > 0:
            section_depth = min(section_depth, max_beam_depth)
        if length <= 0 or section_width <= 0:
            diagnostics.append(
                _structural_review_item(group, "beam", "invalid grouped envelope")
            )
            continue
        if section_depth <= tolerances["vertical_bound_m"]:
            diagnostics.append(
                _structural_review_item(
                    group,
                    "beam",
                    "detected beam soffit must be below the dominant ceiling",
                )
            )
            continue
        rounded = [
            _round_to_step(
                section_width,
                tolerances["structural_section_rounding_m"],
            ),
            _round_to_step(
                section_depth,
                tolerances["structural_section_rounding_m"],
            ),
        ]
        if rounded[0] <= 0:
            diagnostics.append(
                _structural_review_item(
                    group,
                    "beam",
                    "observed beam width is thinner than the configured rounding resolution",
                )
            )
            continue
        if rounded[1] <= 0:
            diagnostics.append(
                _structural_review_item(
                    group,
                    "beam",
                    "ceiling-connected beam depth is thinner than the configured rounding resolution",
                )
            )
            continue
        section_center_z = ceiling_elevation - rounded[1] / 2.0
        z = section_center_z + rounded[1] / 2.0
        centerline = (
            [[bounds.minimum[0], bounds.center[1], z],
             [bounds.maximum[0], bounds.center[1], z]]
            if horizontal_x
            else [[bounds.center[0], bounds.minimum[1], z],
                  [bounds.center[0], bounds.maximum[1], z]]
        )
        beam_action = _structural_action(
            group,
            action_id=f"beam_{index:02d}",
            action="create_beam",
            category="StructuralFraming",
            level=level,
            geometry={
                "kind": "beam",
                "centerline": centerline,
                "elevation_m": z,
                "length_m": length,
                "estimated_section_m": [section_width, section_depth],
                "rounded_section_m": rounded,
                "section_depth_inferred": True,
                "observed_soffit_elevation_m": soffit_elevation,
            },
            rounded=rounded,
            tolerances=tolerances,
            project_context=project_context,
        )
        beam_action["reason"] = (
            "Beam evidence supplies the soffit and width; the section extends "
            "upward to the dominant ceiling base."
        )
        beam_action["parameters"]["rule_status"] = "beam_soffit_to_ceiling"
        beam_action["parameters"]["provenance"] = "ceiling_connected_depth"
        actions.append(beam_action)
    return actions, diagnostics


def _apply_door_beam_constraints(
    opening_actions: list[dict[str, Any]],
    structural_actions: list[dict[str, Any]],
    tolerances: dict[str, float],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    beams = [
        action
        for action in structural_actions
        if action.get("action") == "create_beam"
    ]
    if not beams:
        return opening_actions, []

    family_by_opening = {
        action.get("parameters", {}).get("opening_action_id"): action
        for action in opening_actions
        if action.get("action") == "place_hosted_family"
    }
    remove_ids: set[str] = set()
    diagnostics: list[dict[str, Any]] = []
    for opening_action in opening_actions:
        parameters = opening_action.get("parameters", {})
        opening = parameters.get("opening", {})
        if (
            opening_action.get("action") != "create_wall_opening"
            or str(opening.get("kind", "")).lower() != "door"
        ):
            continue

        blocking_beams = [
            beam
            for beam in beams
            if _door_beam_plan_overlap(
                opening_action,
                beam,
                tolerances["door_beam_plan_clearance_m"],
            )
        ]
        if not blocking_beams:
            continue

        soffits = [
            (_beam_soffit_elevation(beam), beam)
            for beam in blocking_beams
        ]
        soffits = [item for item in soffits if item[0] is not None]
        if not soffits:
            continue
        soffit, controlling_beam = min(
            soffits,
            key=lambda item: (float(item[0]), item[1]["action_id"]),
        )
        soffit = float(soffit)
        corners = opening.get("corner_points", [])
        if len(corners) != 2 or any(len(point) != 3 for point in corners):
            continue
        bottom = min(float(corners[0][2]), float(corners[1][2]))
        maximum_height = (
            soffit
            - tolerances["door_beam_head_clearance_m"]
            - bottom
        )
        measured_height = float(opening.get("height_m", 0.0))
        blocking_source_ids = list(
            dict.fromkeys(
                source
                for beam in blocking_beams
                for source in beam.get("source_ids", [])
            )
        )
        family_action = family_by_opening.get(opening_action["action_id"])
        minimum_door_height = 1.80
        if (
            maximum_height < minimum_door_height
            or measured_height > maximum_height + tolerances["vertical_bound_m"]
            or family_action is None
        ):
            remove_ids.add(opening_action["action_id"])
            if family_action is not None:
                remove_ids.add(family_action["action_id"])
            diagnostics.append(
                {
                    "action_id": f"review_{opening_action['action_id']}_beam_clearance",
                    "item_kind": "opening",
                    "reason": (
                        "Door is review-only because its measured head cannot "
                        "fit below the controlling structural beam with the "
                        "configured clearance."
                    ),
                    "source_ids": opening_action.get("source_ids", []),
                    "blocking_source_ids": blocking_source_ids,
                    "confidence": float(opening_action.get("confidence", 0.0)),
                    "provenance": parameters.get("provenance"),
                    "host_key": parameters.get("host_key"),
                    "measured_height_m": measured_height,
                    "maximum_allowed_height_m": maximum_height,
                    "beam_soffit_elevation_m": soffit,
                    "head_clearance_m": tolerances["door_beam_head_clearance_m"],
                    "controlling_beam_action_id": controlling_beam["action_id"],
                    "approval": {"required": False, "state": "review_only"},
                }
            )
            continue

        family_match = family_action["parameters"]["family_match"]
        targets = family_match.get("rounded_target_dimensions_m", [])
        if len(targets) != 2:
            continue
        safe_target_height = _floor_to_step(
            maximum_height,
            tolerances["door_rounding_m"],
        )
        if safe_target_height < minimum_door_height:
            remove_ids.update(
                {opening_action["action_id"], family_action["action_id"]}
            )
            diagnostics.append(
                {
                    "action_id": f"review_{opening_action['action_id']}_beam_clearance",
                    "item_kind": "opening",
                    "reason": (
                        "Door is review-only because no standard rounded height "
                        "fits below the structural beam."
                    ),
                    "source_ids": opening_action.get("source_ids", []),
                    "blocking_source_ids": blocking_source_ids,
                    "confidence": float(opening_action.get("confidence", 0.0)),
                    "host_key": parameters.get("host_key"),
                    "maximum_allowed_height_m": maximum_height,
                    "approval": {"required": False, "state": "review_only"},
                }
            )
            continue

        constrained_target = min(float(targets[1]), safe_target_height)
        family_match["rounded_target_dimensions_m"][1] = constrained_target
        family_match["generated_type_name"] = _generated_type_name(
            "door",
            float(targets[0]),
            constrained_target,
        )
        family_match["maximum_allowed_height_m"] = maximum_height
        family_match["head_clearance_m"] = tolerances[
            "door_beam_head_clearance_m"
        ]
        family_match["height_constraint_status"] = "beam_head_clearance"
        family_match["height_constraint_source_ids"] = blocking_source_ids
        parameters["head_constraint"] = {
            "status": "beam_head_clearance",
            "maximum_allowed_height_m": maximum_height,
            "beam_soffit_elevation_m": soffit,
            "head_clearance_m": tolerances["door_beam_head_clearance_m"],
            "controlling_beam_action_id": controlling_beam["action_id"],
            "blocking_source_ids": blocking_source_ids,
        }

    return (
        [
            action
            for action in opening_actions
            if action.get("action_id") not in remove_ids
        ],
        diagnostics,
    )


def _door_beam_plan_overlap(
    opening_action: dict[str, Any],
    beam_action: dict[str, Any],
    clearance: float,
) -> bool:
    corners = opening_action.get("parameters", {}).get("opening", {}).get(
        "corner_points", []
    )
    geometry = beam_action.get("parameters", {}).get("geometry_for_revit", {})
    centerline = geometry.get("centerline", [])
    section = geometry.get("rounded_section_m", [])
    if (
        len(corners) != 2
        or any(len(point) != 3 for point in corners)
        or len(centerline) != 2
        or any(len(point) != 3 for point in centerline)
        or len(section) != 2
    ):
        return False
    beam_width = float(section[0])
    if beam_width <= 0:
        return False
    p0, p1 = centerline
    along_x = abs(float(p1[0]) - float(p0[0])) >= abs(
        float(p1[1]) - float(p0[1])
    )
    half_width = beam_width / 2.0
    if along_x:
        beam_min_x = min(float(p0[0]), float(p1[0])) - clearance
        beam_max_x = max(float(p0[0]), float(p1[0])) + clearance
        beam_min_y = min(float(p0[1]), float(p1[1])) - half_width - clearance
        beam_max_y = max(float(p0[1]), float(p1[1])) + half_width + clearance
    else:
        beam_min_x = min(float(p0[0]), float(p1[0])) - half_width - clearance
        beam_max_x = max(float(p0[0]), float(p1[0])) + half_width + clearance
        beam_min_y = min(float(p0[1]), float(p1[1])) - clearance
        beam_max_y = max(float(p0[1]), float(p1[1])) + clearance
    door_min_x = min(float(corners[0][0]), float(corners[1][0]))
    door_max_x = max(float(corners[0][0]), float(corners[1][0]))
    door_min_y = min(float(corners[0][1]), float(corners[1][1]))
    door_max_y = max(float(corners[0][1]), float(corners[1][1]))
    return (
        door_max_x >= beam_min_x
        and door_min_x <= beam_max_x
        and door_max_y >= beam_min_y
        and door_min_y <= beam_max_y
    )


def _beam_soffit_elevation(beam_action: dict[str, Any]) -> float | None:
    geometry = beam_action.get("parameters", {}).get("geometry_for_revit", {})
    observed = geometry.get("observed_soffit_elevation_m")
    if isinstance(observed, (int, float)) and math.isfinite(float(observed)):
        return float(observed)
    centerline = geometry.get("centerline", [])
    section = geometry.get("rounded_section_m", [])
    if len(centerline) != 2 or len(section) != 2:
        return None
    return min(float(point[2]) for point in centerline) - float(section[1])


def _floor_to_step(value: float, step: float) -> float:
    if not math.isfinite(value) or not math.isfinite(step) or step <= 0:
        raise TopologyValidationError("Rounding values must be finite and positive.")
    return round(math.floor((value + 1e-9) / step) * step, 9)


def _structural_action(
    group: list[dict[str, Any]],
    *,
    action_id: str,
    action: str,
    category: str,
    level: str,
    geometry: dict[str, Any],
    rounded: list[float],
    tolerances: dict[str, float],
    project_context: dict[str, Any] | None = None,
) -> dict[str, Any]:
    source_ids = list(
        dict.fromkeys(
            source
            for candidate in group
            for source in _candidate_sources(candidate)
        )
    )
    kind = "column" if action == "create_column" else "beam"
    category_name = "Column" if action == "create_column" else "Beam"
    preferred_family = _configured_structural_family_preference(
        project_context,
        category_name,
    )
    preferred_family_file_path = _configured_structural_family_file_path(
        project_context,
        category_name,
    )
    return {
        "action_id": action_id,
        "action": action,
        "source_ids": source_ids,
        "confidence": max(float(item.get("confidence", 0)) for item in group),
        "reason": f"Grouped {kind} evidence supports one native family instance.",
        "parameters": {
            "candidate_id": action_id,
            "category": category,
            "rule_status": f"grouped_{kind}_candidate",
            "approval": {"required": False, "state": "approved"},
            "revit": {
                "target_category": category,
                "target_type": (
                    "M_Rectangular Column"
                    if action == "create_column"
                    else "Rectangular Beam"
                ),
                "level": level,
                "base_offset_m": 0.0,
            },
            "geometry_for_revit": geometry,
            "projection": {
                "mode": (
                    "project_column_to_level"
                    if action == "create_column"
                    else "project_beam_centerline"
                )
            },
            "execution_state": "ready",
            "family_match": {
                "mode": "reuse_match_or_duplicate",
                "estimated_dimensions_m": geometry["estimated_section_m"],
                "rounded_target_dimensions_m": rounded,
                "generated_type_name": _generated_type_name(
                    kind,
                    rounded[0],
                    rounded[1],
                ),
                "preferred_family_name_contains": (
                    preferred_family
                    if preferred_family
                    else "M_Rectangular Column"
                    if action == "create_column"
                    else None
                ),
                "preferred_family_file_path": preferred_family_file_path,
                "verification_tolerance_m": tolerances[
                    "type_dimension_verify_m"
                ],
                "status": "pending_revit_catalog",
            },
        },
    }


def _structural_review_item(
    group: list[dict[str, Any]],
    kind: str,
    reason: str,
) -> dict[str, Any]:
    return {
        "action_id": f"review_{kind}_{_safe_id(group[0])}",
        "item_kind": kind,
        "reason": f"{kind.title()} candidate is review-only: {reason}.",
        "source_ids": list(
            dict.fromkeys(
                source
                for item in group
                for source in _candidate_sources(item)
            )
        ),
        "confidence": max(float(item.get("confidence", 0)) for item in group),
        "approval": {"required": False, "state": "review_only"},
    }


def _relationship_review_item(
    action: dict[str, Any],
    kind: str,
    reason: str,
) -> dict[str, Any]:
    return {
        "action_id": f"review_relationship_{action.get('action_id', kind)}",
        "item_kind": kind,
        "reason": f"{kind.title()} relationship cleanup is review-only: {reason}.",
        "source_ids": list(action.get("source_ids", [])),
        "confidence": float(action.get("confidence", 0.0)),
        "provenance": "relationship_cleanup",
        "approval": {"required": False, "state": "review_only"},
    }


def _apply_relationship_cleanup(
    wall_actions: list[dict[str, Any]],
    structural_actions: list[dict[str, Any]],
    tolerances: dict[str, float],
) -> list[dict[str, Any]]:
    faces = _wall_face_references(wall_actions)
    diagnostics: list[dict[str, Any]] = []
    _extend_shell_walls_to_outer_faces(wall_actions, faces)
    for action in structural_actions:
        if action.get("action") == "create_column":
            diagnostic = _extend_column_to_outer_faces(action, faces, tolerances)
        elif action.get("action") == "create_beam":
            diagnostic = _extend_beam_to_outer_faces(action, faces, tolerances)
        else:
            diagnostic = None
        if diagnostic is not None:
            diagnostics.append(diagnostic)
    return diagnostics


def _wall_face_references(
    wall_actions: list[dict[str, Any]],
) -> dict[str, dict[str, Any]]:
    result: dict[str, dict[str, Any]] = {}
    for action in wall_actions:
        parameters = action.get("parameters", {})
        host_key = str(parameters.get("host_key", ""))
        if not host_key.startswith("wall:"):
            continue
        side = _host_side(host_key)
        if side is None:
            continue
        try:
            normal = _interior_wall_normal(side)
        except TopologyValidationError:
            continue
        geometry = parameters.get("geometry_for_revit", {})
        line = geometry.get("centerline", [])
        if len(line) != 2:
            continue
        thickness = float(geometry.get("thickness_m", 0.2))
        if side in {"south", "north"}:
            normal_axis = 1
            span_axis = 0
        else:
            normal_axis = 0
            span_axis = 1
        normal_sign = normal[normal_axis]
        center_coord = float(line[0][normal_axis])
        location_line = str(geometry.get("location_line", "centerline")).lower()
        span_values = [float(line[0][span_axis]), float(line[1][span_axis])]
        if location_line == "finish_face_interior":
            room_face = center_coord
            outer_face = center_coord - normal_sign * thickness
        else:
            room_face = center_coord + normal_sign * thickness / 2.0
            outer_face = center_coord - normal_sign * thickness / 2.0
        result[side] = {
            "side": side,
            "host_key": host_key,
            "normal_axis": normal_axis,
            "span_axis": span_axis,
            "interior_sign": normal_sign,
            "center_coord": center_coord,
            "room_face": room_face,
            "outer_face": outer_face,
            "span_min": min(span_values),
            "span_max": max(span_values),
        }
    return result


def _host_side(host_key: str) -> str | None:
    parts = host_key.split(":")
    if len(parts) < 2 or parts[0] != "wall":
        return None
    side = parts[1]
    return side if side in {"south", "east", "north", "west"} else None


def _extend_shell_walls_to_outer_faces(
    wall_actions: list[dict[str, Any]],
    faces: dict[str, dict[str, Any]],
) -> None:
    required = {"south", "east", "north", "west"}
    if set(faces) != required:
        return
    if all(
        action.get("parameters", {})
        .get("geometry_for_revit", {})
        .get("location_line")
        == "finish_face_interior"
        for action in wall_actions
    ):
        return
    x_west = faces["west"]["outer_face"]
    x_east = faces["east"]["outer_face"]
    y_south = faces["south"]["outer_face"]
    y_north = faces["north"]["outer_face"]
    target_lines = {
        "south": lambda line: [[x_west, line[0][1], line[0][2]], [x_east, line[1][1], line[1][2]]],
        "east": lambda line: [[line[0][0], y_south, line[0][2]], [line[1][0], y_north, line[1][2]]],
        "north": lambda line: [[x_east, line[0][1], line[0][2]], [x_west, line[1][1], line[1][2]]],
        "west": lambda line: [[line[0][0], y_north, line[0][2]], [line[1][0], y_south, line[1][2]]],
    }
    for action in wall_actions:
        parameters = action.get("parameters", {})
        side = str(parameters.get("host_key", "")).split(":", 1)[-1]
        if side not in target_lines:
            continue
        geometry = parameters.get("geometry_for_revit", {})
        line = geometry.get("centerline", [])
        if len(line) != 2:
            continue
        original = json.loads(json.dumps(geometry))
        geometry["centerline"] = target_lines[side](line)
        parameters["relationship_adjustment"] = {
            "rule": "wall_endpoints_to_adjacent_outer_faces",
            "target_faces": [
                f"wall:{'west' if side in {'south', 'north'} else 'south'}:outer_face",
                f"wall:{'east' if side in {'south', 'north'} else 'north'}:outer_face",
            ],
            "original_geometry": original,
        }


def _extend_column_to_outer_faces(
    action: dict[str, Any],
    faces: dict[str, dict[str, Any]],
    tolerances: dict[str, float],
) -> dict[str, Any] | None:
    geometry = action.get("parameters", {}).get("geometry_for_revit", {})
    try:
        bounds = _geometry_bounds(geometry)
    except TopologyValidationError:
        return _relationship_review_item(action, "column", "missing footprint bounds")
    targets = [
        face
        for face in faces.values()
        if _bounds_near_face(
            bounds,
            face,
            face_key="outer_face",
            snap=tolerances["relationship_face_snap_m"],
            minimum_overlap=tolerances["relationship_min_overlap_m"],
        )
    ]
    if len(targets) != 2 or {item["normal_axis"] for item in targets} != {0, 1}:
        return _relationship_review_item(
            action,
            "column",
            f"expected two perpendicular outer-face targets, found {len(targets)}",
        )

    original = json.loads(json.dumps(geometry))
    minimum = list(bounds.minimum)
    maximum = list(bounds.maximum)
    for face in targets:
        _snap_bounds_to_face(minimum, maximum, face, "outer_face")
    if any(maximum[index] <= minimum[index] for index in range(3)):
        return _relationship_review_item(
            action,
            "column",
            "outer-face snap produced invalid column bounds",
        )

    adjusted = Bounds(tuple(minimum), tuple(maximum))
    rounded = [
        _round_to_step(
            adjusted.width,
            tolerances["structural_section_rounding_m"],
        ),
        _round_to_step(
            adjusted.depth,
            tolerances["structural_section_rounding_m"],
        ),
    ]
    if any(value <= 0 for value in rounded):
        return _relationship_review_item(
            action,
            "column",
            "outer-face snap produced a non-positive rounded section",
        )

    geometry["center"] = list(adjusted.center)
    geometry["base_elevation_m"] = adjusted.minimum[2]
    geometry["top_elevation_m"] = adjusted.maximum[2]
    geometry["height_m"] = adjusted.height
    geometry["footprint_bounds"] = {
        "min": list(adjusted.minimum),
        "max": list(adjusted.maximum),
    }
    geometry["estimated_section_m"] = [adjusted.width, adjusted.depth]
    geometry["rounded_section_m"] = rounded
    _update_structural_family_match(action, "column", rounded)
    action["parameters"]["relationship_adjustment"] = {
        "rule": "column_footprint_to_two_outer_faces",
        "target_faces": [
            f"wall:{face['side']}:outer_face" for face in targets
        ],
        "original_geometry": original,
    }
    return None


def _extend_beam_to_outer_faces(
    action: dict[str, Any],
    faces: dict[str, dict[str, Any]],
    tolerances: dict[str, float],
) -> dict[str, Any] | None:
    geometry = action.get("parameters", {}).get("geometry_for_revit", {})
    line = geometry.get("centerline", [])
    if len(line) != 2:
        return _relationship_review_item(action, "beam", "missing centerline")
    horizontal_x = abs(line[1][0] - line[0][0]) >= abs(line[1][1] - line[0][1])
    axis = 0 if horizontal_x else 1
    side_names = ("west", "east") if axis == 0 else ("south", "north")
    available = [faces[name] for name in side_names if name in faces]
    targets = [
        face
        for face in available
        if _beam_near_face(
            line,
            axis,
            face,
            tolerances["relationship_face_snap_m"],
        )
    ]
    if len(targets) != 2:
        return _relationship_review_item(
            action,
            "beam",
            f"expected two perpendicular outer-face targets, found {len(targets)}",
        )

    original = json.loads(json.dumps(geometry))
    lower_target = min(float(face["outer_face"]) for face in targets)
    upper_target = max(float(face["outer_face"]) for face in targets)
    adjusted_line = json.loads(json.dumps(line))
    if float(adjusted_line[0][axis]) <= float(adjusted_line[1][axis]):
        adjusted_line[0][axis] = lower_target
        adjusted_line[1][axis] = upper_target
    else:
        adjusted_line[0][axis] = upper_target
        adjusted_line[1][axis] = lower_target

    geometry["centerline"] = adjusted_line
    geometry["length_m"] = abs(upper_target - lower_target)
    target_faces = [f"wall:{face['side']}:outer_face" for face in targets]
    action["parameters"]["relationship_adjustment"] = {
        "rule": "beam_centerline_to_two_outer_faces",
        "target_faces": target_faces,
        "original_geometry": original,
    }
    return None

def _bounds_near_face(
    bounds: Bounds,
    face: dict[str, Any],
    *,
    face_key: str,
    snap: float,
    minimum_overlap: float,
) -> bool:
    axis = int(face["normal_axis"])
    span_axis = int(face["span_axis"])
    coord = float(face[face_key])
    edge = bounds.minimum[axis] if face["interior_sign"] > 0 else bounds.maximum[axis]
    overlap = min(bounds.maximum[span_axis], face["span_max"]) - max(
        bounds.minimum[span_axis],
        face["span_min"],
    )
    return abs(edge - coord) <= snap and overlap >= minimum_overlap


def _snap_bounds_to_face(
    minimum: list[float],
    maximum: list[float],
    face: dict[str, Any],
    face_key: str,
) -> None:
    axis = int(face["normal_axis"])
    coord = float(face[face_key])
    if face["interior_sign"] > 0:
        minimum[axis] = coord
    else:
        maximum[axis] = coord


def _beam_near_face(
    line: list[list[float]],
    axis: int,
    face: dict[str, Any],
    snap: float,
) -> bool:
    coords = [float(point[axis]) for point in line]
    coord = float(face["outer_face"])
    return min(abs(value - coord) for value in coords) <= snap


def _update_structural_family_match(
    action: dict[str, Any],
    kind: str,
    rounded: list[float],
) -> None:
    match = action.get("parameters", {}).get("family_match", {})
    if not isinstance(match, dict):
        return
    match["estimated_dimensions_m"] = action["parameters"]["geometry_for_revit"][
        "estimated_section_m"
    ]
    match["rounded_target_dimensions_m"] = rounded
    match["generated_type_name"] = _generated_type_name(
        kind,
        rounded[0],
        rounded[1],
    )


def _group_column_candidates(
    candidates: list[dict[str, Any]],
    maximum_distance: float,
    minimum_vertical_overlap_ratio: float,
) -> list[list[dict[str, Any]]]:
    return _connected_candidate_groups(
        candidates,
        lambda first, second: (
            _horizontal_bounds_distance(
                _candidate_bounds(first),
                _candidate_bounds(second),
            ) <= maximum_distance
            and _vertical_overlap_ratio(
                _candidate_bounds(first),
                _candidate_bounds(second),
            ) >= minimum_vertical_overlap_ratio
        ),
    )


def _group_beam_candidates(
    candidates: list[dict[str, Any]],
    maximum_gap: float,
) -> list[list[dict[str, Any]]]:
    def compatible(first: dict[str, Any], second: dict[str, Any]) -> bool:
        a = _candidate_bounds(first)
        b = _candidate_bounds(second)
        a_x = a.width >= a.depth
        b_x = b.width >= b.depth
        if a_x != b_x or abs(a.center[2] - b.center[2]) > maximum_gap:
            return False
        cross_distance = (
            abs(a.center[1] - b.center[1])
            if a_x
            else abs(a.center[0] - b.center[0])
        )
        if cross_distance > maximum_gap:
            return False
        a_interval = (
            (a.minimum[0], a.maximum[0])
            if a_x
            else (a.minimum[1], a.maximum[1])
        )
        b_interval = (
            (b.minimum[0], b.maximum[0])
            if b_x
            else (b.minimum[1], b.maximum[1])
        )
        return max(a_interval[0], b_interval[0]) <= (
            min(a_interval[1], b_interval[1]) + maximum_gap
        )

    return _connected_candidate_groups(candidates, compatible)


def _connected_candidate_groups(
    candidates: list[dict[str, Any]],
    connected: Any,
) -> list[list[dict[str, Any]]]:
    groups: list[list[dict[str, Any]]] = []
    remaining = set(range(len(candidates)))
    while remaining:
        seed = min(remaining)
        remaining.remove(seed)
        component = [seed]
        frontier = [seed]
        while frontier:
            current = frontier.pop()
            for other in sorted(tuple(remaining)):
                if connected(candidates[current], candidates[other]):
                    remaining.remove(other)
                    component.append(other)
                    frontier.append(other)
        groups.append([candidates[index] for index in sorted(component)])
    return groups


def _horizontal_bounds_distance(first: Bounds, second: Bounds) -> float:
    dx = max(
        first.minimum[0] - second.maximum[0],
        second.minimum[0] - first.maximum[0],
        0.0,
    )
    dy = max(
        first.minimum[1] - second.maximum[1],
        second.minimum[1] - first.maximum[1],
        0.0,
    )
    return math.hypot(dx, dy)


def _vertical_overlap_ratio(first: Bounds, second: Bounds) -> float:
    overlap = max(
        0.0,
        min(first.maximum[2], second.maximum[2]) -
        max(first.minimum[2], second.minimum[2]),
    )
    shorter = min(first.height, second.height)
    return overlap / shorter if shorter > 0 else 0.0


def _consolidate_actions(
    actions: list[dict[str, Any]],
    overlap_tolerance: float,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    canonical: list[dict[str, Any]] = []
    records: list[dict[str, Any]] = []
    adjacency: dict[int, set[int]] = {
        index: set() for index in range(len(actions))
    }
    for index, action in enumerate(actions):
        for other in range(index + 1, len(actions)):
            if _actions_overlap_compatibly(
                action,
                actions[other],
                overlap_tolerance,
            ):
                adjacency[index].add(other)
                adjacency[other].add(index)

    visited: set[int] = set()
    for index in range(len(actions)):
        if index in visited:
            continue
        component: list[int] = []
        pending = [index]
        while pending:
            current = pending.pop()
            if current in visited:
                continue
            visited.add(current)
            component.append(current)
            pending.extend(sorted(adjacency[current] - visited))
        if len(component) == 1:
            canonical.append(actions[index])
            continue
        members = [actions[item] for item in sorted(component)]
        winner = max(
            members,
            key=lambda item: (
                float(item.get("confidence", 0)),
                item["action_id"],
            ),
        )
        merged = json.loads(json.dumps(winner))
        _merge_action_geometry(merged, members)
        source_action_ids = sorted(item["action_id"] for item in members)
        merged["canonical_action_id"] = winner["action_id"]
        merged["superseded_action_ids"] = [
            item for item in source_action_ids if item != winner["action_id"]
        ]
        merged["source_ids"] = sorted(
            {
                source
                for item in members
                for source in item.get("source_ids", [])
            }
        )
        canonical.append(merged)
        records.append(
            {
                "canonical_action_id": winner["action_id"],
                "source_action_ids": source_action_ids,
                "superseded_action_ids": merged["superseded_action_ids"],
                "merged_source_ids": merged["source_ids"],
                "rule": f"{winner['action']}_compatible_overlap",
                "overlap_metric": 1.0,
                "effective_overlap_tolerance_m": overlap_tolerance,
            }
        )
    return canonical, records


def _actions_overlap_compatibly(
    first: dict[str, Any],
    second: dict[str, Any],
    tolerance: float,
) -> bool:
    if first.get("action") != second.get("action"):
        return False
    if first.get("action") not in {
        "create_wall",
        "create_floor",
        "create_ceiling",
        "create_wall_opening",
        "create_column",
        "create_beam",
    }:
        return False
    first_parameters = first.get("parameters", {})
    second_parameters = second.get("parameters", {})
    if (
        first_parameters.get("category") != second_parameters.get("category")
        or first_parameters.get("host_key") != second_parameters.get("host_key")
        or first_parameters.get("revit", {}).get("level")
        != second_parameters.get("revit", {}).get("level")
        or first_parameters.get("revit", {}).get("target_type")
        != second_parameters.get("revit", {}).get("target_type")
    ):
        return False
    if first["action"] == "create_wall":
        if (
            first_parameters.get("required_for_closure")
            != second_parameters.get("required_for_closure")
            or first_parameters.get("rule_status")
            != second_parameters.get("rule_status")
        ):
            return False
        return _lines_overlap(first, second, tolerance)
    if first["action"] in {"create_floor", "create_ceiling"}:
        first_geometry = first_parameters.get("geometry_for_revit", {})
        second_geometry = second_parameters.get("geometry_for_revit", {})
        if abs(
            float(first_geometry.get("elevation_m", 0))
            - float(second_geometry.get("elevation_m", 0))
        ) > tolerance:
            return False
        a = _profile_bounds(first_geometry)
        b = _profile_bounds(second_geometry)
        return _horizontal_overlap_area(a, b) > tolerance * tolerance
    if first["action"] == "create_wall_opening":
        first_opening = first_parameters.get("opening", {})
        second_opening = second_parameters.get("opening", {})
        if first_opening.get("kind") != second_opening.get("kind"):
            return False
        a = _opening_interval(first)
        b = _opening_interval(second)
        return min(a[1], b[1]) - max(a[0], b[0]) > tolerance
    if first["action"] == "create_column":
        a = _geometry_bounds(first_parameters.get("geometry_for_revit", {}))
        b = _geometry_bounds(second_parameters.get("geometry_for_revit", {}))
        return (
            _rounded_sections_match(first_parameters, second_parameters)
            and
            _horizontal_overlap_area(a, b) > tolerance * tolerance
            and _vertical_overlap_ratio(a, b) > 0
        )
    if not _rounded_sections_match(first_parameters, second_parameters):
        return False
    return _lines_overlap(first, second, tolerance)


def _lines_overlap(
    first: dict[str, Any],
    second: dict[str, Any],
    tolerance: float,
) -> bool:
    first_parameters = first.get("parameters", {})
    second_parameters = second.get("parameters", {})
    first_line = first_parameters.get("geometry_for_revit", {}).get("centerline", [])
    second_line = second_parameters.get("geometry_for_revit", {}).get("centerline", [])
    if len(first_line) != 2 or len(second_line) != 2:
        return False
    first_x = abs(first_line[1][0] - first_line[0][0]) >= abs(
        first_line[1][1] - first_line[0][1]
    )
    second_x = abs(second_line[1][0] - second_line[0][0]) >= abs(
        second_line[1][1] - second_line[0][1]
    )
    if first_x != second_x:
        return False
    axis = 0 if first_x else 1
    cross = 1 - axis
    if abs(first_line[0][cross] - second_line[0][cross]) > tolerance:
        return False
    a = sorted((first_line[0][axis], first_line[1][axis]))
    b = sorted((second_line[0][axis], second_line[1][axis]))
    return min(a[1], b[1]) - max(a[0], b[0]) > tolerance


def _rounded_sections_match(
    first_parameters: dict[str, Any],
    second_parameters: dict[str, Any],
) -> bool:
    first = first_parameters.get("geometry_for_revit", {}).get(
        "rounded_section_m"
    )
    second = second_parameters.get("geometry_for_revit", {}).get(
        "rounded_section_m"
    )
    return first == second


def _profile_bounds(geometry: dict[str, Any]) -> Bounds:
    raw = geometry.get("profile_bounds")
    if not isinstance(raw, dict):
        raise TopologyValidationError("Surface profile bounds are required.")
    return _bounds_from_payload(raw)


def _merge_action_geometry(
    merged: dict[str, Any],
    members: list[dict[str, Any]],
) -> None:
    action = merged["action"]
    geometry = merged["parameters"].get("geometry_for_revit", {})
    member_geometry = [
        item["parameters"].get("geometry_for_revit", {}) for item in members
    ]
    if action in {"create_wall", "create_beam"}:
        lines = [item.get("centerline", []) for item in member_geometry]
        valid_lines = [line for line in lines if len(line) == 2]
        if valid_lines:
            horizontal_x = abs(valid_lines[0][1][0] - valid_lines[0][0][0]) >= abs(
                valid_lines[0][1][1] - valid_lines[0][0][1]
            )
            axis = 0 if horizontal_x else 1
            points = [point for line in valid_lines for point in line]
            start = min(points, key=lambda point: point[axis])
            end = max(points, key=lambda point: point[axis])
            geometry["centerline"] = [start, end]
            if action == "create_beam":
                geometry["length_m"] = abs(end[axis] - start[axis])
    elif action in {"create_floor", "create_ceiling"}:
        bounds = _bounds_envelope(_profile_bounds(item) for item in member_geometry)
        geometry["profile_bounds"] = {
            "min": list(bounds.minimum),
            "max": list(bounds.maximum),
        }
    elif action == "create_column":
        bounds = _bounds_envelope(_geometry_bounds(item) for item in member_geometry)
        geometry["footprint_bounds"] = {
            "min": list(bounds.minimum),
            "max": list(bounds.maximum),
        }
        existing_base = geometry.get("base_elevation_m")
        existing_top = geometry.get("top_elevation_m")
        base_elevation = (
            float(existing_base)
            if isinstance(existing_base, (int, float)) and math.isfinite(float(existing_base))
            else bounds.minimum[2]
        )
        top_elevation = (
            float(existing_top)
            if isinstance(existing_top, (int, float)) and math.isfinite(float(existing_top))
            else bounds.maximum[2]
        )
        geometry["center"] = [
            bounds.center[0],
            bounds.center[1],
            (base_elevation + top_elevation) / 2.0,
        ]
        geometry["base_elevation_m"] = base_elevation
        geometry["top_elevation_m"] = top_elevation
        geometry["height_m"] = max(0.0, top_elevation - base_elevation)


def _geometry_bounds(geometry: dict[str, Any]) -> Bounds:
    raw = geometry.get("footprint_bounds")
    if not isinstance(raw, dict):
        raise TopologyValidationError("Column footprint bounds are required.")
    return _bounds_from_payload(raw)


def _bounds_from_payload(raw: dict[str, Any]) -> Bounds:
    minimum = raw.get("min")
    maximum = raw.get("max")
    if (
        not isinstance(minimum, list)
        or not isinstance(maximum, list)
        or len(minimum) != 3
        or len(maximum) != 3
    ):
        raise TopologyValidationError("Bounds require min/max XYZ values.")
    values = [float(value) for value in [*minimum, *maximum]]
    if any(not math.isfinite(value) for value in values):
        raise TopologyValidationError("Bounds values must be finite.")
    return Bounds(tuple(values[:3]), tuple(values[3:]))


def _opening_interval(action: dict[str, Any]) -> tuple[float, float]:
    corners = action["parameters"]["opening"].get("corner_points", [])
    if len(corners) != 2:
        raise TopologyValidationError("Opening requires two corner points.")
    first, second = corners
    if abs(second[0] - first[0]) >= abs(second[1] - first[1]):
        values = (float(first[0]), float(second[0]))
    else:
        values = (float(first[1]), float(second[1]))
    return min(values), max(values)


def _horizontal_overlap_area(first: Bounds, second: Bounds) -> float:
    width = max(
        0.0,
        min(first.maximum[0], second.maximum[0]) -
        max(first.minimum[0], second.minimum[0]),
    )
    depth = max(
        0.0,
        min(first.maximum[1], second.maximum[1]) -
        max(first.minimum[1], second.minimum[1]),
    )
    return width * depth


def _canonical_coordinate_status(
    raw_status: Any,
    review_handoff: dict[str, Any],
    project_context: dict[str, Any] | None,
) -> dict[str, Any]:
    candidates = [
        raw_status,
        review_handoff.get("coordinate_status"),
        (project_context or {}).get("coordinates"),
    ]
    sources = [item for item in candidates if isinstance(item, dict)]
    source = max(sources, key=_coordinate_source_score, default={})
    matrix = _coerce_transform_matrix(source.get("local_to_project"))
    if matrix is None:
        matrix = _identity_matrix()
    _validate_transform_matrix(matrix)
    legacy_source = source.get("source")
    allow_demo = bool(source.get("allow_local_placement_for_demo", False))
    transform_pending = legacy_source in {None, "", "project_transform_pending"}
    configured = bool(matrix) and not transform_pending
    status = source.get("status")
    if status == "missing" and configured:
        status = None
    if not status:
        if matrix == _identity_matrix() and configured:
            status = "identity"
        elif configured:
            status = "configured"
        elif allow_demo:
            status = "demo-local-placement"
        else:
            status = "missing"
    canonical = ",".join(format(value, ".17g") for value in matrix)
    return {
        "status": status,
        "source_kind": source.get("source_kind", "matrix"),
        "source_metadata": source.get("source_metadata", legacy_source),
        "local_to_project": matrix,
        "matrix_identity": hashlib.sha256(canonical.encode("utf-8")).hexdigest(),
        "allow_local_placement_for_demo": allow_demo,
    }


def _coordinate_source_score(source: dict[str, Any]) -> tuple[int, int]:
    matrix = _coerce_transform_matrix(source.get("local_to_project"))
    has_matrix = matrix is not None and len(matrix) == 16
    status = str(source.get("status", "")).lower()
    legacy_source = source.get("source")
    transform_pending = legacy_source in {None, "", "project_transform_pending"}
    if status in {"configured", "identity"} and has_matrix:
        return (4, 1)
    if has_matrix and not transform_pending:
        return (3, 1)
    if status == "demo-local-placement" or source.get("allow_local_placement_for_demo") is True:
        return (2, 1 if has_matrix else 0)
    if status == "missing":
        return (0, 1 if has_matrix else 0)
    return (1, 1 if has_matrix else 0)


def _coerce_transform_matrix(raw_matrix: Any) -> list[float] | None:
    if raw_matrix == "identity":
        return _identity_matrix()
    if not isinstance(raw_matrix, list):
        return None
    flattened: list[float] = []
    for item in raw_matrix:
        if isinstance(item, list):
            nested = _coerce_transform_matrix(item)
            if nested is None:
                return None
            flattened.extend(nested)
        else:
            try:
                value = float(item)
            except (TypeError, ValueError):
                return None
            flattened.append(value)
    return flattened


def _identity_matrix() -> list[float]:
    return [
        1.0, 0.0, 0.0, 0.0,
        0.0, 1.0, 0.0, 0.0,
        0.0, 0.0, 1.0, 0.0,
        0.0, 0.0, 0.0, 1.0,
    ]


def _validate_transform_matrix(matrix: list[float]) -> None:
    if len(matrix) != 16 or any(not math.isfinite(value) for value in matrix):
        raise TopologyValidationError(
            "local_to_project must contain 16 finite values."
        )
    if any(abs(matrix[index]) > 1e-9 for index in (12, 13, 14)) or abs(
        matrix[15] - 1.0
    ) > 1e-9:
        raise TopologyValidationError("local_to_project must be affine.")
    determinant = (
        matrix[0] * (matrix[5] * matrix[10] - matrix[6] * matrix[9])
        - matrix[1] * (matrix[4] * matrix[10] - matrix[6] * matrix[8])
        + matrix[2] * (matrix[4] * matrix[9] - matrix[5] * matrix[8])
    )
    if abs(determinant) <= 1e-9:
        raise TopologyValidationError("local_to_project must be invertible.")


def _group_opening_observations(
    observations: list[dict[str, Any]],
    wall_hosts: dict[str, dict[str, Any]],
    maximum_gap: float,
) -> list[list[dict[str, Any]]]:
    grouped: list[list[dict[str, Any]]] = []
    for key in sorted({(item["host_key"], item["kind"]) for item in observations}):
        host_key, kind = key
        line = wall_hosts[host_key]["parameters"]["geometry_for_revit"]["centerline"]
        horizontal = abs(line[1][0] - line[0][0]) >= abs(line[1][1] - line[0][1])
        ordered = sorted(
            (
                (
                    item["bounds"].minimum[0 if horizontal else 1],
                    item["bounds"].maximum[0 if horizontal else 1],
                    item,
                )
                for item in observations
                if item["host_key"] == host_key and item["kind"] == kind
            ),
            key=lambda item: (item[0], item[1]),
        )
        current: list[dict[str, Any]] = []
        current_end = -math.inf
        for start, end, item in ordered:
            if current and start - current_end > maximum_gap:
                grouped.append(current)
                current = []
            current.append(item)
            current_end = max(current_end, end)
        if current:
            grouped.append(current)
    return grouped


def _bounds_envelope(bounds: Iterable[Bounds]) -> Bounds:
    values = list(bounds)
    return Bounds(
        tuple(min(item.minimum[index] for item in values) for index in range(3)),
        tuple(max(item.maximum[index] for item in values) for index in range(3)),
    )


def _opening_review_item(
    candidate: dict[str, Any],
    opening_kind: str,
    reason: str,
) -> dict[str, Any]:
    evidence = candidate.get("evidence", {})
    opening_provenance = (
        evidence.get("opening_provenance")
        if isinstance(evidence, dict)
        else None
    )
    return {
        "action_id": f"review_opening_{_safe_id(candidate)}",
        "item_kind": "opening",
        "reason": f"{opening_kind.title()} candidate is review-only: {reason}",
        "source_ids": _candidate_sources(candidate),
        "confidence": float(candidate.get("confidence", 0.0)),
        "provenance": (
            opening_provenance or "projected_open_leaf"
            if opening_kind == "door"
            else "window_occlusion"
        ),
        "host_key": None,
        "approval": {"required": False, "state": "review_only"},
    }


def _surface_action(
    candidate: dict[str, Any],
    action_name: str,
    elevation: float,
    level: str,
    level_elevation: float,
    footprint: dict[str, float],
    project_context: dict[str, Any] | None,
) -> dict[str, Any]:
    action_id = f"shell_{action_name.removeprefix('create_')}"
    default_type = "Generic Floor" if action_name == "create_floor" else "Generic Ceiling"
    observed_face = "top" if action_name == "create_floor" else "lower"
    category_name = "Floor" if action_name == "create_floor" else "Ceiling"
    configured_type = _configured_default_revit_type(project_context, category_name)
    candidate_type = _candidate_revit(candidate).get("target_type")
    target_type = (
        configured_type
        or candidate_type
        or default_type
    )
    return {
        "action_id": action_id,
        "action": action_name,
        "source_ids": _candidate_sources(candidate),
        "confidence": float(candidate.get("confidence", 0.0)),
        "reason": "Dominant horizontal surface selected for room shell.",
        "parameters": {
            "candidate_id": _safe_id(candidate),
            "category": category_name,
            "rule_status": "normalized_shell_surface",
            "provenance": "observed",
            "approval": {"required": False, "state": "approved"},
            "revit": {
                "target_category": "Floors" if action_name == "create_floor" else "Ceilings",
                "target_type": target_type,
                "level": level,
                "base_offset_m": elevation - level_elevation,
            },
            "geometry_for_revit": {
                "kind": "normalized_horizontal_profile",
                "observed_face": observed_face,
                "profile_bounds": {
                    "min": [
                        footprint["min_x"],
                        footprint["min_y"],
                        elevation,
                    ],
                    "max": [
                        footprint["max_x"],
                        footprint["max_y"],
                        elevation,
                    ],
                },
                "elevation_m": elevation,
            },
            "projection": {"mode": "project_profile_to_horizontal_plane"},
        },
    }


def _shared_footprint(floor: Bounds, ceiling: Bounds) -> dict[str, float]:
    min_x = max(floor.minimum[0], ceiling.minimum[0])
    min_y = max(floor.minimum[1], ceiling.minimum[1])
    max_x = min(floor.maximum[0], ceiling.maximum[0])
    max_y = min(floor.maximum[1], ceiling.maximum[1])
    if max_x <= min_x or max_y <= min_y:
        raise TopologyValidationError(
            "Dominant floor and ceiling do not share a valid footprint."
        )
    return {"min_x": min_x, "min_y": min_y, "max_x": max_x, "max_y": max_y}


def _side_definitions(
    footprint: dict[str, float],
    base: float,
) -> dict[str, list[list[float]]]:
    x0, y0 = footprint["min_x"], footprint["min_y"]
    x1, y1 = footprint["max_x"], footprint["max_y"]
    return {
        "west": [[x0, y0, base], [x0, y1, base]],
        "north": [[x0, y1, base], [x1, y1, base]],
        "east": [[x1, y1, base], [x1, y0, base]],
        "south": [[x1, y0, base], [x0, y0, base]],
    }


def _beam_supported_sides(
    beam_candidates: list[dict[str, Any]],
    side_names: list[str],
    sides: dict[str, list[list[float]]],
    tolerances: dict[str, float],
) -> dict[str, list[dict[str, Any]]]:
    if not side_names:
        return {}
    candidates_by_side: dict[str, list[tuple[dict[str, Any], float]]] = {
        side: [] for side in side_names
    }
    proximity_tolerance = max(
        tolerances["side_assignment_m"],
        tolerances["relationship_face_snap_m"],
    )
    for candidate in beam_candidates:
        try:
            bounds = _candidate_bounds(candidate)
        except TopologyValidationError:
            continue
        side = _assign_side(bounds, sides, proximity_tolerance)
        if side not in candidates_by_side:
            continue
        if not _beam_spans_side(bounds, side, tolerances["minimum_wall_span_m"]):
            continue
        coordinate = _beam_room_face_coordinate(bounds, side)
        side_coordinate = _side_coordinate(sides[side], side)
        narrow = min(bounds.width, bounds.depth)
        allowed_distance = max(proximity_tolerance, narrow * 2.0)
        if abs(coordinate - side_coordinate) > allowed_distance:
            continue
        candidates_by_side[side].append((candidate, coordinate))

    result: dict[str, list[dict[str, Any]]] = {}
    for side, matches in candidates_by_side.items():
        if not matches:
            continue
        coordinates = [coordinate for _, coordinate in matches]
        if max(coordinates) - min(coordinates) > proximity_tolerance:
            continue
        result[side] = [candidate for candidate, _ in matches]
    return result


def _apply_beam_aligned_footprint(
    footprint: dict[str, float],
    assigned_walls: dict[str, list[dict[str, Any]]],
    beam_support: dict[str, list[dict[str, Any]]],
) -> dict[str, float]:
    result = dict(footprint)
    for side, candidates in beam_support.items():
        outer_faces = [
            _beam_outer_face_coordinate(_candidate_bounds(candidate), side)
            for candidate in candidates
        ]
        if not outer_faces:
            continue
        beam_outer_face = sum(outer_faces) / len(outer_faces)
        wall_thickness = _wall_thickness(assigned_walls.get(side, []))
        desired_room_face = _wall_room_face_from_outer_face(
            side,
            beam_outer_face,
            wall_thickness,
        )
        if side == "south" and desired_room_face < result["min_y"]:
            result["min_y"] = desired_room_face
        elif side == "north" and desired_room_face > result["max_y"]:
            result["max_y"] = desired_room_face
        elif side == "west" and desired_room_face < result["min_x"]:
            result["min_x"] = desired_room_face
        elif side == "east" and desired_room_face > result["max_x"]:
            result["max_x"] = desired_room_face
    if result["max_x"] <= result["min_x"] or result["max_y"] <= result["min_y"]:
        raise TopologyValidationError(
            "Beam-supported room shell footprint is invalid."
        )
    return result


def _beam_spans_side(
    bounds: Bounds,
    side: str,
    minimum_span: float,
) -> bool:
    return (
        bounds.width >= minimum_span
        if side in {"south", "north"}
        else bounds.depth >= minimum_span
    )


def _beam_room_face_coordinate(bounds: Bounds, side: str) -> float:
    if side == "south":
        return bounds.maximum[1]
    if side == "north":
        return bounds.minimum[1]
    if side == "west":
        return bounds.maximum[0]
    if side == "east":
        return bounds.minimum[0]
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _beam_outer_face_coordinate(bounds: Bounds, side: str) -> float:
    if side == "south":
        return bounds.minimum[1]
    if side == "north":
        return bounds.maximum[1]
    if side == "west":
        return bounds.minimum[0]
    if side == "east":
        return bounds.maximum[0]
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _wall_room_face_from_outer_face(
    side: str,
    outer_face: float,
    thickness: float,
) -> float:
    if side in {"south", "west"}:
        return outer_face + thickness
    if side in {"north", "east"}:
        return outer_face - thickness
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _profile_shell_replacements(
    wall_candidates: list[dict[str, Any]],
    sides: dict[str, list[list[float]]],
    *,
    base: float,
    top: float,
    tolerances: dict[str, float],
) -> dict[str, list[dict[str, Any]]]:
    replacements: dict[str, list[dict[str, Any]]] = {}
    minimum_height = max(1.0, (top - base) * 0.45)
    search_distance = max(
        tolerances["relationship_face_snap_m"] * 2.0,
        tolerances["side_assignment_m"] * 4.0,
    )
    for side in sides:
        segments: list[dict[str, Any]] = []
        side_coord = _side_coordinate(sides[side], side)
        for candidate in wall_candidates:
            try:
                bounds = _candidate_bounds(candidate)
            except TopologyValidationError:
                continue
            if bounds.height < minimum_height:
                continue
            if not _wall_spans_side_axis(
                bounds,
                side,
                tolerances["minimum_wall_span_m"],
            ):
                continue
            if not _wall_axis_matches_side(bounds, side):
                continue
            coordinate = _wall_room_face_coordinate(bounds, side)
            if abs(coordinate - side_coord) > search_distance:
                continue
            segments.append(
                {
                    "candidate": candidate,
                    "bounds": bounds,
                    "coordinate": coordinate,
                    "span": _wall_span_interval(bounds, side),
                }
            )
        if len(segments) < 2:
            continue
        coordinates = [item["coordinate"] for item in segments]
        non_rectangular = (
            max(coordinates) - min(coordinates) > tolerances["side_assignment_m"]
            or any(
                abs(coordinate - side_coord) > tolerances["side_assignment_m"]
                for coordinate in coordinates
            )
        )
        if not non_rectangular:
            continue
        replacements[side] = _dedupe_profile_segments(
            segments,
            tolerances["element_consolidation_overlap_m"],
        )
    return replacements


def _wall_axis_matches_side(bounds: Bounds, side: str) -> bool:
    horizontal = bounds.width >= bounds.depth
    return horizontal if side in {"south", "north"} else not horizontal


def _wall_spans_side_axis(
    bounds: Bounds,
    side: str,
    minimum_span: float,
) -> bool:
    measured = bounds.width if side in {"south", "north"} else bounds.depth
    return measured + 1e-9 >= minimum_span


def _wall_room_face_coordinate(bounds: Bounds, side: str) -> float:
    if side == "south":
        return bounds.maximum[1]
    if side == "north":
        return bounds.minimum[1]
    if side == "west":
        return bounds.maximum[0]
    if side == "east":
        return bounds.minimum[0]
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _wall_span_interval(bounds: Bounds, side: str) -> tuple[float, float]:
    if side in {"south", "north"}:
        return (bounds.minimum[0], bounds.maximum[0])
    if side in {"east", "west"}:
        return (bounds.minimum[1], bounds.maximum[1])
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _dedupe_profile_segments(
    segments: list[dict[str, Any]],
    overlap_tolerance: float,
) -> list[dict[str, Any]]:
    ordered = sorted(
        segments,
        key=lambda item: (
            item["span"][0],
            item["span"][1],
            -float(item["candidate"].get("confidence", 0.0)),
            _safe_id(item["candidate"]),
        ),
    )
    result: list[dict[str, Any]] = []
    for segment in ordered:
        duplicate = False
        for existing in result:
            overlap = min(segment["span"][1], existing["span"][1]) - max(
                segment["span"][0],
                existing["span"][0],
            )
            close_coord = (
                abs(segment["coordinate"] - existing["coordinate"])
                <= overlap_tolerance
            )
            if close_coord and overlap >= -overlap_tolerance:
                duplicate = True
                if float(segment["candidate"].get("confidence", 0.0)) > float(
                    existing["candidate"].get("confidence", 0.0)
                ):
                    existing.update(segment)
                break
        if not duplicate:
            result.append(segment)
    return result


def _profile_wall_action(
    segment: dict[str, Any],
    *,
    side_name: str,
    index: int,
    base: float,
    top: float,
    level: str,
    level_elevation: float,
) -> dict[str, Any]:
    candidate = segment["candidate"]
    bounds = segment["bounds"]
    line = _profile_wall_centerline(bounds, side_name, base)
    host_key = f"wall:{side_name}:{index:02d}"
    action_id = f"shell_wall_{side_name}_{index:02d}"
    source_ids = _candidate_sources(candidate)
    interior_normal = _interior_wall_normal(side_name)
    return {
        "action_id": action_id,
        "action": "create_wall",
        "source_ids": source_ids,
        "confidence": float(candidate.get("confidence", 0.0)),
        "reason": (
            "Observed stepped shell profile preserved as a distinct room "
            "boundary segment."
        ),
        "parameters": {
            "candidate_id": action_id,
            "category": "Wall",
            "rule_status": "profile_shell_wall",
            "host_key": host_key,
            "provenance": "observed_profile",
            "required_for_closure": True,
            "approval": {"required": False, "state": "approved"},
            "observed_geometry": [_candidate_observed_geometry(candidate)],
            "revit": {
                "target_category": "Walls",
                "target_type": _first_target_type([candidate], "Basic Wall"),
                "level": level,
                "base_offset_m": base - level_elevation,
            },
            "geometry_for_revit": {
                "kind": "profile_shell_wall",
                "centerline": line,
                "location_line": "finish_face_interior",
                "observed_face": "interior_finish",
                "interior_face_normal": list(interior_normal),
                "height_m": top - base,
                "thickness_m": _wall_thickness([candidate]),
            },
            "projection": {"mode": "use_normalized_wall_centerline"},
        },
    }


def _profile_wall_centerline(
    bounds: Bounds,
    side: str,
    base: float,
) -> list[list[float]]:
    coordinate = _wall_room_face_coordinate(bounds, side)
    if side == "south":
        return [
            [bounds.maximum[0], coordinate, base],
            [bounds.minimum[0], coordinate, base],
        ]
    if side == "north":
        return [
            [bounds.minimum[0], coordinate, base],
            [bounds.maximum[0], coordinate, base],
        ]
    if side == "west":
        return [
            [coordinate, bounds.minimum[1], base],
            [coordinate, bounds.maximum[1], base],
        ]
    if side == "east":
        return [
            [coordinate, bounds.maximum[1], base],
            [coordinate, bounds.minimum[1], base],
        ]
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _side_coordinate(line: list[list[float]], side: str) -> float:
    if side in {"south", "north"}:
        return float(line[0][1])
    if side in {"east", "west"}:
        return float(line[0][0])
    raise TopologyValidationError(f"Unknown shell wall side '{side}'.")


def _interior_wall_normal(side: str) -> tuple[int, int]:
    normals = {
        "south": (0, 1),
        "east": (-1, 0),
        "north": (0, -1),
        "west": (1, 0),
    }
    if side not in normals:
        raise TopologyValidationError(f"Unknown shell wall side '{side}'.")
    return normals[side]


def _assign_side(
    bounds: Bounds,
    sides: dict[str, list[list[float]]],
    tolerance: float,
) -> str | None:
    center = bounds.center
    horizontal = bounds.width >= bounds.depth
    candidates = ["south", "north"] if horizontal else ["east", "west"]
    distances = {
        name: _point_line_distance_xy(center, sides[name])
        for name in candidates
    }
    side = min(distances, key=distances.get)
    return side if distances[side] <= max(tolerance, min(bounds.width, bounds.depth)) else None


def _wall_provenance(
    candidates: list[dict[str, Any]],
    line: list[list[float]],
) -> str:
    spans = []
    for candidate in candidates:
        bounds = _candidate_bounds(candidate)
        spans.append(max(bounds.width, bounds.depth))
    target = math.dist(line[0][:2], line[1][:2])
    return "extended" if sum(spans) + 1e-9 < target else "normalized"


def _is_partial_height_partition(candidate: dict[str, Any]) -> bool:
    rule_status = str(candidate.get("rule_status", "")).lower()
    evidence = candidate.get("evidence", {})
    return (
        "partial_height_partition" in rule_status
        or (
            isinstance(evidence, dict)
            and evidence.get("partial_height_partition") is True
        )
    )


def _partial_partition_review_items(
    candidates: Iterable[dict[str, Any]],
) -> list[dict[str, Any]]:
    return [
        {
            "action_id": f"review_partition_{_safe_id(candidate)}",
            "item_kind": "partial_height_partition",
            "reason": (
                "Explicit partial-height partition preserved as evidence and "
                "excluded from full-height shell promotion."
            ),
            "source_ids": _candidate_sources(candidate),
            "confidence": float(candidate.get("confidence", 0.0)),
            "provenance": "observed_partial_partition",
            "host_key": None,
            "approval": {"required": False, "state": "review_only"},
        }
        for candidate in candidates
        if _is_partial_height_partition(candidate)
    ]


def _nearest_host(
    bounds: Bounds,
    wall_hosts: dict[str, dict[str, Any]],
    maximum_distance: float,
    *,
    prefer_parallel_extent: bool = False,
) -> str:
    distances: dict[str, float] = {}
    parallel_hosts: set[str] = set()
    for key, action in wall_hosts.items():
        line = action["parameters"]["geometry_for_revit"]["centerline"]
        distances[key] = _bounds_to_host_distance(bounds, line)
        if prefer_parallel_extent:
            horizontal = abs(line[1][0] - line[0][0]) >= abs(
                line[1][1] - line[0][1]
            )
            parallel_extent = bounds.width if horizontal else bounds.depth
            perpendicular_extent = bounds.depth if horizontal else bounds.width
            if (
                parallel_extent >= 0.35
                and parallel_extent >= perpendicular_extent * 2.0
            ):
                parallel_hosts.add(key)
    eligible = {
        key: distance
        for key, distance in distances.items()
        if distance <= maximum_distance
    }
    if parallel_hosts:
        aligned = {
            key: distance
            for key, distance in eligible.items()
            if key in parallel_hosts
        }
        if aligned:
            eligible = aligned
    if not eligible:
        raise TopologyValidationError(
            "Opening observation is not close enough to a completed host wall."
        )
    ordered = sorted(eligible.items(), key=lambda item: (item[1], item[0]))
    host_key, distance = ordered[0]
    if len(ordered) > 1 and abs(ordered[1][1] - distance) <= 1e-6:
        raise TopologyValidationError(
            "Opening observation has an ambiguous host wall."
        )
    return host_key


def _bounds_to_host_distance(
    bounds: Bounds,
    line: list[list[float]],
) -> float:
    p0, p1 = line
    horizontal = abs(p1[0] - p0[0]) >= abs(p1[1] - p0[1])
    if horizontal:
        coordinate = p0[1]
        if bounds.minimum[1] <= coordinate <= bounds.maximum[1]:
            return 0.0
        return min(
            abs(bounds.minimum[1] - coordinate),
            abs(bounds.maximum[1] - coordinate),
        )
    coordinate = p0[0]
    if bounds.minimum[0] <= coordinate <= bounds.maximum[0]:
        return 0.0
    return min(
        abs(bounds.minimum[0] - coordinate),
        abs(bounds.maximum[0] - coordinate),
    )


def _opening_rectangle(
    bounds: Bounds,
    *,
    line: list[list[float]],
    kind: str,
    base: float,
    top: float,
    corner_clearance: float,
) -> dict[str, Any]:
    p0, p1 = line
    horizontal = abs(p1[0] - p0[0]) >= abs(p1[1] - p0[1])
    wall_start = min(p0[0], p1[0]) if horizontal else min(p0[1], p1[1])
    wall_end = max(p0[0], p1[0]) if horizontal else max(p0[1], p1[1])
    observed_center = bounds.center[0] if horizontal else bounds.center[1]
    observed_width = _opening_observed_width(bounds, horizontal=horizontal, kind=kind)
    width = min(2.4, observed_width)
    lower = max(wall_start + corner_clearance, observed_center - width / 2)
    upper = min(wall_end - corner_clearance, observed_center + width / 2)
    if upper <= lower:
        raise TopologyValidationError("Opening cannot fit inside its host wall.")
    width = upper - lower
    sill = 0.0 if kind == "door" else max(0.3, bounds.minimum[2] - base)
    height = min(
        top - base - sill,
        max(1.0, bounds.height),
    )
    if height <= 0:
        raise TopologyValidationError("Opening height is invalid.")
    if horizontal:
        y = p0[1]
        corners = [[lower, y, base + sill], [upper, y, base + sill + height]]
    else:
        x = p0[0]
        corners = [[x, lower, base + sill], [x, upper, base + sill + height]]
    return {
        "kind": kind,
        "center_parameter": (
            ((lower + upper) / 2 - wall_start) / (wall_end - wall_start)
        ),
        "width_m": width,
        "height_m": height,
        "base_or_sill_m": sill,
        "corner_points": corners,
        "realization": "hosted_family_or_explicit_opening",
    }


def _validate_opening_observation(
    bounds: Bounds,
    *,
    line: list[list[float]],
    kind: str,
) -> None:
    p0, p1 = line
    horizontal = abs(p1[0] - p0[0]) >= abs(p1[1] - p0[1])
    observed_width = _opening_observed_width(bounds, horizontal=horizontal, kind=kind)
    minimum_width = 0.60 if kind == "door" else 0.35
    minimum_height = 1.80 if kind == "door" else 0.35
    if observed_width < minimum_width:
        raise TopologyValidationError(
            f"{kind.title()} observation is too narrow to support an opening."
        )
    if bounds.height < minimum_height:
        raise TopologyValidationError(
            f"{kind.title()} observation is too short to support an opening."
        )


def _opening_observed_width(
    bounds: Bounds,
    *,
    horizontal: bool,
    kind: str,
) -> float:
    host_axis_width = bounds.width if horizontal else bounds.depth
    if kind == "door" and host_axis_width < 0.60:
        return max(bounds.width, bounds.depth)
    return host_axis_width


def _aligned_window_sill(
    opening_groups: list[list[dict[str, Any]]],
    *,
    wall_hosts: dict[str, dict[str, Any]],
    base: float,
    top: float,
    tolerances: dict[str, float],
) -> float:
    observed_sills: list[float] = []
    for group in opening_groups:
        if not group or group[0]["kind"] != "window":
            continue
        host_key = group[0]["host_key"]
        line = wall_hosts[host_key]["parameters"]["geometry_for_revit"]["centerline"]
        grouped_bounds = _bounds_envelope(item["bounds"] for item in group)
        try:
            _validate_opening_observation(
                grouped_bounds,
                line=line,
                kind="window",
            )
            opening = _opening_rectangle(
                grouped_bounds,
                line=line,
                kind="window",
                base=base,
                top=top,
                corner_clearance=tolerances["opening_corner_clearance_m"],
            )
            _validate_opening_dimensions(opening, kind="window")
        except TopologyValidationError:
            continue
        observed_sills.append(float(opening["base_or_sill_m"]))

    if observed_sills:
        sill = sum(observed_sills) / len(observed_sills)
    else:
        sill = tolerances["window_preferred_sill_m"]
    sill = min(
        tolerances["window_max_sill_m"],
        max(tolerances["window_min_sill_m"], sill),
    )
    return _round_to_step(sill, tolerances["window_sill_rounding_m"])


def _normalize_window_opening(
    opening: dict[str, Any],
    *,
    base: float,
    top: float,
    tolerances: dict[str, float],
    aligned_sill_m: float | None = None,
) -> None:
    height_rounding = tolerances["window_rounding_m"]
    normalized_sill = aligned_sill_m
    if normalized_sill is None:
        fallback_sill = min(
            tolerances["window_max_sill_m"],
            max(
                tolerances["window_min_sill_m"],
                tolerances["window_preferred_sill_m"],
            ),
        )
        normalized_sill = _round_to_step(
            fallback_sill,
            tolerances["window_sill_rounding_m"],
        )
    corners = opening.get("corner_points")
    if (
        not isinstance(corners, list)
        or len(corners) != 2
        or not all(isinstance(point, list) and len(point) >= 3 for point in corners)
    ):
        raise TopologyValidationError("Window opening corners are invalid.")

    lower_z = base + normalized_sill
    observed_head_z = float(corners[1][2])
    minimum_guard = tolerances["window_head_clearance_m"]
    ceiling_guard = max(minimum_guard, tolerances["vertical_bound_m"])
    guarded_head_z = top - ceiling_guard
    target_head_z = min(observed_head_z, guarded_head_z)
    candidate_height = target_head_z - lower_z
    normalized_height = _floor_to_step(candidate_height, height_rounding)
    if normalized_height < 0.35:
        raise TopologyValidationError(
            "Window becomes too short after sill alignment and scan-head preservation."
        )

    upper_z = lower_z + normalized_height
    actual_head_clearance = max(0.0, top - upper_z)
    corners[0][2] = lower_z
    corners[1][2] = upper_z

    opening["base_or_sill_m"] = normalized_sill
    opening["height_m"] = normalized_height
    opening["rounded_height_m"] = normalized_height
    opening["rounded_base_or_sill_m"] = normalized_sill
    opening["maximum_allowed_height_m"] = normalized_height
    opening["head_clearance_m"] = actual_head_clearance
    opening["sill_alignment_status"] = "average_observed_sill"
    opening["height_constraint_status"] = (
        "scan_head_preserved"
        if observed_head_z <= guarded_head_z
        else "ceiling_guard"
    )


def _validate_opening_dimensions(opening: dict[str, Any], *, kind: str) -> None:
    minimum_width = 0.60 if kind == "door" else 0.35
    minimum_height = 1.80 if kind == "door" else 0.35
    width = float(opening.get("width_m", 0.0))
    height = float(opening.get("height_m", 0.0))
    if width < minimum_width or height < minimum_height:
        raise TopologyValidationError(
            f"{kind.title()} final dimensions are below sanity thresholds."
        )


def _opening_evidence_bounds(
    candidate: dict[str, Any],
    observed_bounds: Bounds,
    kind: str,
) -> Bounds:
    evidence = candidate.get("evidence", {})
    if kind == "door" and isinstance(evidence, dict):
        host_gap = evidence.get("host_gap_bounds")
        if isinstance(host_gap, dict):
            minimum = _point(host_gap.get("min"), "door host-gap minimum")
            maximum = _point(host_gap.get("max"), "door host-gap maximum")
            if any(maximum[index] <= minimum[index] for index in range(2)):
                raise TopologyValidationError(
                    "Door host-gap bounds are degenerate."
                )
            return Bounds(minimum, maximum)
    return observed_bounds


def _validate_opening_overlaps(actions: list[dict[str, Any]], tolerance: float) -> None:
    overlapping = _overlapping_opening_ids(actions, tolerance)
    if overlapping:
        ordered = sorted(overlapping)
        raise TopologyValidationError(
            f"Openings '{ordered[0]}' and '{ordered[1]}' overlap."
        )


def _overlapping_opening_ids(
    actions: list[dict[str, Any]],
    tolerance: float,
) -> set[str]:
    intervals: dict[str, list[tuple[float, float, str]]] = {}
    for action in actions:
        if action["action"] != "create_wall_opening":
            continue
        opening = action["parameters"]["opening"]
        corners = opening["corner_points"]
        first = corners[0]
        second = corners[1]
        horizontal = abs(second[0] - first[0]) >= abs(second[1] - first[1])
        lower = min(first[0], second[0]) if horizontal else min(first[1], second[1])
        upper = max(first[0], second[0]) if horizontal else max(first[1], second[1])
        intervals.setdefault(action["parameters"]["host_key"], []).append(
            (lower, upper, action["action_id"])
        )
    overlapping: set[str] = set()
    for host_intervals in intervals.values():
        ordered = sorted(host_intervals)
        for first, second in zip(ordered, ordered[1:]):
            if second[0] < first[1] - tolerance:
                overlapping.update((first[2], second[2]))
    return overlapping


def _overlapping_opening_losers(
    actions: list[dict[str, Any]],
    tolerance: float,
) -> dict[str, str]:
    openings = [
        action
        for action in actions
        if action.get("action") == "create_wall_opening"
    ]
    adjacency: dict[str, set[str]] = {
        action["action_id"]: set() for action in openings
    }
    by_id = {action["action_id"]: action for action in openings}
    intervals: dict[str, list[tuple[float, float, str]]] = {}
    for action in openings:
        first, second = action["parameters"]["opening"]["corner_points"]
        horizontal = abs(first[0] - second[0]) >= abs(first[1] - second[1])
        lower = min(first[0], second[0]) if horizontal else min(first[1], second[1])
        upper = max(first[0], second[0]) if horizontal else max(first[1], second[1])
        intervals.setdefault(action["parameters"]["host_key"], []).append(
            (lower, upper, action["action_id"])
        )
    for host_intervals in intervals.values():
        ordered = sorted(host_intervals)
        for index, first in enumerate(ordered):
            for second in ordered[index + 1 :]:
                if second[0] >= first[1] - tolerance:
                    break
                adjacency[first[2]].add(second[2])
                adjacency[second[2]].add(first[2])

    losers: dict[str, str] = {}
    visited: set[str] = set()
    for action_id in sorted(adjacency):
        if action_id in visited or not adjacency[action_id]:
            continue
        component: set[str] = set()
        pending = [action_id]
        while pending:
            current = pending.pop()
            if current in component:
                continue
            component.add(current)
            pending.extend(adjacency[current] - component)
        visited.update(component)
        winner = min(
            component,
            key=lambda item_id: (
                -float(by_id[item_id].get("confidence", 0.0)),
                item_id,
            ),
        )
        for loser in component - {winner}:
            losers[loser] = winner
    return losers


def _footprint_payload(footprint: dict[str, float]) -> dict[str, Any]:
    x0, y0 = footprint["min_x"], footprint["min_y"]
    x1, y1 = footprint["max_x"], footprint["max_y"]
    return {
        "footprint_id": "room_footprint",
        "kind": "orthogonal_four_sided",
        "corners": [[x0, y0], [x1, y0], [x1, y1], [x0, y1]],
        "sides": ["south", "east", "north", "west"],
        "closure_gap_m": 0.0,
        "orthogonality_error_deg": 0.0,
        "status": "valid",
    }


def _validate_surface_orientation(
    candidate: dict[str, Any],
    tolerance_deg: float,
    surface_name: str,
) -> None:
    evidence = candidate.get("evidence", {})
    geometry = candidate.get("geometry_for_revit", {})
    value = None
    if isinstance(evidence, dict):
        value = evidence.get("orientation_deg")
    if value is None and isinstance(geometry, dict):
        value = geometry.get("orientation_deg")
    if value is None:
        return
    if not isinstance(value, (int, float)) or not math.isfinite(float(value)):
        raise TopologyValidationError(
            f"Dominant {surface_name} orientation is invalid."
        )
    normalized = abs(float(value)) % 90.0
    error = min(normalized, 90.0 - normalized)
    if error > tolerance_deg:
        raise TopologyValidationError(
            f"Dominant {surface_name} is outside the orthogonality tolerance."
        )


def _validate_shell_topology(
    wall_actions: list[dict[str, Any]],
    tolerances: dict[str, float],
) -> None:
    by_host: dict[str, list[list[float]]] = {}
    by_side: dict[str, list[list[list[float]]]] = {}
    for action in wall_actions:
        host_key = action["parameters"].get("host_key")
        line = action["parameters"]["geometry_for_revit"].get("centerline")
        if not isinstance(host_key, str) or not host_key:
            raise TopologyValidationError("Every shell wall needs a host key.")
        if host_key in by_host:
            raise TopologyValidationError(
                f"Duplicate shell side '{host_key}'."
            )
        if (
            not isinstance(line, list)
            or len(line) != 2
            or any(not isinstance(point, list) or len(point) != 3 for point in line)
        ):
            raise TopologyValidationError(
                f"Shell side '{host_key}' has invalid centerline geometry."
            )
        length = math.dist(line[0][:2], line[1][:2])
        if length + 1e-9 < tolerances["minimum_wall_span_m"]:
            raise TopologyValidationError(
                f"Shell side '{host_key}' is shorter than the minimum wall span."
            )
        angle = abs(
            math.degrees(
                math.atan2(
                    line[1][1] - line[0][1],
                    line[1][0] - line[0][0],
                )
            )
        ) % 90.0
        axis_error = min(angle, 90.0 - angle)
        if axis_error > tolerances["orthogonality_deg"]:
            raise TopologyValidationError(
                f"Shell side '{host_key}' is non-orthogonal."
            )
        by_host[host_key] = line
        side = _host_side(host_key)
        if side is None:
            raise TopologyValidationError(
                f"Shell side '{host_key}' does not identify a room side."
            )
        by_side.setdefault(side, []).append(line)

    expected = ["wall:west", "wall:north", "wall:east", "wall:south"]
    expected_sides = {"west", "north", "east", "south"}
    if set(by_side) != expected_sides:
        raise TopologyValidationError(
            "Shell must contain south, east, north, and west boundary sides."
        )
    if set(by_host) != set(expected):
        return
    for current, following in zip(expected, expected[1:] + expected[:1]):
        gap = math.dist(
            by_host[current][1][:2],
            by_host[following][0][:2],
        )
        if gap > tolerances["closure_m"]:
            raise TopologyValidationError(
                f"Shell corner gap between '{current}' and '{following}' "
                f"exceeds closure tolerance."
            )
    if _segments_cross(
        by_host["wall:south"],
        by_host["wall:north"],
    ) or _segments_cross(
        by_host["wall:east"],
        by_host["wall:west"],
    ):
        raise TopologyValidationError("Non-adjacent shell sides cross.")


def _segments_cross(
    first: list[list[float]],
    second: list[list[float]],
) -> bool:
    def orientation(a: list[float], b: list[float], c: list[float]) -> float:
        return (b[0] - a[0]) * (c[1] - a[1]) - (
            b[1] - a[1]
        ) * (c[0] - a[0])

    o1 = orientation(first[0], first[1], second[0])
    o2 = orientation(first[0], first[1], second[1])
    o3 = orientation(second[0], second[1], first[0])
    o4 = orientation(second[0], second[1], first[1])
    return o1 * o2 < 0 and o3 * o4 < 0


def _select_dominant(
    candidates: list[dict[str, Any]],
    *,
    ambiguity_tolerance: float | None = None,
    surface_name: str = "surface",
) -> dict[str, Any]:
    ordered = sorted(
        candidates,
        key=lambda item: (
            _candidate_bounds(item).width * _candidate_bounds(item).depth,
            float(item.get("confidence", 0.0)),
        ),
        reverse=True,
    )
    selected = ordered[0]
    if len(ordered) > 1 and ambiguity_tolerance is not None:
        selected_bounds = _candidate_bounds(selected)
        second_bounds = _candidate_bounds(ordered[1])
        selected_area = selected_bounds.width * selected_bounds.depth
        second_area = second_bounds.width * second_bounds.depth
        elevation_gap = abs(
            _candidate_elevation(selected, selected_bounds.minimum[2])
            - _candidate_elevation(ordered[1], second_bounds.minimum[2])
        )
        if (
            second_area >= selected_area * 0.9
            and (
                elevation_gap > ambiguity_tolerance
                or _bounds_iou_xy(selected_bounds, second_bounds) < 0.8
            )
        ):
            raise TopologyValidationError(
                f"Competing dominant {surface_name} candidates are ambiguous."
            )
    return selected


def _bounds_iou_xy(first: Bounds, second: Bounds) -> float:
    overlap_x = max(
        0.0,
        min(first.maximum[0], second.maximum[0])
        - max(first.minimum[0], second.minimum[0]),
    )
    overlap_y = max(
        0.0,
        min(first.maximum[1], second.maximum[1])
        - max(first.minimum[1], second.minimum[1]),
    )
    intersection = overlap_x * overlap_y
    first_area = first.width * first.depth
    second_area = second.width * second.depth
    union = first_area + second_area - intersection
    return intersection / union if union > 0 else 0.0


def _candidates_by_category(
    candidates: Iterable[dict[str, Any]],
    category: str,
) -> list[dict[str, Any]]:
    return [
        candidate
        for candidate in candidates
        if str(candidate.get("category", "")).lower() == category.lower()
    ]


def _candidate_sources(candidate: dict[str, Any]) -> list[str]:
    raw = candidate.get("source_ids")
    if isinstance(raw, list):
        return [str(item) for item in raw if str(item).strip()]
    identifier = candidate.get("id")
    return [str(identifier)] if identifier else []


def _candidate_bounds(candidate: dict[str, Any]) -> Bounds:
    evidence = candidate.get("evidence", {})
    raw = evidence.get("source_bounds") if isinstance(evidence, dict) else None
    geometry = candidate.get("geometry_for_revit", {})
    if not isinstance(raw, dict) and isinstance(geometry, dict):
        raw = geometry.get("profile_bounds")
    if not isinstance(raw, dict) and isinstance(geometry, dict):
        raw = geometry.get("bounds")
    if not isinstance(raw, dict):
        raw = _bounds_from_centerline(geometry)
    if not isinstance(raw, dict):
        raise TopologyValidationError(
            f"Candidate '{_safe_id(candidate)}' has no usable bounds."
        )
    minimum = _point(raw.get("min"), "minimum")
    maximum = _point(raw.get("max"), "maximum")
    if any(maximum[index] <= minimum[index] for index in range(2)):
        raise TopologyValidationError(
            f"Candidate '{_safe_id(candidate)}' has degenerate XY bounds."
        )
    return Bounds(minimum, maximum)


def _bounds_from_centerline(geometry: Any) -> dict[str, list[float]] | None:
    if not isinstance(geometry, dict):
        return None
    centerline = geometry.get("centerline")
    if not isinstance(centerline, list) or len(centerline) != 2:
        return None
    p0 = _point(centerline[0], "centerline")
    p1 = _point(centerline[1], "centerline")
    thickness = float(geometry.get("thickness_m", 0.2))
    height = float(geometry.get("height_m", 1.0))
    return {
        "min": [
            min(p0[0], p1[0]) - thickness / 2,
            min(p0[1], p1[1]) - thickness / 2,
            min(p0[2], p1[2]),
        ],
        "max": [
            max(p0[0], p1[0]) + thickness / 2,
            max(p0[1], p1[1]) + thickness / 2,
            min(p0[2], p1[2]) + height,
        ],
    }


def _point(value: Any, name: str) -> tuple[float, float, float]:
    if (
        not isinstance(value, list)
        or len(value) != 3
        or any(
            not isinstance(item, (int, float))
            or isinstance(item, bool)
            or not math.isfinite(float(item))
            for item in value
        )
    ):
        raise TopologyValidationError(f"Invalid {name} XYZ point.")
    return tuple(float(item) for item in value)


def _candidate_face_elevation(
    candidate: dict[str, Any],
    surface_name: str,
    bounds: Bounds,
) -> float:
    if surface_name == "floor":
        return bounds.maximum[2]
    if surface_name == "ceiling":
        return bounds.minimum[2]
    raise TopologyValidationError(f"Unknown horizontal surface '{surface_name}'.")


def _candidate_elevation(candidate: dict[str, Any], fallback: float) -> float:
    geometry = candidate.get("geometry_for_revit", {})
    value = geometry.get("elevation_m") if isinstance(geometry, dict) else None
    return float(value) if isinstance(value, (int, float)) else fallback


def _candidate_revit(candidate: dict[str, Any]) -> dict[str, Any]:
    value = candidate.get("revit", {})
    return value if isinstance(value, dict) else {}


def _configured_structural_family_preference(
    project_context: dict[str, Any] | None,
    category_name: str,
) -> str | None:
    if not isinstance(project_context, dict):
        return None
    category_rules = project_context.get("category_rules", {})
    if not isinstance(category_rules, dict):
        return None
    category = category_rules.get(category_name, {})
    if not isinstance(category, dict):
        return None
    for key in ("preferred_family_name_contains", "preferred_revit_family_contains"):
        value = category.get(key)
        if isinstance(value, str) and value.strip():
            return value.strip()
    return None


def _configured_structural_family_file_path(
    project_context: dict[str, Any] | None,
    category_name: str,
) -> str | None:
    if not isinstance(project_context, dict):
        return None
    category_rules = project_context.get("category_rules", {})
    if not isinstance(category_rules, dict):
        return None
    category = category_rules.get(category_name, {})
    if not isinstance(category, dict):
        return None
    for key in ("preferred_family_file_path", "preferred_revit_family_file_path"):
        value = category.get(key)
        if isinstance(value, str) and value.strip():
            return value.strip()
    return None


def _configured_structural_max_depth_m(
    project_context: dict[str, Any] | None,
    category_name: str,
) -> float | None:
    if not isinstance(project_context, dict):
        return None
    category_rules = project_context.get("category_rules", {})
    if not isinstance(category_rules, dict):
        return None
    category = category_rules.get(category_name, {})
    if not isinstance(category, dict):
        return None
    for key in ("max_depth_m", "max_section_depth_m"):
        value = category.get(key)
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            numeric = float(value)
            if math.isfinite(numeric) and numeric > 0:
                return numeric
    return None


def _configured_default_revit_type(
    project_context: dict[str, Any] | None,
    category_name: str,
) -> str | None:
    if not isinstance(project_context, dict):
        return None
    category_rules = project_context.get("category_rules", {})
    if not isinstance(category_rules, dict):
        return None
    category = category_rules.get(category_name, {})
    if not isinstance(category, dict):
        return None
    value = category.get("default_revit_type")
    if isinstance(value, str) and value.strip():
        return value.strip()
    return None


def _configured_finish_floor_thickness_m(
    project_context: dict[str, Any] | None,
) -> float | None:
    if not isinstance(project_context, dict):
        return None
    category_rules = project_context.get("category_rules", {})
    if not isinstance(category_rules, dict):
        return None
    category = category_rules.get("Floor", {})
    if not isinstance(category, dict):
        return None
    for key in ("default_thickness_m", "finish_floor_thickness_m", "thickness_m"):
        value = category.get(key)
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            numeric = float(value)
            if math.isfinite(numeric) and numeric > 0:
                return numeric
    return None


def _column_base_elevation_m(
    base_elevation: float | None,
    project_context: dict[str, Any] | None,
) -> float | None:
    if base_elevation is None:
        return None
    thickness = _configured_finish_floor_thickness_m(project_context)
    if thickness is None:
        return base_elevation
    return base_elevation - thickness


def _resolve_level_elevation(
    review_handoff: dict[str, Any],
    project_context: dict[str, Any] | None,
    level_name: str,
) -> float:
    for context in (project_context, review_handoff.get("project_context")):
        if not isinstance(context, dict):
            continue
        levels = context.get("levels", [])
        if not isinstance(levels, list):
            continue
        for level in levels:
            if (
                isinstance(level, dict)
                and str(level.get("name", "")).lower() == level_name.lower()
                and isinstance(level.get("elevation_m"), (int, float))
            ):
                return float(level["elevation_m"])
    return 0.0


def _candidate_observed_geometry(candidate: dict[str, Any]) -> dict[str, Any]:
    return {
        "candidate_id": _safe_id(candidate),
        "source_ids": _candidate_sources(candidate),
        "bounds": {
            "min": list(_candidate_bounds(candidate).minimum),
            "max": list(_candidate_bounds(candidate).maximum),
        },
        "geometry_for_revit": candidate.get("geometry_for_revit", {}),
    }


def _wall_thickness(candidates: list[dict[str, Any]]) -> float:
    values = []
    for candidate in candidates:
        geometry = candidate.get("geometry_for_revit", {})
        value = geometry.get("thickness_m") if isinstance(geometry, dict) else None
        if isinstance(value, (int, float)) and value > 0:
            values.append(float(value))
    return min(values) if values else 0.2


def _first_target_type(
    candidates: list[dict[str, Any]],
    fallback: str,
) -> str:
    for candidate in candidates:
        value = _candidate_revit(candidate).get("target_type")
        if isinstance(value, str) and value.strip():
            return value
    return fallback


def _safe_id(candidate: dict[str, Any]) -> str:
    value = str(candidate.get("id") or _candidate_sources(candidate)[0])
    return "".join(character if character.isalnum() else "_" for character in value)


def _point_line_distance_xy(
    point: tuple[float, float, float],
    line: list[list[float]],
) -> float:
    x, y = point[0], point[1]
    x0, y0 = line[0][0], line[0][1]
    x1, y1 = line[1][0], line[1][1]
    dx, dy = x1 - x0, y1 - y0
    length_squared = dx * dx + dy * dy
    if length_squared == 0:
        return math.hypot(x - x0, y - y0)
    parameter = max(0.0, min(1.0, ((x - x0) * dx + (y - y0) * dy) / length_squared))
    return math.hypot(x - (x0 + parameter * dx), y - (y0 + parameter * dy))


def _read_bytes(path: Path, label: str) -> bytes:
    try:
        return path.read_bytes()
    except FileNotFoundError as exc:
        raise TopologyValidationError(f"{label} not found: {path}") from exc


def _load_object(data: bytes, path: Path) -> dict[str, Any]:
    try:
        value = json.loads(data.decode("utf-8-sig"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        raise TopologyValidationError(f"Invalid JSON in {path}: {exc}") from exc
    if not isinstance(value, dict):
        raise TopologyValidationError(f"JSON root must be an object: {path}")
    return value


def _room_id(path: str) -> str:
    name = Path(path).name
    suffix = "_ai_revit_action_plan.json"
    return name[: -len(suffix)] if name.endswith(suffix) else Path(name).stem


def _default_output(action_plan_path: Path) -> Path:
    suffix = "_ai_revit_action_plan.json"
    if action_plan_path.name.endswith(suffix):
        return action_plan_path.with_name(
            action_plan_path.name[: -len(suffix)]
            + "_normalized_room_shell_plan.json"
        )
    return action_plan_path.with_name(
        action_plan_path.stem + "_normalized_room_shell_plan.json"
    )


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--action-plan", required=True, type=Path)
    parser.add_argument("--review-handoff", required=True, type=Path)
    parser.add_argument("--project-context", type=Path)
    parser.add_argument("--output", type=Path)
    for key in DEFAULT_TOLERANCES:
        parser.add_argument("--" + key.replace("_", "-"), type=float)
    args = parser.parse_args()
    overrides = {
        key: getattr(args, key)
        for key in DEFAULT_TOLERANCES
    }
    try:
        output = write_normalized_plan(
            args.action_plan,
            args.review_handoff,
            output_path=args.output,
            project_context_path=args.project_context,
            overrides=overrides,
        )
    except TopologyValidationError as exc:
        parser.error(str(exc))
    print(output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

