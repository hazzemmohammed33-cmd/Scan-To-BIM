# Tasks: Revit WebView2 Execution Bridge

**Input**: Design documents from `specs/015-revit-webview2-bridge/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: Tests are included because the specification requires contract, build,
failure, and interactive Revit validation for every execution boundary.

**Organization**: Tasks are grouped by user story so each workflow can be
implemented and validated as an independently useful increment.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel with other marked tasks in the same phase
- **[Story]**: Maps the task to a user story in `spec.md`
- Every task names the exact file or directory it changes or validates

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare the net48 add-in to package the existing React UI and
WebView2 runtime without changing pipeline behavior.

- [X] T001 Add the pinned `Microsoft.Web.WebView2` dependency and WPF/UI build-copy targets to `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBIMStudio.csproj`
- [X] T002 [P] Add production/developer host and local-service defaults to `ScanToBIM-Studio/src/ScanToBIMStudio/StudioHostSettings.json`
- [X] T003 [P] Extend API readiness metadata and Revit artifact preparation defaults in `PointCloudPipeline.Api/appsettings.json`
- [X] T004 Update `ScanToBIM-Studio/deploy-revit-2024.ps1` to deploy `StudioUi`, host settings, and required WebView2 managed/native files
- [X] T005 Verify the setup changes with a net48 Release build and packaged-asset inventory using `ScanToBIM-Studio/ScanToBIM-Studio.sln`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish the shared settings, artifact, session, and deterministic
review models required by every story.

**CRITICAL**: Complete this phase before user-story implementation.

- [X] T006 [P] Implement precedence-aware packaged UI, endpoint, timeout, model, and jobs-root settings in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/StudioHostSettings.cs`
- [X] T007 [P] Define Studio session, document binding, service state, reviewed-plan reference, and draw-state models in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/StudioSessionModels.cs`
- [X] T008 [P] Extend job stage, failure-code, artifact-kind, and artifact-identity models in `PointCloudPipeline.Api/Jobs/JobModels.cs`
- [X] T009 [P] Add reviewed-plan, review-decision, chat-request, patch-operation, and API response DTOs in `PointCloudPipeline.Api/RevitReview/RevitReviewModels.cs`
- [X] T010 [P] Add reviewed and normalized Revit artifact kinds plus host/chat state types in `ScanToBim.Studio.Ui/src/domain/models.ts`
- [X] T011 [P] Add normalized-plan fixtures covering actionable review rows, diagnostics, approvals, coordinates, and bounded edits in `tests/ml/revit_action_plan_review_fixtures.py`
- [X] T012 [P] Write failing deterministic review-editor tests for identity, atomic writes, allowed operations, and geometry/transform preservation in `tests/ml/test_revit_action_plan_review.py`
- [X] T013 Implement the deterministic approval/patch editor and reviewed-plan writer in `execution/revit_action_plan_review.py`
- [X] T014 [P] Write deterministic fallback planner tests for strong candidates, review-only ambiguous candidates, source preservation, and degraded metadata in `tests/ml/test_revit_action_plan_fallback.py`
- [X] T015 Implement deterministic fallback action-plan generation in `execution/revit_action_plan_fallback.py`
- [X] T016 Run `tests/ml/test_revit_action_plan_review.py` and `tests/ml/test_revit_action_plan_fallback.py` and record the passing contract baseline in `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: Shared contracts and deterministic reviewed-plan mutation are ready.

---

## Phase 3: User Story 1 - Open the Integrated Studio in Revit (Priority: P1) MVP

**Goal**: Open one reusable modeless WPF window that hosts packaged React UI,
starts or reuses required local services, and remains non-blocking in Revit.

**Independent Test**: Open a Revit document, invoke the ribbon command twice,
and verify one modeless packaged Studio window is shown/focused while API and AI
service states reach ready, degraded, or a specific failure.

### Tests for User Story 1

- [X] T017 [P] [US1] Write settings precedence, packaged-path, developer-origin, and missing-asset tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/StudioHostSettingsTests.cs`
- [X] T018 [P] [US1] Write service reuse, ownership, timeout, duplicate-launch, and owned-process shutdown tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/LocalServiceSupervisorTests.cs`
- [X] T019 [P] [US1] Write single-window open/focus/close lifecycle tests in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/StudioWindowManagerTests.cs`
- [X] T020 [P] [US1] Add React tests for host/service readiness and packaged-UI recovery presentation in `ScanToBim.Studio.Ui/src/App.test.tsx`

### Implementation for User Story 1

- [X] T021 [P] [US1] Port the UI location and virtual-host resolution behavior into `ScanToBIM-Studio/src/ScanToBIMStudio/Services/StudioUiLocator.cs`
- [X] T022 [P] [US1] Implement compatible health probing, hidden process launch, ownership tracking, bounded log draining, and owned-process shutdown in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/LocalServiceSupervisor.cs`
- [X] T023 [US1] Implement the reusable modeless window lifecycle and Revit owner/focus behavior in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/StudioWindowManager.cs`
- [X] T024 [P] [US1] Create the modeless WPF shell, loading state, recovery panel, and WebView2 control in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml`
- [X] T025 [US1] Initialize WebView2, map packaged content with minimum access, restrict navigation/origins, disable production developer features, and publish service state in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml.cs`
- [X] T026 [US1] Add the Revit command that opens or focuses the Studio window in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/OpenScanToBimStudioCommand.cs`
- [X] T027 [US1] Register the integrated Studio ribbon button, application lifecycle, and clean host shutdown while retaining compatibility commands in `ScanToBIM-Studio/src/ScanToBIMStudio/App.cs`
- [X] T028 [US1] Display native host and service readiness notifications in `ScanToBim.Studio.Ui/src/components/StudioShell.tsx`
- [ ] T029 [US1] Validate the US1 modeless-window, packaged-origin, duplicate-open, service-start, and missing-assets scenarios from `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: The embedded Studio opens in Revit and can be developed without
any Revit drawing capability.

---

## Phase 4: User Story 2 - Process and Review a Point Cloud (Priority: P1)

**Goal**: Run the current API/pipeline artifact chain, display the current 014
preview, expose only actionable review rows, persist decisions, and show concise
confirmation counts.

**Independent Test**: Select/drop a point cloud, process it through the local
API, inspect the normalized execution preview, decide every actionable row, and
receive a validated reviewed-plan identity with regenerated preview.

### Tests for User Story 2

- [ ] T030 [P] [US2] Write API artifact-preparation tests for AI planning, topology normalization, preview ordering, stage reporting, and missing-artifact failures in `tests/PointCloudPipeline.Tests/Pipeline/RevitArtifactPreparationServiceTests.cs`
- [ ] T031 [P] [US2] Write API review endpoint contract tests for job ownership, stale identity, action IDs, atomic persistence, and preview regeneration in `tests/PointCloudPipeline.Tests/Pipeline/RevitReviewApiTests.cs`
- [ ] T032 [P] [US2] Extend API-client tests for normalized/reviewed artifact kinds and `POST /v1/jobs/{id}/revit-review` in `ScanToBim.Studio.Ui/src/api/pipelineApi.test.ts`
- [ ] T033 [P] [US2] Write parser/view-model tests for actionable rows, separate diagnostics, all preview counts, draw eligibility, and concise confirmation in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.test.ts`
- [ ] T034 [P] [US2] Add React interaction tests for drag/drop, progress, review decisions, diagnostics disclosure, and confirmation in `ScanToBim.Studio.Ui/src/App.test.tsx`

### Implementation for User Story 2

- [ ] T035 [P] [US2] Implement process invocation, timeout/error capture, and ordered 014 plan/topology/preview orchestration in `PointCloudPipeline.Api/Jobs/RevitArtifactPreparationService.cs`
- [ ] T036 [US2] Integrate Revit artifact preparation and explicit stage/failure updates after the existing pipeline executor in `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`
- [ ] T037 [US2] Register generated review, source-plan, normalized-plan, preview, reviewed-plan, and result artifacts in `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`
- [ ] T038 [P] [US2] Implement source identity verification, deterministic editor invocation, atomic output publication, and preview regeneration in `PointCloudPipeline.Api/RevitReview/RevitReviewService.cs`
- [ ] T039 [US2] Add authenticated review persistence and reviewed-artifact retrieval routes in `PointCloudPipeline.Api/Program.cs`
- [ ] T040 [P] [US2] Extend artifact mappings, review request/response methods, and reviewed-plan downloads in `ScanToBim.Studio.Ui/src/api/pipelineApi.ts`
- [ ] T041 [P] [US2] Parse current normalized plan review items, diagnostics, reviewed identity, preview counts, and execution eligibility in `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts`
- [ ] T042 [US2] Persist job/review state and refresh reviewed artifacts after decisions in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`
- [ ] T043 [US2] Replace mock review rows with actionable 014 rows, decision controls, collapsed diagnostics, and concise confirmation in `ScanToBim.Studio.Ui/src/pages/StudioPages.tsx`
- [ ] T044 [P] [US2] Add review, diagnostics, and confirmation visual states without altering the established web design in `ScanToBim.Studio.Ui/src/styles.css`
- [ ] T045 [US2] Validate the full US2 upload, processing, artifact-order, preview-count, actionable-review, persistence, and confirmation scenarios from `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: A reviewed executable artifact can be prepared entirely through
the embedded UI and current 014 pipeline contracts.

---

## Phase 5: User Story 3 - Draw Through the Safe Revit Boundary (Priority: P1)

**Goal**: Send only a reviewed-plan path to WPF, queue one request, raise
`ExternalEvent`, revalidate mutable state, and execute through the unchanged 014
creation behavior.

**Independent Test**: Click Draw for an eligible reviewed plan and verify
queued/executing/result notifications, native element creation, durable result
publication, stale-plan rejection, document-change rejection, and duplicate
request prevention.

### Tests for User Story 3

- [ ] T046 [P] [US3] Write shared-executor regression tests for identity, preflight, duplicate ledger, rollback, optional deferral, metadata, and result writing in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/RevitActionPlanExecutionServiceTests.cs`
- [ ] T047 [P] [US3] Write single-slot queue tests for enqueue, duplicate rejection, consume, completion, and cancellation in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/DrawActionPlanRequestQueueTests.cs`
- [ ] T048 [P] [US3] Write host-router tests for exact origin, strict schema/type, canonical job-root path, malformed JSON, and unknown messages in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/StudioHostMessageRouterTests.cs`
- [ ] T049 [P] [US3] Write external-event tests for active-document mismatch, changed exact bytes, unresolved approvals, invalid coordinates, and pre-transaction rejection in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/DrawActionPlanExternalEventHandlerTests.cs`
- [ ] T050 [P] [US3] Add browser-bridge tests proving only `draw_action_plan` is posted and host notifications update Draw/result state in `ScanToBim.Studio.Ui/src/bridge/revitHostBridge.test.ts`

### Implementation for User Story 3

- [ ] T051 [US3] Extract existing 014 validation, duplicate confirmation, transaction, rollback, optional subtransactions, metadata, ledger, and result logic into `ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitActionPlanExecutionService.cs`
- [ ] T052 [US3] Reduce the legacy create command to session loading/confirmation plus the shared executor call in `ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs`
- [ ] T053 [P] [US3] Define strict draw request/response envelopes and host notification DTOs in `ScanToBIM-Studio/src/ScanToBIMStudio/Bridge/StudioHostMessages.cs`
- [ ] T054 [P] [US3] Implement the thread-safe capacity-one request lifecycle and exact-byte snapshot in `ScanToBIM-Studio/src/ScanToBIMStudio/Bridge/DrawActionPlanRequestQueue.cs`
- [ ] T055 [US3] Implement origin, schema, message-type, canonical path, jobs-root, and request-state validation without Revit modification in `ScanToBIM-Studio/src/ScanToBIMStudio/Bridge/StudioHostMessageRouter.cs`
- [ ] T056 [US3] Implement active-document and exact-plan revalidation plus shared-executor invocation in `ScanToBIM-Studio/src/ScanToBIMStudio/Bridge/DrawActionPlanExternalEventHandler.cs`
- [ ] T057 [US3] Create and dispose the `ExternalEvent`, connect the router/queue/window manager, and invalidate sessions on document activation/change in `ScanToBIM-Studio/src/ScanToBIMStudio/App.cs`
- [ ] T058 [US3] Connect `WebMessageReceived`, `ExternalEvent.Raise`, and host-to-web notifications while keeping document modification out of WPF callbacks in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml.cs`
- [ ] T059 [P] [US3] Implement WebView2 detection, one `draw_action_plan` sender, and typed host notification listeners in `ScanToBim.Studio.Ui/src/bridge/revitHostBridge.ts`
- [ ] T060 [US3] Gate Draw on reviewed identity/document eligibility and display queued, executing, rejected, succeeded, and failed states in `ScanToBim.Studio.Ui/src/pages/StudioPages.tsx`
- [ ] T061 [US3] Refresh and display created, skipped, deferred, failed, and result-path outcomes after host completion in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`
- [ ] T062 [US3] Validate the full US3 ExternalEvent, stale-byte, active-document-change, double-click, rollback, deferral, and execution-result scenarios from `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: The embedded UI can create Revit elements only through the
controlled native bridge and the shared 014 executor.

---

## Phase 6: User Story 4 - Refine the Plan Through Local AI Chat (Priority: P1)

**Goal**: Send bounded instructions through the API and local Ollama sidecar,
apply only validated patch operations, regenerate reviewed artifacts, and never
trigger native execution from chat.

**Independent Test**: Ask for a supported approval/thickness change and verify a
new reviewed identity and preview; submit unsupported/path/execution requests
and verify rejection; enter "draw it" and verify no native message is sent.

### Tests for User Story 4

- [ ] T063 [P] [US4] Write sidecar schema tests for allowed patches, forbidden paths/code/execution operations, unknown IDs, and "draw it" behavior in `tests/ml/test_ollama_revit_sidecar.py`
- [ ] T064 [P] [US4] Write API chat contract tests for job ownership, stale identity, sidecar failure, deterministic patch rejection, and artifact refresh in `tests/PointCloudPipeline.Tests/Pipeline/RevitChatApiTests.cs`
- [ ] T065 [P] [US4] Add API-client tests for `POST /v1/jobs/{id}/revit-chat` and assistant/reviewed-preview responses in `ScanToBim.Studio.Ui/src/api/pipelineApi.test.ts`
- [ ] T066 [P] [US4] Add React tests proving chat refreshes artifacts and never calls `revitHostBridge.drawActionPlan` in `ScanToBim.Studio.Ui/src/App.test.tsx`

### Implementation for User Story 4

- [ ] T067 [P] [US4] Add schema-bound chat request, explanation, and allowlisted patch operation models in `ml/ollama_revit_sidecar.py`
- [ ] T068 [US4] Implement the bounded plan-refinement endpoint and prompt that cannot emit geometry, paths, code, or execution operations in `ml/ollama_revit_sidecar.py`
- [ ] T069 [P] [US4] Implement sidecar invocation, source-identity checks, deterministic patch application, and reviewed-preview publication in `PointCloudPipeline.Api/RevitReview/RevitChatService.cs`
- [ ] T070 [US4] Add the authenticated job-bound Revit chat route and stable error responses in `PointCloudPipeline.Api/Program.cs`
- [ ] T071 [P] [US4] Add typed chat request/response methods in `ScanToBim.Studio.Ui/src/api/pipelineApi.ts`
- [ ] T072 [US4] Add chat state, serialization, stale-response protection, artifact refresh, and explicit separation from the host bridge in `ScanToBim.Studio.Ui/src/state/StudioState.tsx`
- [ ] T073 [US4] Add the local AI chat panel, assistant explanation, disabled/degraded states, and explicit Draw separation in `ScanToBim.Studio.Ui/src/pages/StudioPages.tsx`
- [ ] T074 [P] [US4] Style chat history, input, validation, and degraded states consistently in `ScanToBim.Studio.Ui/src/styles.css`
- [ ] T075 [US4] Validate the supported patch, invalid operation/ID/path, unavailable AI, artifact refresh, and "draw it does not execute" scenarios from `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: Chat can refine the durable reviewed plan but has no native
Revit execution authority.

---

## Phase 7: User Story 5 - Recover From Local Service and Execution Failures (Priority: P2)

**Goal**: Make failures visible, bounded, and recoverable without unauthorized
or partially committed required model changes.

**Independent Test**: Simulate service, navigation, message, artifact, document,
and transaction failures and verify stable UI errors, disabled Draw, no
unauthorized callback, required rollback, and allowed optional deferral.

### Tests for User Story 5

- [ ] T076 [P] [US5] Extend supervisor tests for incompatible health, occupied ports, process exit, bounded logs, restart, and shutdown races in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/LocalServiceSupervisorTests.cs`
- [ ] T077 [P] [US5] Extend host-router tests for external navigation, unexpected properties, path escape, missing files, close-time messages, and queue races in `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/StudioHostMessageRouterTests.cs`
- [ ] T078 [P] [US5] Add UI recovery tests for API offline, AI degraded, missing artifacts, rejected Draw, execution failure, and retry in `ScanToBim.Studio.Ui/src/App.test.tsx`
- [ ] T079 [P] [US5] Add API failure tests for subprocess timeout, absent required artifact, non-zero tool exit, and preserved prior reviewed output in `tests/PointCloudPipeline.Tests/Pipeline/RevitArtifactPreparationServiceTests.cs`

### Implementation for User Story 5

- [ ] T080 [P] [US5] Add bounded native diagnostics, process-exit recovery, restart policy, and safe owned-process cleanup in `ScanToBIM-Studio/src/ScanToBIMStudio/Services/LocalServiceSupervisor.cs`
- [ ] T081 [US5] Add close-time cancellation, WebView process-failure recovery, blocked navigation handling, and non-blocking recovery messages in `ScanToBIM-Studio/src/ScanToBIMStudio/Views/ScanToBimStudioWindow.xaml.cs`
- [ ] T082 [US5] Emit stable preparation/review/chat failure codes while preserving prior valid artifacts in `PointCloudPipeline.Api/Program.cs`
- [ ] T083 [US5] Surface service, pipeline, review, chat, document, and execution recovery actions without warning dumps in `ScanToBim.Studio.Ui/src/components/StudioShell.tsx`
- [ ] T084 [US5] Validate the complete US5 failure matrix and capture outcomes in `specs/015-revit-webview2-bridge/quickstart.md`

**Checkpoint**: All specified failure modes stop safely and provide an actionable
local recovery path.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Complete regression, packaging, architecture documentation, and
branch-safety checks across all stories.

- [ ] T085 [P] Add final host-message, review API, chat API, service-state, and artifact examples to `specs/015-revit-webview2-bridge/contracts/`
- [ ] T086 Update `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md` with packaged WebView2 hosting, service ownership, API artifact orchestration, reviewed-plan/chat boundaries, document binding, and ExternalEvent execution
- [ ] T087 Reconcile host/API/sidecar defaults and precedence across `ScanToBIM-Studio/src/ScanToBIMStudio/StudioHostSettings.json`, `PointCloudPipeline.Api/appsettings.json`, `ml/ollama_revit_sidecar.py`, and `specs/015-revit-webview2-bridge/contracts/local-service-supervision-contract.md`
- [ ] T088 Run React lint/tests/build from `ScanToBim.Studio.Ui/package.json` and record final results in `specs/015-revit-webview2-bridge/quickstart.md`
- [ ] T089 Run the complete Python contract/regression suite under `tests/ml/` and record final results in `specs/015-revit-webview2-bridge/quickstart.md`
- [ ] T090 Run the complete .NET pipeline/API suite in `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj` and record final results in `specs/015-revit-webview2-bridge/quickstart.md`
- [ ] T091 Run the net48 add-in tests and Revit 2024 Release build using `ScanToBIM-Studio/src/ScanToBIMStudio.Tests/ScanToBIMStudio.Tests.csproj` and `ScanToBIM-Studio/ScanToBIM-Studio.sln`
- [ ] T092 Deploy with `ScanToBIM-Studio/deploy-revit-2024.ps1` and complete the modeless host, review, chat, ExternalEvent, document-change, duplicate, rollback, and deferral smoke matrix in `specs/015-revit-webview2-bridge/quickstart.md`
- [ ] T093 Audit `git diff 014-room-shell-topology...HEAD` and document imported UI/adapters versus intentionally absent 010 pipeline logic in `specs/015-revit-webview2-bridge/quickstart.md`
- [ ] T094 Verify `.tmp/`, generated Studio assets, Revit binaries, logs, credentials, and `tmp/randla_official_reference/RandLA-Net` are not staged using repository `.gitignore` and `git status --short`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 Setup**: Starts immediately.
- **Phase 2 Foundational**: Depends on Setup and blocks all user stories.
- **US1**: Starts after Foundational and delivers the embedded host MVP.
- **US2**: Starts after Foundational; can proceed in parallel with most US1
  implementation, but embedded smoke validation uses the US1 host.
- **US3**: Depends on the US1 host and US2 reviewed-plan output.
- **US4**: Depends on the Foundational deterministic editor and US2 review
  service; it can proceed in parallel with US3.
- **US5**: Depends on the implemented paths from US1-US4 so their failures can
  be exercised.
- **Polish**: Depends on all stories selected for delivery.

### User Story Dependencies

```text
Setup -> Foundational -> US1
                    \-> US2 -> US3
                           \-> US4
US1 + US2 + US3 + US4 -> US5 -> Polish
```

### Within Each User Story

- Write boundary tests first and confirm they fail for the intended reason.
- Implement models before services, services before endpoints, and endpoints
  before React integration.
- Do not mark a story complete until its independent test passes.
- Preserve the existing 014 executor and artifact contracts throughout.

### Parallel Opportunities

- T002 and T003 can proceed in parallel.
- T006-T012 and T014 can proceed in parallel before T013/T015.
- US1 tests T017-T020 can proceed together; T021, T022, and T024 can proceed
  together.
- US2 tests T030-T034 can proceed together; T035, T038, T040, T041, and T044
  operate in separate files.
- US3 tests T046-T050 can proceed together; T053, T054, and T059 can proceed
  together after contracts are stable.
- US4 tests T063-T066 can proceed together; T067, T069, T071, and T072 operate
  in separate runtime layers.
- US5 tests T076-T079 can proceed together.
- Final automated suites T088-T091 can run in parallel when machine resources
  permit; Revit deployment/smoke T092 remains sequential.

---

## Parallel Example: User Story 2

```text
Task T030: API artifact preparation tests
Task T031: API review endpoint tests
Task T032: React API client tests
Task T033: React parser/view-model tests
Task T034: React review interaction tests
```

After those tests establish the contracts:

```text
Task T035: API artifact orchestration service
Task T038: API reviewed-plan persistence service
Task T040: React API methods
Task T041: React plan/preview parsers
Task T044: Review and confirmation styles
```

## Parallel Example: User Story 3

```text
Task T046: Shared executor regression tests
Task T047: Draw queue tests
Task T048: Host message router tests
Task T049: ExternalEvent handler tests
Task T050: Browser bridge tests
```

## Parallel Example: User Story 4

```text
Task T063: Sidecar bounded-patch tests
Task T064: API chat contract tests
Task T065: React API chat tests
Task T066: React execution-separation tests
```

---

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational.
2. Complete US1 to deliver the packaged modeless Studio host.
3. Validate one reusable window, restricted origin, and service readiness.
4. Continue with US2 before enabling any Draw behavior.

### Safe Execution Increment

1. Complete US2 so approvals exist as durable reviewed artifacts.
2. Extract and regression-test the shared 014 executor.
3. Complete US3 host bridge and ExternalEvent callback.
4. Validate stale-plan and active-document rejection before broader rollout.

### Full Product Increment

1. Add US4 local AI refinement through the API only.
2. Complete US5 recovery and failure-path coverage.
3. Run all Polish gates, Revit smoke tests, prohibited-code audit, and
   canonical documentation updates.

## Notes

- `[P]` means different files and no dependency on another incomplete task in
  the same phase.
- Compatibility ribbon commands remain until integrated smoke validation is
  complete, but they must use the same shared executor.
- No task may import 010 segmentation, detection, classification, handoff,
  runtime, or Revit execution behavior.
- Chat, browser callbacks, HTTP callbacks, and file pickers never receive Revit
  document-modification authority.
- Generated artifacts and smoke evidence remain local and untracked.
