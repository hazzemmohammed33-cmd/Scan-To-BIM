# Implementation Plan: Context-Aware AI Revit Reconstruction

**Branch**: `013-ai-revit-reconstruction` | **Date**: 2026-06-07 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/013-ai-revit-reconstruction/spec.md`

## Summary

The pipeline, compact AI/Revit handoff, local-model decision bridge, hydrated
action plan, and deterministic execution preview are complete. The remaining
milestone is a deliberately small native Revit workflow:

```text
load saved action plan
-> show read-only counts and warnings
-> confirm or cancel
-> create native walls/floor/ceiling atomically
-> attach auditable metadata
-> record successful execution identity
```

The first milestone does not host WebView2, upload point clouds, launch the
pipeline, expose chat, or edit action plans. Any element-creation or required
metadata failure rolls back the entire run. Structured element audit data uses
Revit Extensible Storage, Comments provides a required readable summary, and a
document-level execution ledger blocks the same action plan from being executed
twice.

## Technical Context

**Language/Version**: C# `net10.0` pipeline contracts/tools; Python 3.11 FastAPI sidecar; Revit add-in C# `net48` in `D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio`
**Primary Dependencies**: Existing `PointCloudEngine`, `System.Text.Json`, FastAPI/Pydantic, Ollama `qwen3:8b`, Autodesk Revit API, xUnit
**Storage**: Versioned local JSON handoffs; Revit Extensible Storage on created elements; a Revit `DataStorage` execution ledger; Comments summary; generated artifacts under `.tmp/`
**Testing**: Existing .NET/Python suites; Revit add-in unit tests for plan identity and non-Revit logic; add-in build; interactive Revit smoke test for load/preview/cancel/confirm/rollback/metadata/duplicate blocking
**Target Platform**: Local Windows workstation with Revit, .NET SDK, PowerShell, Conda `scan2bim`, and local Ollama
**Project Type**: Mixed deterministic pipeline, local AI bridge, and Revit desktop add-in
**Performance Goals**: Planning under 5 minutes and deterministic preview under 10 seconds for a single-room scan with tens of actions; one confirmed room-shell run per transaction
**Constraints**: Offline/local; no AI-authored execution geometry; no AI direct Revit writes; native UI only for this milestone; read-only preview; explicit confirmation; atomic creation; duplicate-plan blocking
**Scale/Scope**: Walls, one main floor, one main ceiling, review/ignore summary, source metadata, and execution result. WebView2, upload, pipeline launch, chat, action edits, doors/windows, and hosted families are deferred.

## Constitution Check

- **Deterministic execution boundaries**: PASS. AI remains decision-only; Python
  hydrates the action plan; Revit validation, identity checks, transactions,
  native creation, and metadata are deterministic.
- **Versioned handoff contracts**: PASS with updates. The Revit command contract
  now defines read-only UI, atomic execution, Extensible Storage fields, stable
  execution identity, and duplicate-run behavior.
- **Fail-fast quality gates**: PASS with implementation tasks. Invalid plans,
  unresolved level/type/geometry, forbidden coordinates, prior successful
  execution, or metadata schema failure stop the run before commit. Any create
  failure rolls back the full transaction.
- **Canonical documentation**: REQUIRED. The implementation change must update
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
- **Local/offline-safe operation**: PASS. The add-in consumes local saved JSON
  and modifies only the active local Revit document.
- **Runtime source-of-truth defaults**: PASS. Levels and types remain action-plan
  values hydrated from project context; the add-in does not invent defaults.

No constitution exception is required.

## Project Structure

### Documentation

```text
specs/013-ai-revit-reconstruction/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- ai-action-plan-contract.md
|   |-- revit-execution-preview-contract.md
|   `-- revit-addin-command-contract.md
`-- tasks.md
```

### Source Code

```text
PointCloudPipeline/
|-- PointCloudEngine/
|-- ml/ollama_revit_sidecar.py
|-- execution/revit_execution_preview.py
|-- tests/
`-- plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md

D:/ITI/PCO project/PointCloudPipeline/ScanToBIM-Studio/src/
|-- ScanToBIMStudio/
|   |-- App.cs
|   |-- Commands/
|   |   |-- LoadAiPlanCommand.cs
|   |   `-- CreateFromAiPlanCommand.cs
|   `-- ScanToBim/
|       |-- AiRevitActionPlanModels.cs
|       |-- RevitActionPlanValidator.cs
|       |-- RevitElementCreationService.cs
|       |-- RevitSourceMetadataService.cs
|       |-- ActionPlanExecutionIdentity.cs
|       |-- RevitExecutionLedgerService.cs
|       `-- RevitExecutionResultWriter.cs
`-- ScanToBIMStudio.Tests/
```

**Structure Decision**: Keep the existing ribbon plus `IExternalCommand`
architecture. A modal native `TaskDialog` flow is sufficient for the first
read-only milestone, so no modeless WPF/WebView2 surface or `ExternalEvent` is
introduced yet.

## Phase 0: Research Outputs

[research.md](./research.md) records these additional decisions:

- use a native modal command flow for the first milestone
- treat preview as read-only and defer the revision service
- use one Revit transaction for all create actions and fail atomically
- write structured audit metadata through a stable Extensible Storage schema
  and a concise Comments summary
- derive a stable SHA-256 execution identity from the exact action-plan bytes
- recompute that identity immediately before transaction start and reject stale
  loaded plans
- store successful identities in a document-level `DataStorage` ledger
- block duplicate execution before opening the creation transaction

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): adds execution identity, element audit
  entity, execution ledger, atomic state transitions, and deferred revisions.
- [contracts/revit-addin-command-contract.md](./contracts/revit-addin-command-contract.md):
  defines the native read-only UI, preflight, transaction, metadata, ledger,
  and duplicate-run contracts.
- [quickstart.md](./quickstart.md): defines the Office_1 interactive smoke
  checklist and expected rollback, metadata, and duplicate-run evidence.
- Existing AI action-plan and dry-run preview contracts remain unchanged.

## Implementation Strategy

### Track A: Read-Only Native Preview

1. Keep ribbon commands for `Load AI Plan` and `Create from AI Plan`.
2. Load and validate only saved `*_ai_revit_action_plan.json`.
3. Display create counts by category, review/ignore counts, coordinate status,
   and warnings in a native modal dialog.
4. Expose no level/type/thickness/review/ignore editing in this milestone.
5. Clear loaded session state on validation failure or document change.

### Track B: Atomic Revit Execution

1. Compute the action-plan SHA-256 identity from the exact file bytes.
2. Check the active document execution ledger before confirmation.
3. Resolve every required level and type during preflight.
4. Ask for explicit confirmation.
5. Recompute the identity from the current file bytes, reject a mismatch with
   the loaded identity, and repeat the execution-ledger duplicate check.
6. Create all executable walls, floor, and ceiling in one transaction.
7. Treat every unexpected create or metadata failure as critical and roll back
   the whole run; review/ignore/merge-warning actions are non-create plan
   outcomes, not transaction failures.
8. Commit only after native creation, both required metadata representations,
   and successful-run
   ledger recording all succeed.

### Track C: Audit And Idempotency

1. Define stable Extensible Storage schemas with fixed GUIDs.
2. Store source IDs, candidate ID, action ID/type, confidence, reason, source
   plan path, and execution identity on each created element.
3. Write a concise readable summary to Comments and fail the transaction if the
   parameter is missing, read-only, or rejects the value.
4. Record the successful execution identity and source plan in document-level
   `DataStorage` inside the same transaction.
5. Write `*_revit_execution_result.json` after commit and use structured
   `failed_actions` entries with `action_id`, `code`, and `reason` after
   rollback. Report any external result-file failure without claiming the Revit
   transaction rolled back.

### Track D: Verification And Documentation

1. Unit test hashing, duplicate detection helpers, and result shape where Revit
   API isolation permits.
2. Build the Revit add-in solution.
3. Run the interactive Office_1 smoke test: 3 walls, 1 floor, 1 ceiling,
   2 review groups, 1 ignored action, 0 rejected actions, and one advisory merge
   warning.
4. Verify cancel creates nothing, forced failure creates nothing, success
   writes metadata, and repeat execution is blocked.
5. Update canonical architecture and record screenshots/manual evidence.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| None | N/A | N/A |

## Post-Design Constitution Check

- **Deterministic execution boundaries**: PASS. The add-in executes only saved,
  validated action plans and owns all Revit API operations.
- **Versioned handoff contracts**: PASS. JSON artifacts remain versioned;
  Extensible Storage schemas use stable GUIDs and documented fields.
- **Fail-fast quality gates**: PASS. Duplicate, invalid, unresolved, or failed
  runs cannot leave partial native geometry.
- **Canonical documentation**: PASS when the implementation task updates the
  master architecture in the same change.
- **Local/offline-safe operation**: PASS. No new service dependency is added to
  the Revit creation step.
- **Runtime source-of-truth defaults**: PASS. The add-in resolves exact names
  from the plan and active document. The documented v1 aliases `Basic Wall`,
  `Generic Floor`, and `Generic Ceiling` resolve to the document's default
  compatible category type; no level fallback is permitted.
