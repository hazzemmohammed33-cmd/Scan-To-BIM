# Tasks: Context-Aware AI Revit Reconstruction

**Input**: Design documents from `specs/013-ai-revit-reconstruction/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/)

**Tests**: Included because this feature changes handoff contracts, local AI sidecar behavior, required-model failure behavior, dry-run execution validation, projection behavior, and future Revit document creation.

**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm current bridge files, sample artifacts, local model dependency, and validation commands before feature work.

- [ ] T001 Confirm `ml/ollama_revit_sidecar.py` exposes `/health`, `/ai/plan-from-compact`, `/ai/plan-from-handoff`, and `/ai/plan-file`, and document current liveness versus readiness behavior
- [ ] T002 [P] Confirm `config/project_context.json` contains Level 1/Level 2, wall/floor/ceiling category rules, AI policy, and coordinate policy
- [ ] T003 [P] Confirm sample handoff exists at `.tmp/mode_runs/conferenceRoom_1/conferenceRoom_1/integration run/conferenceRoom_1_ai_revit_review.json`
- [ ] T004 [P] Confirm Ollama `qwen3:8b` local dependency and planning-readiness commands in `specs/013-ai-revit-reconstruction/quickstart.md`
- [ ] T005 Run Python compile check for `ml/ollama_revit_sidecar.py`
- [ ] T006 Run focused .NET BIM export tests in `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish shared schemas, validation helpers, and source-of-truth documentation used by all user stories.

**CRITICAL**: No user story work should begin until this phase is complete.

- [ ] T007 Create action-plan validation models or helpers for `*_ai_revit_action_plan.json` in `execution/revit_execution_preview.py`
- [ ] T008 Create projection helper functions for wall centerlines and horizontal profiles in `execution/revit_execution_preview.py`
- [ ] T009 Create preview artifact writer for `*_revit_execution_preview.json` in `execution/revit_execution_preview.py`
- [ ] T010 [P] Add decision-only AI response examples to `specs/013-ai-revit-reconstruction/contracts/ai-action-plan-contract.md`
- [ ] T011 [P] Add preview rejection examples for invalid actions in `specs/013-ai-revit-reconstruction/contracts/revit-execution-preview-contract.md`
- [ ] T012 [P] Add preliminary canonical contract intent for decision-only AI, sidecar hydration, fallback handoff, action-plan, and preview artifacts in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T013 Add deterministic validation for unknown action, duplicate source ID, missing confirmation, missing geometry, and non-finite coordinate in `execution/revit_execution_preview.py`
- [ ] T014 Add local-coordinate policy validation using action-plan coordinate status in `execution/revit_execution_preview.py`

**Checkpoint**: Action-plan and preview foundations are ready; user stories can begin.

---

## Phase 3: User Story 1 - Configure Project-Aware Revit Candidates (Priority: P1) MVP

**Goal**: Ensure compact Revit candidates remain project-context-driven and ready for sidecar hydration and deterministic downstream planning.

**Independent Test**: Convert or inspect the same handoff using a project context and verify accepted candidates include target level, target Revit type, source IDs, rule status, confidence/reason metadata, geometry intent, and coordinate status.

### Tests for User Story 1

- [ ] T015 [US1] Add or update project-context emission test in `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`
- [ ] T016 [US1] Add or update disabled-category and threshold-failed review/skip tests in `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`
- [ ] T017 [US1] Add or update same-handoff-different-context test in `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`

### Implementation for User Story 1

- [ ] T018 [US1] Verify `PointCloudEngine/IO/AiRevitReviewArtifactWriter.cs` reads `PointCloudEngine/Bim/RevitProjectContext.cs` instead of hidden hardcoded Revit defaults
- [ ] T019 [US1] Ensure accepted wall candidates include centerline, height, thickness, source IDs, target level, target type, rule status, confidence, and reason in `PointCloudEngine/IO/AiRevitReviewArtifactWriter.cs`
- [ ] T020 [US1] Ensure accepted floor/ceiling candidates include profile bounds, elevation, thickness, source IDs, target level, target type, rule status, confidence, and reason in `PointCloudEngine/IO/AiRevitReviewArtifactWriter.cs`
- [ ] T021 [US1] Ensure unsupported/rejected segment summaries remain compact in `PointCloudEngine/IO/AiRevitReviewArtifactWriter.cs`
- [ ] T022 [US1] Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter BimExportStageTests`

**Checkpoint**: User Story 1 is independently testable through `*_ai_revit_review.json`.

---

## Phase 4: User Story 2 - Produce AI-Reviewable Revit Action Inputs (Priority: P2)

**Goal**: Require the local model for user communication while making model output decision-only and letting the Python sidecar write the final hydrated action plan.

**Independent Test**: Send `*_ai_revit_review.json` to `/ai/plan-file` with Ollama reachable and verify the saved action plan contains only allowed actions, known source IDs, `needs_user_confirmation: true`, create actions for all strong v1 candidates, deterministic Revit parameters from the handoff, and no duplicate source IDs. Then repeat with Ollama unavailable or malformed and verify no trusted action plan is saved.

### Tests for User Story 2

- [ ] T023 [US2] Add Python unit tests for `AiDecisionPlan` decision-only schema in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T024 [US2] Add Python unit test rejecting or ignoring model-authored nested `parameters` in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T025 [US2] Add Python unit tests for final action-plan hydration, inferred-span metadata, and coordinate-status propagation from compact candidates in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T026 [US2] Add Python unit tests for strong wall/floor/ceiling preservation after a valid model decision response in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T027 [US2] Add Python unit tests for duplicate source conflict resolution in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T028 [US2] Add Python unit tests proving sidecar liveness without Ollama/model readiness, unavailable/empty/truncated/malformed output, and unknown IDs save no trusted action plan while preserving the compact review handoff in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T029 [US2] Add Python unit tests for `/ai/plan-file` output path naming and `schema_version`/`artifact_type` stamping in `tests/ml/test_ollama_revit_sidecar.py`

### Implementation for User Story 2

- [ ] T030 [US2] Add `AiActionDecision` and `AiDecisionPlan` Pydantic models in `ml/ollama_revit_sidecar.py`
- [ ] T031 [US2] Change `_ollama_plan_payload` in `ml/ollama_revit_sidecar.py` to request the decision-only schema instead of the full `RevitActionPlan` schema
- [ ] T032 [US2] Shrink `_model_handoff_view` in `ml/ollama_revit_sidecar.py` to candidate summaries without nested Revit geometry or projection payloads
- [ ] T033 [US2] Implement candidate lookup by `source_id` in `ml/ollama_revit_sidecar.py`
- [ ] T034 [US2] Implement deterministic action-parameter hydration from compact candidates in `ml/ollama_revit_sidecar.py`
- [ ] T035 [US2] Ensure `ml/ollama_revit_sidecar.py` maps `strong_wall_candidate` to `create_wall` after valid model decision response
- [ ] T036 [US2] Ensure `ml/ollama_revit_sidecar.py` maps `strong_floor_candidate` to `create_floor` after valid model decision response
- [ ] T037 [US2] Ensure `ml/ollama_revit_sidecar.py` maps `strong_ceiling_candidate` to `create_ceiling` after valid model decision response
- [ ] T038 [US2] Remove or disable model-free deterministic fallback plan saving from `ml/ollama_revit_sidecar.py`
- [ ] T039 [US2] Make `/health` in `ml/ollama_revit_sidecar.py` report planning readiness from Ollama connectivity and configured-model availability, and return visible model-unavailable or model-invalid errors when planning is not ready
- [ ] T040 [US2] Ensure `ml/ollama_revit_sidecar.py` validates unknown source IDs and unknown actions before returning final plans
- [ ] T041 [US2] Ensure `ml/ollama_revit_sidecar.py` writes `*_ai_revit_action_plan.json` from `/ai/plan-file` only after model response and hydration validation succeed
- [ ] T042 [US2] Run `/ai/plan-file` against `.tmp/mode_runs/conferenceRoom_1/conferenceRoom_1/integration run/conferenceRoom_1_ai_revit_review.json` and verify `schema_version`, `artifact_type`, 4 `create_wall`, 1 `create_floor`, and 1 `create_ceiling`
- [ ] T043 [US2] Update `ml/README.md` with required Ollama behavior, decision-only output, hydration, expected action counts, and no-model/no-plan failure behavior

**Checkpoint**: User Story 2 is independently testable through sidecar-authored `*_ai_revit_action_plan.json`.

---

## Phase 5: User Story 3 - Handle Fragmented Or Occluded Walls Safely (Priority: P3)

**Goal**: Keep fragment merge/inference policy explicit and prevent uncertain spans from silently becoming final Revit geometry.

**Independent Test**: Give the preview runner action plans containing tiny fragments, review actions, ignore actions, and merge candidates; verify only allowed create candidates are projected, while ambiguous fragments remain review/ignore or rejected.

### Tests for User Story 3

- [ ] T044 [US3] Add dry-run preview test that `review` actions are not projected in `tests/ml/test_revit_execution_preview.py`
- [ ] T045 [US3] Add dry-run preview test that `ignore` actions are preserved without geometry creation in `tests/ml/test_revit_execution_preview.py`
- [ ] T046 [US3] Add dry-run preview test that inferred geometry disabled by policy is rejected in `tests/ml/test_revit_execution_preview.py`
- [ ] T047 [US3] Add dry-run preview test that merge candidates are warning-only in v1 in `tests/ml/test_revit_execution_preview.py`

### Implementation for User Story 3

- [ ] T048 [US3] Implement review/ignore preservation in `execution/revit_execution_preview.py`
- [ ] T049 [US3] Implement rejection for create actions whose `rule_status` is tiny, disabled, low-confidence, or unsupported in `execution/revit_execution_preview.py`
- [ ] T050 [US3] Implement inferred-span policy checks in `execution/revit_execution_preview.py`
- [ ] T051 [US3] Add warning output for merge candidates that are not executable in v1 in `execution/revit_execution_preview.py`
- [ ] T052 [US3] Update `specs/013-ai-revit-reconstruction/contracts/revit-execution-preview-contract.md` with fragment/merge rejection behavior

**Checkpoint**: User Story 3 is independently testable through dry-run preview with no Revit dependency.

---

## Phase 6: User Story 4 - Confirm And Execute Native Revit Elements (Priority: P4)

**Goal**: Build the dry-run and Revit add-in bridge that validates an action plan/preview, asks for confirmation, projects geometry, and creates native walls/floors/ceilings with source metadata.

**Independent Test**: Load a valid action plan in Revit, preview the counts, confirm creation, and verify native walls/floors/ceilings are created with source segment metadata; rejecting confirmation creates nothing.

### Tests for User Story 4

- [ ] T053 [US4] Add dry-run projection test for wall centerline base-plane projection in `tests/ml/test_revit_execution_preview.py`
- [ ] T054 [US4] Add dry-run projection test for floor horizontal profile projection in `tests/ml/test_revit_execution_preview.py`
- [ ] T055 [US4] Add dry-run projection test for ceiling horizontal profile projection in `tests/ml/test_revit_execution_preview.py`
- [ ] T056 [P] [US4] Add action-plan correction and manual Revit smoke validation notes in `specs/013-ai-revit-reconstruction/contracts/revit-addin-command-contract.md`

### Implementation for User Story 4

- [ ] T057 [US4] Implement CLI entry point for `execution/revit_execution_preview.py` that accepts `--action-plan` and optional `--output`
- [ ] T058 [US4] Implement wall centerline projection in `execution/revit_execution_preview.py`
- [ ] T059 [US4] Implement floor profile projection in `execution/revit_execution_preview.py`
- [ ] T060 [US4] Implement ceiling profile projection in `execution/revit_execution_preview.py`
- [ ] T061 [US4] Write `*_revit_execution_preview.json` with counts, projected actions, review actions, ignored actions, rejections, and warnings in `execution/revit_execution_preview.py`
- [ ] T062 [US4] Create or update Revit add-in startup class `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/App.cs` to add Scan-to-BIM action-plan buttons
- [ ] T063 [US4] Add `LoadAiPlanCommand : IExternalCommand` in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/Commands/LoadAiPlanCommand.cs`
- [ ] T064 [US4] Add `CreateFromAiPlanCommand : IExternalCommand` in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/Commands/CreateFromAiPlanCommand.cs`
- [ ] T065 [US4] Add action-plan parsing models in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/AiRevitActionPlanModels.cs`
- [ ] T066 [US4] Add Revit execution validation service in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitActionPlanValidator.cs`
- [ ] T067 [US4] Add Revit geometry projection service in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitProjectionService.cs`
- [ ] T068 [US4] Add native element creation service for walls/floors/ceilings in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitElementCreationService.cs`
- [ ] T069 [US4] Add source metadata writing helper that persists segment IDs, candidate IDs, and action IDs in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitSourceMetadataService.cs`
- [ ] T070 [US4] Add execution-result writer for `*_revit_execution_result.json` in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitExecutionResultWriter.cs`
- [ ] T071 [US4] Add deterministic level/type/thickness/review/ignore correction and revised-plan persistence service in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitActionPlanRevisionService.cs`
- [ ] T072 [US4] Create `D:/ITI/Revit API/project/src/BIMIntelligenceConsole.Tests/BIMIntelligenceConsole.Tests.csproj` and add revision service tests for saved corrections, preserved IDs, and rejection of unsaved UI state in `D:/ITI/Revit API/project/src/BIMIntelligenceConsole.Tests/RevitActionPlanRevisionServiceTests.cs`
- [ ] T073 [US4] Add the revision test project to and build `D:/ITI/Revit API/project/BIMIntelligenceConsole.sln`
- [ ] T074 [US4] Manually smoke test load/preview/correct/save/confirm/cancel behavior in Revit and record result in `specs/013-ai-revit-reconstruction/quickstart.md`

**Checkpoint**: User Story 4 completes the first native Revit creation path.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Documentation, validation, and cleanup across the full feature.

- [ ] T075 [P] Reconcile final implemented behavior in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`, replacing the preliminary contract intent from T012
- [ ] T076 [P] Update `ml/README.md` with final action-plan and preview commands
- [ ] T077 [P] Update `specs/013-ai-revit-reconstruction/quickstart.md` with asserted under-5-minute planning and under-10-second preview smoke gates
- [ ] T078 Run `python -m py_compile .\ml\ollama_revit_sidecar.py .\execution\revit_execution_preview.py`
- [ ] T079 Run `python -m pytest .\tests\ml\test_ollama_revit_sidecar.py .\tests\ml\test_revit_execution_preview.py`
- [ ] T080 Run `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj`
- [ ] T081 Run action-plan and fallback-handoff smoke plus dry-run preview for `conferenceRoom_1`, asserting planning completes under 5 minutes and preview completes under 10 seconds using `specs/013-ai-revit-reconstruction/quickstart.md`
- [ ] T082 Confirm `.tmp/` generated action-plan, preview, and result artifacts are not staged in git
- [ ] T083 Review `specs/013-ai-revit-reconstruction/contracts/` against implemented JSON output and update mismatches
- [ ] T084 Confirm `*_ai_revit_action_plan.json`, `*_revit_execution_preview.json`, and `*_revit_execution_result.json` all include `schema_version` and `artifact_type` in `specs/013-ai-revit-reconstruction/contracts/`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup; blocks all user stories.
- **US1 (Phase 3)**: Depends on Foundational; validates compact candidate handoff.
- **US2 (Phase 4)**: Depends on US1 candidate contract; produces saved action plans.
- **US3 (Phase 5)**: Depends on Foundational and US2 action-plan shape; protects fragments/ambiguous geometry.
- **US4 (Phase 6)**: Depends on US2 and US3; uses validated action plans and dry-run projection before Revit creation.
- **Polish (Phase 7)**: Depends on desired stories being complete.

### User Story Dependencies

- **US1 (P1)**: MVP candidate export; can be validated independently.
- **US2 (P2)**: Requires US1 handoff shape and local model availability; independent output is sidecar-authored `*_ai_revit_action_plan.json`.
- **US3 (P3)**: Requires action-plan shape; independent output is dry-run preview behavior for review/ignore/fragment cases.
- **US4 (P4)**: Requires dry-run preview and projection; creates native Revit elements.

### Parallel Opportunities

- T002, T003, and T004 can run in parallel.
- T010, T011, and T012 can run in parallel.
- US1 tests T015 through T017 are sequential because they edit the same test file.
- US2 tests T023 through T029 are sequential because they edit the same test file.
- US3 tests T044 through T047 are sequential because they edit the same test file.
- US4 projection tests T053 through T055 are sequential because they edit the same test file.
- Revit services T067 through T071 can proceed in parallel after T065 parsing models and T066 validation contracts are stable.

---

## Sequential Example: User Story 2

```text
Task: "T023 [US2] Add Python unit tests for AiDecisionPlan decision-only schema in tests/ml/test_ollama_revit_sidecar.py"
Task: "T025 [US2] Add Python unit tests for final action-plan hydration and metadata propagation in tests/ml/test_ollama_revit_sidecar.py"
Task: "T028 [US2] Add Python unit tests for planning readiness, invalid model output, and fallback-handoff preservation in tests/ml/test_ollama_revit_sidecar.py"
```

---

## Parallel Example: User Story 4

```text
Task: "T065 [US4] Add action-plan parsing models in D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/AiRevitActionPlanModels.cs"
Task: "T066 [US4] Add Revit execution validation service in D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitActionPlanValidator.cs"
Task: "T067 [US4] Add Revit geometry projection service in D:/ITI/Revit API/project/src/BIMIntelligenceConsole/ScanToBim/RevitProjectionService.cs"
```

---

## Implementation Strategy

### MVP First

1. Complete Phase 1 and Phase 2.
2. Complete US1 to confirm project-aware compact handoff.
3. Complete US2 to save stable sidecar-authored action plans from required local-model decisions.
4. Stop and validate `conferenceRoom_1` action counts plus no-model/no-plan failure behavior.

### Safe Revit Path

1. Complete US3 and the dry-run parts of US4 through `*_revit_execution_preview.json`.
2. Inspect projected geometry outside Revit.
3. Only then implement Revit `IExternalCommand` creation.

### Delivery Sequence

1. Handoff JSON reliable.
2. Required-model decision and sidecar hydration reliable.
3. Action plan reliable.
4. Dry-run preview reliable.
5. Revit add-in load/preview reliable.
6. Revit create command enabled after confirmation.
