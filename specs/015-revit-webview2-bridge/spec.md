# Feature Specification: Revit WebView2 Execution Bridge

**Feature Branch**: `015-revit-webview2-bridge`  
**Created**: 2026-06-08  
**Status**: Draft  
**Input**: User description: "Build the Revit UI as a WPF modeless window hosting a local WebView2 web UI. The web UI handles drag/drop, progress, preview, review, and confirmation. It must not call the Revit API directly; when the user clicks Draw, it sends a controlled message to WPF, WPF raises an ExternalEvent, and the ExternalEvent handler executes the current validated 014 Revit action plan."

## Clarifications

### Session 2026-06-08

- Q: How are reviewed approval decisions transferred to Draw execution? → A: The web UI/API persists approvals into a reviewed action-plan artifact before Draw; the Draw message sends only that action-plan path to WPF.
- Q: Who starts and supervises the local pipeline API and required sidecars? → A: The native WPF host starts, health-checks, and reports the required local services automatically.
- Q: How should the embedded UI load in production versus development? → A: Production loads packaged local UI by default; localhost is allowed only through explicit developer configuration.
- Q: Which web-to-WPF host messages are supported in v1? → A: Only `draw_action_plan` crosses from WebView2 to WPF; chat and all non-Revit operations use the local API.
- Q: What happens when the active Revit document changes after preview or review? → A: The document change invalidates Draw; the reviewed plan must be reloaded and revalidated for the newly active document.

- Q: What should happen when the local AI/Ollama planner is unavailable during processing? â†’ A: The API must still allow fallback processing by generating a deterministic review-only action plan from the current review handoff; the UI must replace chat input with an AI-unavailable warning before processing starts.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Open the Integrated Studio in Revit (Priority: P1)

As a Revit user, I want one ribbon command to open a modeless Scan-to-BIM Studio window containing the modern local web interface, so I can keep working in Revit while managing a scan-to-BIM job.

**Why this priority**: This establishes the native Revit container and the embedded user experience required by every later workflow.

**Independent Test**: Open a Revit document, invoke the Studio ribbon command, and verify that one reusable modeless window displays the local Studio interface without blocking the Revit application.

**Acceptance Scenarios**:

1. **Given** an open Revit document, **When** the user invokes Scan-to-BIM Studio, **Then** a modeless Studio window opens and displays the local web interface.
2. **Given** the Studio window is already open, **When** the user invokes the ribbon command again, **Then** the existing window is focused instead of creating conflicting execution hosts.
3. **Given** the packaged local web interface cannot be loaded, **When** the Studio opens, **Then** the user sees a clear local recovery message and no Revit action is attempted.
4. **Given** required local services are stopped, **When** the Studio opens, **Then** the native host starts them, waits for readiness, and reports startup progress or failure in the Studio.

---

### User Story 2 - Process and Review a Point Cloud (Priority: P1)

As a Revit user, I want to select or drop a point cloud, start the current pipeline, monitor progress, and review the resulting execution preview in the embedded Studio, so I can prepare a trustworthy Revit action plan without leaving Revit.

**Why this priority**: The Studio is useful only when it exposes the current pipeline and its review artifacts rather than a disconnected visual mock.

**Independent Test**: Select a supported point-cloud file, start processing, and verify that the Studio displays job state, current preview counts, actionable review items, and coordinate status from the current artifact chain.

**Acceptance Scenarios**:

1. **Given** a supported point-cloud file, **When** the user starts processing, **Then** the Studio submits it to the current local pipeline and shows the job state until completion or failure.
2. **Given** a completed execution preview, **When** the preview screen opens, **Then** it shows walls, floors, ceilings, doors, windows, columns, beams, family-type duplication, fallback openings, pending approvals, review-only count, and coordinate status.
3. **Given** actionable and diagnostic review data, **When** the review screen opens, **Then** only actionable items appear as review rows and diagnostics remain hidden or separately expandable.
4. **Given** integrated classification data, **When** the review screen builds its candidate list, **Then** it shows only literal `ReviewRequired` classifications and non-`Clutter` classifications below the 85% confidence threshold.
5. **Given** a non-`ReviewRequired` low-confidence row, **When** it is displayed, **Then** it shows a checkbox allowing the user to accept the current classification without relabeling it.
6. **Given** a literal `ReviewRequired` row, **When** it is displayed, **Then** it does not show the acceptance checkbox and requires explicit manual classification.
7. **Given** an actionable review item, **When** it is displayed, **Then** it has a working decision control and its decision is reflected in the validated plan used for confirmation.
8. **Given** the classification dropdown is visible, **When** the user opens it, **Then** it offers concrete target labels such as Wall, Floor, Ceiling, Column, Door, Window, HvacCandidate, and Clutter, but not `ReviewRequired`.
9. **Given** the Studio is resized, **When** the review or classified viewer is visible, **Then** the point-cloud viewport fills the available panel width and does not impose a fixed maximum width cap.
10. **Given** all required review decisions are complete, **When** the user proceeds to confirmation, **Then** those decisions are persisted into the reviewed action-plan artifact before Draw becomes available.

---

### User Story 3 - Draw Through the Safe Revit Boundary (Priority: P1)

As a Revit user, I want the Draw command to create approved native elements safely in the active document, so the modern web interface never modifies Revit outside a valid Revit execution context.

**Why this priority**: This is the essential safety and architecture boundary. Without it, a modeless web-hosted interface cannot safely invoke Revit document modifications.

**Independent Test**: Load a validated action plan, click Draw in the embedded interface, and verify that the request crosses the controlled host bridge, is executed in the valid Revit callback context, and produces native elements plus an execution result.

**Acceptance Scenarios**:

1. **Given** a validated action plan and completed approvals, **When** the user clicks Draw, **Then** the web interface sends a controlled draw request to the native host.
2. **Given** a valid controlled draw request, **When** the native host receives it, **Then** it queues the request and raises the approved Revit execution callback without modifying the document in the web-message handler.
3. **Given** the Revit execution callback is invoked, **When** it validates the pending request, **Then** it executes only the current validated 014 action plan through the existing Revit executor.
4. **Given** successful execution, **When** the transaction completes, **Then** the Studio shows created, skipped, deferred, and failed outcomes from the execution-result artifact.
5. **Given** invalid, changed, unapproved, or out-of-scope plan data, **When** Draw is requested, **Then** execution is rejected before document modification and the user receives an actionable error.
6. **Given** the active Revit document differs from the document used for preview or review, **When** the user returns to the Studio, **Then** Draw is disabled until the reviewed plan is reloaded and revalidated for the active document.

---

### User Story 4 - Refine the Plan Through Local AI Chat (Priority: P1)

As a Revit user, I want to give high-level instructions to the local AI and see a refreshed reviewed plan and preview, so I can refine what will be created without granting the AI or chat interface direct Revit execution authority.

**Why this priority**: Chat is part of the intended review workflow, but it must remain inside the validated artifact pipeline and separate from native Revit execution.

**Independent Test**: Submit a bounded instruction such as changing wall thickness or approving openings, and verify that the local backend returns an explanatory response, persists a reviewed action plan, regenerates the preview, and does not send a native host message.

**Acceptance Scenarios**:

1. **Given** a current job and action plan, **When** the user sends a chat instruction, **Then** the web UI sends the instruction and current plan context to the local API.
2. **Given** a supported instruction, **When** the local AI proposes a bounded plan patch, **Then** deterministic validation checks allowed operations, source IDs, affected action IDs, and policy constraints before saving a reviewed plan.
3. **Given** a validated chat update, **When** the reviewed plan and preview are regenerated, **Then** the web UI refreshes review and preview data and shows the assistant explanation.
4. **Given** the user says "draw it" in chat, **When** the instruction is processed, **Then** the system may prepare or summarize the reviewed plan but MUST still require the user to click Draw.
5. **Given** a chat request, **When** it is processed, **Then** no message is sent to WPF and no Revit execution callback is raised.

---

### User Story 5 - Recover From Local Service and Execution Failures (Priority: P2)

As a Revit user, I want clear recovery behavior when the local interface, pipeline, AI sidecar, action plan, or Revit execution fails, so I can diagnose the problem without risking partial or misleading model changes.

**Why this priority**: The workflow spans multiple local processes and must fail visibly and safely.

**Independent Test**: Simulate unavailable services, malformed messages, missing plans, changed plans, and transaction failures; verify that each failure is reported and no unauthorized or partial required execution occurs.

**Acceptance Scenarios**:

1. **Given** the pipeline service is unavailable, **When** processing is requested, **Then** the Studio reports the local service failure and keeps Draw unavailable.
2. **Given** an unknown host message type, **When** the native host receives it, **Then** the message is rejected and no Revit callback is raised.
3. **Given** a transaction failure during required element creation, **When** execution stops, **Then** required work is rolled back and the execution result records the failure.
4. **Given** optional element creation fails, **When** the current executor allows deferral, **Then** valid required work may complete and the optional item is reported as deferred.

### Edge Cases

- Revit has no active document when the Studio opens or Draw is requested.
- The Studio window is reopened after the active Revit document changes.
- The active document changes while a Draw request is queued but before the external execution callback runs.
- The selected point-cloud path contains spaces or non-ASCII characters.
- The pipeline completes but one or more required artifacts are absent.
- The action-plan file changes after preview, review, or confirmation.
- Multiple Draw requests arrive while one request is queued or executing.
- A chat request arrives before an action plan exists or while another plan update is being saved.
- The AI proposes an unsupported patch operation, unknown source ID, unknown action ID, arbitrary path, shell command, or direct execution request.
- The embedded interface sends malformed JSON, an unknown message type, or an unexpected property.
- The requested action-plan path is outside approved job and artifact directories.
- The coordinate transform is missing or invalid for non-demo execution.
- Revit is closing while the Studio window or a pending request still exists.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST provide a Revit ribbon command that opens the integrated Scan-to-BIM Studio.
- **FR-002**: The Studio MUST run in a modeless native Revit-owned window.
- **FR-003**: The native Studio window MUST host the local modern web interface.
- **FR-004**: The native host MUST load packaged local UI by default and MAY load a localhost development interface only when explicit developer configuration enables it.
- **FR-004A**: The native WPF host MUST own startup and health supervision for PointCloudPipeline.Api and required local sidecars.
- **FR-004B**: The embedded web interface MUST NOT launch local processes directly.
- **FR-004C**: The Studio MUST report service states including starting, ready, degraded, failed, and stopped.
- **FR-004D**: The native host MUST reuse compatible healthy local service instances and MUST prevent duplicate service launches for the same configured endpoint.
- **FR-004E**: Before processing starts, if the local AI planner is unavailable, the Studio MUST show an AI-unavailable warning in place of the chat input while still allowing fallback processing.
- **FR-005**: The Studio MUST allow the user to select or drag and drop a supported point-cloud file.
- **FR-006**: The Studio MUST submit processing work to the current local PointCloudPipeline.Api rather than reimplementing pipeline behavior.
- **FR-007**: The Studio MUST display job progress, current stage, completion, and failure state.
- **FR-008**: The Studio MUST consume the current `*_ai_revit_review.json`, `*_ai_revit_action_plan.json`, `*_revit_execution_preview.json`, and `*_revit_execution_result.json` artifact chain.
- **FR-008A**: If the AI planner is unavailable or returns an invalid plan, the API MUST generate a deterministic fallback `*_ai_revit_action_plan.json` from the current `*_ai_revit_review.json` instead of blocking processing.
- **FR-008B**: The fallback action plan MUST preserve strong deterministic create candidates, downgrade ambiguous model-only decisions to `review`, preserve source IDs and coordinate status, require user confirmation, and carry metadata identifying the fallback reason.
- **FR-009**: The preview MUST show user-facing counts for walls, floors, ceilings, doors, windows, columns, beams, duplicated or generated family types, fallback openings, pending approvals, review-only items, and coordinate status.
- **FR-010**: The main review screen MUST show only actionable review items: literal `ReviewRequired` classifications and non-`Clutter` classifications with confidence below 85%.
- **FR-010A**: The main review screen MUST NOT show high-confidence non-`ReviewRequired` classifications, including rows carrying legacy `review_only` promotion or fusion metadata.
- **FR-010B**: The point-cloud viewport MUST fill the available Studio panel width and MUST NOT impose a fixed maximum width cap.
- **FR-011**: Every visible non-`ReviewRequired` low-confidence row MUST provide a working checkbox to accept the current classification and a concrete relabel dropdown.
- **FR-011A**: Literal `ReviewRequired` rows MUST require manual classification and MUST NOT show the accept-current-label checkbox.
- **FR-011B**: The review classification dropdown MUST NOT include `ReviewRequired` as a target label.
- **FR-012**: Non-actionable diagnostics MUST be hidden by default or displayed in a separate optional diagnostics section.
- **FR-013**: The confirmation screen MUST show concise user-facing counts and MUST NOT dump long warning collections into the primary confirmation view.
- **FR-014**: The embedded web interface MUST NOT call Revit document-modification logic directly.
- **FR-015**: Revit-only actions from the embedded interface MUST use a controlled, versioned host-message contract.
- **FR-015A**: The v1 web-to-WPF request contract MUST support only `draw_action_plan`.
- **FR-015B**: Native status, validation errors, execution state, and execution-result information MAY be sent from WPF to the web UI as host responses or notifications.
- **FR-016**: The native host MUST accept only known message types and MUST reject malformed or unknown requests.
- **FR-017**: A Draw request MUST identify the validated action plan and sufficient job context to verify its provenance.
- **FR-017A**: Review decisions MUST be persisted into a reviewed action-plan artifact before Draw is enabled.
- **FR-017B**: The Draw host message MUST reference the reviewed action-plan path and MUST NOT carry transient approval decisions as executable authority.
- **FR-018**: The native host MUST validate that the requested plan is inside an approved local job or artifact directory.
- **FR-019**: The native host MUST queue validated Draw request data separately from the web-message callback.
- **FR-020**: The native host MUST raise the approved Revit external execution callback for every document-modifying request.
- **FR-021**: The web-message handler, file-picker callback, HTTP callback, and other modeless UI callbacks MUST NOT modify the Revit document.
- **FR-022**: The external execution callback MUST revalidate the active document, plan identity, plan schema, approval state, coordinate status, and execution eligibility before modification.
- **FR-022A**: The Studio session MUST bind preview, review, confirmation, and Draw eligibility to the Revit document active when validation completed.
- **FR-022B**: An active-document change MUST invalidate Draw and require the reviewed plan to be reloaded and revalidated for the newly active document.
- **FR-022C**: If the active document changes after a Draw request is queued, the external execution callback MUST reject the request before opening a transaction.
- **FR-023**: Revit execution MUST consume only the current validated 014 action plan and MUST use the existing 014 Revit executor.
- **FR-024**: Revit execution MUST preserve the current transaction, rollback, duplicate-execution, family realization, opening fallback, coordinate transformation, and result-writing behavior.
- **FR-025**: The system MUST prevent concurrent or duplicate pending Draw requests from bypassing execution checks.
- **FR-026**: The Studio MUST disable or reject Draw until a validated executable plan exists and all required approvals are resolved.
- **FR-027**: After execution, the Studio MUST display created, skipped, deferred, and failed outcomes and the execution-result location.
- **FR-028**: The feature MUST NOT restore or depend on obsolete 010 segmentation, detection, classification, handoff, schema, runtime, or Revit execution logic.
- **FR-029**: The system MUST remain local-first and MUST load only approved localhost or packaged local interface content.
- **FR-029A**: The native host MUST reject navigation and host-message exchange from unapproved origins.
- **FR-030**: The system MUST NOT expose arbitrary command execution, arbitrary file execution, or unvalidated AI output through the host-message bridge.
- **FR-031**: The web UI MUST provide a chat interface for high-level user instructions about the current action plan.
- **FR-032**: Chat messages MUST be sent to the local API with current job and action-plan context and MUST NOT be sent to WPF.
- **FR-033**: The local API MUST route chat requests to the current local AI sidecar and retain ownership of job context and updated artifact paths.
- **FR-033A**: When the AI sidecar is unavailable, the web UI MUST disable chat input and show the fallback-processing warning; it MUST NOT route chat requests to WPF.
- **FR-034**: The AI sidecar MUST return bounded action-plan decisions or patches rather than arbitrary code, geometry execution, or Revit commands.
- **FR-035**: Chat patch validation MUST reject unsupported operations, unknown source IDs, unknown action IDs, arbitrary file paths, shell commands, and direct Revit execution requests.
- **FR-036**: Allowed chat patches MAY approve or reject actions, adjust supported wall thickness, allow supported fallback openings, force review, ignore actions, choose supported family matching policy, request supported type duplication/resizing, or persist current approvals into a reviewed plan.
- **FR-037**: Every accepted chat patch MUST produce a new validated reviewed action-plan artifact and a regenerated execution preview.
- **FR-038**: The web UI MUST refresh its preview and review state from the updated artifacts and show the assistant response.
- **FR-039**: Chat instructions, including instructions phrased as "draw" or "create," MUST NOT raise the Revit external execution callback or bypass the explicit Draw confirmation.

### Key Entities

- **Studio Session**: The modeless UI session associated with a Revit application and validated active-document identity, including window lifecycle, current job state, and Draw eligibility.
- **Pipeline Job**: A local processing request with input file, job identifier, status, progress, artifact paths, and failure information.
- **Host Message**: A controlled request from the embedded interface to the native host, identified by a known message type and validated payload.
- **Chat Request**: A user instruction plus current job and plan context sent from the web UI to the local API for bounded plan interpretation.
- **Validated Plan Patch**: A constrained set of allowed changes proposed by the local AI and accepted only after deterministic validation.
- **Draw Request**: A queued Revit-only request containing the persisted reviewed action-plan location, job context, request status, and execution identity; transient web-state approvals are not execution authority.
- **Action Plan**: The current validated 014 plan containing bounded actions, approvals, coordinates, and execution metadata.
- **Execution Preview**: The read-only summary of elements that would be created, reviewed, rejected, or deferred.
- **Execution Result**: The durable record of transaction status, created elements, deferred items, failures, warnings, and source-plan identity.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A user can open the integrated Studio from the Revit ribbon and see the packaged local interface within 5 seconds under normal workstation conditions.
- **SC-001A**: When required services are initially stopped, the Studio either reaches a ready state or presents a specific startup failure within 30 seconds under normal workstation conditions.
- **SC-001B**: When the AI planner is unavailable but the pipeline API is ready, processing can still reach a deterministic fallback preview and the chat input is replaced by a clear warning before the user starts processing.
- **SC-002**: A user can select a supported point cloud, start processing, and reach either a completed preview or a clear failure state without leaving the Studio.
- **SC-003**: 100% of visible main-review rows are actionable and provide a working decision control.
- **SC-004**: 100% of Revit document modifications initiated from the Studio pass through the approved native execution callback; no modeless UI callback modifies the document directly.
- **SC-005**: 100% of Draw requests with unknown message types, invalid paths, invalid schemas, unresolved required approvals, changed identities, or missing coordinate authorization are rejected before document modification.
- **SC-005A**: 100% of Draw requests targeting a document other than the currently validated active document are rejected before a transaction starts.
- **SC-006**: The confirmation view presents all required category and approval counts without displaying long diagnostic warning collections.
- **SC-007**: Successful executions produce an execution-result artifact and display its created, skipped, deferred, and failed outcomes in the Studio.
- **SC-008**: Required transaction failures leave no partially committed required Scan-to-BIM element set.
- **SC-009**: A repository audit finds no imported obsolete 010 geometry, segmentation, detection, handoff, or Revit execution behavior.
- **SC-010**: A developer can continue UI work using the documented host-message and artifact boundaries without changing the 014 pipeline or Revit executor contracts.
- **SC-011**: 100% of chat requests use the local API path and send no web-to-WPF execution message.
- **SC-012**: 100% of accepted chat changes are persisted in a validated reviewed action plan and reflected in a regenerated execution preview.
- **SC-013**: Chat instructions cannot directly trigger Revit execution; every execution still requires an explicit Draw click and the native external execution callback.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: PointCloudPipeline.Api and the current 014 pipeline own processing and artifact production. The current 014 Revit executor, invoked only from the valid Revit external execution callback, owns document modification.
- **Handoff contracts**: The feature consumes the current review, action-plan, execution-preview, and execution-result artifacts. It adds a bounded local host-message contract but does not redefine pipeline geometry or action-plan semantics.
- **Fail-fast gates**: Unknown messages, invalid paths, invalid or changed plan identities, failed schema validation, unresolved required approvals, missing coordinate authorization, inactive documents, and duplicate pending execution requests stop execution before document modification.
- **Canonical docs impact**: The canonical master architecture must describe the modeless native host, embedded local interface, controlled message bridge, external execution callback, and ownership boundaries.
- **Local/offline behavior**: The interface and processing remain local-first. Packaged local assets are the production default; localhost is a developer-mode override only, and cloud hosting is not required.
- **Runtime defaults/source of truth**: Current 014 configuration, artifact schemas, action-plan validation, coordinate policy, family policy, execution preview, Revit executor, and execution-result writer remain authoritative.

## Assumptions

- Autodesk Revit 2024 is the primary supported host for this feature.
- The existing current 014 pipeline, local API, AI sidecar, action-plan validator, preview generator, and Revit executor remain available and authoritative.
- The embedded interface may call the local pipeline API directly for non-Revit processing operations.
- The chat interface is a client of the local API and AI sidecar; it is not part of the native WPF/Revit bridge.
- The native WPF host owns local service process startup and readiness supervision; the embedded interface consumes the resulting service status.
- Only Revit-specific actions cross the native host-message bridge.
- The first release supports one active Studio window and one queued or executing Draw request per Revit application session.
- Supported point-cloud formats and processing options remain defined by the current pipeline and API.
- Cloud deployment and remote web content are out of scope.
- Production runtime uses packaged local UI assets unless a developer explicitly enables localhost.
- Arbitrary geometry editing in the embedded interface is out of scope.
