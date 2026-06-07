# Data Model: Room Shell Topology

## Room Shell Evidence

Input evidence associated with one selected room.

Fields:

- `room_id`
- `source_action_plan`
- `source_ids[]`
- `floor_candidates[]`
- `ceiling_candidates[]`
- `wall_fragments[]`
- `door_observations[]`
- `window_observations[]`
- `coordinate_status`

Validation:

- One room is processed per normalized artifact.
- Source IDs must exist in the source action plan.
- Coordinates must be finite metric values.
- Evidence remains immutable and separate from executable geometry.

## Dominant Floor/Ceiling Pair

Fields:

- `floor_action_id`
- `ceiling_action_id`
- `floor_elevation_m`
- `ceiling_elevation_m`
- `shared_profile`
- `height_m`
- `support_score`
- `selection_reason`

Validation:

- Ceiling elevation must exceed floor elevation.
- Shared profile must have positive area.
- Ambiguous pairs remain review-only.
- Height and footprint must satisfy effective topology tolerances.

## Room Footprint

Fields:

- `footprint_id`
- `kind`: `orthogonal_four_sided`
- `corners[4]`
- `sides[4]`
- `closure_gap_m`
- `orthogonality_error_deg`
- `support_score`
- `status`: `valid`, `review_required`, `rejected`

Relationships:

- Derived from one dominant floor/ceiling pair.
- Each shell wall maps to exactly one footprint side.

Validation:

- Four non-crossing sides form one closed loop.
- Adjacent sides are orthogonal within the effective tolerance.
- No side is duplicated or degenerate.

## Shell Wall

Fields:

- `action_id`
- `side_id`
- `source_ids[]`
- `host_key`
- `provenance`: `observed`, `normalized`, `extended`, `inferred`
- `observed_geometry[]`
- `executable_centerline`
- `base_elevation_m`
- `top_elevation_m`
- `height_m`
- `thickness_m`
- `confidence`
- `evidence[]`
- `required_for_closure`
- `approval_state`
- `execution_state`

Validation:

- One wall per footprint side.
- Executable centerline endpoints match side corners within tolerance.
- Base/top match the selected floor/ceiling.
- Inferred walls begin in `pending`.
- A required inferred wall is executable only when `approved`.

## Opening Candidate

Fields:

- `action_id`
- `opening_kind`: `door` or `window`
- `host_key`
- `source_ids[]`
- `provenance`: `observed_gap`, `projected_open_leaf`, `window_occlusion`, `inferred`
- `observed_geometry[]`
- `center_parameter`
- `width_m`
- `height_m`
- `base_or_sill_m`
- `corner_points`
- `confidence`
- `evidence[]`
- `approval_state`
- `execution_state`

Validation:

- Exactly one valid shell-wall host.
- Positive width and height.
- Rectangle remains inside the wall's horizontal and vertical extents.
- Required corner clearance is satisfied.
- Openings on one host do not overlap.
- Inferred openings begin in `pending`.

## Hosted Family Candidate

Fields:

- `action_id`
- `opening_action_id`
- `family_category`
- `requested_family`
- `requested_type`
- `placement_point`
- `host_key`
- `level`
- `execution_state`: `ready`, `deferred_missing_family`, `review_required`, `created`

Validation:

- Depends on an approved valid opening and created host wall.
- Family symbol must match category and be active before placement.
- Missing family content defers this entity only; it does not invalidate the
  opening.

## Inference Approval

Fields:

- `item_action_id`
- `item_kind`: `wall` or `opening`
- `state`: `pending`, `approved`, `rejected`
- `reviewed_by`
- `reviewed_at_utc`

State transitions:

```text
pending -> approved
pending -> rejected
approved -> rejected (before execution snapshot)
rejected -> approved (before execution snapshot)
approved -> locked (inside approved execution snapshot)
```

Validation:

- Overall confirmation does not change a per-item state.
- Every inferred executable item must be `approved`.
- Rejected or pending required walls block the target room.

## Normalized Room Shell Plan

Fields:

- `schema_version`
- `artifact_type`
- `source_action_plan`
- `source_action_plan_identity`
- `room_id`
- `message_to_user`
- `needs_user_confirmation`
- `coordinate_status`
- `effective_tolerances`
- `dominant_surfaces`
- `footprint`
- `actions[]`
- `review_items[]`
- `warnings[]`

Validation:

- `artifact_type` is `normalized_room_shell_plan`.
- Source identity is SHA-256 of exact source action-plan bytes.
- All action IDs and host keys are unique.
- The shell is closed before openings become executable.
- Pending approvals remain non-executable.

## Approved Execution Snapshot

Immutable in-memory representation created after review.

Fields:

- normalized-plan identity
- approved item IDs
- rejected item IDs
- deferred family item IDs
- executable actions in dependency order
- snapshot identity

State transitions:

```text
plan loaded
-> topology validated
-> approvals collected
-> room executable or room blocked
-> snapshot locked
-> Revit preflight
-> transaction committed or rolled back
```

Validation:

- Snapshot identity covers normalized-plan bytes plus explicit approval states.
- A stale file or changed approval set requires a new snapshot.
- Duplicate ledger checks use the snapshot identity.

