# Research: Tune Geo-Model Integration Results

## Decision: Model Priority Bypasses Runtime Acceptance Gates

**Rationale**: The updated clarification requires model labels to override geometry for `Door`, `Beam`, `Wall`, and `Window` regardless of confidence. The current learned vote path still records coverage, winning vote ratio, mean confidence, mapped label, and acceptance status in `RandLaSegmentVote`; final fusion must preserve those fields for audit, but must not let them veto priority model labels.

**Alternatives considered**:

- Keep gates as vetoes: rejected because hallway 5 showed accepted model doors still blocked by geometry plausibility.
- Add new per-class thresholds: rejected because the clarified policy is model authority, not threshold tuning.

## Decision: Use Explicit Priority Override Provenance Instead Of A Loosened Gate

**Rationale**: A loosened numeric gate is weaker than the clarified rule. The implementation should use explicit priority outcomes for model `Door`, `Beam`, `Wall`, and `Window` labels while retaining the original acceptance status and rejection reason in the artifact.

**Required validation evidence**: Record affected class labels, focused test names, optional smoke artifact path or `not run: local data/worker unavailable`, and expected final artifact impact including source, fusion outcome, fallback reason, acceptance status, geometry plausibility status, and evidence summary.

**Alternatives considered**:

- Hard-code a lower confidence threshold in the spec: rejected because confidence no longer controls priority labels.
- Route all blocked cases to review: rejected because the feature goal is to recover model labels even when geometry disagrees.

## Decision: Apply Global Class Policy, Not Room-Specific Fixes

**Rationale**: The repeated wall/door pattern appears across several rooms and the user stated it occurs often. Room-specific exceptions would pass the screenshots while leaving the actual integration behavior brittle.

**Alternatives considered**:

- Patch only EC-001 through EC-009: rejected as under-scoped and likely to regress on new rooms.
- Apply global policy only to doors and beams: rejected because walls, windows, and floors are also in the accepted feature scope.

## Decision: Implement In Final Fusion

**Rationale**: `SegmentClassificationStage.BuildFinalClassifications` already sees Tier-B/geometry labels, learned votes, prediction metadata, segment features, and final artifact provenance fields. This is the narrowest deterministic owner for global source precedence.

**Alternatives considered**:

- Change the geometry classifier: rejected because several failures are geometry false positives that should be resolved by integration policy, not by weakening all geometry rules.
- Change RandLA sidecar inference: rejected because the feature is about integrating existing model and geometry outputs, not retraining or re-inferencing.

## Decision: Preserve Floors From Either Source

**Rationale**: EC-004 shows a floor found by the model but lost in integration. Floors are foundational scene elements, and losing them to clutter reduces downstream BIM usefulness. Preservation should happen when either source identifies floor unless an explicit invalidation rule applies.

**Alternatives considered**:

- Model-only floor authority: rejected because geometry floor detection is also strong in local deterministic fallback.
- Geometry-only floor authority: rejected because the observed failure is model-found floor missed by geometry.

## Decision: Use Completion-First Occluded Window Handling

**Rationale**: The updated clarification requires completion-first behavior when indentation suggests a boundary. EC-002 remains color-ambiguous, so completion must be driven by indentation or non-color boundary evidence rather than by blind/window color.

**Alternatives considered**:

- Review-first window expansion: rejected because it no longer matches the clarification target.
- No completion in this feature: rejected because the existing window-anchor work can support strong-evidence completion and the user wants this case analyzed.

## Decision: Regression Anchors Plus Focused Synthetic Tests

**Rationale**: The screenshots name real failure cases, while focused xUnit tests are faster and deterministic. The plan should require both synthetic tests for exact fusion branches and optional/available smoke checks for the Area 1 evidence cases.

**Alternatives considered**:

- Screenshot-only verification: rejected as manual and not repeatable.
- Full Area 1 smoke as the only gate: rejected because learned worker/data availability may vary locally.

## Analysis Gate: 2026-06-03

**Decision**: Latest `/speckit-analyze` found no HIGH or CRITICAL issues. Implementation may proceed after recording the three LOW follow-ups in this research/quickstart/tasks cleanup.

**Rationale**: Requirement and task coverage is 100%, constitution alignment has no blocking issues, and the remaining concerns are documentation/process precision rather than implementation blockers.

## Runtime Source-of-Truth Check: 2026-06-03

**Decision**: A priority model gate bypass is required for the focused implementation. Existing runtime acceptance gates remain artifact metadata, not the active veto for priority labels.

**Rationale**: `PointCloudEngine/Pipeline/PipelineConfig.cs` defines `RandLaInferenceConfig.MinimumCoverageRatio = 0.50f`, `MinimumWinningVoteRatio = 0.70f`, and `MinimumMeanConfidence = 0.70f`. The hallway 5 artifact showed priority model labels can be present while integration still falls back because the old plausibility path vetoed them. Final fusion must now bypass acceptance/plausibility vetoes for `Door`, `Beam`, `Wall`, and `Window` labels and record the bypass in provenance.

**Alternatives considered**: A model-favoring loosened numeric gate was rejected because it would still leave threshold debate in a path that now has a class-authority policy.
