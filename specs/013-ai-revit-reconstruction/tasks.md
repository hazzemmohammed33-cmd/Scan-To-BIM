# Tasks: Context-Aware AI Revit Reconstruction

**Input**: Design documents from `specs/013-ai-revit-reconstruction/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/)

**Scope**: The pipeline, compact handoff, AI decision bridge, hydrated action
plan, and dry-run preview are implemented. These tasks verify that baseline and
complete the clarified native Revit milestone.

## Phase 1: Setup

**Purpose**: Reconcile the existing add-in with the revised native command
contract before implementation.

- [X] T001 Inventory current command, session, creation, metadata, result, and test behavior against `specs/013-ai-revit-reconstruction/contracts/revit-addin-command-contract.md`
- [X] T002 Confirm the Revit target/version and `RevitInstallPath` build inputs in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBIMStudio.csproj`
- [X] T003 [P] Record fixed schema names, field names, and generated GUID decisions in `specs/013-ai-revit-reconstruction/contracts/revit-addin-command-contract.md`
- [X] T004 [P] Add reusable Office_1 action-plan fixture data for the preview tests in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/Office1PreviewFixture.cs`

---

## Phase 2: Foundational

**Purpose**: Add shared identity, session, result, and preflight structures used
by the native UI and execution command.

**CRITICAL**: Complete this phase before modifying transaction behavior.

- [X] T005 Add SHA-256 exact-file-byte execution identity generation in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/ActionPlanExecutionIdentity.cs`
- [X] T006 [P] Extend execution identity tests for identical, copied, modified, and changed-after-load plan files in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ActionPlanExecutionIdentityTests.cs`
- [X] T007 Extend loaded-plan session state with execution identity and active-document identity in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/ScanToBimSession.cs`
- [X] T008 Extend execution results with execution identity, transaction status, and structured failed-action entries containing `action_id`, `code`, and `reason` in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [X] T009 [P] Add committed, rolled-back structured failure, and post-commit file-write serialization tests in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionResultWriterTests.cs`
- [X] T010 Add full-plan Revit preflight resolution for every required level and type in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs`

**Checkpoint**: Stable identity, session state, result semantics, and complete
preflight are available to the commands.

---

## Phase 3: User Story 1 - Project-Aware Candidates (Priority: P1)

**Goal**: Confirm the completed compact handoff remains project-context-driven
while the Revit-side work changes.

**Independent Test**: The same handoff under differing project contexts still
changes level/type/threshold decisions, and accepted candidates retain complete
Revit metadata.

- [X] T011 [US1] Run and fix project-context candidate regressions in `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`
- [X] T012 [US1] Verify Office_1 create candidates contain level, type, geometry, projection, source IDs, and local-placement status using `specs/013-ai-revit-reconstruction/quickstart.md`

**Checkpoint**: Revit add-in work has not changed candidate-generation behavior.

---

## Phase 4: User Story 2 - AI-Reviewable Action Plan (Priority: P2)

**Goal**: Confirm the completed decision-only model and deterministic hydration
contract remains intact.

**Independent Test**: A valid local-model response yields a hydrated action plan;
model-unavailable or malformed output saves no trusted action plan.

- [X] T013 [US2] Run and fix decision-only, hydration, readiness, and failure regressions in `tests/ml/test_ollama_revit_sidecar.py`
- [X] T014 [US2] Re-run and time the Office_1 `/ai/plan-file` smoke, assert completion under 5 minutes, and record saved action-plan counts in `specs/013-ai-revit-reconstruction/quickstart.md`

**Checkpoint**: The saved action plan remains the sole executable source of
truth consumed by Revit.

---

## Phase 5: User Story 3 - Safe Fragment Handling (Priority: P3)

**Goal**: Confirm review, ignore, inferred, and merge-warning actions remain
non-executable before native creation.

**Independent Test**: Dry-run preview projects only valid creates, preserves
review/ignore outcomes, and keeps merge execution advisory-only.

- [X] T015 [US3] Run and fix fragment, inferred-geometry, review, ignore, and merge-warning regressions in `tests/ml/test_revit_execution_preview.py`
- [X] T016 [US3] Time the Office_1 preview under 10 seconds and verify it reports 2 review groups, 1 ignored action, 0 rejected actions, and the advisory merge warning using `specs/013-ai-revit-reconstruction/quickstart.md`

**Checkpoint**: Only validated wall/floor/ceiling creates can reach the native
transaction.

---

## Phase 6: User Story 4 - Confirm And Execute Native Revit Elements (Priority: P4)

**Goal**: Deliver the native read-only load/preview/confirm flow with atomic
creation, structured metadata, execution result, and duplicate-run prevention.

**Independent Test**: In Revit, Office_1 previews as 3 walls, 1 floor, 1 ceiling,
2 review groups, 1 ignored action, 0 rejected actions, and one merge warning;
cancel creates nothing, confirm creates five native elements with audit data, a
forced failure rolls everything back, and a second execution is blocked.

### Tests

- [X] T017 [P] [US4] Add read-only preview summary tests for category counts, review/ignore counts, coordinate status, and warnings in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitPlanPreviewServiceTests.cs`
- [X] T018 [P] [US4] Add element audit payload, Comments-summary formatting, and required Comments missing/read-only/write-failure policy tests in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitSourceMetadataServiceTests.cs`
- [X] T019 [P] [US4] Add execution-ledger record and duplicate identity tests in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionLedgerServiceTests.cs`
- [X] T020 [P] [US4] Add preflight aggregation tests proving one unresolved level/type blocks the whole run in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionPreflightServiceTests.cs`

### Native Read-Only Preview

- [X] T021 [US4] Implement create/review/ignore/rejection/coordinate/warning summary generation in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitPlanPreviewService.cs`
- [X] T022 [US4] Update plan loading to compute identity, bind it to the active document, clear stale state, and show the read-only preview in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/LoadAiPlanCommand.cs`
- [X] T023 [US4] Update Scan-to-BIM ribbon labels and tooltips to describe load/preview and confirmed atomic creation in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/App.cs`

### Structured Audit Metadata

- [X] T024 [US4] Implement the fixed element Extensible Storage schema and authoritative audit entity in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitSourceMetadataService.cs`
- [X] T025 [US4] Make the concise built-in Comments audit summary required and throw on a missing, read-only, or rejected write while keeping Extensible Storage authoritative in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitSourceMetadataService.cs`
- [X] T026 [US4] Pass execution identity and complete action audit fields into metadata writes from `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitElementCreationService.cs`

### Duplicate Prevention And Atomic Execution

- [X] T027 [US4] Implement the fixed document `DataStorage` execution-ledger schema, lookup, and successful-record write in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionLedgerService.cs`
- [X] T028 [US4] Recompute the current exact-file-byte identity after confirmation, reject a mismatch with the loaded identity, and repeat duplicate checks immediately before transaction work in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T029 [US4] Integrate full-plan preflight before confirmation in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T030 [US4] Verify one explicit all-or-nothing transaction rolls back elements, required Extensible Storage, required Comments, and the successful ledger record on any failure in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T031 [US4] Record review/ignore/merge outcomes without treating them as partial create failures in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T032 [US4] Write committed or rolled-back execution results with structured failed-action entries and correct post-commit file-write error messaging in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T033 [US4] Ensure no native command exposes revision-service edits during this milestone in `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/ScanToBIMStudio/Commands/LoadAiPlanCommand.cs`

### Verification

- [X] T034 [US4] Build and run all add-in unit tests through `D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/ScanToBIM-Studio.sln` after T018, T025, T028, T030, and T032 are complete
- [ ] T035 [US4] Run the Office_1 interactive cancel/confirm/metadata/stale-file/duplicate smoke plus a controlled Comments failure after at least one creation attempt, and record atomic rollback and structured failure results in `specs/013-ai-revit-reconstruction/quickstart.md`
- [ ] T036 [US4] Capture preview, created shell, Extensible Storage inspection, and Comments screenshots under `D:/ITI/pco data/running/revit-smoke/`

**Checkpoint**: The first native Revit milestone is manually demonstrated and
auditable end to end.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Reconcile contracts, canonical docs, and full regression evidence.

- [X] T037 Update native UI scope, post-confirmation identity recheck, atomic transaction behavior, required metadata, structured failures, schemas, and execution-ledger intent in `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md`
- [X] T038 [P] Reconcile planned fields and failure semantics in `specs/013-ai-revit-reconstruction/contracts/revit-addin-command-contract.md`
- [X] T039 [P] Reconcile planned state transitions and entities in `specs/013-ai-revit-reconstruction/data-model.md`
- [X] T040 Run Python compile and focused AI/preview tests from `specs/013-ai-revit-reconstruction/quickstart.md`
- [X] T041 Run the full pipeline .NET test suite in `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`
- [X] T042 Confirm generated action-plan, preview, execution-result, and screenshot artifacts are not staged using `.gitignore` and `git status`
- [ ] T043 Record final automated and manual validation status in `specs/013-ai-revit-reconstruction/quickstart.md` after T034-T036 are complete

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup**: No dependencies.
- **Foundational**: Depends on Setup and blocks transaction changes.
- **US1**: Baseline regression gate after Foundational.
- **US2**: Depends on the existing US1 handoff contract.
- **US3**: Depends on the existing US2 action-plan contract.
- **US4**: Depends on Foundational and the US1-US3 regression gates.
- **Polish**: Depends on the implemented and manually tested US4 milestone.

### User Story Completion Order

```text
US1 candidate contract
-> US2 saved hydrated action plan
-> US3 executable-action preview gate
-> US4 native Revit execution
```

### Parallel Opportunities

- T003 and T004 can run in parallel.
- T006 and T009 can run in parallel after their production shapes are defined.
- T017 through T020 can be authored in parallel in separate test files.
- T023 can run in parallel with metadata work T024-T026.
- T038 and T039 can run in parallel after implementation stabilizes.

---

## Parallel Example: User Story 4

```text
Task: "T017 [US4] Add read-only preview summary tests in RevitPlanPreviewServiceTests.cs"
Task: "T018 [US4] Add audit payload formatting tests in RevitSourceMetadataServiceTests.cs"
Task: "T019 [US4] Add execution-ledger duplicate tests in RevitExecutionLedgerServiceTests.cs"
Task: "T020 [US4] Add full-plan preflight aggregation tests in RevitExecutionPreflightServiceTests.cs"
```

---

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational.
2. Run US1-US3 regression gates.
3. Complete the US4 read-only preview.
4. Complete metadata and ledger services.
5. Wire one atomic transaction.
6. Perform the Office_1 interactive smoke.

### Deferred After MVP

- WebView2/modeless assistant and `ExternalEvent`
- point-cloud drag/drop and pipeline launch from Revit
- chat action-plan patches
- level/type/thickness/review/ignore editing
- doors, windows, hosted families, and executable merge cleanup
