# Data Model: Element Continuity Draw Queue

## Draw Queue Manifest

The user-selected collection of reviewed normalized room-shell plans that will
be resolved together before native creation.

Fields:

- `schema_version`
- `artifact_type`: `continuity_draw_queue`
- `queue_id`
- `project_context_path`
- `project_context_identity`
- `created_at_utc`
- `updated_at_utc`
- `entries[]`
- `status`: `ready`, `blocked`, `resolved`, or `drawn`
- `diagnostics[]`

Validation:

- Every queue entry points to a reviewed normalized room-shell plan.
- The queue is valid only when all entries are identity-current and share a
  compatible coordinate frame.
- A queue may be resolved many times before drawing, but drawing consumes the
  latest validated queue and continuity artifact.

## Queue Entry

One reviewed room plan selected for a queued draw.

Fields:

- `entry_id`
- `room_id`
- `source_plan_path`
- `source_plan_identity`
- `review_state`: `reviewed`, `stale`, `blocked`, or `drawn`
- `approval_summary`
- `coordinate_status`
- `matrix_identity`
- `added_at_utc`
- `last_validated_at_utc`
- `eligibility_status`: `eligible`, `stale_source`, `unsafe_coordinates`, or `incomplete_review`

Validation:

- Source identity must match the exact file bytes at resolve/draw time.
- Required review decisions must be complete before `eligibility_status` can be
  `eligible`.
- Missing, demo-only, inconsistent, or non-finite coordinates block automatic
  queue drawing.

## Continuity Source Set

The project-level input collection for one continuity run, derived from a draw
queue manifest.

Fields:

- `queue_id`
- `queue_identity`
- `source_plan_paths[]`
- `source_plan_identities[]`
- `project_context_identity`
- `coordinate_frame_identity`
- `rooms[]`
- `run_scope`: `queued_proposed_candidates_only`

Validation:

- Every source plan is a valid reviewed normalized room-shell plan.
- All source plans use compatible coordinate status and matrix identity.
- Demo-only or missing coordinates block automatic queue continuity.
- The first milestone accepts queued proposed candidates only.

## Continuity Candidate

One proposed wall, floor, ceiling, column, or beam eligible for continuity.

Fields:

- `candidate_id`
- `queue_entry_id`
- `source_plan_identity`
- `source_room_id`
- `action_id`
- `category`
- `level`
- `host_key`
- `structural_role`
- `target_type`
- `source_ids[]`
- `observed_geometry`
- `executable_geometry`
- `evidence_strength`
- `approval_state`

Validation:

- Geometry is finite and already in shared project coordinates.
- Category is one of wall, floor, ceiling, column, or beam.
- Candidates with unresolved required approval are not auto-merged into
  executable canonical actions.
- `evidence_strength` is a deterministic scalar from 0.0 to 1.0. The resolver
  reads explicit action confidence when present, otherwise derives strength from
  normalized support signals: source point count, observed span/area/height
  coverage, then inferred-geometry penalty. Candidates are considered tied when
  their strengths differ by at most `evidence_strength_tie_delta`.

## Continuity Tolerance Profile

Validated effective defaults used for grouping and canonicalization.

Fields:

- `profile_source`: `cli`, `project_context`, or `built_in`
- `column_footprint_gap_m`
- `column_vertical_overlap_ratio`
- `column_section_delta_m`
- `beam_axis_drift_m`
- `beam_direction_delta_deg`
- `beam_elevation_delta_m`
- `beam_section_delta_m`
- `beam_interval_gap_m`
- `slab_elevation_delta_m`
- `slab_boundary_gap_m`
- `wall_axis_drift_m`
- `wall_direction_delta_deg`
- `wall_span_gap_m`
- `wall_thickness_delta_m`
- `evidence_strength_tie_delta`

Validation:

- Numeric values are finite and non-negative.
- Ratio values are between 0 and 1.
- `evidence_strength_tie_delta` is between 0 and 1.
- Effective values are written into the continuity artifact.

## Continuity Group

A set of compatible candidates believed to represent one physical element.

Fields:

- `group_id`
- `category`
- `member_candidate_ids[]`
- `queue_entry_ids[]`
- `rooms_involved[]`
- `compatibility_checks[]`
- `merge_status`: `accepted`, `review_required`, or `rejected`
- `merge_rationale`
- `non_merge_reasons[]`

Validation:

- All members share category and compatible level/type/role constraints.
- Groups are stable regardless of input order.
- Chain ambiguity does not collapse incompatible endpoints into one group.

## Canonical Element Candidate

The single executable candidate produced from an accepted continuity group.

Fields:

- `canonical_action_id`
- `category`
- `source_candidate_ids[]`
- `superseded_action_ids[]`
- `merged_source_ids[]`
- `queue_entry_ids[]`
- `rooms_involved[]`
- `canonical_geometry`
- `observed_geometry[]`
- `axis_selection`: `strongest_evidence`, `centered`, or `union_profile`
- `merge_rationale`
- `effective_tolerances`
- `approval_state`

Validation:

- Canonical IDs are unique.
- Executable geometry is finite and category-valid.
- Superseded actions are not independently executable.
- Observed geometry remains available for audit.

## Superseded Candidate

A source action absorbed by a canonical element.

Fields:

- `superseded_action_id`
- `canonical_action_id`
- `source_candidate_id`
- `queue_entry_id`
- `source_room_id`
- `source_ids[]`
- `reason`

Validation:

- Each superseded candidate points to exactly one canonical action.
- Superseded candidates remain auditable but are excluded from native creation.

## Hosted Dependency Remap

Mapping from a hosted opening/family candidate to the canonical wall produced by
wall continuity.

Fields:

- `dependent_action_id`
- `original_host_action_id`
- `canonical_host_action_id`
- `status`: `remapped`, `review_required`, or `unchanged`
- `reason`

Validation:

- A hosted dependency may execute only when it maps to exactly one canonical
  host wall.
- Ambiguous host remaps become review-only.

## Non-Merge Reason

An explanation for a nearby candidate pair or group that was considered but not
merged automatically.

Fields:

- `candidate_ids[]`
- `category`
- `reason_code`
- `reason`
- `measured_value`
- `threshold_value`

Common reason codes:

- `category_mismatch`
- `level_mismatch`
- `type_or_thickness_mismatch`
- `direction_mismatch`
- `elevation_mismatch`
- `section_mismatch`
- `insufficient_overlap`
- `gap_exceeds_tolerance`
- `chain_ambiguity`
- `unsafe_coordinate_status`
- `stale_queue_entry`
- `host_not_unique`

## Continuity Resolved Plan

Schema `1.0` project-level handoff consumed by preview and native creation.

Fields:

- `schema_version`
- `artifact_type`: `continuity_resolved_plan`
- `source_set`
- `queue_manifest`
- `coordinate_status`
- `effective_continuity_tolerances`
- `canonical_actions[]`
- `superseded_actions[]`
- `continuity_groups[]`
- `hosted_dependency_remaps[]`
- `non_merge_reasons[]`
- `summary`
- `review_items[]`
- `diagnostics[]`
- `warnings[]`

Validation:

- Queue and source identities match exact source bytes.
- Only canonical actions are eligible for native creation.
- Superseded actions are excluded from dependency order.
- Review-only groups and ambiguous host remaps block only affected candidates.
