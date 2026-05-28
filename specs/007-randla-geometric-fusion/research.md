# Research: RandLA Geometric Fusion

## Decision: Keep RandLA Scene-Level, Then Aggregate Onto Segments

**Decision**: RandLA must run on the scene or reduced-scene bundle, not on isolated geometric segments. The fusion layer aggregates point-wise predictions onto existing reduced-scene segments.

**Rationale**: RandLA is trained as a point-wise semantic segmentation model and uses local room context. Feeding isolated segments removes surrounding context and is likely to confuse classes such as beam, wall, door, window, table, and clutter. The existing pipeline already preserves reduced-point-to-segment assignments, so aggregation can reuse deterministic segment identity.

**Alternatives considered**:

- Classify isolated segments directly with RandLA: rejected because it changes the model input distribution and loses context.
- Replace geometric segments with RandLA point clusters: rejected because downstream BIM handoff is already segment-based and the user trusts the geometric segmenter.

## Decision: Use Reduced-Scene Points For Final Fusion Voting

**Decision**: Final learned segment evidence is computed from reduced-scene points that already have canonical segment assignments.

**Rationale**: This avoids a second full-resolution remapping problem and keeps the fusion contract aligned with the current region-growing output. Full-resolution observation can still exist for review, but final fusion must use the same point identity as the segmenter.

**Alternatives considered**:

- Vote from full-resolution RandLA predictions back to reduced segments: rejected for this feature because nearest-neighbor projection can smear boundaries and complicate provenance.
- Store both full and reduced evidence for final decision: deferred until reduced-scene fusion is stable.

## Decision: Moderate Initial Learned-Evidence Thresholds

**Decision**: Initial acceptance thresholds are:

- minimum segment coverage: `0.50`
- minimum winning vote ratio: `0.60`
- minimum mean confidence: `0.70`

**Rationale**: These values let RandLA help with weak geometric classification while rejecting obvious noisy votes. They are stricter than the current confidence default and less brittle than a conservative policy that would rarely accept learned evidence.

**Alternatives considered**:

- Conservative `0.70 / 0.70 / 0.80`: safer, but likely underuses learned evidence during research iteration.
- Permissive `0.30 / 0.50 / 0.60`: useful for exploration, but too risky for final segment labels.
- No defaults in spec: rejected because the constitution requires runtime source-of-truth clarity for default-affecting behavior.

## Decision: Add Geometry Plausibility Before Learned Acceptance

**Decision**: Learned evidence can choose the final label only after deterministic geometry marks the learned label physically plausible for the segment.

**Rationale**: The user has a strong segmenter but weaker classifier. Geometry should not always win, but it should veto learned labels that are physically incompatible with a segment's orientation, position, shape, or context. This keeps learned evidence useful without silently overriding BIM-critical geometry.

**Alternatives considered**:

- Geometry always wins: too conservative and does not address the weak-classifier problem.
- RandLA wins after thresholds only: rejected because false confident labels can still occur.
- Review all disagreements: safe but slows iteration and reduces automation.

## Decision: Separate Official Observation From Runtime Fusion

**Decision**: Official-style S3DIS observation remains a validation and inspection path. Runtime fusion still consumes scene-level worker predictions aligned to reduced-scene point identity.

**Rationale**: Official S3DIS observation uses annotation folders to build evaluation data and compute accuracy. Real pipeline scans do not have annotation folders, so the production seam must remain scene-bundle based. Observation is still useful to understand checkpoint behavior and category strengths.

**Alternatives considered**:

- Make official S3DIS pipeline the runtime path: rejected because it requires annotation-folder structure not present in real scans.
- Remove official observation after custom bridge exists: rejected because observation provides a trusted baseline for checkpoint behavior.

## Decision: Reconcile Runtime Defaults During Implementation

**Decision**: Implementation must update and validate code defaults, checked-in YAML, CLI examples, contracts, canonical docs, and smoke artifacts for threshold/routing defaults.

**Rationale**: Current config/code defaults are `0.60` coverage, `0.50` winning vote, and `0.50` confidence. The clarified spec chooses `0.50`, `0.60`, and `0.70`. The constitution requires a source-of-truth check before default-affecting changes are considered active guidance.

**Alternatives considered**:

- Leave current defaults and only document recommended overrides: rejected because it creates silent runtime/doc drift.
- Change docs only: rejected because runtime behavior would remain inconsistent with the spec.
