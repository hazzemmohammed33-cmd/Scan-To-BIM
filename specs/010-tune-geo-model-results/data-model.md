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

Represents model evidence that may override or preserve final labels. For `Door`, `Beam`, `Wall`, and `Window`, the winning model label is authoritative only when the segment-level runtime acceptance gate passes.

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
- For `Door`, `Beam`, `Wall`, and `Window`, accepted model labels may override geometry labels for the same geo segment.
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
