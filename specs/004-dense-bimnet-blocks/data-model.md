# Data Model: Dense BIM-Net Block Semantic Prior

## Scene Block

Represents one fixed-size world-space block sent to BIM-Net.

Fields:

- `block_id` (string): stable ID for the block in a run.
- `origin_world` (`x,y,z` float): minimum world coordinate of the block.
- `voxel_size_m` (float): must be `0.02`.
- `grid_size` (int): must be `96`.
- `stride_m` (float): must be `0.96` for generated neighboring blocks.
- `occupancy_grid` (bool `96 x 96 x 96`): occupied voxels from reduced scan points.
- `point_indices` (array int): reduced-cloud point indices covered by the block.

Validation:

- `voxel_size_m == 0.02`.
- `grid_size == 96`.
- Block physical size is `1.92 m`.
- Empty blocks may be skipped and must not call the sidecar.

## Dense Block Prediction

Per-block output from the dense BIM-Net sidecar.

Fields:

- `block_id` (string)
- `schema_version` (string): `1.0`.
- `labels` (int `96 x 96 x 96`): BIM-Net class ID per voxel.
- `confidences` (float `96 x 96 x 96`): confidence per voxel in `[0,1]`.
- `occupied_only` (bool): true when only occupied voxels are semantically meaningful.

Validation:

- Shape must match `96 x 96 x 96`.
- Confidence must be finite and in `[0,1]`.
- Unknown class IDs are treated as residual/fallback.

## World Semantic Field

Merged semantic prediction in world/reduced-cloud coordinates.

Fields:

- `schema_version` (string): `1.0`.
- `voxel_size_m` (float): `0.02`.
- `merge_strategy` (string): `confidence_weighted_vote`.
- `points` (array): point-level semantic records after projection.
- `voxels` (optional array): sparse voxel-level semantic records for QA/debugging.

Point semantic record:

- `point_index` (int)
- `x`, `y`, `z` (float)
- `label` (`SegmentLabel`-compatible string)
- `confidence` (float)
- `source` (string): `dense_bimnet` or `fallback`
- `vote_count` (int): number of block predictions contributing.

Validation:

- Each covered point has one merged label/confidence.
- Points with no coverage are residual.
- Merge is deterministic for identical inputs.

## Residual Region

Points/voxels that must continue through deterministic geometry.

Reasons:

- `low_confidence`
- `clutter`
- `uncovered`
- `unknown_class`
- `hvac_like`
- `sidecar_unavailable`
- `malformed_prediction`

Fields:

- `reason` (string)
- `point_indices` (array int)
- `count` (int)
- `recommended_path` (string): `tier_b_geometry` or `hvac_geometry`

Validation:

- Every low-confidence, unlabeled, clutter, or HVAC-like point/region appears in residual routing.
- Residual routing never blocks Tier-B fallback.

## Fragmentation Report

QA summary for architectural dense predictions.

Fields:

- `schema_version` (string): `1.0`.
- `class_components` (array)
- `fallback_counts` (object)
- `warnings` (array string)

Class component record:

- `label` (string)
- `component_count` (int)
- `small_component_count` (int)
- `largest_component_point_count` (int)
- `fragmentation_score` (float)

Validation:

- Wall, floor, and ceiling are reported when present.
- Fragmented architectural predictions are flagged before downstream handoff treats them as final BIM elements.
