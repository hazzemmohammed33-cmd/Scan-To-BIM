# Tasks: Element Continuity Draw Queue

**Input**: Design documents from `specs/017-element-continuity/`  
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: Required because the specification defines measurable queue, artifact,
false-merge, coordinate, preview, and native-creation outcomes.

**Organization**: Tasks are grouped by user story so the draw queue and column
continuity MVP can ship first, while beams, slabs, and walls can be added
independently.

## Phase 1: Setup

**Purpose**: Establish queue vocabulary, source-of-truth defaults, fixtures, and
documentation before behavior changes.

- [X] T001 Run GitNexus impact analysis for planned queue, preview, API, and Revit Studio edits and record findings in `specs/017-element-continuity/plan.md`
- [X] T002 [P] Add reviewed-room draw queue fixture builders in `tests/ml/element_continuity_fixtures.py`
- [X] T003 [P] Add queue and adjacent-room JSON fixture manifests under `tests/evaluation/fixtures/element_continuity/`
- [X] T004 [P] Reconcile continuity tolerance defaults in `config/project_context.json`
- [X] T005 Reconcile continuity tolerance parsing and validation in `PointCloudEngine/Bim/RevitProjectContext.cs`
- [X] T006 [P] Update queue and artifact examples in `specs/017-element-continuity/quickstart.md`
- [X] T007 Update draw queue and continuity stage documentation in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`

---

## Phase 2: Foundational Queue And Continuity Contracts

**Purpose**: Build the shared queue manifest, resolved artifact schema, and
validation primitives required by every story.

**CRITICAL**: Complete this phase before user-story implementation.

- [X] T008 [P] Add queue manifest contract tests for source identity, review state, coordinate status, and stale entry detection in `tests/ml/test_element_continuity.py`
- [X] T009 [P] Add continuity-resolved contract tests for queue metadata, canonical actions, superseded actions, summary counts, and non-merge reasons in `tests/ml/test_element_continuity.py`
- [X] T010 [P] Add preview-schema tests for accepting `continuity_resolved_plan` queue output in `tests/ml/test_revit_execution_preview.py`
- [X] T011 Create draw queue manifest loading, writing, identity hashing, and validation helpers in `execution/element_continuity.py`
- [X] T012 Extend `execution/element_continuity.py` CLI with `--create-queue`, `--queue`, repeated `--normalized-plan`, `--project-context`, `--tolerance`, and `--output`
- [X] T013 Implement source plan loading, SHA-256 identity capture, queue stale-source validation, coordinate compatibility validation, and fail-fast diagnostics in `execution/element_continuity.py`
- [X] T014 Implement effective continuity tolerance loading with precedence `CLI > project context > built-in` in `execution/element_continuity.py`
- [X] T015 Implement queue-derived continuity candidate extraction for wall, floor, ceiling, column, and beam actions in `execution/element_continuity.py`
- [X] T016 Implement stable candidate IDs, queue entry IDs, source room IDs, source action IDs, deterministic evidence-strength extraction, and `evidence_strength_tie_delta` handling in `execution/element_continuity.py`
- [X] T017 Implement generic category partitioning, pair consideration, chain-ambiguity detection, and input-order-stable grouping in `execution/element_continuity.py`
- [X] T018 Implement canonical action writing, superseded action writing, queue-aware aggregate summary counts, hosted remap placeholders, review items, diagnostics, and warnings in `execution/element_continuity.py`
- [X] T019 Add queue-aware continuity artifact loading and canonical/superseded action validation to `execution/revit_execution_preview.py`
- [ ] T020 Extend Revit action-plan models for queue and continuity fields in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/AiRevitActionPlanModels.cs`
- [ ] T021 [P] Add C# model round-trip tests for queue and continuity fields in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/AiRevitActionPlanModelsTests.cs`
- [ ] T022 Extend canonical-only validation, duplicate ID checks, superseded-action exclusion, and hosted remap validation in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitActionPlanValidator.cs`
- [ ] T023 [P] Add validator tests for unsafe coordinates, duplicate canonical IDs, superseded executable actions, malformed hosted remaps, and stale queue metadata in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanValidatorTests.cs`
- [ ] T024 Run foundational pytest and C# model/validator slices and record command output summary in `specs/017-element-continuity/quickstart.md`

**Checkpoint**: A reviewed draw queue can be produced, validated, resolved into
a continuity artifact, and previewed without category-specific auto-merges.

---

## Phase 3: User Story 1 - Queue Reviewed Rooms Before Drawing (Priority: P1)

**Goal**: Let users review rooms one by one and add them to a project draw queue
without creating native Revit elements yet.

**Independent Test**: Add two reviewed normalized room-shell plans to the queue,
reload the queue, validate source identity and coordinate state, and verify that
no native creation command runs.

### Tests for User Story 1

- [X] T025 [P] [US1] Add queue creation and reload tests in `tests/ml/test_element_continuity.py`
- [X] T026 [P] [US1] Add stale source, missing source, incomplete review, and unsafe coordinate queue tests in `tests/ml/test_element_continuity.py`
- [ ] T027 [P] [US1] Add API review response tests for queueable reviewed normalized plans in `tests/PointCloudPipeline.Tests/Pipeline/RevitReviewServiceTests.cs`
- [ ] T028 [P] [US1] Add Studio command/view-model tests for adding reviewed plans to the draw queue in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ContinuityDrawQueueViewModelTests.cs`

### Implementation for User Story 1

- [X] T029 [US1] Implement queue manifest creation and update behavior in `execution/element_continuity.py`
- [ ] T030 [US1] Add queue metadata to Revit review response models in `PointCloudPipeline.Api/RevitReview/RevitReviewModels.cs`
- [ ] T031 [US1] Add reviewed normalized plan queue handoff logic in `PointCloudPipeline.Api/RevitReview/RevitReviewService.cs`
- [X] T032 [US1] Add `Add to Draw Queue` command state and persistence service in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/ContinuityDrawQueueService.cs`
- [ ] T033 [US1] Add queue status display and stale/blocked entry messaging in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewViewModel.cs`
- [X] T034 [US1] Wire queue action availability into `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/LoadAiPlanCommand.cs`
- [ ] T035 [US1] Ensure `Create Approved` does not draw queued entries immediately in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T036 [US1] Update queue workflow documentation in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T037 [US1] Run US1 pytest, API, and Studio test slices and record validation in `specs/017-element-continuity/quickstart.md`

**Checkpoint**: Users can build a reviewed draw queue without creating native
elements.

---

## Phase 4: User Story 2 - Resolve Queued Columns And Draw Once (Priority: P1)

**Goal**: Resolve adjacent-room column fragments in the queue into one canonical
column before drawing the final result.

**Independent Test**: Queue two adjacent-room column fragments, resolve queue
continuity, preview one canonical column, and create only the canonical column.

### Tests for User Story 2

- [ ] T038 [P] [US2] Add positive two-room and three-fragment queued column merge tests in `tests/ml/test_element_continuity.py`
- [ ] T039 [P] [US2] Add negative queued column tests for insufficient vertical overlap, section mismatch, level mismatch, and distinct close columns in `tests/ml/test_element_continuity.py`
- [X] T040 [P] [US2] Add queue continuity preview tests for canonical column counts and superseded column counts in `tests/ml/test_revit_execution_preview.py`
- [ ] T041 [P] [US2] Add C# validator/result tests proving superseded queued column actions are not executable in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanValidatorTests.cs`

### Implementation for User Story 2

- [X] T042 [US2] Implement column footprint gap, footprint overlap, vertical-overlap ratio, section compatibility, and level compatibility checks in `execution/element_continuity.py`
- [X] T043 [US2] Implement canonical column geometry using unioned footprint, base/top span, merged source IDs, queue entry IDs, superseded action IDs, and `axis_selection=union_profile` in `execution/element_continuity.py`
- [X] T044 [US2] Emit queued column merge rationale, compatibility check values, and non-merge reasons in `execution/element_continuity.py`
- [X] T045 [US2] Extend queue continuity preview reporting for canonical column counts and superseded column counts in `execution/revit_execution_preview.py`
- [ ] T046 [US2] Extend Revit execution result reporting for queue ID, canonical column IDs, and superseded column provenance in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T047 [US2] Add `Resolve and Draw Queue` execution path for continuity output in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [ ] T048 [US2] Run US2 pytest and C# validator/result slices and record MVP validation in `specs/017-element-continuity/quickstart.md`

**Checkpoint**: Column continuity is independently usable as the queue MVP.

---

## Phase 5: User Story 3 - Extend And Center Queued Beam Continuity (Priority: P2)

**Goal**: Merge compatible queued beam fragments and center the canonical axis
when shifted compatible axes have similar evidence strength.

**Independent Test**: Shifted compatible queued beams produce one canonical beam
whose axis is centered within tolerance; incompatible beams remain separate.

### Tests for User Story 3

- [X] T049 [P] [US3] Add positive queued beam interval-union and centered-axis tests in `tests/ml/test_element_continuity.py`
- [ ] T050 [P] [US3] Add negative queued beam tests for elevation mismatch, direction mismatch, section mismatch, role mismatch, and excessive interval gap in `tests/ml/test_element_continuity.py`
- [ ] T051 [P] [US3] Add beam preview/result provenance tests in `tests/ml/test_revit_execution_preview.py`

### Implementation for User Story 3

- [X] T052 [US3] Implement beam direction, elevation, section, structural-role, collinearity, axis-drift, and interval-gap compatibility checks in `execution/element_continuity.py`
- [X] T053 [US3] Implement canonical beam centerline union and `axis_selection=centered` or `axis_selection=strongest_evidence` using deterministic evidence-strength tie rules in `execution/element_continuity.py`
- [X] T054 [US3] Emit queued beam merge rationale, contributing axes, drift metrics, and non-merge reasons in `execution/element_continuity.py`
- [ ] T055 [US3] Extend preview/result reporting for queued canonical and superseded beam provenance in `execution/revit_execution_preview.py` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T056 [US3] Run US3 pytest slices and record validation in `specs/017-element-continuity/quickstart.md`

---

## Phase 6: User Story 4 - Preserve Continuous Queued Floors And Ceilings (Priority: P3)

**Goal**: Merge compatible queued floor and ceiling candidates into continuous
canonical slab surfaces.

**Independent Test**: Adjacent queued floors and ceilings at matching elevations
produce one canonical floor and one canonical ceiling; split-level slabs remain
separate.

### Tests for User Story 4

- [X] T057 [P] [US4] Add positive queued floor and ceiling boundary-union tests in `tests/ml/test_element_continuity.py`
- [ ] T058 [P] [US4] Add negative queued slab tests for split-level elevations, type mismatch, level mismatch, and boundary gaps beyond tolerance in `tests/ml/test_element_continuity.py`
- [ ] T059 [P] [US4] Add slab preview/result provenance tests in `tests/ml/test_revit_execution_preview.py`

### Implementation for User Story 4

- [X] T060 [US4] Implement floor and ceiling elevation, level, type, surface-kind, overlap, and boundary-gap compatibility checks in `execution/element_continuity.py`
- [X] T061 [US4] Implement canonical floor and ceiling profile union with observed profile audit retention in `execution/element_continuity.py`
- [X] T062 [US4] Emit queued slab merge rationale and split-level or boundary-gap non-merge reasons in `execution/element_continuity.py`
- [ ] T063 [US4] Extend preview/result reporting for queued canonical and superseded slab provenance in `execution/revit_execution_preview.py` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T064 [US4] Run US4 pytest slices and record validation in `specs/017-element-continuity/quickstart.md`

---

## Phase 7: User Story 5 - Align Slightly Shifted Queued Wall Continuations (Priority: P4)

**Goal**: Merge compatible queued wall continuations, choose centered or
strongest-evidence axes, and remap hosted dependencies.

**Independent Test**: Slightly shifted compatible queued wall candidates produce
one canonical wall span; hosted openings remap to the canonical wall; ambiguous
or corner-only candidates do not merge.

### Tests for User Story 5

- [X] T065 [P] [US5] Add positive queued wall span-union, centered-axis, and strongest-evidence-axis tests in `tests/ml/test_element_continuity.py`
- [ ] T066 [P] [US5] Add negative queued wall tests for corner-only contact, opposite boundary surfaces, type/thickness mismatch, level mismatch, and chain ambiguity in `tests/ml/test_element_continuity.py`
- [ ] T067 [P] [US5] Add hosted opening/family remap and ambiguous-host review tests in `tests/ml/test_element_continuity.py`
- [ ] T068 [P] [US5] Add wall preview/result provenance tests in `tests/ml/test_revit_execution_preview.py`

### Implementation for User Story 5

- [X] T069 [US5] Implement wall direction, axis drift, span gap, level, shell role, type, and thickness compatibility checks in `execution/element_continuity.py`
- [X] T070 [US5] Implement canonical wall span union and `axis_selection=centered` or `axis_selection=strongest_evidence` using deterministic evidence-strength tie rules in `execution/element_continuity.py`
- [X] T071 [US5] Implement hosted opening and hosted-family remapping to canonical wall hosts in `execution/element_continuity.py`
- [X] T072 [US5] Emit queued wall merge rationale, host remap records, ambiguous-host review items, and non-merge reasons in `execution/element_continuity.py`
- [ ] T073 [US5] Extend Revit preflight, execution ordering, and result reporting for canonical walls and remapped hosted dependencies in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T074 [US5] Run US5 pytest and C# preflight slices and record validation in `specs/017-element-continuity/quickstart.md`

---

## Phase 8: Polish And Cross-Cutting Validation

**Purpose**: Confirm queue-first behavior, defaults, performance, documentation,
and regression safety across the full feature.

- [ ] T075 [P] Add project-context and built-in default reconciliation tests for continuity tolerances in `tests/ml/test_element_continuity.py`
- [ ] T076 [P] Add up-to-200-candidate queued performance fixture and timing assertion in `tests/ml/test_element_continuity.py`
- [ ] T077 [P] Add aggregate queued/original/merged/canonical/superseded/blocked count assertions in `tests/ml/test_element_continuity.py`
- [ ] T078 Reconcile runtime defaults across `config/project_context.json`, `PointCloudEngine/Bim/RevitProjectContext.cs`, `execution/element_continuity.py`, `specs/017-element-continuity/contracts/continuity-resolved-plan-contract.md`, and `specs/017-element-continuity/quickstart.md`
- [ ] T079 Run `python -m pytest tests/ml/test_element_continuity.py` and record the result in `specs/017-element-continuity/quickstart.md`
- [ ] T080 Run `python -m pytest tests/ml/test_revit_execution_preview.py` and record the result in `specs/017-element-continuity/quickstart.md`
- [ ] T081 Run `dotnet test ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ScanToBIMStudio.Tests.csproj --no-restore /p:BuildStudioUi=false` and record the result in `specs/017-element-continuity/quickstart.md`
- [ ] T082 Run relevant API tests in `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj` and record the result in `specs/017-element-continuity/quickstart.md`
- [ ] T083 Run GitNexus `detect_changes()` before commit and verify affected flows match queue/continuity scope
- [ ] T084 Finalize canonical architecture documentation in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`

---

## Dependencies And Execution Order

### Phase Dependencies

- Phase 1 setup can begin immediately.
- Phase 2 foundational contracts block all user stories.
- US1 queue workflow blocks US2-US5 because continuity resolution depends on queued reviewed sources.
- US2 columns is the MVP after US1.
- US3 beams, US4 slabs, and US5 walls can proceed independently after Phase 2 and US1.
- Phase 8 polish depends on all implemented story slices.

### User Story Dependencies

- **US1 (P1)**: No story dependency after foundational contracts.
- **US2 (P1)**: Depends on US1 queue workflow.
- **US3 (P2)**: Depends on US1 and foundational resolver primitives.
- **US4 (P3)**: Depends on US1 and foundational resolver primitives.
- **US5 (P4)**: Depends on US1 and foundational resolver primitives.

---

## Parallel Execution Examples

### US1 Queue Workflow

```text
Task: "Add queue creation and reload tests in tests/ml/test_element_continuity.py"
Task: "Add API review response tests in tests/PointCloudPipeline.Tests/Pipeline/RevitReviewServiceTests.cs"
Task: "Add Studio command/view-model tests under ScanToBIM-Studio/src/ScanToBIMStudio.Tests/"
```

### US2 Column MVP

```text
Task: "Add positive queued column merge tests in tests/ml/test_element_continuity.py"
Task: "Add queue continuity preview tests in tests/ml/test_revit_execution_preview.py"
Task: "Add C# validator/result tests in ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanValidatorTests.cs"
```

### US3-US5 Category Extensions

```text
Task: "Add queued beam tests in tests/ml/test_element_continuity.py"
Task: "Add queued slab tests in tests/ml/test_element_continuity.py"
Task: "Add queued wall and hosted remap tests in tests/ml/test_element_continuity.py"
```

---

## Implementation Strategy

### MVP First

1. Complete Phase 1 and Phase 2.
2. Ship US1 so reviewed rooms can be queued without drawing.
3. Ship US2 so queued column fragments resolve and draw once.
4. Validate the MVP with queue stale-source checks, column positive/negative
   fixtures, preview, and C# validation.

### Incremental Delivery

1. Add beam continuity.
2. Add floor and ceiling continuity.
3. Add wall continuity and hosted dependency remaps.
4. Complete performance, default reconciliation, API, Studio, and GitNexus
   validation.
