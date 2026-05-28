# Contract: RandLA Observation Artifacts

## Purpose

Define the operator-facing artifacts produced when RandLA is run without fusion so reviewers can understand checkpoint behavior before final segment-routing changes.

## Scope

This contract covers observation and validation only. It does not replace the runtime scene prediction contract used by the C# pipeline.

## Inputs

### Required

- `input_room` or annotation-derived room source
- `room_id`
- `observation_role` (`fixed_baseline` for `office_1`, `configurable_second_room` for the second representative room)
- `checkpoint` identity
- `label_space`
- output directory

### Optional

- annotation directory for evaluation metrics
- sub-grid size for official-style S3DIS preprocessing
- number of voting passes
- colored point-cloud export path

## Output: Observation Summary

**Schema version**: `1.0.0`

Required fields:

- `schema_version`
- `room_id`
- `observation_role`
- `status`
- `label_space`
- `checkpoint_area`
- `checkpoint_snapshot`
- `point_count`
- `prediction_count`
- `raw_category_histogram`
- `mapped_label_histogram`
- `confidence_stats`
- `outputs`

Optional fields:

- `accuracy_against_annotations`
- `subcloud_point_count`
- `sub_grid_size`
- `num_votes`
- `notes`

## Output: Visual Artifacts

Observation should provide at least one visualizable point-cloud output:

- colored full-room PLY or XYZRGB
- optional subcloud colored PLY
- optional prediction `.npz` for numeric inspection

## Rules

1. Observation must not apply geometric segment fusion.
2. Observation must report raw RandLA categories before project-label collapse.
3. If annotations are available, they may be used for evaluation metrics but must not be included as model input features.
4. Observation artifacts may be stored under `.tmp/` or `ml/artifacts/` and remain disposable unless explicitly promoted to a tracked summary.
5. Observation output must identify the checkpoint and label space used.
6. Observation commands must accept `--room-id` and `--observation-role`; these fields must not be inferred from paths.
7. Fusion authority cannot be finalized until observation summaries exist for both `office_1` with `observation_role=fixed_baseline` and one configurable second representative room with `observation_role=configurable_second_room`.

## Failure Semantics

- Missing checkpoint bundle: fail the observation run.
- Unknown label space: fail the observation run.
- Missing `--room-id` or `--observation-role`: fail the observation run.
- Missing or duplicate observation roles in the two-room gate: keep fusion authority unresolved.
- Annotation directory missing when accuracy is requested: run without accuracy or fail with a clear diagnostic, depending on the command mode.
- Non-finite prediction confidence: reject the affected prediction and report invalid evidence.
