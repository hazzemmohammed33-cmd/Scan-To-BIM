# Data Model: RandLA Geometric Fusion

## Scene-Level RandLA Prediction

Point-wise learned output for one reduced scene.

Fields:

- `schema_version` (string)
- `label_space` (string)
- `point_count` (int)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string)
- `chunked_internally` (bool)
- `predictions` (list of point predictions)

Validation:

- `point_count` must match the reduced scene bundle point count.
- Every prediction `point_index` must be in `[0, point_count - 1]`.
- `confidence` must be finite and in `[0, 1]`.
- Duplicate final prediction rows for the same point are invalid after worker merge.
- Unknown `label_space` or unmappable `class_id` values must not become accepted learned evidence.

## Geometric Segment

Existing segment produced by deterministic region growing.

Fields:

- `segment_index` (int)
- `point_count` (int)
- `reduced_point_indices` (derived from reduced point-to-segment assignment)
- `geometric_features` (orientation, dimensions, PCA features, Z-band relation, context evidence)
- `tier_b_label` (project label)
- `tier_b_confidence` (float)
- `tier_b_rule_outcome` (string)

Validation:

- `segment_index` must reference an existing `SegmentCluster`.
- Reduced point membership must come from the existing region-growing assignment map.
- Segments with no assigned reduced points cannot accept learned evidence.

## Learned Segment Evidence

RandLA point predictions aggregated onto one geometric segment.

Fields:

- `segment_index` (int)
- `segment_point_count` (int)
- `matched_prediction_count` (int)
- `mapped_prediction_count` (int)
- `coverage_ratio` (float)
- `winning_raw_class_id` (int, optional)
- `winning_raw_class_name` (string, optional)
- `mapped_label` (project label, optional)
- `winning_vote_ratio` (float)
- `mean_confidence` (float)
- `top_competing_classes` (list of class summaries)
- `label_space` (string)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string)
- `status` (enum)
- `rejection_reason` (string, optional)

Statuses:

- `accepted`
- `below_threshold`
- `unavailable`
- `invalid`
- `unmappable`

Validation:

- Ratios must be finite and in `[0, 1]`.
- `accepted` requires mapped label, coverage >= `0.50`, winning vote ratio >= `0.60`, and mean confidence >= `0.70` unless runtime config explicitly overrides those values.
- Non-accepted evidence must include a rejection reason.
- Top competing classes must be derived only from points belonging to the segment.
- Raw furniture classes (`table`, `chair`, `sofa`, `bookcase`) must be preserved in `winning_raw_class_name` or `top_competing_classes` even when the mapped project label is `Clutter` or `ReviewRequired`.

## Board Completion Evidence

Deterministic geometry evidence that fills or regularizes an incomplete raw RandLA `board` prediction.

Fields:

- `segment_index` (int)
- `raw_class_id` (int: S3DIS `11`)
- `raw_class_name` (string: `board`)
- `wall_plane_association` (string, optional)
- `rectangular_extent` (object: min/max or corner points)
- `filled_gap_ratio` (float)
- `completion_reason` (string)
- `review_status` (string)

Validation:

- Board completion requires raw RandLA `board` evidence and a plausible wall-mounted planar/rectangular geometry support.
- Filled extents must be derived from deterministic geometry, not raw RandLA point boundaries alone.
- Completed board evidence must remain reviewable and must not silently become a structural wall, beam, or column label.

## Raw Furniture Evidence

Raw learned evidence for furniture-like categories that the current project label vocabulary does not model as final BIM classes.

Fields:

- `raw_class_id` (int)
- `raw_class_name` (string: `table`, `chair`, `sofa`, or `bookcase`)
- `mapped_label` (project label: `Clutter` or `ReviewRequired`)
- `segment_index` (int)
- `vote_ratio` (float)
- `mean_confidence` (float)

Validation:

- Furniture categories are preserved as learned provenance.
- Furniture categories do not become final project labels in this feature.
- Geometry may bound furniture segments, but deterministic geometric rules must not pretend to classify furniture type.

## Geometric Plausibility Result

Deterministic validation of whether a learned label is physically plausible for a segment.

Fields:

- `segment_index` (int)
- `learned_label` (project label)
- `plausible` (bool)
- `checked_rules` (list of rule IDs)
- `failure_reasons` (list of strings)
- `geometry_summary` (orientation, Z-band/context, dimensions, support evidence)

Validation:

- `plausible=false` must provide at least one failure reason.
- BIM-critical labels require explicit rule coverage before learned evidence can correct geometry.
- Beam and column learned labels remain valid RandLA evidence, but final acceptance requires restored deterministic beam/column geometric support and keeps geometric segment boundaries as the final extents.

## Fusion Policy

The named policy that resolves learned evidence and geometry into a final label.

Fields:

- `policy_name` (string)
- `minimum_coverage_ratio` (float)
- `minimum_winning_vote_ratio` (float)
- `minimum_mean_confidence` (float)
- `trusted_classes` (list of labels or empty for all mapped labels)
- `bim_critical_labels` (list of labels)
- `degraded_behavior` (string)
- `source_precedence` (string)

Validation:

- Thresholds must be finite and in `[0, 1]`.
- Built-in defaults must match code defaults, checked-in YAML, CLI examples, xUnit tests, contracts, canonical docs, and smoke artifacts.
- CLI values override checked-in config; config values override built-in defaults.

## Fusion Decision

The resolved explanation for one segment's final label.

Fields:

- `segment_index` (int)
- `outcome` (enum)
- `final_label` (project label)
- `final_confidence` (float)
- `decision_source` (string)
- `learned_evidence` (reference or embedded summary)
- `geometric_evidence` (reference or embedded summary)
- `plausibility_result` (optional)
- `fallback_reason` (string, optional)
- `review_status` (string)

Outcomes:

- `learned_and_geometry_agree`
- `learned_accepted_after_geometry_check`
- `geometry_fallback`
- `degraded_learned_unavailable`
- `invalid_learned_evidence`
- `below_learned_threshold`
- `review_required`

Validation:

- Exactly one fusion decision must exist for each classified segment.
- Learned-accepted outcomes require accepted learned evidence and a passing plausibility result.
- Fallback and rejected outcomes require a machine-readable reason.
- Final label must not be `Unknown`.

## Final Segment Classification

Durable artifact row consumed by reviewers and downstream stages.

Fields:

- `segment_index` (int)
- `label` (project label)
- `confidence` (float)
- `source` (string)
- `decision_tier` (string)
- `promotion_status` (string)
- `residual_reason` (string)
- `method_ids` (list)
- `context_evidence` (object)
- `randla_label_space` (string, optional)
- `checkpoint_area` (string, optional)
- `checkpoint_snapshot` (string, optional)
- `evidence_summary` (string or structured object)
- `fusion_outcome` (string)
- `learned_coverage_ratio` (float, optional)
- `learned_winning_vote_ratio` (float, optional)
- `learned_mean_confidence` (float, optional)

Validation:

- Exactly one record exists per classified segment.
- Records must be reviewable without re-running inference.
- If learned evidence is rejected, the artifact must still expose the rejection reason.

## RandLA Observation Summary

Room-level artifact for observing checkpoint behavior before fusion policy changes.

Fields:

- `schema_version` (string)
- `room_id` (string)
- `observation_role` (string: `fixed_baseline` or `configurable_second_room`)
- `checkpoint_area` (string)
- `checkpoint_snapshot` (string)
- `label_space` (string)
- `raw_category_histogram` (object)
- `mapped_label_histogram` (object)
- `confidence_stats` (object)
- `accuracy_against_annotations` (float, optional)
- `outputs` (colored point-cloud paths and prediction arrays)

Validation:

- `office_1` observation must use `observation_role=fixed_baseline`.
- The configurable second representative room must use `observation_role=configurable_second_room`.
- `room_id` and `observation_role` must come from explicit CLI arguments, not path inference.
- The two-room observation gate is incomplete unless both roles are present before final fusion authority is finalized.
- Annotation-derived accuracy may be present only when annotation files exist.
- Annotation labels must not be used as model input features.
- Outputs are observation artifacts and must not be required for runtime fusion.

## .NET Validation Harness

Dedicated C# test project for deterministic classifier and pipeline behavior.

Fields:

- `project_path` (string: `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`)
- `test_framework` (string: `xUnit`)
- `target_framework` (string)
- `covered_areas` (list: classifier aggregation, geometry plausibility, artifact writing, threshold precedence, worker fallback)
- `test_result` (pass/fail)

Validation:

- Build and smoke runs alone are insufficient for this feature.
- The test project must use xUnit.
- The test project must reference `PointCloudEngine/PointCloudEngine.csproj`.
- Focused classifier, fusion, artifact, threshold precedence, and fallback tests must pass before implementation is considered complete.

## Degraded Operation Record

Run-level and segment-level evidence that learned inference was unavailable or rejected.

Fields:

- `reason` (string)
- `worker_status` (string, optional)
- `checkpoint_identity` (optional)
- `affected_segment_count` (int)
- `fallback_source` (string)

Validation:

- Worker-unavailable runs must still produce final segment classifications from deterministic geometry.
- Degraded records must not pretend learned evidence was available.
