# Data Model: RandLA-Net Review and Experimental Pipeline Integration

## Interop Scene Bundle

The reduced-scene export written by C# for the RandLA worker.

Fields:
- `scene_dir` (string)
- `scene_xyz_path` (string)
- `scene_metadata_path` (string)
- `scene_rgb_path` (string, optional)
- `point_count` (int)
- `rgb_available` (bool)
- `interop_contract_version` (string)

Validation:
- `scene_xyz_path` and `scene_metadata_path` are required.
- `point_count` must match the number of rows in `scene.xyz`.
- If `rgb_available=true`, `scene_rgb_path` must exist and contain exactly `point_count` rows.
- The exported point order is the canonical reduced-cloud point order used by both the worker and C# aggregation.

## ReducedCloudPointAssignment

The deterministic mapping from reduced-cloud point index to region-growing segment index.

Fields:
- `point_index` (int)
- `segment_index` (int, optional)
- `assigned` (bool)

Validation:
- `point_index` must be in `[0, point_count - 1]`.
- `assigned=false` means region growing did not keep that point in a final segment and the point must not contribute to a segment vote.
- Assigned rows must reference an existing `SegmentCluster.Index`.

## RandLaSceneRequest

Request sent from C# to the RandLA worker.

Fields:
- `scene_dir` (string)
- `scene_xyz_path` (string)
- `scene_metadata_path` (string)
- `scene_rgb_path` (string, optional)
- `label_space` (string, optional)
- `max_points_per_pass` (int, optional)

Validation:
- The request describes one reduced-scene bundle, not one segment.
- `max_points_per_pass`, if supplied, bounds worker-side chunking or windowing while preserving one merged prediction set for the scene.

## RandLaCheckpointConfig

The runtime configuration that tells the worker which trained model bundle to load.

Fields:
- `checkpoint_root` (string)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string, optional)
- `checkpoint_format` (string): `tensorflow_checkpoint`

Validation:
- `checkpoint_root` must resolve to a directory containing the selected area-specific bundle.
- The selected bundle must contain a `checkpoint` manifest plus matching `.meta`, `.index`, and `.data-*` files.
- `checkpoint_snapshot`, if supplied, must match the selected files or the worker's resolved manifest target.

## RandLaPointPrediction

One point-wise semantic prediction returned by the worker.

Fields:
- `point_index` (int)
- `class_id` (int)
- `confidence` (float)

Validation:
- `point_index` must be in `[0, point_count - 1]`.
- `confidence` must be finite and in `[0, 1]`.
- Duplicate `point_index` values are not allowed in the final merged response.

## RandLaScenePrediction

The full scene response returned by the worker.

Fields:
- `schema_version` (string)
- `label_space` (string)
- `point_count` (int)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string)
- `chunked_internally` (bool)
- `predictions` (list of `RandLaPointPrediction`)

Validation:
- `point_count` must match the scene bundle point count.
- `checkpoint_area` and `checkpoint_snapshot` must identify the model bundle used for the response.
- If `chunked_internally=true`, the response must still be merged back into one prediction set keyed by the original reduced-cloud point indices.
- Missing point indices are allowed only if the response is explicitly partial and the aggregation layer treats that as reduced coverage.

## RandLaWorkerHealth

The readiness state reported by the worker before inference begins.

Fields:
- `status` (string)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string)
- `checkpoint_format` (string)
- `rgb_supported` (bool)
- `backend` (string, optional)
- `detail` (string, optional)

Validation:
- Healthy status requires a complete checkpoint bundle and successful model load.
- Reported checkpoint identity must match the configured or auto-resolved bundle.
- `backend`, when present, must identify which worker path is active.

## SegmentSemanticVote

The aggregation result for one existing `SegmentCluster`.

Fields:
- `segment_index` (int)
- `segment_point_count` (int)
- `matched_prediction_count` (int)
- `mapped_prediction_count` (int)
- `coverage_ratio` (float)
- `winning_label` (`SegmentLabel`, optional)
- `winning_vote_ratio` (float)
- `mean_confidence` (float)
- `accepted` (bool)
- `rejection_reason` (string, optional)

Validation:
- `coverage_ratio` must be in `[0, 1]`.
- `accepted=true` requires a mapped winning label plus configured minimums for coverage, vote dominance, and confidence.
- `accepted=false` requires a non-empty `rejection_reason`.

## Final Segment Classification Record

The final per-segment output after RandLA aggregation and Tier-B fallback.

Fields:
- `segment_index` (int)
- `label` (`SegmentLabel`)
- `confidence` (float)
- `source` (string): `randla` or `tier_b`
- `randla_label_space` (string, optional)
- `evidence_summary` (string, optional)

Validation:
- Exactly one final record exists per segment.
- `source=randla` requires an accepted `SegmentSemanticVote`.
- `source=tier_b` is used whenever RandLA does not produce an accepted vote.
- `evidence_summary`, when present, must explain whether the segment used accepted RandLA evidence or why it fell back.
