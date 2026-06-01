# Data Model: Integrate Corrected RandLA Runtime

## Corrected RandLA Runtime Source

Represents the auditable 006 branch state used for migration.

**Fields**

- `source_branch`: expected `006-randla-net-review`
- `baseline_commit`: expected to include `8e7d228`
- `changed_files`: files considered for migration
- `migration_decision`: `port_behavior`, `port_docs`, `already_covered`, or `do_not_port`
- `rationale`: why the file or behavior was handled that way

**Validation Rules**

- Baseline commit must be present in local git history before implementation tasks start.
- Each migrated behavior must be traceable to a source file or documented decision.

## Effective Runtime Settings

Final resolved settings used for a run after built-ins, config, CLI, and script parameters are applied.

**Fields**

- `voxel_size`
- `randla_coverage_target`
- `randla_min_vote`
- `randla_min_mean_confidence`
- `randla_timeout_seconds`
- `randla_endpoint`
- `randla_backend`
- `projection_enabled`
- `source_precedence`: records whether each value came from built-in, config, CLI, or script

**Validation Rules**

- `voxel_size` must be positive and defaults to `0.02` for this validation profile.
- `randla_coverage_target` must resolve to `1.0` / `100%`.
- `randla_min_vote` must resolve to `0.70`.
- Confidence and ratio values must be finite and in `[0, 1]`.
- Run summaries must expose the resolved values.

## Full-Coverage Learned Prediction Set

Worker response used by segment aggregation.

**Fields**

- `schema_version`
- `requested_point_count`
- `prediction_count`
- `point_index`
- `raw_class_id`
- `raw_class_name`
- `mapped_label`
- `confidence`
- `label_space`
- `checkpoint_area`
- `checkpoint_snapshot`
- `backend`
- `coverage_status`

**Validation Rules**

- `prediction_count` must equal `requested_point_count`.
- Point indices must be unique and cover every requested point, or response order must be explicitly order-preserving.
- Confidence values must be finite and in `[0, 1]`.
- Label space must be compatible with the project mapper.

## Reduced-Scene Semantic Output

Primary visual review artifact for this feature.

**Fields**

- `output_path`
- `point_count`
- `label_palette`
- `source_run_id`
- `projection_status`: expected `not_projected` for the primary artifact
- `effective_runtime_settings`

**Validation Rules**

- Must represent final reduced-scene segment labels.
- Must not depend on full-room nearest-neighbor projection to be reviewable.

## Area Batch Run Summary

Per-room summary produced or dry-run-printed by sequential execution.

**Fields**

- `area_path`
- `room_id`
- `input_room`
- `output_dir`
- `command`
- `dry_run`
- `effective_runtime_settings`
- `learned_status`
- `fallback_or_degraded_reason`
- `exit_code`

**Validation Rules**

- Each room output directory must be isolated.
- Dry-run commands must be pasteable PowerShell commands.
- Runtime defaults must match the single-room command unless explicitly overridden.

## Nested RandLA Checkout State

Diagnostic record for `tmp/randla_official_reference/RandLA-Net`.

**Fields**

- `path`
- `parent_git_status`
- `nested_git_status`
- `state_type`: `clean`, `modified_child`, `untracked_child`, `gitlink_dirty`, or `not_a_nested_checkout`
- `recommended_action`

**Validation Rules**

- Diagnosis must not clean, delete, deinitialize, or stage nested files.
- Parent commits must not include unrelated nested checkout artifacts.
