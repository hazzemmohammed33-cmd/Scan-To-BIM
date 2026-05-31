# Contract: Segment Fusion Evidence and Final Classification

## Purpose

Define how scene-level RandLA point predictions are aggregated onto existing geometric segments and how final classification artifacts expose the decision.

## Input Contracts

### Reduced Scene Point Identity

- `scene.xyz` row index is the canonical reduced-scene point identity.
- `ReducedPointSegmentAssignments` maps each reduced-scene point index to a segment index or an unassigned marker.
- Final fusion must not use a separate full-resolution remapping as the primary segment vote source.

### RandLA Scene Prediction

The learned response must include:

- `schema_version`
- `label_space`
- `point_count`
- `checkpoint_area`
- `checkpoint_snapshot`
- `predictions`

Each prediction contains:

- `point_index`
- `class_id`
- `confidence`

The active `custom_tf1_xyzrgb_bridge` worker must produce these predictions
with the official-style S3DIS path: 0.04m subcloud inference, official spatial
sampling/voting, and deterministic voxel-membership projection back to every
requested worker scene point.
The legacy raw multi-block bridge is diagnostic-only and must not be the
production worker source for boundary-sensitive fusion.

## Learned Segment Evidence

Each segment must receive a learned evidence record.

Required fields:

- `segment_index`
- `segment_point_count`
- `matched_prediction_count`
- `mapped_prediction_count`
- `coverage_ratio`
- `winning_raw_class_id`
- `winning_raw_class_name`
- `mapped_label`
- `winning_vote_ratio`
- `mean_confidence`
- `top_competing_classes`
- `checkpoint_area`
- `checkpoint_snapshot`
- `label_space`
- `status`
- `rejection_reason`

## Acceptance Rules

Learned evidence is accepted only when all are true:

1. `coverage_ratio >= effective.minimum_coverage_ratio`
2. `winning_vote_ratio >= effective.minimum_winning_vote_ratio`
3. `mean_confidence >= effective.minimum_mean_confidence`
4. `mapped_label` is present
5. the geometry plausibility check passes for `mapped_label`

Initial default thresholds:

- `minimum_coverage_ratio = 0.50`
- `minimum_winning_vote_ratio = 0.60`
- `minimum_mean_confidence = 0.70`

## Geometry Plausibility Check

The plausibility check must return:

- `plausible`
- `checked_rules`
- `failure_reasons`
- `geometry_summary`

If `plausible=false`, learned evidence cannot choose the final label.

## Observed Category Policies

### S3DIS Architectural Openings

- Raw S3DIS `window` evidence maps to project `Window`.
- Raw S3DIS `door` evidence maps to project `Door`.
- Door and window raw evidence must not be silently collapsed to `Clutter`.

### Board

- Raw S3DIS `board` evidence must be preserved as learned provenance.
- Confident partial board evidence may seed deterministic rectangular completion.
- Board completion must use wall/plane association and rectangular geometry support.
- Raw RandLA board point boundaries must not be used as the final extent without deterministic completion/review.

### Beam and Column

- Beam and column must be available as deterministic geometric classifier labels.
- Raw RandLA beam/column evidence can support final labels only after threshold and geometry plausibility gates pass.
- Geometric segment boundaries control final extents when RandLA boundaries bleed into adjacent walls, ceilings, or clutter.
- In integrated runs where learned predictions are available, geometry-only `Beam` or `Column` labels must be routed to `ReviewRequired` unless accepted RandLA evidence supports the same structural label.

### Furniture

- Raw RandLA furniture classes (`table`, `chair`, `sofa`, `bookcase`) must be preserved in learned evidence and final artifacts.
- Furniture classes do not become final project labels in this feature.
- The final mapped project label for furniture remains `Clutter` or `ReviewRequired` unless a later feature expands the project label vocabulary.

### Window

- Accepted RandLA `window` evidence overrides wall-like geometric labels (`Wall`, `WallCandidate`, `FinishSurface`, `FinishSurfaceCandidate`) when the deterministic window plausibility gate passes.
- RandLA `Window` evidence is authoritative for the same segment when coverage and mean confidence pass. This includes accepted `Window` votes and strong soft `Window` votes that fall slightly below the final winning-vote override threshold.
- A geometry-only `Window` segment may remain `Window` when it is within the configured window-neighborhood distance of RandLA `window` evidence.
- Non-window wall/finish/clutter/review fragments must not be promoted to `Window` by proximity alone.
- When learned window anchors exist, isolated geometry-only `Window` segments are routed to `Clutter`.

## Final Classification Outcomes

Allowed outcomes:

- `learned_and_geometry_agree`
- `learned_accepted_after_geometry_check`
- `learned_window_overrides_geometry_wall`
- `randla_window_authority`
- `geometry_window_near_learned_window`
- `geometry_window_without_learned_neighbor`
- `geometry_structural_without_learned_support`
- `geometry_fallback`
- `degraded_learned_unavailable`
- `invalid_learned_evidence`
- `below_learned_threshold`
- `review_required`

## Artifact Requirements

Final CSV/JSON artifacts must allow a reviewer to answer:

1. What label was assigned?
2. Which source controlled the decision?
3. What did RandLA propose?
4. Did RandLA pass thresholds?
5. Did geometry plausibility pass?
6. Why did fallback or review happen?
7. Which checkpoint and label space produced the learned evidence?

## Failure Semantics

- Missing segment assignment map: fail learned fusion and use deterministic fallback only if the run explicitly supports degraded operation.
- Point-count mismatch between scene bundle and learned response: reject learned evidence.
- Unknown label space or unmappable class IDs: reject affected learned evidence.
- Non-finite confidence, coverage, or vote ratio: reject affected learned evidence.
- Final output may not contain `Unknown` labels.
