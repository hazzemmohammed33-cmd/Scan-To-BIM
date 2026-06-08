# Implementation Plan: Revit WebView2 Execution Bridge

**Branch**: `015-revit-webview2-bridge` | **Date**: 2026-06-08 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/015-revit-webview2-bridge/spec.md`

## Summary

Embed the existing React Studio in one reusable modeless WPF window inside the
Revit 2024 add-in. The native host loads packaged UI assets in production,
supervises the local API and Ollama planning sidecar, and accepts only a
versioned `draw_action_plan` web message. That request is queued and raised
through Revit `ExternalEvent`; its handler revalidates the active document and
exact reviewed-plan bytes before calling a shared service extracted from the
current 014 creation command. Review decisions and chat changes remain on the
web-to-API path and produce validated reviewed-plan and preview artifacts before
Draw is enabled. If AI planning is unavailable, the API writes a deterministic
fallback action plan from the current review handoff and continues topology and
preview generation without reintroducing old 010 pipeline logic.

## Technical Context

**Language/Version**: C# with latest compiler on .NET Framework 4.8 for the Revit add-in; C#/.NET 10 for `PointCloudPipeline.Api`; TypeScript 6/React 19/Vite 8; Python 3.11 for deterministic artifact tools and the FastAPI Ollama sidecar
**Primary Dependencies**: Autodesk Revit 2024 API, WPF, `Microsoft.Web.WebView2` pinned to the repository-tested package, ASP.NET Core minimal API, React, FastAPI, Ollama, existing 014 plan validator/executor/preview scripts
**Storage**: Local versioned JSON artifacts under the configured jobs root, in-memory API job records, and existing Revit Extensible Storage execution ledger
**Testing**: xUnit for the net48 add-in and API, Vitest/Testing Library for React, pytest for Python contracts, Revit 2024 build/deploy and interactive smoke validation
**Target Platform**: Windows 11 workstation with Autodesk Revit 2024, WebView2 Runtime, local .NET/Python/Ollama processes
**Project Type**: Mixed Revit desktop add-in, embedded web application, local API, and deterministic local sidecars
**Performance Goals**: Packaged Studio visible within 5 seconds when services are ready; startup reaches ready or a specific failure within 30 seconds; host-message validation remains sub-second; one Draw request at a time
**Constraints**: Local/offline first; no Revit API calls from web, HTTP, file-picker, or WPF callbacks; production navigation restricted to packaged content; no obsolete 010 pipeline code; exact plan identity and active-document binding must be revalidated inside `ExternalEvent.Execute`
**Scale/Scope**: One Revit application session, one Studio window, one active job/room context, and one queued or executing Draw request; existing room-scale 014 actions for walls, floors, ceilings, doors, windows, columns, and beams

## Constitution Check

*GATE: Passed before research and re-checked after design.*

- **Deterministic execution boundaries**: `PointCloudPipeline.Api` continues to
  own jobs and orchestrates the current AI/fallback plan, topology-normalization,
  and preview tools after pipeline output; existing pipeline stages produce
  source artifacts; `execution/revit_action_plan_review.py` applies bounded
  approvals/patches; `execution/revit_action_plan_fallback.py` writes degraded
  action plans when AI planning is unavailable; `execution/revit_execution_preview.py`
  regenerates previews; the existing 014 Revit creation code is extracted into a
  shared executor called only by an external command or
  `IExternalEventHandler.Execute`.
- **Versioned handoff contracts**: Existing review, action-plan, normalized
  room-shell, preview, and result schemas remain authoritative. New versioned
  contracts cover reviewed-plan persistence, chat patches, service supervision,
  and the single web-to-host message. A reviewed plan preserves the source
  `artifact_type` and schema; it is an immutable approved copy, not a new
  geometry contract.
- **Fail-fast quality gates**: Reject unapproved origins, malformed messages,
  paths outside the configured jobs root, stale source identities, unresolved
  required approvals, invalid coordinates, missing active documents, document
  changes, duplicate pending requests, and executor preflight failures before a
  transaction opens. AI planner failures degrade only through the documented
  deterministic fallback action-plan path.
- **Canonical documentation**: Implementation must update
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with the modeless host,
  packaged UI, process ownership, API review/chat route, fallback action-plan
  generation, host bridge, document binding, and `ExternalEvent` execution
  boundary.
- **Local/offline-safe operation**: All UI assets and services are local.
  Missing AI disables chat/AI refinement and triggers a deterministic
  review-only fallback action plan generated from the current review handoff.
  The API remains responsible for its existing RandLA worker lifecycle; WPF
  supervises only the API and Ollama planning sidecar. Generated artifacts
  remain in configured job folders or `.tmp/`.
- **Runtime source-of-truth defaults**: Reuse current API URL, jobs root,
  sidecar URL/model, Revit 2024 path, action schemas, coordinate rules, and
  executor policies. New host settings have explicit precedence
  `environment/developer override > deployed host settings > built-in local
  defaults`, and effective endpoints/mode are shown in diagnostics.
- **Dependency gate**: Add WebView2 to the net48 Revit project only after a
  net48 build verifies the pinned package and native runtime assets. No new
  geometry, segmentation, or cloud dependency is introduced.
- **Analysis gate**: No unresolved HIGH or CRITICAL design finding remains.
  The API key currently embedded in the web client is not expanded into native
  authority; the host bridge independently validates origin, path, bytes,
  document, and plan eligibility.

## Project Structure

### Documentation

```text
specs/015-revit-webview2-bridge/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- artifact-review-api-contract.md
|   |-- chat-plan-patch-contract.md
|   |-- local-service-supervision-contract.md
|   `-- webview-host-message-contract.md
`-- tasks.md

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

### Source Code

```text
ScanToBIM-Studio/src/ScanToBIMStudio/
|-- App.cs
|-- Commands/
|   |-- OpenScanToBimStudioCommand.cs
|   |-- LoadAiPlanCommand.cs
|   `-- CreateFromAiPlanCommand.cs
|-- Bridge/
|   |-- DrawActionPlanExternalEventHandler.cs
|   |-- DrawActionPlanRequestQueue.cs
|   |-- StudioHostMessageRouter.cs
|   `-- StudioHostMessages.cs
|-- Services/
|   |-- LocalServiceSupervisor.cs
|   |-- StudioHostSettings.cs
|   |-- StudioUiLocator.cs
|   `-- StudioWindowManager.cs
|-- Views/
|   |-- ScanToBimStudioWindow.xaml
|   `-- ScanToBimStudioWindow.xaml.cs
`-- ScanToBim/
    `-- RevitActionPlanExecutionService.cs

ScanToBIM-Studio/src/ScanToBIMStudio.Tests/
|-- Bridge/
|-- Services/
`-- ScanToBim/

ScanToBim.Studio.Ui/src/
|-- api/
|-- bridge/
|-- components/
|-- pages/
|-- state/
`-- viewModels/

PointCloudPipeline.Api/
|-- Program.cs
|-- Jobs/
|   `-- RevitArtifactPreparationService.cs
`-- RevitReview/

execution/
|-- revit_action_plan_fallback.py
|-- revit_action_plan_review.py
|-- room_shell_topology.py
`-- revit_execution_preview.py

ml/
`-- ollama_revit_sidecar.py

tests/
|-- ml/
`-- PointCloudPipeline.Tests/
```

**Structure Decision**: Put the WPF/WebView2 host directly in the net48 Revit
add-in because the existing standalone net10 shell cannot be referenced by
Revit. Reuse its visual assets and UI build/copy pattern, but not its runtime
assembly. Keep review/chat persistence behind the API and deterministic Python
tools. Extract the existing command body into one shared Revit executor so the
legacy command and new external-event path cannot diverge.

## Design And Delivery

### Phase 0: Research

1. Confirm WebView2 net48/WPF support, packaged-content mapping, restricted
   navigation, origin validation, and production settings.
2. Confirm Autodesk's modeless `ExternalEvent` and transaction requirements.
3. Identify the exact 014 validation/execution logic that must be shared rather
   than copied.
4. Define process ownership and readiness behavior for API, Ollama sidecar, and
   API-owned RandLA startup.
5. Define reviewed-plan and bounded chat-patch artifact ownership without
   changing 014 geometry contracts.
6. Define deterministic fallback action-plan behavior when the AI/Ollama planner
   is unavailable or returns invalid output.

Output: [research.md](./research.md)

### Phase 1: Contracts And Models

1. Define Studio session, document binding, service state, draw queue, reviewed
   artifact, fallback action-plan metadata, chat request, validated patch, and
   host notification models.
2. Define the strict `draw_action_plan` envelope and host response states.
3. Define API endpoints for review persistence and chat refinement.
4. Define deterministic fallback planning, patch operations, immutable source
   identities, and reviewed-plan/preview output rules.
5. Define production/developer host settings and service ownership semantics.

Outputs: [data-model.md](./data-model.md), [contracts](./contracts/),
[quickstart.md](./quickstart.md)

### Phase 2: Implementation Tracks

1. **Executor track**: Extract `CreateFromAiPlanCommand` validation, duplicate
   detection, preflight, transaction, rollback, optional subtransactions,
   metadata, ledger, and result writing into
   `RevitActionPlanExecutionService`. Keep the existing command as a thin
   compatibility caller and add focused regression tests.
2. **Native host track**: Add one ribbon command, reusable modeless WPF window,
   packaged WebView2 assets, production navigation restrictions, runtime
   diagnostics, clean shutdown, and explicit localhost developer mode.
3. **ExternalEvent track**: Add strict origin/message/path validation, an
   atomic single-request queue, active-document binding, `ExternalEvent.Raise`,
   callback revalidation, and host-to-web status/result notifications.
4. **Service track**: Supervise API and Ollama sidecar readiness, reuse
   compatible existing processes, track ownership, drain output, and stop only
   processes owned by this Revit session. Leave RandLA startup to the API.
5. **014 artifact orchestration track**: Extend API job processing through a
   dedicated orchestration service that calls the current Ollama planning
   endpoint, `execution/room_shell_topology.py`, and
   `execution/revit_execution_preview.py` in order. If AI planning is
   unavailable or invalid, call `execution/revit_action_plan_fallback.py` to
   write a deterministic review-only fallback plan, then continue topology and
   preview generation. Publish the review, source-plan, normalized
   executable-plan, and preview artifacts with explicit stage/failure status.
   Do not port those algorithms into the API or UI.
6. **Review API track**: Add job-bound approval persistence that verifies exact
   source identity, applies only allowed decisions, writes an immutable reviewed
   plan, regenerates preview, and publishes both artifacts.
7. **Chat track**: Extend the sidecar with a schema-bound patch response; let
   the API authorize job context and invoke the deterministic patch/preview
   path. Chat never sends a native message and phrases such as "draw it" never
   execute Revit.
8. **React track**: Replace mock review rows with current actionable plan rows,
   add diagnostics disclosure, concise confirmation, AI-unavailable warning,
   chat, host-status handling, reviewed-artifact refresh, Draw availability
   rules, and execution-result display while preserving existing
   drag/drop/progress/preview behavior.
9. **Packaging and validation track**: Build React assets as part of add-in
   packaging, copy WebView2 runtime files and `StudioUi`, update deployment,
   run all automated suites, perform Revit document-change/duplicate/failure
   smoke tests, audit the diff for prohibited 010 logic, and update canonical
   architecture documentation.

## Dependency Order

1. Contracts, settings, deterministic reviewed-plan editor, deterministic
   fallback planner, and fixtures.
2. Shared Revit executor extraction and regression tests.
3. WebView2 host, window lifecycle, and packaged asset deployment.
4. Draw queue, origin/path checks, document binding, and `ExternalEvent`.
5. API orchestration of the existing 014 plan/fallback plan, topology, and
   preview tools.
6. API approval persistence and preview regeneration.
7. AI patch endpoint and deterministic chat application.
8. React review/chat/confirmation/result integration.
9. Full build, local-service, Revit smoke, prohibited-code audit, and docs.

## Post-Design Constitution Check

- Every new process and language boundary has a versioned contract.
- The model and web UI can propose or request changes but cannot create Revit
  elements or bypass deterministic validation.
- The external-event handler calls the same 014 executor as the compatibility
  command and rechecks all mutable state at execution time.
- Required failures occur before transaction start or roll back the outer
  transaction; optional 014 deferral behavior is unchanged.
- Production UI is packaged and origin-restricted; localhost requires an
  explicit developer setting.
- AI planner failure follows the deterministic fallback contract and still
  requires user confirmation before Draw.
- Existing runtime defaults remain authoritative and effective host settings
  are observable.
- Canonical architecture and deployment documentation are required in the
  implementation task list.
- No constitution exception or complexity waiver is required.

## Complexity Tracking

No constitution violation is required. The additional native bridge and local
API routes formalize boundaries already implied by the existing mixed-runtime
architecture.
