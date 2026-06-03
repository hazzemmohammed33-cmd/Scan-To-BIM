# Contract: Geo-Model Integration Policy

## Scope

This contract documents final classification behavior for geo-model integration tuning. It does not change the learned worker request/response schema or the raw geometry classifier contract.

## Inputs

Final fusion consumes:

- deterministic geometry/Tier-B segment classifications
- learned/model segment votes with coverage, vote ratio, confidence, mapped label, acceptance status, and rejection reason
- segment geometric features used by existing plausibility and completion checks
- existing runtime acceptance-gate configuration

## Acceptance Gate Policy

1. Existing runtime acceptance gates are the first authority for model-over-geometry decisions.
2. If EC-001 through EC-009 cannot be corrected because the gate is too strict, implementation may add or adjust a model-favoring loosened gate only when:
   - the affected class is explicit
   - the loosened behavior is regression-tested
   - final provenance indicates the model-favoring path
   - canonical architecture and contract docs describe the behavior
3. Room names and evidence-case IDs must not be used as runtime decision keys.

## Global Class Policies

### Door

- Geometry-only `Door` labels must be rejected when model evidence does not identify the same segment as a door through the accepted policy.
- Model-detected doors must survive geometry misses or disagreements when model evidence passes the accepted policy.

### Beam

- Model-detected beams are authoritative when model evidence passes the accepted policy.
- Geometry-only beams remain review-oriented unless accepted model evidence supports the structural label.

### Floor

- A segment classified as floor by either source must remain floor when that source passes the relevant runtime gate.
- Floor preservation must happen before the segment can fall through to clutter.

### Wall

- A model wall that passes the accepted policy must override geometry `ReviewRequired` for the same segment.
- Review may still be used when model evidence is unavailable, below gate, or invalidated by a documented quality gate.

### Window

- Model window labels that pass the accepted policy override geometry disagreement.
- Geometry-only window candidates must not override a model wall accepted for the same region.
- Blind-covered or partially occluded spans default to review unless strong non-color boundary evidence supports completion.

## Final Classification Provenance

Every affected final classification must preserve enough fields for review:

```text
label
source
fusion_outcome
learned_evidence_status
learned_coverage_ratio
learned_winning_vote_ratio
learned_mean_confidence
geometry_plausibility_status
fallback_reason
evidence_summary
```

Expected new or revised outcomes should distinguish:

- model/class-policy override: `learned_accepted_after_geometry_check`
- geometry-only false door rejected: `learned_door_rejects_geometry_door`
- geometry-only false window rejected: `learned_window_rejects_geometry_window`
- floor preserved from either source through existing accepted learned evidence or `geometry_fallback`
- review-first occluded window: `occluded_window_span_review_required`
- validated model-favoring loosened gate, if introduced

## Review-First Occluded Window Behavior

A partially occluded window span may be completed only when all are true:

1. A credible model or geometry anchor exists.
2. Strong non-color boundary evidence supports the missing span.
3. Completion remains within plausible window geometry.
4. The final provenance names the boundary evidence.

If those conditions are not met, final output must use `ReviewRequired` with an occlusion-related reason instead of inventing a confident full window.

Expected review-first fields:

```text
label: ReviewRequired
source: fusion
fusion_outcome: occluded_window_span_review_required
geometry_plausibility_status: occluded_window_boundary_insufficient
fallback_reason: occluded_window_span_uncertain
```

## Validation Requirements

Focused tests must cover:

- geometry-only false doors rejected
- model doors preserved when geometry misses
- model beams preserved when geometry misses or truncates
- floor preserved from either source
- model wall overriding geometry review
- geometry-only false window rejected over model wall
- occluded window review-first behavior
- learned-unavailable fallback remains explicit

Optional smoke validation should rerun the listed Area 1 evidence rooms when local data and the learned worker are available.
