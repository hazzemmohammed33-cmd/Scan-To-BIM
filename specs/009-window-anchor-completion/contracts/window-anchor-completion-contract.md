# Contract: Window Anchor Completion

## Scope

This contract documents final classification behavior for window completion. It does not change the RandLA worker request or response contract.

## Completion Preconditions

A non-window segment may be promoted to `Window` only when all of the following are true:

1. Learned inference is available for the run.
2. At least one learned window anchor exists.
3. The candidate is not already handled by direct learned window authority.
4. The candidate has plausible vertical window/opening geometry.
5. The candidate touches or nearly touches the learned anchor in room coordinates.
6. The candidate and anchor overlap in the expected window height band.
7. The candidate has opening-boundary or wall-plane offset support, not proximity alone.
8. The candidate's original deterministic label is wall-like or review-oriented; ordinary clutter is not pulled into completion.

## Completed Fragment Output

Expected final classification fields:

```text
label: Window
source: fusion
fusion_outcome: randla_window_anchor_geometry_completion
geometry_plausibility_status: plausible_window_anchor_completion
evidence_summary: includes anchor id/distance/overlap/reason
```

Learned provenance fields should remain populated from the candidate vote when present. When the candidate has no useful learned vote, the learned status should still make that clear while the evidence summary identifies the learned anchor.

## Negative Candidate Output

If the candidate is merely nearby but lacks required geometry support, it must keep the existing fallback result. The completion rule must not convert it to `Window`.

## Artifact Requirements

CSV and JSON final-classification artifacts must preserve:

- final label
- source
- fusion outcome
- learned evidence status
- geometry plausibility status
- fallback or evidence summary

## Validation Requirements

Tests must cover:

- positive anchor completion
- non-touching nearby fragment rejection
- implausible geometry rejection
- learned-unavailable fallback preservation

Current focused validation lives in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
