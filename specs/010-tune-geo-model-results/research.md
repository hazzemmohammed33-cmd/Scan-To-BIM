# Research: Tune Geo-Model Integration Results

## Decision: Keep Existing Runtime Acceptance Gates As The First Authority

**Rationale**: The spec clarification chose the existing runtime gate first. The current learned vote acceptance path already records coverage, winning vote ratio, mean confidence, mapped label, and acceptance status in `RandLaSegmentVote`. Reusing that gate preserves the constitution's runtime source-of-truth rule and keeps threshold behavior auditable.

**Alternatives considered**:

- Always trust model labels regardless of confidence: rejected as too risky for global policy.
- Add new per-class thresholds immediately: deferred until regression anchors prove the current gate blocks known corrections.

## Decision: Allow A Validated Model-Favoring Loosened Gate Only If Needed

**Rationale**: The user explicitly allowed loosening toward model-favoring behavior if the existing gate fails the evidence cases. That loosening must be explicit, class-limited, regression-tested, and documented against code/config/default sources.

**Required validation evidence**: Record affected class labels, previous gate value, proposed effective gate value, focused test names, optional smoke artifact path or `not run: local data/worker unavailable`, and expected final artifact impact including source, fusion outcome, fallback reason, and evidence summary.

**Alternatives considered**:

- Hard-code a lower confidence threshold in the spec: rejected because planning must verify runtime defaults first.
- Route all blocked cases to review: rejected because the feature goal is to recover known correct model labels when evidence is good enough.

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

**Rationale**: EC-004 shows a floor found by the model but lost in integration. Floors are foundational scene elements, and losing them to clutter reduces downstream BIM usefulness. Preservation should happen when either source passes the existing runtime acceptance gate unless an explicit invalidation rule applies.

**Alternatives considered**:

- Model-only floor authority: rejected because geometry floor detection is also strong in local deterministic fallback.
- Geometry-only floor authority: rejected because the observed failure is model-found floor missed by geometry.

## Decision: Keep Occluded Window Completion Review-First

**Rationale**: EC-002 is genuinely ambiguous because blinds obscure the window and neither source sees the full span. Review-first behavior avoids inventing confident geometry while still allowing completion when strong non-color side/boundary evidence exists.

**Alternatives considered**:

- Completion-first window expansion: rejected as too risky for early tasks.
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

**Decision**: No loosened model-favoring gate was required for the focused implementation. Existing runtime acceptance gates remain the active source of truth.

**Rationale**: `PointCloudEngine/Pipeline/PipelineConfig.cs` defines `RandLaInferenceConfig.MinimumCoverageRatio = 0.50f`, `MinimumWinningVoteRatio = 0.70f`, and `MinimumMeanConfidence = 0.70f`. `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` passes those values into `RandLaSegmentAggregator` and the window-anchor evidence checks.

**Alternatives considered**: A model-favoring loosened gate remains available for a later validated change if evidence cases cannot pass under the current defaults, but this implementation did not need one.
