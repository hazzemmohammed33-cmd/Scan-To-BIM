# Tasks: Room Shell Topology

**Input**: Design documents from `specs/014-room-shell-topology/`  
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: Required because the specification defines measurable geometry,
family realization, consolidation, transaction, UI, and coordinate outcomes.

**History**: T001-T075 are the completed baseline recorded by the previous task
plan. This correction backlog continues at T076 and does not reopen that
history. Interactive baseline tasks T067-T068 are superseded by the expanded
interactive validation tasks below.

## Phase 1: Correction Setup

**Purpose**: Establish schema/default ownership and fixtures for the expanded
scope without changing native behavior.

- [X] T076 Add schema 1.1 transform, structural, family-realization, consolidation, and deferral fixture builders in `tests/ml/room_shell_topology_fixtures.py`
- [X] T077 [P] Add matching schema 1.1 C# fixture builders in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RoomShellPlanFixture.cs`
- [X] T078 [P] Add column grouping, beam grouping, dimension rounding, type verification, and consolidation defaults to `config/project_context.json` and `PointCloudEngine/Bim/RevitProjectContext.cs`
- [X] T079 [P] Add adjacent-room coordinate metadata and overlapping-element fixture manifests under `tests/evaluation/fixtures/room_shell/`

---

## Phase 2: Foundational Contracts And Services

**Purpose**: Implement shared models, validation, transform, consolidation, and
category-neutral family realization required by all stories.

**CRITICAL**: Complete this phase before story implementation.

- [X] T080 Extend schema 1.1 models for canonical transforms, rounded targets, structural geometry, type realization, consolidation, and optional deferrals in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/AiRevitActionPlanModels.cs`
- [X] T081 [P] Add schema 1.0 compatibility and schema 1.1 round-trip tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/AiRevitActionPlanModelsTests.cs`
- [X] T082 Extend allowed-action, matrix, structural geometry, consolidation provenance, and dependency validation in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitActionPlanValidator.cs`
- [X] T083 [P] Add malformed transform, invalid structural action, duplicate canonical ID, and false consolidation validator tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanValidatorTests.cs`
- [X] T084 Implement canonical row-major 4x4 parsing, validation, identity hashing, and point/vector projection in `PointCloudEngine/Models/ProjectLocalTransform.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitProjectionService.cs`
- [X] T085 Implement deterministic category-partitioned overlap consolidation with canonical IDs and superseded provenance in `execution/room_shell_topology.py`
- [X] T086 [P] Add wall/floor/ceiling/opening/column/beam consolidation and touching-only false-merge tests in `tests/ml/test_room_shell_topology.py`
- [X] T087 Refactor category-neutral symbol enumeration, generated-type reuse, nearest matching, duplicate/resize, regenerate, and 5 mm verification into `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitFamilyTypeRealizationService.cs`
- [X] T088 [P] Add pure matching, generated-name, reuse-before-duplicate, writable-parameter, and verification tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitFamilyTypeRealizationServiceTests.cs`
- [X] T089 Extend approved snapshot identity and dependency ordering to include transform identity, canonical actions, superseded IDs, `create_column`, and `create_beam` in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RoomShellApprovalService.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/ActionPlanExecutionIdentity.cs`
- [X] T090 [P] Add snapshot determinism and action-order tests for transformed consolidated structural plans in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RoomShellApprovalServiceTests.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ActionPlanExecutionIdentityTests.cs`

**Checkpoint**: Schema 1.1 plans validate deterministically and shared transform,
consolidation, and family-realization primitives are testable without Revit UI.

---

## Phase 3: User Story 1 - Create Floor-to-Ceiling Walls (Priority: P1)

**Goal**: Preserve the completed vertical shell behavior when transforms and
consolidation are applied.

**Independent Test**: Partial wall evidence still emits one transformed,
floor-to-ceiling wall per side with observed geometry unchanged.

- [X] T091 [P] [US1] Add transformed vertical-bound and overlapping-wall consolidation regression tests in `tests/ml/test_room_shell_topology.py`
- [X] T092 [US1] Apply canonical action consolidation after wall normalization without changing observed evidence in `execution/room_shell_topology.py`
- [X] T093 [US1] Apply `local_to_project` consistently to wall projection before Revit unit conversion in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitProjectionService.cs`
- [X] T094 [US1] Run the US1 pytest and projection test slices and record the new result in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Existing wall normalization remains correct under schema 1.1.

---

## Phase 4: User Story 2 - Complete A Closed Room Footprint (Priority: P2)

**Goal**: Preserve four-side closure and inferred-wall approval after transform
and consolidation.

**Independent Test**: The hidden-wall fixture remains a four-side closed shell,
and adjacent-room contact does not falsely merge walls.

- [X] T095 [P] [US2] Add transformed closure, inferred-side approval, adjacent-room contact, and incompatible-wall non-merge tests in `tests/ml/test_room_shell_topology.py`
- [X] T096 [US2] Make footprint and wall consolidation room/side/role aware so adjacent-room boundaries remain distinct in `execution/room_shell_topology.py`
- [X] T097 [US2] Extend normalized preview validation for canonical/superseded wall actions and transformed closure in `execution/revit_execution_preview.py`
- [X] T098 [P] [US2] Add schema 1.1 closed-shell preview regressions in `tests/ml/test_revit_execution_preview.py`
- [X] T099 [US2] Run the hidden-wall benchmark and record closure, inference, and false-merge results in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: A transformed room remains closed and adjacent rooms remain
separate physical shells.

---

## Phase 5: User Story 3 - Locate Door And Window Openings (Priority: P3)

**Goal**: Realize grouped evidence through a verified native family type or one
approved grouped-evidence fallback opening.

**Independent Test**: A fragmented 2.033 x 1.699 m window rounds to
2.05 x 1.70 m, reuses or creates one matching type, and is never silently
omitted or double-realized.

- [X] T100 [P] [US3] Add grouped opening estimate, 0.05/0.10 m rounding, sanity threshold, and overlapping opening consolidation tests in `tests/ml/test_room_shell_topology.py`
- [X] T101 [P] [US3] Add existing/generated/duplicated type and approved fallback execution tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionPreflightServiceTests.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitOpeningGeometryTests.cs`
- [X] T102 [US3] Emit original estimates, rounded targets, generated names, and single-approval fallback policy for grouped openings in `execution/room_shell_topology.py`
- [X] T103 [US3] Replace door/window-only matching with the shared realization service and preserve host/sill placement in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitHostedFamilyService.cs`
- [X] T104 [US3] Resolve reusable/generated door and window types during preflight without mutating the document in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs`
- [X] T105 [US3] Execute one approved opening lifecycle as hosted family then grouped-evidence raw fallback, never both, in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T106 [US3] Extend opening/family result and audit fields with original, rounded, actual, type source, score, and fallback usage in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitSourceMetadataService.cs`
- [X] T107 [P] [US3] Add result and metadata regression tests for reused, duplicated, fallback, and no-double-realization cases in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionResultWriterTests.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitSourceMetadataServiceTests.cs`
- [X] T108 [US3] Run the open-door/window Python and add-in test slices and record type-reuse and fallback evidence in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Door/window fragments can no longer directly become tiny final
dimensions.

---

## Phase 6: User Story 4 - Create Grouped Columns And Beams (Priority: P4)

**Goal**: Emit and place native grouped structural elements without duplicates.

**Independent Test**: Three qualifying column fragments create one native
column with all source IDs; compatible beam fragments create one native beam.

- [X] T109 [P] [US4] Add column footprint/proximity/60%-vertical-overlap and beam direction/elevation/collinearity grouping tests in `tests/ml/test_room_shell_topology.py`
- [X] T110 [P] [US4] Add structural symbol matching, duplicate/resize failure, and placement description tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitStructuralFamilyServiceTests.cs`
- [X] T111 [US4] Extract column and beam evidence and emit rounded `create_column`/`create_beam` actions in `execution/room_shell_topology.py`
- [X] T112 [US4] Implement column and beam category resolution, type realization, and native `FamilyInstance` placement in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitStructuralFamilyService.cs`
- [X] T113 [US4] Extend preflight and reference validation for column levels/categories and beam centerlines/categories in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionReferenceValidator.cs`
- [X] T114 [US4] Add structural actions to creation ordering, metadata, created-element descriptions, and execution results in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`, `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitElementCreationService.cs`, and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [X] T115 [P] [US4] Add result/metadata tests proving one native element and complete merged provenance for overlapping columns and beams in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionResultWriterTests.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitSourceMetadataServiceTests.cs`
- [X] T116 [US4] Run the structural grouping and add-in test slices and record created/deferred outcomes in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Supported structural evidence is no longer skipped.

---

## Phase 7: User Story 5 - Review Topology Before Native Creation (Priority: P5)

**Goal**: Make review actionable and let optional failures defer without
rolling back valid required shell work.

**Independent Test**: The main table has no disabled rows, confirmation contains
counts only, and one forced optional failure leaves a committed shell plus an
explicit deferral.

- [X] T117 [P] [US5] Add actionable-row, collapsed-diagnostics, concise-count, and no-warning-dump tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/TopologyReviewViewModelTests.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitPlanPreviewServiceTests.cs`
- [X] T118 [P] [US5] Add optional subtransaction deferral versus required rollback result tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionResultWriterTests.cs`
- [X] T119 [US5] Remove diagnostic rows from the actionable collection and expose collapsed diagnostic details in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewViewModel.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewWindow.xaml`
- [X] T120 [US5] Replace family/warning detail output with concise category, type, fallback, consolidation, approval, deferral, and coordinate counts in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitPlanPreviewService.cs`
- [X] T121 [US5] Wrap each optional door/window/column/beam realization in a Revit `SubTransaction`, roll back residue on failure, and continue with a deterministic deferral in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [X] T122 [US5] Preserve full outer rollback for transform, required shell, metadata, ledger, or commit failure and add structured failure codes in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [X] T123 [US5] Run UI/view-model/result tests and record the optional-failure smoke procedure in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Review communicates only choices, and optional content cannot
erase a valid room shell.

---

## Phase 8: User Story 6 - Place Rooms In Project Coordinates (Priority: P6)

**Goal**: Derive placement automatically from scan metadata and preserve
multi-room adjacency.

**Independent Test**: Two adjacent room fixtures align within 50 mm in preview
and Revit projection without user-entered transforms.

- [X] T124 [P] [US6] Add matrix and origin/orientation/scale metadata normalization, identity, malformed, and missing-transform tests in `tests/PointCloudPipeline.Tests/IO/AiRevitReviewArtifactWriterTests.cs` and `tests/ml/test_room_shell_topology.py`
- [X] T125 [P] [US6] Add adjacent-room transformed preview and Revit projection tests in `tests/ml/test_revit_execution_preview.py` and `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanRevisionServiceTests.cs`
- [X] T126 [US6] Extract authoritative point-cloud coordinate metadata and write canonical transform/status into the AI review handoff in `PointCloudEngine/IO/AiRevitReviewArtifactWriter.cs` and `PointCloudEngine/Bim/RevitProjectContext.cs`
- [X] T127 [US6] Propagate and validate the canonical matrix and identity through normalized plan generation in `execution/room_shell_topology.py`
- [X] T128 [US6] Apply the same transform implementation to offline preview and every Revit geometry kind in `execution/revit_execution_preview.py` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitProjectionService.cs`
- [X] T129 [US6] Block missing non-demo transforms in Python and Revit preflight while reporting configured identity correctly in `execution/revit_execution_preview.py` and `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs`
- [X] T130 [US6] Run the adjacent-room fixture and record matrix identities and shared-boundary error in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Independently processed rooms land in one shared project frame.

---

## Phase 9: Polish And End-To-End Validation

- [X] T131 [P] Update schema/default/stage/action/transaction behavior in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` and reconcile it with `specs/014-room-shell-topology/contracts/`
- [X] T132 Reconcile effective defaults across `config/project_context.json`, `PointCloudEngine/Bim/RevitProjectContext.cs`, `execution/room_shell_topology.py`, artifact output, contracts, and quickstart smoke reports
- [X] T133 [P] Update Revit 2024 deployment and supported-action guidance in `ScanToBIM-Studio/README.md` and `ScanToBIM-Studio/deploy-revit-2024.ps1`
- [X] T134 Run the complete Python, PointCloudPipeline .NET, Revit add-in, and Revit 2024 build commands from `specs/014-room-shell-topology/quickstart.md` and record exact results there
- [X] T135 Run hidden-wall, open-door, structural grouping, overlap consolidation, and adjacent-room manifests and record SC-003, SC-005, SC-013, SC-017, SC-019, and SC-020 results in `specs/014-room-shell-topology/quickstart.md`
- [ ] T136 Perform the interactive Revit 2024 review, generated-type reuse, window fallback, native column/beam, optional deferral, required rollback, metadata, stale-file, and duplicate-run checklist in `specs/014-room-shell-topology/quickstart.md`
- [ ] T137 Capture the required review, confirmation, native element, multi-room placement, and result/metadata evidence at the locations documented in `specs/014-room-shell-topology/quickstart.md`
- [X] T138 Run `speckit-analyze`, resolve or explicitly defer all HIGH/CRITICAL findings in `specs/014-room-shell-topology/plan.md`, and verify `.tmp/`, Revit binaries, and unrelated worktree files are not staged

---

## Dependencies And Execution Order

- Phase 1 starts immediately.
- Phase 2 depends on Phase 1 and blocks all stories.
- US1 and US2 preserve the required shell baseline and should complete before
  native optional work.
- US3 and US4 may proceed in parallel after Phase 2 and shell contract
  stabilization.
- US5 depends on shared family realization and structural creation paths.
- US6 metadata extraction may proceed in parallel, but final projection tests
  depend on all geometry kinds.
- Phase 9 depends on every selected story.

## Parallel Opportunities

- T076-T079 can run in parallel.
- Model/validator tests T081, T083, T086, T088, and T090 can be authored in
  parallel after field names are fixed.
- US3 test tasks T100-T101 and US4 test tasks T109-T110 can run in parallel.
- UI tests T117-T118 can run while US6 metadata tests T124-T125 are developed.
- Documentation T131/T133 can proceed after contracts stabilize.

## Implementation Strategy

The smallest safe correction increment is Phase 1, Phase 2, US1, US2, and US3:
it preserves the closed shell and fixes the missing/undersized window behavior.
US4 adds the requested columns and beams. US5 makes failures and review usable.
US6 is required before processing multiple rooms as a correctly geolocated
project.

## Notes

- Write each new test first and verify it fails for the intended reason.
- Do not resize existing project family types in place.
- Do not create duplicate native elements and merge them afterward.
- Do not treat touching boundaries as proof of one physical element.
- Keep optional Revit work inside subtransactions and required room work inside
  the outer transaction.
- The optional Spec Kit git hooks were not executed.
