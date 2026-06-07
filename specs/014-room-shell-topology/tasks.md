# Tasks: Room Shell Topology

**Input**: Design documents from `specs/014-room-shell-topology/`  
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: Included because the specification defines independent acceptance
tests and measurable geometry, approval, rollback, and performance outcomes.

**Organization**: Tasks are grouped by user story. Each story ends with an
independent validation checkpoint.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel because it touches different files and has no
  dependency on another incomplete task in the same phase.
- **[Story]**: Maps the task to a specification user story.
- Every task names an exact file path.

## Phase 1: Setup

**Purpose**: Establish fixtures, configuration ownership, and build coverage
without changing runtime behavior.

- [ ] T001 Add normalized room-shell fixture builders and Office_1 source-plan discovery helpers in `tests/ml/room_shell_topology_fixtures.py`
- [ ] T002 [P] Add C# normalized-plan and approval fixture builders in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RoomShellPlanFixture.cs`
- [ ] T003 [P] Add topology tolerance fields, defaults, and JSON binding to `config/project_context.json` and `PointCloudEngine/Bim/RevitProjectContext.cs`
- [ ] T004 Verify the Revit 2024 build/test baseline and record the commands and current result in `specs/014-room-shell-topology/quickstart.md`

---

## Phase 2: Foundational

**Purpose**: Implement shared artifact, validation, approval, identity, and
preview structures required by all user stories.

**CRITICAL**: No user-story implementation begins until this phase is complete.

- [ ] T005 Create the normalized-plan CLI, envelope parser, source SHA-256 identity check, tolerance precedence, deterministic JSON writer, and non-zero failure handling in `execution/room_shell_topology.py`
- [ ] T006 [P] Add envelope, source-identity, tolerance-precedence, deterministic-output, and no-output-on-failure tests in `tests/ml/test_room_shell_topology.py`
- [ ] T007 Extend normalized-plan, footprint, provenance, approval, opening, family, and review-item JSON models in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/AiRevitActionPlanModels.cs`
- [ ] T008 [P] Add normalized-plan parsing and round-trip tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/AiRevitActionPlanModelsTests.cs`
- [ ] T009 Extend allowed actions and common topology envelope validation in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitActionPlanValidator.cs`
- [ ] T010 [P] Add legacy compatibility and normalized-envelope validator tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanValidatorTests.cs`
- [ ] T011 Implement per-item approval state evaluation, room-level blocking, executable filtering, dependency ordering, and immutable approved snapshot construction in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RoomShellApprovalService.cs`
- [ ] T012 [P] Add approval, required-wall rejection, pending-opening exclusion, and snapshot determinism tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RoomShellApprovalServiceTests.cs`
- [ ] T013 Extend session state with normalized-plan bytes, topology review decisions, approved snapshot, and snapshot identity in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/ScanToBimSession.cs`
- [ ] T014 Extend preview counts and groups for provenance, openings, hosted families, pending approvals, rejected items, and room-blocked status in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitPlanPreviewService.cs`
- [ ] T015 [P] Add topology preview grouping and executable-count tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitPlanPreviewServiceTests.cs`

**Checkpoint**: Both legacy and normalized artifacts parse safely; inferred
items cannot become executable without explicit approval.

---

## Phase 3: User Story 1 - Create Floor-to-Ceiling Walls (Priority: P1) MVP

**Goal**: Normalize main room walls to one dominant floor-to-ceiling span while
preserving observed evidence and excluding partial-height partitions.

**Independent Test**: A fixture with vertically partial wall observations emits
walls whose executable bases/tops match the selected dominant floor/ceiling
within 20 mm, while observed geometry remains unchanged.

### Tests

- [ ] T016 [P] [US1] Add dominant floor/ceiling selection, ambiguity, missing-surface, and shared-profile tests in `tests/ml/test_room_shell_topology.py`
- [ ] T017 [P] [US1] Add wall vertical-normalization, observed-geometry preservation, and partial-partition exclusion tests in `tests/ml/test_room_shell_topology.py`

### Implementation

- [ ] T018 [US1] Implement dominant floor/ceiling candidate extraction, compatibility scoring, ambiguity handling, and shared vertical bounds in `execution/room_shell_topology.py`
- [ ] T019 [US1] Implement main-wall vertical normalization with separate observed and executable geometry in `execution/room_shell_topology.py`
- [ ] T020 [US1] Implement partial-height partition detection/preservation and review reasons in `execution/room_shell_topology.py`
- [ ] T021 [US1] Emit dominant-surface provenance, effective vertical tolerance, and normalized wall reasons in `execution/room_shell_topology.py`
- [ ] T022 [US1] Run the US1 pytest slice and document the fixture result in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: User Story 1 independently produces auditable floor-to-ceiling
walls without requiring footprint completion or Revit.

---

## Phase 4: User Story 2 - Complete A Closed Room Footprint (Priority: P2)

**Goal**: Snap and extend observed fragments to four connected sides and propose
approval-gated missing boundary walls.

**Independent Test**: A rectangular fixture with one shortened side and one
hidden side emits four non-crossing sides with corner gaps no greater than
50 mm; the hidden side is marked inferred and pending approval.

### Tests

- [ ] T023 [P] [US2] Add orthogonal footprint derivation, side assignment, and corner snapping tests in `tests/ml/test_room_shell_topology.py`
- [ ] T024 [P] [US2] Add missing-side inference, provenance, evidence, and pending-approval tests in `tests/ml/test_room_shell_topology.py`
- [ ] T025 [P] [US2] Add rejection tests for duplicate sides, crossings, unsupported gaps, non-orthogonal rooms, split levels, and ambiguous footprints in `tests/ml/test_room_shell_topology.py`

### Implementation

- [ ] T026 [US2] Implement shared floor/ceiling orthogonal footprint derivation and support scoring in `execution/room_shell_topology.py`
- [ ] T027 [US2] Implement wall-fragment-to-side assignment with at-most-one-side ownership in `execution/room_shell_topology.py`
- [ ] T028 [US2] Implement corner snapping, shortened-wall extension, four-side closure, and normalized centerline emission in `execution/room_shell_topology.py`
- [ ] T029 [US2] Implement evidence-backed missing-wall inference with `pending` per-item approval and `required_for_closure` in `execution/room_shell_topology.py`
- [ ] T030 [US2] Implement topology validation for closure, dimensions, duplicates, crossings, unsupported gaps, and out-of-scope footprints in `execution/room_shell_topology.py`
- [ ] T031 [US2] Run the US2 pytest slice against synthetic fixtures and Office_1 and record side counts, closure gaps, and provenance in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: User Stories 1 and 2 produce a closed, floor-to-ceiling,
reviewable shell proposal without modifying Revit.

---

## Phase 5: User Story 3 - Locate Door And Window Openings (Priority: P3)

**Goal**: Associate door/window observations with completed walls, derive valid
rectangular openings, and keep optional family placement separate.

**Independent Test**: A fixture containing an open door leaf and a
window-occluded wall emits one valid host-wall opening for each observation; an
approved opening remains executable when no family is available.

### Tests

- [ ] T032 [P] [US3] Add open-door leaf projection, nearby wall-gap, floor-contact, and wrong-nearest-wall tests in `tests/ml/test_room_shell_topology.py`
- [ ] T033 [P] [US3] Add window-occluded host inference, unique-host, dimensions, sill/base, corner-clearance, and overlap tests in `tests/ml/test_room_shell_topology.py`
- [ ] T034 [P] [US3] Add approval-gated opening and family-independent execution tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RoomShellApprovalServiceTests.cs`
- [ ] T035 [P] [US3] Add metric-to-Revit opening-corner and host-containment tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitOpeningGeometryTests.cs`

### Implementation

- [ ] T036 [US3] Implement door/window observation extraction and completed-host-wall association in `execution/room_shell_topology.py`
- [ ] T037 [US3] Implement open-door opening inference from host gap, floor contact, and panel evidence instead of leaf centroid in `execution/room_shell_topology.py`
- [ ] T038 [US3] Implement window opening and occluded-host evidence resolution in `execution/room_shell_topology.py`
- [ ] T039 [US3] Implement opening rectangle validation, per-item approval fields, ambiguity routing, and hosted-family candidate emission in `execution/room_shell_topology.py`
- [ ] T040 [US3] Implement rectangular opening coordinate conversion and Revit `NewOpening` creation in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitOpeningCreationService.cs`
- [ ] T041 [US3] Implement optional loaded-symbol resolution, activation, hosted door/window placement, and missing-family deferral in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitHostedFamilyService.cs`
- [ ] T042 [US3] Extend Revit preflight to validate host keys/opening rectangles and classify missing family symbols as deferred rather than fatal in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionPreflightService.cs`
- [ ] T043 [US3] Add host, opening, and deferred-family preflight tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionPreflightServiceTests.cs`
- [ ] T044 [US3] Run the US3 Python and .NET test slices and record opening accuracy/deferred-family results in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: Openings are independently valid, approval-gated host
modifications; family content remains optional.

---

## Phase 6: User Story 4 - Review Topology Before Native Creation (Priority: P4)

**Goal**: Provide a provenance-aware approval UI and execute the approved room
snapshot atomically in Revit.

**Independent Test**: Load a normalized plan containing normalized, extended,
inferred, approved, rejected, and deferred items; the UI excludes unresolved
items, blocks a room with a rejected required wall, and a confirmed valid room
either commits all required elements or leaves none.

### Tests

- [ ] T045 [P] [US4] Add review-view-model tests for provenance grouping, independent decisions, confirm enablement, and cancel behavior in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/TopologyReviewViewModelTests.cs`
- [ ] T046 [P] [US4] Add approved-snapshot identity, stale-file, changed-approval, and duplicate-ledger tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ActionPlanExecutionIdentityTests.cs`
- [ ] T047 [P] [US4] Add execution-result tests for room status, approved/rejected/deferred actions, openings, and hosted families in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitExecutionResultWriterTests.cs`
- [ ] T048 [P] [US4] Add extended metadata/Comments payload tests for room ID, host key, provenance, approval, and snapshot identity in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitSourceMetadataServiceTests.cs`

### Implementation

- [ ] T049 [US4] Implement topology review item/view-model classes and approval commands in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewViewModel.cs`
- [ ] T050 [US4] Build the modal provenance, evidence, dimensions, approval, warning, and confirmation UI in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewWindow.xaml`
- [ ] T051 [US4] Wire modal window lifecycle, result capture, and cancellation in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/TopologyReviewWindow.xaml.cs`
- [ ] T052 [US4] Extend plan loading to accept normalized artifacts, preserve exact bytes, validate source identity, show topology review, and store the approved snapshot in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/LoadAiPlanCommand.cs`
- [ ] T053 [US4] Extend snapshot hashing to include exact normalized-plan bytes and canonical approval states in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/ActionPlanExecutionIdentity.cs`
- [ ] T054 [US4] Refactor native creation into floor, host-wall map, approved openings, optional families, and ceiling dependency order in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitElementCreationService.cs`
- [ ] T055 [US4] Extend confirmation, stale checks, preflight, atomic transaction, room blocking, skipped/deferred reporting, and ledger identity use in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [ ] T056 [US4] Extend Extensible Storage and Comments with room, host, provenance, approval, source-plan identity, and snapshot identity in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitSourceMetadataService.cs`
- [ ] T057 [US4] Extend created-element and execution-result models/writer with openings, hosted families, approved/rejected/deferred actions, and shell status in `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T058 [US4] Update ribbon labels/tooltips and normalized-plan file filters for topology review in `ScanToBIM-Studio/src/ScanToBIMStudio/App.cs` and `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/LoadAiPlanCommand.cs`
- [ ] T059 [US4] Run the complete add-in test suite and Revit 2024 build and record results in `specs/014-room-shell-topology/quickstart.md`

**Checkpoint**: All four user stories work through the approved deterministic
artifact; Revit execution is atomic and auditable.

---

## Phase 7: Polish And Cross-Cutting Validation

**Purpose**: Reconcile contracts, defaults, documentation, deployment, and
end-to-end evidence.

- [ ] T060 [P] Extend the dry-run preview to support normalized walls, openings, approvals, host keys, deferred families, and shell status in `execution/revit_execution_preview.py`
- [ ] T061 [P] Add normalized-plan preview regression tests while preserving legacy preview behavior in `tests/ml/test_revit_execution_preview.py`
- [ ] T062 Update topology tolerance ownership, CLI precedence, artifact examples, stage ordering, approval flow, and Revit opening/family execution in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T063 Reconcile runtime defaults across `execution/room_shell_topology.py`, `config/project_context.json`, `PointCloudEngine/Bim/RevitProjectContext.cs`, `specs/014-room-shell-topology/contracts/normalized-room-shell-contract.md`, and `specs/014-room-shell-topology/quickstart.md`
- [ ] T064 Update build, deployment, supported artifact, review UI, and Revit 2024 instructions in `ScanToBIM-Studio/README.md` and `ScanToBIM-Studio/deploy-revit-2024.ps1`
- [ ] T065 Run the complete Python and .NET regression suites and record exact pass/fail counts in `specs/014-room-shell-topology/quickstart.md`
- [ ] T066 Run the Office_1 normalization benchmark, verify the 20 mm vertical and 50 mm closure criteria plus under-10-second preview, and record artifact evidence in `specs/014-room-shell-topology/quickstart.md`
- [ ] T067 Perform the interactive Revit 2024 approval, closed-shell, opening, missing-family, rollback, metadata, stale-file, and duplicate-run smoke checklist in `specs/014-room-shell-topology/quickstart.md`
- [ ] T068 Capture the topology review, closed shell, openings, deferred-family warning, and properties screenshots at the evidence locations documented in `specs/014-room-shell-topology/quickstart.md`
- [ ] T069 Run `/speckit-analyze`, resolve or explicitly defer every HIGH/CRITICAL finding in `specs/014-room-shell-topology/plan.md`, and confirm `.tmp/` plus generated Revit binaries are not staged

---

## Dependencies And Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Starts immediately.
- **Foundational (Phase 2)**: Depends on Setup and blocks all user stories.
- **US1 (Phase 3)**: Depends on Foundational.
- **US2 (Phase 4)**: Depends on US1 vertical bounds and shared evidence models.
- **US3 (Phase 5)**: Depends on US2 completed host-wall topology.
- **US4 (Phase 6)**: Depends on US1-US3 artifact/actions; UI work T049-T051 may
  begin after Foundational using fixtures.
- **Polish (Phase 7)**: Depends on all selected user stories.

### User Story Dependencies

- **US1**: Independently proves vertical normalization.
- **US2**: Builds on US1 geometry but independently proves footprint closure.
- **US3**: Builds on US2 host walls but independently proves opening and family
  separation.
- **US4**: Integrates approved actions into native Revit creation and proves UI,
  atomicity, audit, and rollback.

### Parallel Opportunities

- T001-T003 can proceed in parallel.
- T006, T008, T010, T012, and T015 can be authored in parallel after their
  corresponding interfaces are agreed.
- Test groups T016-T017, T023-T025, T032-T035, and T045-T048 are parallel within
  their stories.
- WPF tasks T049-T051 can proceed alongside deterministic US1-US3 work using
  `RoomShellPlanFixture.cs`.
- T060-T061 can proceed alongside documentation tasks T062-T064 after the
  normalized contract stabilizes.

## Parallel Examples

### User Story 1

```text
T016: dominant surface selection tests
T017: wall normalization and partition tests
```

### User Story 2

```text
T023: footprint and snapping tests
T024: inferred side tests
T025: invalid topology tests
```

### User Story 3

```text
T032: door projection tests
T033: window/host validation tests
T034: approval/family separation tests
T035: Revit opening geometry tests
```

### User Story 4

```text
T045: review view-model tests
T046: snapshot identity tests
T047: result contract tests
T048: metadata tests
```

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational.
2. Implement US1 only.
3. Validate floor-to-ceiling wall normalization outside Revit.
4. Continue to US2 before presenting a Revit shell, because US1 alone does not
   guarantee room closure.

### Recommended Demonstrable Increment

1. Setup + Foundational.
2. US1 vertical normalization.
3. US2 four-side closure and inferred-wall review.
4. Run deterministic Office_1 preview.

This is the smallest increment that fixes the visible incomplete-shell failure.

### Full Incremental Delivery

1. US1: correct vertical extents.
2. US2: closed host-ready shell.
3. US3: valid host-wall openings and optional families.
4. US4: per-item review and atomic native Revit creation.
5. Polish: regression, documentation, deployment, and evidence.

## Notes

- Write each test task before its paired implementation task and confirm the new
  assertion fails for the expected reason.
- Do not mutate the source AI action plan or silently approve inferred items.
- Keep generated artifacts under `.tmp/` or the selected run folder and out of
  version control.
- Revit API calls remain on Revit's main thread inside the external command.
- The optional Git hooks were not executed; commit only scoped feature changes.
