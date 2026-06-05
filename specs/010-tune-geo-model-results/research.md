# Research: Tune Geo-Model Integration Results

## Decision: Model Priority Uses Runtime Acceptance Gates

**Rationale**: The updated clarification requires geo segmenter boundaries to define integrated shapes. Model labels may override geometry for `Door`, `Beam`, `Column`, `Wall`, and `Window` only when the segment-level non-clutter `RandLaSegmentVote` passes configured coverage, winning vote ratio, and mean confidence thresholds.

**Alternatives considered**:

- Bypass gates entirely: rejected because it allowed low-confidence point-level model labels to create blotchy integrated shapes.
- Add new per-class thresholds: rejected because the existing `--randla-min-coverage`, `--randla-min-vote`, and `--randla-min-confidence` flags are the runtime source of truth.

## Decision: Use Segment-Level Priority Override Provenance

**Rationale**: The implementation should use explicit priority outcomes for accepted non-clutter model `Door`, `Beam`, `Column`, `Wall`, and `Window` segment labels while retaining acceptance status, threshold values, and geometry plausibility in the artifact.

**Required validation evidence**: Record affected class labels, focused test names, optional smoke artifact path or `not run: local data/worker unavailable`, and expected final artifact impact including source, fusion outcome, fallback reason, acceptance status, geometry plausibility status, and evidence summary.

**Alternatives considered**:

- Hard-code a lower confidence threshold in the spec: rejected because CLI/config thresholds already own this decision.
- Route all blocked cases to review: rejected because accepted model labels should recover useful semantic classes when geometry disagrees.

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

## Decision: Add Plane-Offset Compatibility To Region Growing

**Rationale**: The 2026-06-05 clarification identifies an upstream segmentation failure: adjacent surfaces that touch or nearly touch but lie on different planes are being merged into one geo segment, causing segment-level RandLA coverage to relabel both surfaces as one class. Region growing must therefore require both normal-angle compatibility and plane-offset/coplanarity compatibility before accepting a neighbor into the same segment. The checked-in defaults are maximum normal-angle difference `5 deg` and maximum plane offset `0.05 m`.

**Runtime owner**: `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs` owns the merge decision; `PointCloudEngine/Pipeline/PipelineConfig.cs` owns CLI/config defaults and validation; `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs` owns effective-value logging.

**Plane-offset calculation**: Use a deterministic local tangent-plane check during neighbor acceptance. For a candidate edge from the current accepted point to an unassigned neighbor, compute the absolute point-to-plane distance of the neighbor along the current point normal, `abs(dot(neighbor - current, current_normal))`; reject the merge when that distance exceeds the configured plane-offset threshold. Keep the normal-angle gate as the separate orientation compatibility check. This favors a local coplanarity boundary that is cheap, deterministic, and testable without fitting a whole growing-region plane at every queue step.

**Alternatives considered**:

- Tighten normal angle only: rejected because same-or-similar normal surfaces on offset planes can still merge when close enough.
- Split mixed segments only after region growing: rejected as a useful safety net but too late for clean segment-level RandLA coverage.
- Solve only in fusion by lowering RandLA coverage: rejected because the root segment geometry would still be wrong and could regress other labels.
- Fit a running plane for the full growing segment on every neighbor candidate: rejected for the first implementation because it is more expensive and introduces order-dependent fit updates that are harder to reason about than a local tangent-plane gate.

## Analysis Gate: 2026-06-03

**Decision**: Latest `/speckit-analyze` found no HIGH or CRITICAL issues. Implementation may proceed after recording the three LOW follow-ups in this research/quickstart/tasks cleanup.

**Rationale**: Requirement and task coverage is 100%, constitution alignment has no blocking issues, and the remaining concerns are documentation/process precision rather than implementation blockers.

## Runtime Source-of-Truth Check: 2026-06-03

**Decision**: Priority model overrides must use the existing runtime acceptance gates. Integrated artifacts must render final labels over geo segment boundaries rather than point-level RandLA priority colors.

**Rationale**: `PointCloudEngine/Pipeline/PipelineConfig.cs` defines `RandLaInferenceConfig.MinimumCoverageRatio = 0.50f`, `MinimumWinningVoteRatio = 0.55f`, and `MinimumMeanConfidence = 0.60f`. The integration run uses those model-favoring thresholds to decide whether non-clutter model labels relabel whole geo segments, while avoiding model point-level boundaries in the fused visual artifact.

**Alternatives considered**: An unconditional model-priority bypass was rejected because it created blotchy integrated shapes and contradicted the geo-boundary rule.

## Decision: Studio Upload Jobs Must Share Runtime Defaults

**Rationale**: The current Studio upload path posts only `RunSegmentClassification`, `WriteFeatureCsv`, `AreaName`, and `RoomName`. The API then builds a fresh `PipelineConfig` in `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`, which can drift from the validated CLI/runtime configuration in `PointCloudEngine/Pipeline/PipelineConfig.cs` and `config/pipeline_runtime.yaml`. Reconnecting UI to integrated mode requires the API job request to either use the same runtime option loader or prove parity for classification mode, RandLA endpoint, RandLA acceptance gates, multiblock settings, sidecar defaults, and scan-quality threshold profile.

**Alternatives considered**:

- Keep relying on implicit backend defaults: rejected because the user-visible symptoms show Studio can appear to run the older geometry-centered behavior.
- Move fusion choices into the UI: rejected because final classification is deterministic backend business logic.
- Add a one-off "beam fix" flag: rejected because beams are one symptom of broader API/runtime contract drift.

## Decision: Studio Should Submit Explicit Integrated-Mode Intent

**Rationale**: Integrated mode is currently the backend default when classification is enabled, but the UI should send the explicit mode and threshold/profile choices that define the run. This makes job records auditable, keeps Studio aligned with CLI examples, and prevents future backend default changes from silently changing Studio behavior.

**Required fields**: `ClassificationMode = integration`, `ScanQualityThresholdsPath`, `RandLaEndpoint`, `RandLaMinCoverage`, `RandLaMinVote`, `RandLaMinConfidence`, and existing segmentation/run options.

**Alternatives considered**:

- Add a separate "model mode" Studio workflow first: rejected because the user's current failure is integrated-mode parity.
- Let users type arbitrary CLI flags in the UI: rejected for v1 because it weakens validation and creates hard-to-reproduce runs.

## Decision: UI Diagnostics Come From Artifacts, Not Color Guessing

**Rationale**: `segment_classifications.csv` and the corresponding JSON payload already include `source`, `fusion_outcome`, `learned_evidence_status`, coverage ratio, winning vote ratio, mean confidence, raw/mapped learned labels, geometry plausibility, fallback reason, and evidence summary. Studio should parse and summarize these fields so a beam can be described as accepted model priority, geometry-only review fallback, below-threshold learned evidence, or unsupported geometry rather than being treated like an old geometry-classifier beam.

**Alternatives considered**:

- Infer source from RGB colors in `semantic_candidates.xyz`: rejected because color only encodes final label, not why the label was selected.
- Add a new backend summary artifact immediately: deferred because the existing CSV/JSON contract is sufficient for first reconnection.

## Decision: Preflight Failure Messages Should Include Metric-Level Detail

**Rationale**: Studio currently appends a generic density-gate explanation when the backend reports `Scan-quality preflight failed`. The backend already publishes `preflight_json` on successful artifact collection, and failed runs often leave `*_preflight.json` in the output folder. Studio/API should expose enough information to show `pd_pts_per_m3_p10`, `pd_pts_per_m3_p10_min`, `doc_p10`, `doc_p10_min`, and pass/fail booleans when the artifact exists.

**Alternatives considered**:

- Relax or bypass preflight from the UI: rejected because preflight is a fail-fast quality gate.
- Keep only the generic failure copy: rejected because it sends the operator to inspect files manually even when the backend can surface the relevant thresholds.

## Runtime Source-of-Truth Check: 2026-06-04

**Decision**: The implementation must reconcile Studio/API upload defaults with the following runtime owners before changing behavior:

- `PointCloudEngine/Pipeline/PipelineConfig.cs` for classification mode, RandLA thresholds, endpoint parsing, and runtime option precedence.
- `config/pipeline_runtime.yaml` for checked-in sidecar/classification defaults.
- `config/scan_quality_thresholds.yaml` and `config/scan_quality_thresholds_evaluation.yaml` for preflight profile paths and gate values.
- `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs` for API form/body contract.
- `ScanToBim.Studio.Ui/src/api/pipelineApi.ts` and `ScanToBim.Studio.Ui/src/state/StudioState.tsx` for submitted Studio options and failure messaging.

**Rationale**: The user's current threshold failure and stale beam behavior both point at job-launch/config drift, not just final fusion policy.

**Alternatives considered**: Document-only cleanup was rejected because the UI/API request path itself needs contract parity tests.

## Runtime Source-of-Truth Check: 2026-06-05

**Decision**: Plane-compatible region growing is owned by `PointCloudEngine/Pipeline/PipelineConfig.cs`, `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`, `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`, and `PipelineRunner/Program.cs`. The checked-in defaults are enabled plane-boundary gating with `PlaneOffsetThreshold = 0.05f`; CLI overrides are `--segment-plane-boundary` and `--segment-plane-offset-threshold`.

**Validation evidence**:

- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests"` passed: 30 tests.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` passed: 23 tests.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "ApiCreateJobRequestTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationArtifactWriterTests|PipelineRunnerSummaryTests"` passed: 31 tests.
- `dotnet build .\PipelineRunner\PipelineRunner.csproj` passed with 0 warnings and 0 errors.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests|ApiCreateJobRequestTests|SegmentClassificationArtifactWriterTests|PipelineRunnerSummaryTests"` passed: 58 tests.
- `npm test -- --run` passed: 5 files, 16 tests.
- `npm run build` passed; Vite reported a non-blocking large chunk warning.
- Area 1 smoke was not run: local source data and RandLA worker availability are operator-dependent.

**Rationale**: The new `PlaneOffsetThreshold` runtime setting is a segmentation boundary gate, separate from existing door/window classification evidence fields such as `PlaneOffsetM`, `OpeningPlaneOffsetEvidenceMinM`, and `WindowNeighborMaxPlaneOffsetM`.

**Alternatives considered**: Treating the existing door/window plane-offset evidence as the segmentation gate was rejected because those values apply after segmentation during classification, while the observed failure happens before RandLA vote aggregation.
