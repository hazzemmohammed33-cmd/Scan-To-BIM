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

## Vertical Rectangle Completion

The touching-boundary rule above remains unchanged. A separate post-fusion pass
supports vertically fragmented windows:

1. Select the largest strong learned `Window` anchor in each overlapping
   wall-plane cluster.
2. Merge lower co-planar `Window` seed members when they overlap the anchor's
   vertical band, are horizontally connected within the existing bridge
   distance, and either carry learned `Window` evidence or are existing small
   bridge promotions. Geometry-only near-window fragments do not widen the
   seed.
3. Search upward by at most half the merged lower seed height.
4. Accept only final `Window` or `opening_review` caps on the same plane whose
   own horizontal span is at least 80% inside the merged seed span.
5. Require a compatible cap band whose horizontal union covers at least 50% of
   the merged seed width, then close the rectangle at the highest qualifying
   cap.
6. Relabel a whole enclosed segment as `Window` only when it passes the same
   plane/orientation/thickness gates, has 80% horizontal containment, and its
   full vertical bounds fit with 0.05 m tolerance.

This path is intentionally allowed to override any previous semantic label,
including accepted clutter, but it never clips a segment and upper cap evidence
cannot widen the lower seed.
Completed records use:

```text
label: Window
source: fusion
fusion_outcome: window_vertical_rectangle_completion
geometry_plausibility_status: plausible_window_vertical_rectangle_member
method_id: classify.window_vertical_rectangle_completion
evidence_summary: includes anchor id, merged seed member ids, cap ids,
                  containment ratio, original label/outcome, and rectangle bounds
```

AI Revit review handoff additionally emits a synthetic `Window` candidate for
each proven rectangle using source ID `window_rectangle_segment_<anchor>`. The
candidate's bounds are the completed rectangle bounds, allowing room-shell
topology to draw one hosted window opening even when some interior scan
fragments remain separately labeled in the semantic preview.

For integrated reviewer previews, `*_semantic_labels.xyz` may color
non-floor/non-ceiling points inside a proven completion rectangle as `Window`
without changing the authoritative segment-level CSV/JSON label. The preview
may also append non-duplicated reduced-cloud residual points inside the proven
rectangle as `Window` when their RGB luminance is <= `70`. Lower seed corridors
may widen through co-planar final `Window` members from learned window evidence,
bridge promotion, or the `geometry_window_near_learned_window` path when the
member overlaps the seed vertical band and is horizontally connected within the
bridge distance.
