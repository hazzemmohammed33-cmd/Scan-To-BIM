# Contract: Geo-Model Integration Policy

## Scope

This contract documents final classification behavior for geo-model integration tuning. It does not change the learned worker request/response schema or the raw geometry classifier contract.

## Inputs

Final fusion consumes:

- deterministic geometry/Tier-B segment classifications
- learned/model segment votes with coverage, vote ratio, confidence, mapped label, acceptance status, and rejection reason
- segment geometric features used by existing plausibility and completion checks
- existing runtime acceptance-gate configuration for audit metadata, not for vetoing priority model labels

## Acceptance Gate Policy

1. Model labels for `Door`, `Beam`, `Wall`, and `Window` are authoritative over geometry regardless of runtime acceptance status, model confidence, or geometry-plausibility status.
2. Runtime acceptance and geometry-plausibility statuses must remain in final provenance for audit, but they must not veto priority model labels.
3. Geometry-only false `Door` labels must be rejected when the model does not identify the same segment as `Door`.
4. Room names and evidence-case IDs must not be used as runtime decision keys.

## Global Class Policies

### Door

- Geometry-only `Door` labels must be rejected when model evidence does not identify the same segment as `Door`.
- Model-detected doors must survive geometry misses or disagreements regardless of confidence, acceptance status, or geometry plausibility.

### Beam

- Model-detected beams are authoritative regardless of confidence, acceptance status, or geometry plausibility.
- Geometry-only beams remain review-oriented unless model evidence supports the structural label.

### Floor

- A segment classified as floor by either source must remain floor unless an explicit invalidation rule applies.
- Floor preservation must happen before the segment can fall through to clutter.

### Wall

- A model wall must override geometry `ReviewRequired` for the same segment regardless of confidence, acceptance status, or geometry plausibility.
- Review may still be used when model evidence is unavailable.

### Window

- Model window labels override geometry disagreement regardless of confidence, acceptance status, or geometry plausibility.
- Geometry-only window candidates must not override a model wall for the same region.
- Blind-covered or partially occluded spans are completion-first when indentation or non-color boundary evidence suggests a wider span; otherwise they fall back to review.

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

The integration-mode visual XYZ artifact must also apply model priority at point
level for `Door`, `Beam`, `Wall`, `Window`, and `Floor`. This is required because
model-only views are point-level RandLA predictions, while fused CSV rows are
segment-level decisions; model-priority points inside a larger wall segment must
remain visible in integration-mode Rhino inspection. The visual artifact remains
segment-bounded: reduced points without a segment assignment must be omitted
rather than shown as `Unknown`.

Expected new or revised outcomes should distinguish:

- model/class-policy override: `learned_*_priority_override`
- model/source agreement under priority policy: `learned_priority_agreement`
- geometry-only false door rejected: `learned_door_rejects_geometry_door`
- geometry-only false window rejected: `learned_window_rejects_geometry_window`
- model floor preserved: `learned_floor_priority_preserved`
- geometry-only unsupported door rejected: `geometry_door_without_model_support`
- occluded window completion: `randla_window_anchor_geometry_completion`
- occluded window review fallback: `occluded_window_span_review_required`

## Post-Fusion Door Rectification Artifact

After final fusion, each final `Door` segment may produce a conservative
rectangular completion candidate. This is an artifact-level BIM/review aid, not
a mutation of raw/reduced scan points or final segment labels.

Required outputs:

```text
*_door_completion.json
*_door_completion.xyz
```

`*_door_completion.json` must record the source segment index, source/fusion
metadata, original extent, completed extent, dominant wall-plane axis, completed
corners, bottom floor snap distance, review status, and completion reason.
`*_door_completion.xyz` must visualize synthetic filled rectangles using the
door color so Rhino review can compare the completed panel against the semantic
point cloud and downstream BIM handoff can consume a rectangular door candidate.

## Completion-First Occluded Window Behavior

A partially occluded window span should attempt completion when all are true:

1. A credible model or geometry anchor exists.
2. Indentation or non-color boundary evidence supports the missing span.
3. Completion remains within plausible window geometry.
4. The final provenance names the boundary evidence.

If those conditions are not met, final output must use `ReviewRequired` with an occlusion-related reason.

Expected review fallback fields:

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
- occluded window completion-first behavior and review fallback
- learned-unavailable fallback remains explicit

Optional smoke validation should rerun the listed Area 1 evidence rooms when local data and the learned worker are available.
