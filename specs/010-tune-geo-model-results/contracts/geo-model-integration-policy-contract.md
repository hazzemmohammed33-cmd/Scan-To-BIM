# Contract: Geo-Model Integration Policy

## Scope

This contract documents final classification behavior for geo-model integration tuning. It does not change the learned worker request/response schema or the raw geometry classifier contract.

Studio/API launch and review behavior for this same integrated run is covered by [studio-integrated-mode-contract.md](studio-integrated-mode-contract.md). The UI must display this contract's final fusion evidence; it must not reinterpret final beam, door, wall, window, or floor labels using old geometry-classifier assumptions.

## Inputs

Final fusion consumes:

- deterministic geometry/Tier-B segment classifications
- learned/model segment votes with coverage, vote ratio, confidence, mapped label, acceptance status, and rejection reason
- segment geometric features used by existing plausibility and completion checks
- existing runtime acceptance-gate configuration that defines whether model evidence may relabel a geo segment
- region-growing geometry segments that preserve clear vertical/horizontal orientation boundaries and adjacent non-coplanar plane boundaries by default

## Acceptance Gate Policy

1. Model labels for `Door`, `Beam`, `Column`, `Wall`, and `Window` are authoritative over geometry only when the segment-level RandLA vote passes configured coverage, vote, and confidence thresholds.
2. Runtime acceptance and geometry-plausibility statuses must remain in final provenance for audit; geometry plausibility must not create point-level integrated boundaries.
3. Geometry-only false `Door` labels must be rejected when the model does not identify the same segment as `Door`.
4. Room names and evidence-case IDs must not be used as runtime decision keys.
5. Integrated visual/output boundaries must come from geometry segmentation, not model point-level prediction boundaries.
6. Geometry segmentation must not merge clearly horizontal beam/soffit surfaces into clearly vertical wall surfaces when the orientation boundary gate is enabled.
7. Geometry segmentation must not merge neighboring surfaces into one segment unless both normal-angle compatibility and plane-offset/coplanarity compatibility pass. Checked-in defaults are maximum normal-angle difference `5 deg` and maximum plane offset `0.05 m`.
8. If the top RandLA label is a non-clutter priority class and coverage plus confidence pass, integration may retain that model label as a soft priority result even when the segment is mixed below the strict winning-vote gate; accepted `Clutter` must not trigger occluded-window review by proximity alone.

## Region-Growing Boundary Policy

Region growing is the upstream owner of geo segment identity. Before final fusion aggregates RandLA point evidence to a segment, the segmenter must reject neighboring surface merges that exceed either configured gate:

```text
normal_angle_threshold_degrees: 5
plane_offset_threshold_m: 0.05
plane_offset_method: local tangent-plane point-to-plane distance
```

The local tangent-plane distance is `abs(dot(neighbor - current, current_normal))` for each candidate region-growing neighbor edge. The effective values must be visible through config/CLI parsing and pipeline logs or smoke summaries. A regression sample with adjacent but non-coplanar surfaces must retain distinct geo segment IDs before integrated RandLA voting.

## Global Class Policies

### Door

- Geometry-only `Door` labels must be rejected when model evidence does not identify the same segment as `Door`.
- Model-detected doors must survive geometry misses or disagreements when the segment-level model vote is accepted.

### Beam / Column

- Model-detected beams and columns are authoritative when the segment-level model vote is accepted.
- Geometry-only beams and columns remain review-oriented unless model evidence supports the structural label.
- Accepted model `Clutter` votes do not get structural override authority.

### Floor

- A segment classified as floor by either source must remain floor unless an explicit invalidation rule applies.
- Floor preservation must happen before the segment can fall through to clutter.

### Wall

- A model wall must override geometry `ReviewRequired` for the same segment when the segment-level model vote is accepted.
- Review may still be used when model evidence is unavailable.

### Window

- Model window labels override geometry disagreement when the segment-level model vote is accepted.
- Mixed but confident model window winners may still become final windows through soft model-priority routing instead of review.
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

The integration-mode visual XYZ artifact must color geometry segment point sets
from the final segment classification. Point-level RandLA labels are allowed in
model-mode inspection artifacts only; they must not create blotchy integrated
door, beam, wall, window, or floor boundaries.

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
The batch runner must keep this as a separate artifact and must not append it to
the primary integration-mode semantic XYZ.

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
- model beams and columns preserved when geometry misses or truncates
- floor preserved from either source
- model wall overriding geometry review
- geometry-only false window rejected over model wall
- occluded window completion-first behavior and review fallback
- learned-unavailable fallback remains explicit
- non-coplanar adjacent surfaces remain separate segments before RandLA vote aggregation

Optional smoke validation should rerun the listed Area 1 evidence rooms when local data and the learned worker are available.
