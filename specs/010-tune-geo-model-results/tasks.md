# Tasks: Tune Geo-Model Integration Results

**Input**: Design documents from `specs/010-tune-geo-model-results/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`
**Tests**: Included because FR-011 requires regression validation and the feature changes segmentation defaults, final fusion routing, API job options, and Studio diagnostics.
**Organization**: Tasks are grouped by user story so each story remains independently testable.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel when files do not conflict and dependencies are satisfied
- **[Story]**: Which user story the task belongs to (`US1`, `US2`, `US3`, `US4`)
- Every task includes an exact repository path

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm the active feature context and runtime owners before editing.

- [ ] T001 Inspect active feature context and preserve the current Spec Kit plan reference in `AGENTS.md`
- [ ] T002 Inspect current region-growing merge logic and defaults in `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`, `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`, and `PointCloudEngine/Pipeline/PipelineConfig.cs`
- [ ] T003 [P] Inspect current focused segmentation and fusion regression coverage in `tests/PointCloudPipeline.Tests/Segmentation/RegionGrowingSegmenterTests.cs` and `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`
- [ ] T004 [P] Inspect current Studio/API upload and diagnostic paths in `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`, `ScanToBim.Studio.Ui/src/api/pipelineApi.ts`, and `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish failing tests and source-of-truth checks that block all runtime changes.

**CRITICAL**: No user story implementation should begin until this phase is complete.

- [ ] T005 Add failing plane-offset non-coplanar segmentation regression coverage in `tests/PointCloudPipeline.Tests/Segmentation/RegionGrowingSegmenterTests.cs`
- [ ] T006 Add failing CLI/config parsing tests for plane-boundary enablement and `0.05 m` default offset in `tests/PointCloudPipeline.Tests/Pipeline/PipelineConfigTests.cs`
- [ ] T007 [P] Add failing AreaRunner command coverage for emitted plane-boundary CLI/default behavior in `tests/PointCloudPipeline.Tests/Pipeline/AreaRunnerCommandTests.cs`
- [ ] T008 Add failing model-vs-geometry conflict tests for door, beam, column, wall, and window priority in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`
- [ ] T009 Add failing preservation and occlusion regression tests for floor, model-detected elements, and occluded-window fallback in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`
- [ ] T010 [P] Add failing API request mapping tests for integrated-mode upload defaults in `tests/PointCloudPipeline.Tests/Pipeline/ApiCreateJobRequestTests.cs`
- [ ] T011 [P] Add failing Studio upload option tests in `ScanToBim.Studio.Ui/src/api/pipelineApi.test.ts`
- [ ] T012 [P] Add failing Studio evidence/preflight diagnostic tests in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.test.ts`
- [ ] T013 Run focused failing-test baseline for engine tests with `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests|ApiCreateJobRequestTests"` and record status in `specs/010-tune-geo-model-results/research.md`

**Checkpoint**: Foundational tests describe the expected segmentation, fusion, API, and Studio behavior before implementation.

---

## Phase 3: User Story 1 - Prefer Reliable Model Classifications In Conflicts (Priority: P1) MVP

**Goal**: Prevent over-merged non-coplanar geo segments from corrupting segment-level RandLA votes, then let accepted non-clutter RandLA labels override conflicting geometry for priority classes while keeping geometry segment boundaries.

**Independent Test**: Focused segmentation tests keep adjacent non-coplanar surfaces as distinct segment IDs, and fusion tests show model-supported doors, beams, columns, walls, and windows survive geometry conflict while geometry-only false doors/windows are rejected.

### Tests for User Story 1

- [ ] T014 [P] [US1] Verify plane-offset regression fails before implementation in `tests/PointCloudPipeline.Tests/Segmentation/RegionGrowingSegmenterTests.cs`
- [ ] T015 [P] [US1] Verify priority conflict regressions fail before implementation in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`

### Implementation for User Story 1

- [ ] T016 [US1] Add local tangent-plane offset neighbor gating using `abs(dot(neighbor - current, current_normal))` to `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`
- [ ] T017 [US1] Add region-growing plane-boundary settings, defaults, CLI flags, and validation to `PointCloudEngine/Pipeline/PipelineConfig.cs`
- [ ] T018 [US1] Pass plane-boundary configuration into segmentation and log effective values in `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- [ ] T019 [US1] Update runner summary output for effective plane-boundary settings in `PipelineRunner/Program.cs`
- [ ] T020 [US1] Implement accepted RandLA priority routing for door, beam, column, wall, and window conflicts in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T021 [US1] Ensure final fusion provenance records `source`, `fusion_outcome`, `learned_evidence_status`, `geometry_plausibility_status`, `fallback_reason`, and `evidence_summary` in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T022 [US1] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests"` and confirm US1 regressions pass using `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`

**Checkpoint**: MVP behavior is functional: non-coplanar surfaces are split before RandLA aggregation, and accepted model evidence wins priority conflicts over geometry.

---

## Phase 4: User Story 2 - Preserve Elements Found By Either Reliable Source (Priority: P2)

**Goal**: Preserve valid floors and model-detected doors, beams, columns, and windows instead of demoting them to clutter or review.

**Independent Test**: Focused fusion tests preserve floor from either source and keep model-detected elements when geometry misses them.

### Tests for User Story 2

- [ ] T023 [P] [US2] Verify floor preservation regression coverage in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`
- [ ] T024 [P] [US2] Verify model-detected door/beam/window preservation regression coverage in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`

### Implementation for User Story 2

- [ ] T025 [US2] Implement floor preservation from model or geometry source in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T026 [US2] Keep accepted model door, beam, column, and window preservation from falling through to clutter or review in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T027 [US2] Update classification artifact writing expectations for preservation provenance in `tests/PointCloudPipeline.Tests/IO/SegmentClassificationArtifactWriterTests.cs`
- [ ] T028 [US2] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "SegmentClassificationStageFusionTests|SegmentClassificationArtifactWriterTests"` and confirm US2 regressions pass using `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`

**Checkpoint**: User Story 2 is independently functional and does not regress US1.

---

## Phase 5: User Story 3 - Handle Occluded Windows Without Color-Only Dependence (Priority: P3)

**Goal**: Attempt completion for partially occluded windows when indentation or non-color boundary evidence supports a wider span, and use review only when boundary evidence is absent or unusable.

**Independent Test**: Focused fusion tests produce `randla_window_anchor_geometry_completion` for supported spans and `occluded_window_span_review_required` with `occluded_window_span_uncertain` when support is missing.

### Tests for User Story 3

- [ ] T029 [P] [US3] Verify completion-first occluded-window regression coverage in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`
- [ ] T030 [P] [US3] Verify review-fallback occluded-window regression coverage in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`

### Implementation for User Story 3

- [ ] T031 [US3] Implement non-color boundary/indentation completion-first routing for occluded windows in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T032 [US3] Record occluded-window completion and review fallback provenance in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T033 [US3] Validate door/window completion artifact separation remains unchanged in `tests/PointCloudPipeline.Tests/Pipeline/PipelineRunnerSummaryTests.cs`
- [ ] T034 [US3] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "SegmentClassificationStageFusionTests|PipelineRunnerSummaryTests"` and confirm US3 regressions pass using `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`

**Checkpoint**: User Story 3 is independently functional and preserves US1/US2 conflict and preservation behavior.

---

## Phase 6: User Story 4 - Plan Fixes From Lowest Risk To Highest Risk (Priority: P4)

**Goal**: Keep implementation order lowest-risk first and ensure every behavior-changing task includes validation tied to evidence cases or synthetic regression samples.

**Independent Test**: `tasks.md` starts with direct segmentation/fusion safeguards, then preservation, then occluded-window completion, and every implementation phase includes validation tasks.

### Implementation for User Story 4

- [ ] T035 [US4] Verify task ordering follows segmentation guard, conflict routing, preservation, occluded-window completion, Studio/API parity, then docs in `specs/010-tune-geo-model-results/tasks.md`
- [ ] T036 [US4] Verify each implementation phase references an evidence case or focused regression sample and records per-EC pass/fail expectations in `specs/010-tune-geo-model-results/tasks.md`
- [ ] T037 [US4] Reconcile task wording with quickstart validation commands in `specs/010-tune-geo-model-results/quickstart.md`

**Checkpoint**: User Story 4 is satisfied by the task plan itself and can be reviewed without running pipeline code.

---

## Phase 7: Studio/API Integrated-Mode Parity

**Purpose**: Keep uploaded Studio jobs aligned with the same runtime defaults and artifact evidence as CLI integrated runs.

- [ ] T038 [P] Add integrated-mode request fields and validation mapping in `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`
- [ ] T039 [P] Ensure API job artifact publication includes integrated classification, model inspection, and preflight artifact kinds in `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`
- [ ] T040 [P] Add Studio upload option fields for `ClassificationMode`, `ScanQualityThresholdsPath`, `RandLaEndpoint`, `RandLaMinCoverage`, `RandLaMinVote`, and `RandLaMinConfidence` in `ScanToBim.Studio.Ui/src/api/pipelineApi.ts`
- [ ] T041 [P] Submit explicit integrated-mode defaults from Studio state in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`
- [ ] T042 Implement Studio classification evidence summary parsing from `segment_classifications.csv` in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts`
- [ ] T043 Implement Studio preflight metric diagnostics from `preflight_json` in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts`
- [ ] T044 Verify classified preview remains backed by `semantic_candidates.xyz` rather than `model_semantic_labels.xyz` in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`
- [ ] T045 Run API/engine parity tests with `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "ApiCreateJobRequestTests|PipelineConfigTests|AreaRunnerCommandTests"` using `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`
- [ ] T046 Run Studio tests with `npm test` and `npm run build` in `ScanToBim.Studio.Ui/package.json`

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Documentation, full validation, and repository hygiene.

- [ ] T047 Update canonical pipeline architecture for plane-boundary segmentation defaults, CLI/config behavior, fusion precedence, Studio/API integrated-mode options, and artifact provenance in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T048 [P] Update feature contract details for any final implementation naming changes in `specs/010-tune-geo-model-results/contracts/geo-model-integration-policy-contract.md`
- [ ] T049 [P] Update Studio contract details for any final request field or diagnostic naming changes in `specs/010-tune-geo-model-results/contracts/studio-integrated-mode-contract.md`
- [ ] T050 [P] Update quickstart validation commands and expected outcomes after implementation in `specs/010-tune-geo-model-results/quickstart.md`
- [ ] T051 Run full engine build with `dotnet build .\PipelineRunner\PipelineRunner.csproj` using `PipelineRunner/PipelineRunner.csproj`
- [ ] T052 Run focused engine regression suite with `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests|ApiCreateJobRequestTests|SegmentClassificationArtifactWriterTests|PipelineRunnerSummaryTests"` using `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`
- [ ] T053 Optionally run Area 1 evidence smoke with `.\execution\run_classification_modes.ps1 -Area Area_1 -Rooms conferenceRoom_1,conferenceRoom_2,hallway_1,hallway_2,hallway_4,hallway_5,office_1,office_10` and record per-EC pass/fail results, artifact path, or `not run: local data/worker unavailable` in `specs/010-tune-geo-model-results/quickstart.md`
- [ ] T054 Run source-of-truth scan for RandLA and plane-boundary defaults with `rg -n "MinimumCoverageRatio|MinimumWinningVoteRatio|MinimumMeanConfidence|PlaneOffset|plane offset|segment-plane|segment-orientation-boundary" PointCloudEngine config specs plans` and reconcile findings in `specs/010-tune-geo-model-results/research.md`
- [ ] T055 Confirm generated `.tmp/`, RandLA checkouts, checkpoint binaries, TensorBoard logs, and smoke artifacts are not staged with `git status --short` and record cleanup notes in `specs/010-tune-geo-model-results/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Setup and blocks runtime implementation
- **US1 MVP (Phase 3)**: Depends on Foundational and should be implemented first
- **US2 (Phase 4)**: Depends on US1 because preservation must respect priority routing
- **US3 (Phase 5)**: Depends on US1 and US2 because occluded-window completion must not mask conflict or preservation regressions
- **US4 (Phase 6)**: Can be reviewed after task generation and before implementation starts
- **Studio/API Parity (Phase 7)**: Depends on US1 defaults/provenance and can proceed in parallel with US2/US3 after T017/T021 are stable
- **Polish (Phase 8)**: Depends on all desired implementation phases

### User Story Dependencies

- **US1 (P1)**: MVP and prerequisite for downstream classification policy
- **US2 (P2)**: Builds on US1 final routing
- **US3 (P3)**: Builds on US1/US2 provenance and window routing
- **US4 (P4)**: Validates task order and can be checked independently

### Parallel Opportunities

- T003 and T004 can run in parallel during setup
- T007, T010, T011, and T012 can run in parallel with test additions touching separate files
- T014 and T015 can run in parallel before US1 implementation
- T023 and T024 can run in parallel for US2 test verification
- T029 and T030 can run in parallel for US3 test verification
- T038, T039, T040, and T041 can run in parallel across API and Studio files after defaults are known
- T048, T049, and T050 can run in parallel during documentation polish

---

## Parallel Example: User Story 1

```text
Task: "T014 [P] [US1] Verify plane-offset regression fails before implementation in tests/PointCloudPipeline.Tests/Segmentation/RegionGrowingSegmenterTests.cs"
Task: "T015 [P] [US1] Verify priority conflict regressions fail before implementation in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
```

---

## Parallel Example: Studio/API Parity

```text
Task: "T038 [P] Add integrated-mode request fields and validation mapping in PointCloudPipeline.Api/Jobs/CreateJobRequest.cs"
Task: "T039 [P] Ensure API job artifact publication includes integrated classification, model inspection, and preflight artifact kinds in PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs"
Task: "T040 [P] Add Studio upload option fields for ClassificationMode, ScanQualityThresholdsPath, RandLaEndpoint, RandLaMinCoverage, RandLaMinVote, and RandLaMinConfidence in ScanToBim.Studio.Ui/src/api/pipelineApi.ts"
Task: "T041 [P] Submit explicit integrated-mode defaults from Studio state in ScanToBim.Studio.Ui/src/state/StudioState.tsx"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 and Phase 2.
2. Complete Phase 3 for plane-compatible segmentation and priority conflict routing.
3. Stop and validate with focused segmentation/fusion tests before touching preservation, occlusion, or Studio behavior.

### Incremental Delivery

1. US1: stop over-merged non-coplanar segments and fix priority model-vs-geometry conflicts.
2. US2: preserve floors and model-detected elements.
3. US3: add completion-first occluded-window behavior.
4. US4: verify ordering and validation traceability.
5. Studio/API parity: reconnect upload defaults and diagnostics after runtime behavior is trustworthy.
6. Polish: canonical docs, full validation, optional Area 1 smoke, and git hygiene.

### Validation Notes

- Tests should fail before implementation tasks when the behavior is not already present.
- Optional Area 1 smoke does not block focused build/test validation when local data or the RandLA worker is unavailable.
- Any change to pipeline behavior, defaults, CLI flags, stages, artifacts, or handoff intent must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
