# Tasks: Integrate Corrected RandLA Runtime

**Input**: Design documents from `/specs/008-integrate-randla-runtime/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md
**Tests**: Included because the feature changes runtime defaults, learned handoff validation, CLI/script behavior, and artifact expectations.
**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Every task includes an exact repository path

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Freeze the active 008 planning context and build a migration inventory before code changes.

- [X] T001 Verify `.specify/feature.json` points to `specs/008-integrate-randla-runtime` before implementation starts.
- [X] T002 Verify commit `8e7d228` is present in local history with `git show --stat --oneline 8e7d228` and record the result in `specs/008-integrate-randla-runtime/research.md`.
- [X] T003 Generate a 006-to-008 migration inventory for `PipelineRunner/Program.cs`, `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`, `PointCloudEngine/Pipeline/PipelineConfig.cs`, `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`, `config/pipeline_runtime.yaml`, `ml/randla_multiblock_room_infer.py`, and `ml/README.md` in `specs/008-integrate-randla-runtime/research.md`.
- [X] T004 [P] Confirm `AGENTS.md` references `specs/008-integrate-randla-runtime/plan.md`.
- [X] T005 [P] Confirm generated `.tmp/`, checkpoint, TensorBoard, and nested RandLA checkout artifacts are not staged with `git status --short`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Reconcile runtime defaults and contracts before learned evidence is trusted.

**CRITICAL**: No user story work should begin until this phase is complete.

- [X] T006 Add or update xUnit coverage for voxel, coverage target, vote, confidence, timeout, endpoint, and CLI-over-config precedence in `tests/PointCloudPipeline.Tests/Pipeline/PipelineConfigTests.cs`.
- [X] T007 Update built-in RandLA validation-profile defaults and validation rules in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T008 Update checked-in runtime defaults for voxel, coverage, vote, confidence, timeout, and endpoint guidance in `config/pipeline_runtime.yaml`.
- [X] T009 Update runner effective-setting reporting for voxel, coverage target, vote ratio, confidence, timeout, endpoint, backend, and projection status in `PipelineRunner/Program.cs`.
- [X] T010 [P] Add learned prediction completeness and point-identity validation tests in `tests/PointCloudPipeline.Tests/Classification/RandLaScenePredictionTests.cs`.
- [X] T011 Update learned prediction validation for full requested-point coverage, duplicate point identity rejection, confidence bounds, label-space compatibility, and checkpoint metadata in `PointCloudEngine/Classification/RandLaScenePrediction.cs`.
- [X] T012 Update worker availability checks so health alone is insufficient without a compatible `POST /predict_randla` route in `PipelineRunner/Program.cs` and `PointCloudEngine/Classification/RandLaSceneClassifier.cs`.

**Checkpoint**: Runtime defaults and learned handoff validation are ready for user story implementation.

---

## Phase 3: User Story 1 - Port The Corrected Runtime Path (Priority: P1) MVP

**Goal**: Port the corrected 006 runtime behavior so `office_1` and `office_5` can receive complete aligned RandLA evidence.

**Independent Test**: Run RandLA-enabled classification on `office_1` and `office_5`; verify each run reports one prediction status for 100% of requested reduced-scene points and avoids unintended Tier-B fallback when the worker is healthy.

### Tests for User Story 1

- [X] T013 [P] [US1] Add aggregation tests for 100% requested-point learned coverage and below/incomplete coverage rejection in `tests/PointCloudPipeline.Tests/Classification/RandLaSegmentAggregatorTests.cs`.
- [X] T014 [P] [US1] Add runner summary tests for corrected runtime settings and learned status reporting in `tests/PointCloudPipeline.Tests/Pipeline/PipelineRunnerSummaryTests.cs`.

### Implementation for User Story 1

- [X] T015 [US1] Port corrected coverage-target and request-window behavior from the 006 migration inventory into `ml/randla_multiblock_room_infer.py`.
- [X] T016 [US1] Port corrected worker request environment/default propagation from the 006 migration inventory into `PipelineRunner/Program.cs`.
- [X] T017 [US1] Update `RandLaSegmentAggregator` to preserve full-coverage status, raw class evidence, and rejection reasons required by 008 in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`.
- [X] T018 [US1] Update run-level degraded/fallback status propagation for learned unavailable versus learned rejected cases in `PointCloudEngine/Pipeline/PipelineContext.cs`.
- [X] T019 [US1] Run `dotnet build .\PipelineRunner\PipelineRunner.csproj` from the repository root.
- [X] T020 [US1] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj` from the repository root.
- [X] T021 [US1] Run `python -m py_compile .\ml\randla_worker.py .\ml\randla_multiblock_room_infer.py` from the repository root if either script was changed.
- [X] T022 [US1] Run the `office_1` validation command from `specs/008-integrate-randla-runtime/quickstart.md` and inspect `.tmp/008_runtime_migration/office_1`.
- [X] T023 [US1] Run the `office_5` validation command from `specs/008-integrate-randla-runtime/quickstart.md` and inspect `.tmp/008_runtime_migration/office_5`.

**Checkpoint**: Corrected runtime evidence is available for the two required office rooms.

---

## Phase 4: User Story 2 - Preserve 007 Geometric Fusion Authority (Priority: P2)

**Goal**: Keep final labels controlled by 007 segment aggregation, geometry plausibility, fallback, and provenance after runtime migration.

**Independent Test**: Run fusion on a room with valid learned predictions and verify final labels still use existing segment assignments and geometry gates.

### Tests for User Story 2

- [X] T024 [P] [US2] Add fusion regression tests proving corrected full-coverage evidence still passes through geometry plausibility gates in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T025 [P] [US2] Add artifact regression tests for final labels, learned provenance, fallback reason, and projection status in `tests/PointCloudPipeline.Tests/IO/SegmentClassificationArtifactWriterTests.cs`.

### Implementation for User Story 2

- [X] T026 [US2] Verify `BuildFinalClassifications` preserves 007 geometry plausibility and fallback routing after learned runtime migration in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T027 [US2] Ensure reduced-scene semantic output remains the primary label visualization artifact and full-room projection remains optional in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`.
- [X] T028 [US2] Ensure final CSV/JSON artifacts expose learned status, effective thresholds, decision source, and fallback or rejection reason in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`.
- [X] T029 [US2] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` from the repository root.

**Checkpoint**: Better model coverage improves learned evidence without bypassing deterministic geometric authority.

---

## Phase 5: User Story 3 - Make Runs Repeatable Across Single Rooms And Area Batches (Priority: P3)

**Goal**: Ensure the sequential area runner uses the same corrected runtime profile and emits pasteable PowerShell commands.

**Independent Test**: Run an area-runner dry-run and confirm generated commands match single-room defaults and isolate outputs per room.

### Tests for User Story 3

- [X] T030 [P] [US3] Add area-runner dry-run command generation tests or validation harness coverage in `tests/PointCloudPipeline.Tests/Pipeline/AreaRunnerCommandTests.cs`.

### Implementation for User Story 3

- [X] T031 [US3] Update corrected default parameters for voxel, vote, coverage, confidence, timeout, endpoint, and output isolation in `execution/run_area_integration.ps1`.
- [X] T032 [US3] Update dry-run output formatting so generated commands are pasteable as complete PowerShell commands in `execution/run_area_integration.ps1`.
- [X] T033 [US3] Update area-runner summary fields for effective runtime settings, learned status, fallback/degraded reason, and exit code in `execution/run_area_integration.ps1`.
- [X] T034 [US3] Run the area-runner dry-run command from `specs/008-integrate-randla-runtime/quickstart.md` and inspect the generated commands.

**Checkpoint**: Batch validation cannot drift silently from the single-room validation profile.

---

## Phase 6: User Story 4 - Explain The Persistent Dirty Runtime Checkout (Priority: P4)

**Goal**: Diagnose and document the nested RandLA checkout state without automatic cleanup.

**Independent Test**: Run parent and nested git status commands and verify the result explains the persistent `tmp/randla_official_reference/RandLA-Net` status without staging or deleting nested files.

### Implementation for User Story 4

- [X] T035 [US4] Add nested checkout diagnosis commands and interpretation notes to `specs/008-integrate-randla-runtime/quickstart.md`.
- [X] T036 [US4] Add diagnose-only nested checkout guidance to `ml/README.md`.
- [X] T037 [US4] Run `git status --porcelain=v2 tmp/randla_official_reference/RandLA-Net` and `git -C tmp/randla_official_reference/RandLA-Net status --short` from the repository root.
- [X] T038 [US4] Confirm no nested checkout files are staged with `git status --short`.

**Checkpoint**: The dirty nested checkout is understood and remains non-destructively handled.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Keep docs, contracts, validation artifacts, and git state aligned.

- [X] T039 [P] Update corrected runtime behavior, defaults, reduced-scene primary artifact guidance, optional projection guidance, and validation commands in `ml/README.md`.
- [X] T040 [P] Update corrected runtime defaults, learned evidence contracts, area-runner behavior, artifact guidance, and validation scope in `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md`.
- [X] T041 [P] Update `specs/008-integrate-randla-runtime/contracts/corrected-randla-runtime-contract.md`, `specs/008-integrate-randla-runtime/contracts/runtime-defaults-contract.md`, and `specs/008-integrate-randla-runtime/contracts/area-runner-contract.md` if implementation discovers contract drift.
- [X] T042 Update `specs/008-integrate-randla-runtime/quickstart.md` with the final verified commands and expected artifact names after smoke validation.
- [X] T043 Re-run `dotnet build .\PipelineRunner\PipelineRunner.csproj` from the repository root.
- [X] T044 Re-run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj` from the repository root.
- [X] T045 Re-run Python compile checks for touched `ml/` scripts from the repository root.
- [X] T046 Confirm `.tmp/`, checkpoint binaries, TensorBoard event logs, `tmp/randla_official_reference/RandLA-Net`, and generated validation artifacts are not staged with `git status --short`.

---

## Phase 8: Operational Extension - Explicit Classification Modes

**Purpose**: Support repeatable side-by-side `integration`, `geometry`, and `model` runs for any number of rooms under an input directory.

- [X] T047 Add `--classification-mode integration|geometry|model` parsing and runtime reporting in `PointCloudEngine/Pipeline/PipelineConfig.cs` and `PipelineRunner/Program.cs`.
- [X] T048 Add geometry-only and model-only routing, including RandLA skip behavior for geometry and model-only XYZ export, in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` and `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`.
- [X] T049 Add batch execution script for all three modes and per-room output isolation in `execution/run_classification_modes.ps1`.
- [X] T050 Add focused CLI mode tests in `tests/PointCloudPipeline.Tests/Pipeline/PipelineConfigTests.cs`.
- [X] T051 Update mode contracts and validation commands in `specs/008-integrate-randla-runtime/quickstart.md`, `specs/008-integrate-randla-runtime/contracts/runtime-defaults-contract.md`, and `specs/008-integrate-randla-runtime/contracts/area-runner-contract.md`.
- [X] T052 Update canonical architecture guidance for classification modes, mode artifacts, and three-mode batch layout in `plans/Scan-to-BIM_Pipeline_Ã¢â‚¬â€_Master_Architecture.md`.
- [X] T053 Run `dotnet build .\PipelineRunner\PipelineRunner.csproj`, focused `PipelineConfigTests`, and a dry-run of `execution/run_classification_modes.ps1`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup and blocks all user stories.
- **US1 (Phase 3)**: Depends on Foundational; this is the MVP.
- **US2 (Phase 4)**: Depends on Foundational and can start after US1 contracts are understood, but final validation benefits from US1 runtime behavior.
- **US3 (Phase 5)**: Depends on Foundational and can proceed in parallel with US1/US2 after defaults are known.
- **US4 (Phase 6)**: Depends on Setup only and can run independently because it is diagnose-only.
- **Polish (Phase 7)**: Depends on desired user stories being complete.

### User Story Dependencies

- **US1**: Primary migration path; required before meaningful office smoke validation.
- **US2**: Preserves 007 fusion authority; depends on valid learned evidence shape.
- **US3**: Batch repeatability; depends on resolved default values.
- **US4**: Git/nested checkout diagnosis; independent and non-destructive.

### Parallel Opportunities

- T004 and T005 can run in parallel after T001.
- T006 and T010 can run in parallel before implementation.
- T013 and T014 can run in parallel.
- T024 and T025 can run in parallel.
- T039, T040, and T041 can run in parallel after behavior stabilizes.

---

## Parallel Example: User Story 1

```text
Task: "Add aggregation tests for 100% requested-point learned coverage and below/incomplete coverage rejection in tests/PointCloudPipeline.Tests/Classification/RandLaSegmentAggregatorTests.cs"
Task: "Add runner summary tests for corrected runtime settings and learned status reporting in tests/PointCloudPipeline.Tests/Pipeline/PipelineRunnerSummaryTests.cs"
```

## Parallel Example: User Story 2

```text
Task: "Add fusion regression tests proving corrected full-coverage evidence still passes through geometry plausibility gates in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
Task: "Add artifact regression tests for final labels, learned provenance, fallback reason, and projection status in tests/PointCloudPipeline.Tests/IO/SegmentClassificationArtifactWriterTests.cs"
```

---

## Implementation Strategy

### MVP First (US1 Only)

1. Complete Phase 1 and Phase 2.
2. Complete Phase 3 to port corrected runtime behavior.
3. Validate `office_1` and `office_5` before broadening.

### Incremental Delivery

1. Runtime migration and point-coverage validation: US1.
2. Fusion authority regression protection: US2.
3. Area-runner repeatability: US3.
4. Nested checkout diagnosis: US4.
5. Cross-cutting docs, contracts, and final validation: Phase 7.

### Validation Gates

1. Code/config/CLI/script/docs agree on voxel `0.02`, coverage `100%`, vote `0.70`, endpoint, confidence, timeout, and projection behavior.
2. Healthy worker plus compatible prediction route yields learned evidence instead of unintended Tier-B fallback.
3. Invalid learned evidence rejects with explicit degraded/fallback provenance.
4. Reduced-scene semantic output remains the primary review artifact.
5. Nested RandLA checkout remains unstaged and diagnose-only.
