# Data Model: Tune Geo-Model Integration Results

## Source Classification

Represents a label proposed by one source before final integration.

**Fields**

- `segment_index`: Stable segment identifier within a room run.
- `label`: Proposed project label such as `Wall`, `Door`, `Window`, `Beam`, `Floor`, `Clutter`, or `ReviewRequired`.
- `confidence`: Source confidence or rule confidence when available.
- `source`: Origin, such as geometry/Tier-B or learned/model evidence.
- `evidence_status`: Acceptance/rejection state when produced by learned/model aggregation.

**Validation Rules**

- Every segment must have a deterministic geometry/Tier-B classification before final fusion.
- Learned/model evidence must be treated as unavailable unless a vote exists for the segment and passes validation.

## Learned/Model Evidence

Represents model evidence that may override or preserve final labels. For `Door`, `Beam`, `Column`, `Wall`, and `Window`, the winning non-clutter model label is authoritative only when the segment-level runtime acceptance gate passes.

**Fields**

- `segment_index`
- `winning_label`
- `coverage_ratio`
- `winning_vote_ratio`
- `mean_confidence`
- `accepted`
- `rejection_reason`
- `geometry_plausibility_status`

**Validation Rules**

- Existing runtime acceptance gates define whether learned/model evidence may relabel a geo segment.
- For `Door`, `Beam`, `Column`, `Wall`, and `Window`, accepted non-clutter model labels may override geometry labels for the same geo segment.
- Geometry plausibility failures must be recorded in final provenance when an accepted model-priority label is retained.

## Conflict Resolution Policy

Represents the ordered global class rules used by final fusion.

**Fields**

- `affected_label`: Door, Beam, Floor, Wall, or Window.
- `preferred_source`: Learned/model, geometry, either source, or review.
- `acceptance_gate`: Source-of-truth threshold check for learned evidence.
- `fallback_behavior`: Final behavior when preferred evidence is unavailable or below gate.
- `provenance_outcome`: Final `FusionOutcome` value.

**Validation Rules**

- Policies are global for the affected labels and must not depend on room names or evidence-case IDs.
- Door, beam, wall, and window model authority applies only to threshold-accepted segment votes.
- Floor preservation accepts either source unless an explicit invalidation rule applies.
- Occluded window behavior is completion-first when indentation or non-color boundary evidence suggests a wider span; otherwise it falls back to review.

## Integrated Classification

Represents the final per-segment classification emitted by fusion.

**Fields**

- `segment_index`
- `label`
- `confidence`
- `source`
- `fusion_outcome`
- `learned_evidence_status`
- `learned_coverage_ratio`
- `learned_winning_vote_ratio`
- `learned_mean_confidence`
- `geometry_plausibility_status`
- `fallback_reason`
- `evidence_summary`

**Validation Rules**

- Final output must explain why a source won, why fallback happened, or why review is required.
- Final output must not silently demote an accepted model wall, door, beam, or window to review.
- Final output must not promote geometry-only false doors/windows when model evidence rejects or contradicts the geometry label.
- Final output must preserve floor from either source unless an explicit invalidation rule applies.
- Integrated semantic XYZ must render final classifications on geometry segment point sets; point-level model boundaries are model-mode inspection only.

## Plane-Compatible Geo Segment

Represents a deterministic region-growing segment whose member points have passed spatial neighborhood, normal-angle, color/orientation, and plane-offset compatibility gates before segment-level classification or RandLA vote aggregation.

**Fields**

- `segment_index`
- `point_indices`
- `normal_angle_threshold_degrees`
- `plane_offset_threshold_m`
- `plane_boundary_enabled`
- `local_tangent_plane_evidence`
- `split_reason` when a neighbor is rejected across a non-coplanar boundary

**Validation Rules**

- Neighboring surface points or subregions may merge only when both the normal-angle gate and plane-offset/coplanarity gate pass.
- Plane-offset/coplanarity is evaluated as the absolute neighbor point distance along the current accepted point normal, `abs(dot(neighbor - current, current_normal))`, before the neighbor joins the segment.
- Checked-in defaults use maximum normal-angle difference `5 deg` and maximum plane offset `0.05 m`.
- Segments that exceed either gate must keep distinct geo segment IDs before segment-level RandLA coverage, vote, and confidence are aggregated.
- Effective segmentation gate values must be loggable/reportable so validation can prove which defaults or CLI overrides produced the segment IDs.

## Studio Integrated Job Options

Represents the request options Studio sends when creating a backend integrated-mode upload job.

**Fields**

- `run_segment_classification`: Must be true for integrated classification.
- `classification_mode`: Must be `integration` for the primary Studio integrated-mode workflow.
- `scan_quality_thresholds_path`: Checked-in preflight threshold profile path used for this job.
- `randla_endpoint`: Local worker endpoint used when learned evidence is attempted.
- `randla_min_coverage`
- `randla_min_vote`
- `randla_min_confidence`
- `area_name`
- `room_name`

**Validation Rules**

- `classification_mode` accepts the same aliases/values as backend `PipelineConfig`; Studio should send canonical `integration`.
- RandLA threshold values must be finite numbers in `[0, 1]`.
- The scan-quality threshold profile must resolve to an allowed local checked-in profile or another explicitly accepted backend path.
- Missing optional Studio fields must fall back to the same runtime source of truth used by CLI integrated runs, not to unrelated API-only defaults.

## Studio Integration Evidence Summary

Represents UI-readable diagnostics derived from final classification artifacts.

**Fields**

- `total_segments`
- `label_counts`
- `source_counts`
- `fusion_outcome_counts`
- `learned_evidence_status_counts`
- `accepted_model_priority_counts`
- `below_threshold_counts`
- `review_required_reasons`
- `beam_evidence`: Count and representative rows for `Beam` labels and beam-related fallback outcomes.

**Validation Rules**

- The summary must be derived from `segment_classifications.csv` or JSON fields, not from RGB values in the XYZ preview.
- Beam and column summaries must distinguish accepted model structural priority (`learned_beam_priority_override` or `learned_column_priority_override`) from geometry-only structural review (`geometry_structural_without_learned_support`) and below-threshold learned evidence.
- Missing classification artifact must produce an unavailable diagnostic state, not demo/fallback evidence.

## Preflight Diagnostic

Represents scan-quality gate details shown after a backend preflight failure or available for completed jobs.

**Fields**

- `artifact_path`
- `pd_pts_per_m3_p10`
- `pd_pts_per_m3_p10_min`
- `pd_p10_above_threshold`
- `doc_p10`
- `doc_p10_min`
- `doc_p10_above_threshold`
- `threshold_profile`
- `failure_message`

**Validation Rules**

- Failed preflight remains a failed backend job.
- If a preflight artifact is available, Studio/API diagnostics must prefer concrete metric values over generic density-gate copy.
- If the artifact is unavailable, the UI may show a concise fallback message that names the output folder and expected `*_preflight.json` artifact.

## Evidence Case Anchor

Represents a named visual/regression anchor from the spec.

**Fields**

- `case_id`: EC-001 through EC-009.
- `area_room`: Area and room name.
- `image_reference`: Screenshot number supplied by the user.
- `observed_failure`: What went wrong in integration.
- `expected_policy`: Global policy validated by the case.

**Validation Rules**

- Evidence cases validate global class policy and must not become special-case runtime lookup rules.
- Each implementation slice must include at least one focused regression test or smoke validation tied to the relevant evidence case.

## Review Required Region

Represents a final uncertain region needing reviewer attention.

**Fields**

- `segment_index`
- `label = ReviewRequired`
- `fallback_reason`
- `evidence_summary`
- `review_reason`

**Validation Rules**

- Review is valid for unresolved conflict cases where model evidence does not provide a threshold-accepted authoritative priority label.
- Review must include an actionable reason, such as `occluded_window_span_uncertain`.
- Review must not override threshold-accepted learned/model evidence for affected priority classes.
