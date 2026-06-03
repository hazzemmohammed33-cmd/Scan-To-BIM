# Tasks: Tune Geo-Model Integration Results

**Input**: Design documents from `/specs/010-tune-geo-model-results/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md
**Tests**: Included because FR-011 requires regression validation and the feature changes final fusion label routing.
**Organization**: Tasks are grouped by user story so each story remains independently testable.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel when files do not conflict and dependencies are satisfied
- **[Story]**: Which user story the task belongs to (`US1`, `US2`, `US3`, `US4`)
- Every task includes an exact repository path

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm active feature context and current fusion owners before editing.

- [X] T001 Verify `.specify/feature.json` points to `specs/010-tune-geo-model-results`.
- [X] T002 Inspect current learned vote acceptance and final fusion branches in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`, `PointCloudEngine/Classification/RandLaGeometryPlausibility.cs`, and `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T003 Inspect existing focused fusion coverage in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T004 Confirm generated `.tmp/`, checkpoint binaries, TensorBoard logs, and `tmp/randla_official_reference/RandLA-Net` are not staged with `git status --short`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish failing regression coverage and source-of-truth notes before policy changes.

**CRITICAL**: No implementation task should begin until this phase is complete.

- [X] T005 Add geometry-only door false-positive regression tests for EC-001/EC-003/EC-007 behavior in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T006 Add model-priority door/beam/wall preservation regression tests for EC-001/EC-005/EC-006/EC-008 behavior in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T007 Add floor preservation and false geometry-window-over-model-wall regression tests for EC-004/EC-009 behavior in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T008 Add occluded-window completion-first and review-fallback regression coverage for EC-002 behavior in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T009 Record current effective learned acceptance defaults and any relevant config/CLI precedence notes in `specs/010-tune-geo-model-results/research.md`.
- [X] T010 Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm new policy tests fail before implementation.
- [X] T011 Record the latest `/speckit-analyze` result and confirm no HIGH/CRITICAL findings remain before implementation starts in `specs/010-tune-geo-model-results/research.md`.

**Checkpoint**: Tests and source-of-truth notes describe the desired global policy before runtime edits.

---

## Phase 3: User Story 1 - Prefer Reliable Model Classifications In Conflicts (Priority: P1) MVP

**Goal**: Accepted non-clutter model/learned decisions override conflicting geometry for doors, beams, columns, walls, and windows as global class policy.

**Independent Test**: Focused fusion tests show model-supported doors, beams, columns, walls, and windows survive geometry misses, false positives, or review demotion while geometry-only false doors/windows are rejected.

### Tests for User Story 1

> **NOTE: These tests are added in Phase 2 and must fail before implementation.**

- [X] T012 [US1] Run the US1 subset of `SegmentClassificationStageFusionTests` in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs` and capture the failing outcomes.

### Implementation for User Story 1

- [X] T013 [US1] Implement global door conflict routing in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T014 [US1] Implement model beam authority and geometry-only beam review behavior in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T015 [US1] Implement model wall-over-review behavior in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T016 [US1] Implement model wall/window precedence so geometry-only false windows do not override model wall evidence in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T017 [US1] Ensure policy decisions populate clear `Source`, `FusionOutcome`, `FallbackReason`, `GeometryPlausibilityStatus`, and `EvidenceSummary` values in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T018 [US1] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm US1 regressions pass.

**Checkpoint**: User Story 1 is independently functional and testable as the MVP.

---

## Phase 4: User Story 2 - Preserve Elements Found By Either Reliable Source (Priority: P2)

**Goal**: Valid floors and model-detected doors/beams/windows remain visible in integration instead of falling to clutter or review.

**Independent Test**: Focused fusion tests preserve floor from either source and keep model-detected elements when geometry misses them.

### Implementation for User Story 2

- [X] T019 [US2] Implement floor preservation from model or geometry source in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T020 [US2] Verify model-detected door and beam preservation still works after floor routing changes in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T021 [US2] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm US2 regressions pass.

**Checkpoint**: User Story 2 is independently functional and does not regress US1.

---

## Phase 5: User Story 3 - Handle Occluded Windows Without Color-Only Dependence (Priority: P3)

**Goal**: Blind-covered window spans are completion-first when indentation or non-color boundary evidence suggests a wider span, with review fallback when evidence is absent or unusable.

**Independent Test**: Focused tests complete boundary-supported occluded spans and keep uncertain spans as `ReviewRequired` with an occlusion reason.

### Implementation for User Story 3

- [X] T022 [US3] Review existing anchor-constrained window completion guards in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T023 [US3] Implement completion-first routing plus review fallback for uncertain occluded window spans in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T024 [US3] Ensure occluded-window review and completion paths write distinct provenance in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T025 [US3] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm US3 regressions pass.

**Checkpoint**: User Story 3 handles EC-002 conservatively without weakening window false-positive guards.

---

## Phase 6: User Story 4 - Plan Fixes From Lowest Risk To Highest Risk (Priority: P4)

**Goal**: Keep implementation sequencing and validation ordered from low-risk global conflict policy to exploratory occluded-window behavior.

**Independent Test**: Task order and validation artifacts show conflict routing and preservation are implemented before occluded-window completion/review work.

### Implementation for User Story 4

- [X] T026 [US4] Update `specs/010-tune-geo-model-results/contracts/geo-model-integration-policy-contract.md` with final `FusionOutcome`, fallback, and review reason names from implementation.
- [X] T027 [US4] Update `specs/010-tune-geo-model-results/quickstart.md` with final focused test commands, optional smoke command, and expected provenance checks.
- [X] T028 [US4] Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with final class-policy precedence, acceptance-gate bypass behavior, completion-first occluded window behavior, and artifact provenance.

**Checkpoint**: Documentation and analysis gates are ready before implementation proceeds.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final validation, optional evidence smoke, and git hygiene.

- [X] T029 Run `dotnet build .\PipelineRunner\PipelineRunner.csproj` from the repository root.
- [X] T030 Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` from the repository root.
- [X] T031 Optional: run `.\execution\run_classification_modes.ps1 -Area Area_1 -Rooms conferenceRoom_1,conferenceRoom_2,hallway_1,hallway_2,hallway_4,hallway_5,office_1,office_10` when local Area 1 data and learned worker are available. Not run: local data/worker availability was not established for this implementation pass.
- [X] T032 If T031 is run, record observed EC-001 through EC-009 outcomes and generated artifact locations in `specs/010-tune-geo-model-results/quickstart.md`. Not applicable because T031 was not run.
- [X] T033 Reconcile any default-affecting change against runtime code defaults, checked-in config, CLI examples, `specs/010-tune-geo-model-results/contracts/geo-model-integration-policy-contract.md`, and generated artifact reports.
- [X] T034 Confirm generated `.tmp/`, checkpoint binaries, TensorBoard logs, `tmp/randla_official_reference/RandLA-Net`, and unrelated user changes are not staged with `git status --short`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup and blocks implementation.
- **US1 (Phase 3)**: Depends on Foundational and is the MVP.
- **US2 (Phase 4)**: Depends on US1 conflict routing.
- **US3 (Phase 5)**: Depends on US1 window/wall precedence and existing anchor completion behavior.
- **US4 (Phase 6)**: Depends on final or planned outcome names from US1 through US3.
- **Polish (Phase 7)**: Depends on desired user stories being complete.

### User Story Dependencies

- **US1**: Required first; fixes the highest-frequency model-over-geometry conflict pattern.
- **US2**: Builds on US1 and preserves valid elements from either reliable source.
- **US3**: Runs after lower-risk class policy because occluded-window completion is more exploratory.
- **US4**: Tracks sequencing, documentation, and analysis gates.

### Parallel Opportunities

- Documentation tasks T026 and T027 can run in parallel after final outcome names are stable.
- T029 and T030 are independent validation commands after implementation stabilizes.

---

## Parallel Example: Foundational Tests

```text
Task: "Add geometry-only door false-positive regression tests in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
Task: "Add model-priority door/beam/wall preservation regression tests in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
Task: "Add floor preservation and false window regression tests in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
Task: "Add occluded-window completion-first and review-fallback regression coverage in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
```

## Implementation Strategy

### MVP First (US1 Only)

1. Complete setup and failing source-policy tests.
2. Implement global model-over-geometry conflict routing.
3. Validate focused fusion tests for US1.
4. Stop and inspect final provenance before adding preservation or occluded-window behavior.

### Incremental Delivery

1. Fix repeated door/beam/wall/window conflicts.
2. Preserve floors and model-detected elements from either reliable source.
3. Add completion-first occluded-window behavior with review fallback.
4. Update contracts, quickstart, and canonical architecture.
5. Run build, focused tests, and optional evidence smoke.

### Validation Gates

1. Non-clutter model labels for doors, beams, columns, walls, and windows relabel whole geo segments only after the configured coverage, vote, and confidence gates pass.
2. Acceptance and geometry-plausibility status remain documented, regression-tested artifact metadata.
3. Evidence cases are regression anchors, not room-specific runtime rules.
4. Review-required output includes an actionable reason.
5. Geometry-only and learned-unavailable fallback remain explicit.
6. Region growing keeps clear vertical/horizontal orientation boundaries separate by default and exposes tuning flags for fallback.

---

## Phase 8: Studio/API Integrated-Mode Reconnection

**Purpose**: Reconnect Studio upload jobs and diagnostics to the current integrated-mode runtime after the UI drift report.

- [X] T035 Verify frontend/.NET ignore hygiene for Studio build artifacts in `.gitignore` and `ScanToBim.Studio.Ui/eslint.config.js`.
- [X] T036 Add API config mapping regression coverage for Studio integrated-mode upload options in `tests/PointCloudPipeline.Tests/Pipeline/ApiCreateJobRequestTests.cs`.
- [X] T037 Implement Studio/API integrated-mode request fields and runtime-default parity in `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`.
- [X] T038 Add Studio request contract tests for explicit integrated-mode fields in `ScanToBim.Studio.Ui/src/api/pipelineApi.test.ts`.
- [X] T039 Implement Studio upload options in `ScanToBim.Studio.Ui/src/api/pipelineApi.ts` and `ScanToBim.Studio.Ui/src/state/StudioState.tsx`.
- [X] T040 Add Studio classification evidence and preflight diagnostic parser tests in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.test.ts`.
- [X] T041 Implement artifact-derived integration evidence and preflight diagnostics in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts` and failure copy in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`.
- [X] T042 Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with Studio/API integrated-mode request and diagnostic behavior.
- [X] T043 Run focused backend tests for API/config/fusion parity.
- [X] T044 Run Studio tests and build.
