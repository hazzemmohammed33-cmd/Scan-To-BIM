# Research: Window Anchor Completion

## Decision: Use Anchor-Constrained Completion

**Decision**: Complete hidden/occluded window fragments only when a learned window anchor exists and deterministic geometry shows a touching vertical opening-boundary or offset continuation.

**Rationale**: The current architecture intentionally prevents non-window fragments from becoming windows by proximity alone. Conference 1 needs a stricter rule: the learned window seed identifies the object class, while geometry identifies the missing extent.

**Alternatives considered**:

- Promote all nearby wall/finish fragments around learned windows. Rejected because it would create false-positive window paint on ordinary wall/finish fragments.
- Depend only on color evidence. Rejected because blinds can remove glass-like color evidence from the hidden half.
- Retrain or adjust RandLA. Rejected as out of scope; this is a deterministic fusion repair.

## Decision: Reuse Existing Window And Opening Thresholds

**Decision**: Reuse existing window/opening thresholds for height, width, sill band, neighbor gap, and plane-offset support where practical.

**Rationale**: Runtime source-of-truth rules prefer avoiding new defaults unless necessary. Existing thresholds already encode the window/opening envelope.

**Alternatives considered**:

- Add a new configuration block. Rejected for this slice because it increases default drift risk.
- Hard-code conference 1 measurements. Rejected because the rule should be reusable and testable.

## Decision: Implement During Final Fusion

**Decision**: Evaluate completion in final segment classification fusion after learned votes and Tier-B labels are available.

**Rationale**: This location has access to segment geometry, Tier-B classifications, RandLA window anchors, learned status, and final provenance fields.

**Alternatives considered**:

- Add a new segmentation merge stage. Rejected because the feature changes semantic completion, not geometric segmentation.
- Modify the RandLA worker. Rejected because the worker should remain a bounded learned-evidence producer.

## Decision: Use Completion-Specific Provenance

**Decision**: Completed fragments should be labeled `Window` with `Source = "fusion"` and a distinct completion outcome, not reported as direct learned authority.

**Rationale**: Reviewers need to distinguish direct learned window predictions from deterministic completion seeded by learned evidence.

**Alternatives considered**:

- Mark completed fragments as direct RandLA. Rejected because it hides the deterministic extension step.
- Mark completed fragments as review only. Rejected because the intended behavior is to complete the window label when strict evidence passes.
