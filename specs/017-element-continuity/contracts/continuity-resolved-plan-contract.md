# Contract: Continuity Draw Queue And Resolved Plan

## Draw Queue Manifest

`*_continuity_draw_queue.json` records reviewed normalized room-shell plans that
the user wants to resolve and draw together.

```json
{
  "schema_version": "1.0",
  "artifact_type": "continuity_draw_queue",
  "queue_id": "queue_20260616_001",
  "project_context_path": "config/project_context.json",
  "project_context_identity": "sha256",
  "status": "ready",
  "entries": [
    {
      "entry_id": "entry_room_a",
      "room_id": "room_a",
      "source_plan_path": ".tmp/room_a_normalized_room_shell_plan_reviewed.json",
      "source_plan_identity": "sha256",
      "review_state": "reviewed",
      "approval_summary": {
        "approved": 8,
        "rejected": 1,
        "pending_required": 0
      },
      "coordinate_status": {},
      "matrix_identity": "sha256",
      "eligibility_status": "eligible"
    }
  ],
  "diagnostics": []
}
```

Queue validation rules:

- `schema_version` and `artifact_type` are required.
- Every `source_plan_path` must exist and match `source_plan_identity`.
- Every entry must be reviewed with no unresolved required approvals.
- Every eligible entry must share one compatible coordinate frame.
- Stale, missing, unsafe, or incomplete entries block `Resolve and Draw Queue`.

## Continuity Resolved Plan

`*_continuity_resolved_plan.json`, produced by resolving a validated queue:

```text
python execution/element_continuity.py
  --queue .tmp/project_continuity_draw_queue.json
  --project-context config/project_context.json
```

The existing developer/test CLI may also accept repeated `--normalized-plan`
arguments for fixture and automation use, but the Studio UX should treat the
queue manifest as the primary input.

## Envelope

```json
{
  "schema_version": "1.0",
  "artifact_type": "continuity_resolved_plan",
  "source_set": {},
  "queue_manifest": {
    "queue_id": "queue_20260616_001",
    "queue_identity": "sha256",
    "entry_count": 2
  },
  "coordinate_status": {},
  "effective_continuity_tolerances": {},
  "canonical_actions": [],
  "superseded_actions": [],
  "continuity_groups": [],
  "hosted_dependency_remaps": [],
  "non_merge_reasons": [],
  "summary": {
    "queued_room_count": 0,
    "original_candidate_count": 0,
    "canonical_action_count": 0,
    "merged_group_count": 0,
    "superseded_action_count": 0,
    "non_merge_reason_count": 0,
    "blocked_queue_entry_count": 0
  },
  "review_items": [],
  "diagnostics": [],
  "warnings": []
}
```

## Source Set

```json
{
  "run_scope": "queued_proposed_candidates_only",
  "source_plans": [
    {
      "entry_id": "entry_room_a",
      "room_id": "room_a",
      "path": "room_a_normalized_room_shell_plan_reviewed.json",
      "identity": "sha256"
    }
  ],
  "project_context_identity": "sha256",
  "coordinate_frame_identity": "sha256"
}
```

All source plans must share compatible coordinate status and matrix identity.
`missing`, `demo-local-placement`, non-finite, stale, or inconsistent transforms
block automatic queued drawing.

## Effective Continuity Tolerances

Precedence is `CLI > project context > built-in`; effective values are always
written to the resolved artifact.

| Field | Purpose |
|---|---|
| `column_footprint_gap_m` | Maximum footprint separation for compatible column fragments |
| `column_vertical_overlap_ratio` | Minimum overlap ratio for column vertical spans |
| `column_section_delta_m` | Maximum section difference for compatible columns |
| `beam_axis_drift_m` | Maximum lateral drift for compatible beam axes |
| `beam_direction_delta_deg` | Maximum direction difference for beam grouping |
| `beam_elevation_delta_m` | Maximum elevation difference for beam grouping |
| `beam_section_delta_m` | Maximum section difference for compatible beams |
| `beam_interval_gap_m` | Maximum gap between compatible beam intervals |
| `slab_elevation_delta_m` | Maximum floor/ceiling elevation difference |
| `slab_boundary_gap_m` | Maximum adjacent slab boundary gap |
| `wall_axis_drift_m` | Maximum normal-axis drift for wall continuity |
| `wall_direction_delta_deg` | Maximum direction difference for wall grouping |
| `wall_span_gap_m` | Maximum gap between compatible wall spans |
| `wall_thickness_delta_m` | Maximum wall thickness/type difference |
| `evidence_strength_tie_delta` | Maximum evidence-strength difference still treated as a tie for centered axes |

All values must be finite and non-negative. Ratio values must be between 0 and
1.

## Evidence Strength

`evidence_strength` is a deterministic scalar from 0.0 to 1.0 used only for
choosing between `strongest_evidence` and `centered` axes after geometry
compatibility has already passed. Producers must use this precedence:

1. Explicit action confidence from the source plan when available.
2. Normalized point-count support.
3. Normalized observed span, area, or height coverage for the category.
4. Inferred geometry penalty.

If the absolute difference between two shifted compatible linear candidates is
less than or equal to `evidence_strength_tie_delta`, their axis selection is
`centered`. Otherwise the stronger candidate supplies the axis and the selection
is `strongest_evidence`.

## Continuity Group

```json
{
  "group_id": "continuity_group_column_01",
  "category": "column",
  "member_candidate_ids": ["room_a:column_01", "room_b:column_03"],
  "queue_entry_ids": ["entry_room_a", "entry_room_b"],
  "rooms_involved": ["room_a", "room_b"],
  "merge_status": "accepted",
  "compatibility_checks": [
    {
      "check": "footprint_gap_m",
      "measured": 0.025,
      "threshold": 0.10,
      "passed": true
    }
  ],
  "merge_rationale": "Compatible column footprints and vertical spans represent one physical column."
}
```

`merge_status=accepted` produces one canonical action. `review_required` creates
a review item and excludes affected members from automatic merge until resolved.
`rejected` leaves candidates separate and records non-merge reasons.

## Canonical Action

Canonical actions reuse the existing normalized action shape with additional
continuity fields:

```json
{
  "action_id": "canonical_column_01",
  "action": "create_column",
  "source_ids": ["segment_21", "segment_22", "segment_24"],
  "canonical_action_id": "canonical_column_01",
  "superseded_action_ids": ["column_01", "column_03"],
  "continuity": {
    "group_id": "continuity_group_column_01",
    "queue_entry_ids": ["entry_room_a", "entry_room_b"],
    "source_candidate_ids": ["room_a:column_01", "room_b:column_03"],
    "rooms_involved": ["room_a", "room_b"],
    "axis_selection": "union_profile",
    "merge_rationale": "Column footprints overlap after project transform."
  },
  "parameters": {
    "geometry_for_revit": {}
  }
}
```

Only canonical actions are eligible for native creation. Superseded actions must
not appear independently in dependency order.

## Superseded Action

```json
{
  "superseded_action_id": "column_03",
  "canonical_action_id": "canonical_column_01",
  "source_candidate_id": "room_b:column_03",
  "queue_entry_id": "entry_room_b",
  "source_room_id": "room_b",
  "source_ids": ["segment_24"],
  "reason": "Merged into canonical queued column."
}
```

Every superseded action maps to exactly one canonical action.

## Hosted Dependency Remap

```json
{
  "dependent_action_id": "family_window_01",
  "original_host_action_id": "wall_02",
  "canonical_host_action_id": "canonical_wall_01",
  "status": "remapped",
  "reason": "Original host wall was superseded by continuity resolution."
}
```

If a hosted dependency cannot map to exactly one canonical wall, status becomes
`review_required` and the dependent action is not executable.

## Non-Merge Reason

```json
{
  "candidate_ids": ["room_a:beam_01", "room_b:beam_02"],
  "category": "beam",
  "reason_code": "elevation_mismatch",
  "reason": "Beam elevations differ beyond continuity tolerance.",
  "measured_value": 0.22,
  "threshold_value": 0.05
}
```

Nearby candidates considered by the resolver but not merged must receive at
least one non-merge reason.

## Validation And Ordering

- Queue source identities match exact source bytes.
- Coordinate status is safe for cross-room continuity.
- Effective tolerances are finite and reported.
- Canonical action IDs are unique.
- Superseded actions are excluded from execution.
- Hosted dependencies reference canonical hosts or become review-only.
- Accepted groups cannot contain category, level, type, role, or geometry
  contradictions.
- Chain ambiguity blocks automatic merge for the affected group.

## Failure Behavior

Malformed queue manifests, stale source plans, unsafe coordinates, invalid
tolerances, duplicate canonical IDs, or contradictory accepted groups fail fast
and produce no trusted continuity artifact. Category-valid ambiguity produces
review items and non-merge diagnostics instead of a best-effort merge.
