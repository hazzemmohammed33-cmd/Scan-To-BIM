# Data Model: Room Shell Topology

## Room Shell Evidence

Immutable evidence for one selected room:

- `room_id`
- `source_action_plan`, `source_review_handoff`, and SHA-256 identities
- `source_ids[]`
- floor, ceiling, wall, door, window, column, and beam observations
- point-cloud coordinate metadata reference

All coordinates are finite metric values. Evidence may be shared by dependent
actions but is never replaced by executable geometry.

## Local-to-Project Transform

Fields:

- `status`: `configured`, `identity`, `missing`, `demo-local-placement`
- `source_kind`: `matrix`, `origin_orientation_scale`, `identity`, `demo`
- `source_metadata`
- `matrix[16]`: canonical row-major affine 4x4 matrix
- `matrix_identity`: SHA-256 of canonical matrix values and source metadata
- `allow_local_placement_for_demo`

Validation:

- Matrix values are finite.
- Affine last row is valid within tolerance.
- Scale is non-zero and matrix is invertible.
- `missing` blocks non-demo execution.
- Preview and Revit projection consume the same matrix.

## Dominant Floor/Ceiling Pair And Room Footprint

The existing dominant pair and orthogonal four-sided footprint remain the
required shell basis. The pair records floor/ceiling elevations, level,
shared profile, height, support, and selection reason. The footprint records
four corners/sides, closure gap, orthogonality error, support, and status.

## Shell Wall

Fields:

- `action_id`, `side_id`, `host_key`
- `source_ids[]`, `observed_geometry[]`
- `provenance`: `observed`, `normalized`, `extended`, `inferred`
- executable centerline/base/top/height/thickness
- confidence/evidence
- `required_for_closure`, approval, and execution state
- optional consolidation provenance

One wall maps to one footprint side. Inferred required walls begin pending and
block the room until approved.

## Opening Candidate

Fields:

- `action_id`, `opening_kind`, `host_key`
- grouped `source_ids[]`
- `observed_geometry[]`
- host-coordinate center/interval
- `estimated_width_m`, `estimated_height_m`, `estimated_sill_m`
- `rounded_width_m`, `rounded_height_m`
- Door hosted-family target width equals `rounded_width_m` plus
  `door_frame_width_allowance_m`; opening and raw fallback geometry do not.
- corner points, confidence, evidence
- approval and execution state

Validation:

- Exactly one valid completed host wall.
- Related same-kind fragments are grouped before estimation.
- Window minimum is `0.35 x 0.35 m`.
- Door minimum is `0.60 x 1.80 m` with credible floor contact.
- Opening is contained in the host and does not cross corners or incompatible
  openings.

## Family Type Realization

Used by doors, windows, columns, and beams.

Fields:

- `category`
- `mode`: `reuse_generated`, `matched_existing`, `duplicated_resized`,
  `raw_opening_fallback`, `deferred`
- `source_family`, `source_type`
- `selected_family`, `selected_type`
- `generated_type_name`
- `estimated_dimensions_m`
- `rounded_target_dimensions_m`
- `actual_dimensions_m`
- `dimension_parameter_names`
- `match_score`
- `verification_tolerance_m`
- `status`
- `failure_code`, `failure_reason`

Validation:

- Generated type lookup precedes duplication.
- Existing project types are never resized in place.
- A duplicated type is accepted only after regeneration and dimension
  verification within `0.005 m`.
- One opening candidate has exactly one final realization.

## Column Candidate

Fields:

- `action_id`
- grouped `source_ids[]`
- center point and footprint
- base/top elevations and height
- estimated and rounded width/depth
- level and structural role
- confidence/evidence
- family realization
- approval/execution state

Grouping requires footprint overlap or distance at most `0.10 m` and vertical
overlap at least `0.60` of the shorter span.

## Beam Candidate

Fields:

- `action_id`
- grouped `source_ids[]`
- centerline, elevation, direction, and length
- estimated and rounded width/depth
- level and structural role
- confidence/evidence
- family realization
- approval/execution state

Grouping requires compatible direction, elevation, collinearity, proximity,
and linear interval continuity.

## Consolidated Element Action

Fields:

- `canonical_action_id`
- `action`, category, target type, level, host, and role
- `source_action_ids[]`
- `superseded_action_ids[]`
- merged `source_ids[]` and evidence
- union executable geometry
- confidence provenance
- `consolidation_rule`
- `effective_overlap_tolerance_m`
- overlap metrics

Validation:

- Consolidation occurs before Revit creation.
- All members have compatible category, type, level, host, room, and role.
- Required geometric overlap exceeds tolerance.
- Touching only at a boundary does not consolidate.
- Canonical IDs and merged provenance are deterministic.

## Optional Item Execution

Fields:

- `action_id`
- `state`: `ready`, `attempting`, `created`, `fallback_created`, `deferred`
- `attempts[]`
- `created_element_id`
- `created_type_id`
- `failure_code`, `failure_reason`

State transitions:

```text
ready
-> attempting existing/reused type
-> attempting duplicated type
-> attempting applicable fallback
-> created | fallback_created | deferred
```

Each optional item executes inside a Revit subtransaction. Rollback of that
subtransaction leaves no type or instance residue.

## Inference Approval

Fields:

- `item_action_id`
- `item_kind`: `wall` or `opening`
- `state`: `pending`, `approved`, `rejected`, `locked`
- reviewer and UTC timestamp

Approval of a door/window candidate authorizes the ordered hosted-family and
raw-opening fallback policy. Overall confirmation never changes per-item state.

## Normalized Room Shell Plan

Schema `1.1` fields:

- source artifacts and identities
- `room_id`, message, confirmation requirement
- `coordinate_status` with canonical transform
- `effective_tolerances`
- dominant surfaces and footprint
- `actions[]`
- `review_items[]`
- `diagnostics[]`
- `consolidations[]`
- warnings

Action IDs are unique after consolidation. Source IDs may repeat only for
documented dependencies or consolidation provenance.

## Approved Execution Snapshot

Immutable representation containing:

- exact normalized-plan identity
- canonical transform identity
- approval states
- canonical executable action IDs
- superseded action IDs
- rejected and deferred action IDs
- dependency-ordered actions
- snapshot identity

Any file, transform, consolidation, or approval change produces a different
snapshot identity.

## Revit Execution Result

Fields:

- room and snapshot identities
- transaction status and shell status
- created elements and native IDs
- approved, rejected, deferred, and failed actions
- family sizing decisions
- generated/reused type decisions
- raw fallback usage
- coordinate transform identity/status
- consolidation records
- warnings limited to execution/result concerns

Required failures report `rolled_back`. Optional realization failures report
`committed` with item-specific `deferred_actions`.
