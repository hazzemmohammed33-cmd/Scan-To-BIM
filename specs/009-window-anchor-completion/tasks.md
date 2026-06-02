# Tasks: Window Anchor Completion

**Input**: Design documents from `/specs/009-window-anchor-completion/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md
**Tests**: Included because the feature changes final fusion label routing and artifact provenance.
**Organization**: Tasks are grouped by user story so each story remains independently testable.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`)
- Every task includes an exact repository path

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm active feature context and current fusion inputs before editing.

- [X] T001 Verify `.specify/feature.json` points to `specs/009-window-anchor-completion`.
- [X] T002 Inspect existing window anchor, proximity, and opening-offset rules in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T003 Confirm generated `.tmp/`, checkpoint, TensorBoard, and nested RandLA checkout artifacts are not staged with `git status --short`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Add failing fusion regression coverage before implementation.

**CRITICAL**: No implementation task should begin until this phase is complete.

- [X] T004 [P] Add a positive anchor-completion regression test in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T005 [P] Add negative non-touching or implausible-fragment regression tests in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T006 Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm the new completion tests fail before implementation.

**Checkpoint**: Tests describe desired completion and conservative rejection behavior.

---

## Phase 3: User Story 1 - Complete Occluded Window Extents (Priority: P1) MVP

**Goal**: Complete a blind-covered continuation when a learned window anchor touches a plausible vertical opening fragment.

**Independent Test**: Focused fusion tests label the adjacent boundary-supported fragment as `Window` with completion provenance.

### Implementation for User Story 1

- [X] T007 [US1] Implement anchor-constrained window completion in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T008 [US1] Ensure completed fragments use distinct completion source, fusion outcome, geometry plausibility status, and evidence summary in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T009 [US1] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` and confirm positive completion passes.

**Checkpoint**: User Story 1 is independently functional and testable.

---

## Phase 4: User Story 2 - Keep False Positives Conservative (Priority: P2)

**Goal**: Preserve the no-proximity-alone policy for wall/finish/clutter/review fragments.

**Independent Test**: Negative fusion tests keep nearby non-touching or implausible fragments under their existing fallback labels.

### Implementation for User Story 2

- [X] T010 [US2] Tighten completion guards for non-touching, non-overlapping, oversized, floor-adjacent, or non-vertical candidates in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T011 [US2] Run focused fusion tests in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs` and confirm negative cases pass.

**Checkpoint**: User Story 2 prevents proximity-only promotion.

---

## Phase 5: User Story 3 - Make Completion Auditable (Priority: P3)

**Goal**: Ensure artifacts and documentation distinguish completion from direct learned authority.

**Independent Test**: Final classification fields preserve completion-specific provenance and the contract documents the behavior.

### Implementation for User Story 3

- [X] T012 [US3] Update `specs/009-window-anchor-completion/contracts/window-anchor-completion-contract.md` if implementation changes the planned output fields.
- [X] T013 [US3] Update `specs/009-window-anchor-completion/quickstart.md` with final validation commands and expected completion provenance.
- [X] T014 [US3] Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` to describe anchor-constrained window completion and the no-proximity-alone guard.

**Checkpoint**: Completion behavior is reviewable and documented.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Final validation and git hygiene.

- [X] T015 Run `dotnet build .\PipelineRunner\PipelineRunner.csproj` from the repository root.
- [X] T016 Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests` from the repository root.
- [X] T017 Optional: run the conference 1 integration validation from `specs/009-window-anchor-completion/quickstart.md` when local RandLA worker and input data are available.
- [X] T018 Confirm `.tmp/`, checkpoint binaries, TensorBoard event logs, `tmp/randla_official_reference/RandLA-Net`, and generated validation artifacts are not staged with `git status --short`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup and blocks implementation.
- **US1 (Phase 3)**: Depends on Foundational and is the MVP.
- **US2 (Phase 4)**: Depends on US1 completion helper.
- **US3 (Phase 5)**: Depends on final output field names from US1/US2.
- **Polish (Phase 6)**: Depends on desired user stories being complete.

### User Story Dependencies

- **US1**: Required first; introduces completion behavior.
- **US2**: Builds on US1 guards; independently validates false-positive prevention.
- **US3**: Documents and validates the resulting provenance.

### Parallel Opportunities

- T004 and T005 are marked parallel but both touch the same test file; execute carefully if done by one agent.
- Documentation tasks T012 and T013 can run in parallel after output fields stabilize.

---

## Parallel Example: User Story 1

```text
Task: "Add a positive anchor-completion regression test in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
Task: "Add negative non-touching or implausible-fragment regression tests in tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs"
```

## Implementation Strategy

### MVP First (US1 Only)

1. Complete setup and failing tests.
2. Implement anchor-constrained completion.
3. Validate focused fusion tests.
4. Stop and inspect completion provenance.

### Incremental Delivery

1. Add positive recovery behavior.
2. Add and verify conservative rejection behavior.
3. Update contracts, quickstart, and canonical architecture.
4. Run build and focused tests.

### Validation Gates

1. Completion requires learned window anchor plus deterministic geometry support.
2. Proximity alone never promotes non-window fragments.
3. Completed fragments are auditable as completion, not direct learned authority.
4. Geometry-only and learned-unavailable fallback remain valid.
