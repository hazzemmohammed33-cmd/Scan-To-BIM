# Implementation Plan: Context-Aware AI Revit Reconstruction

**Branch**: `013-ai-revit-reconstruction` | **Date**: 2026-06-06 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/013-ai-revit-reconstruction/spec.md`

## Summary

This feature turns the compact AI Revit handoff into a bounded Revit execution path. The pipeline exports `*_ai_revit_review.json` as the deterministic shippable fallback; the interactive Revit planning/user-communication step requires a planning-ready local Ollama model, but the model is not trusted to serialize full nested action-plan JSON. Instead, the local model emits compact action decisions only, and the Python sidecar hydrates Revit metadata, geometry, and projection parameters from the converter-provided candidates before writing the final validated `*_ai_revit_action_plan.json`.

The next implementation slice stabilizes `ml/ollama_revit_sidecar.py`, updates the action-plan contract around decision-only model output, adds deterministic dry-run Revit execution preview with projection, and then connects the same validated execution logic to a Revit add-in built with the existing `IExternalApplication` plus `IExternalCommand` pattern.

## Technical Context

**Language/Version**: C# `net10.0` for pipeline contracts/tools; Python 3.11 FastAPI sidecar in `scan2bim`; Revit add-in C# targeting the existing Revit API/.NET Framework style in `D:\ITI\Revit API\project`
**Primary Dependencies**: Existing `PointCloudEngine`, `PipelineRunner`, `System.Text.Json`, FastAPI/Pydantic sidecar, Ollama local API with `qwen3:8b`, Autodesk Revit API, existing xUnit tests
**Storage**: Local JSON files only: `*_ai_revit_review.json`, sidecar-authored `*_ai_revit_action_plan.json`, `*_revit_execution_preview.json`, and future `*_revit_execution_result.json`; local AI decision responses are validated in memory or debug output only; generated artifacts remain under `.tmp/`
**Testing**: `dotnet test tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`; Python compile check for `ml/ollama_revit_sidecar.py`; sidecar readiness and `/ai/plan-file` smoke test with Ollama and `qwen3:8b` required; Python tests for decision-only schema, hydration, model-unavailable/model-missing failure, compact-handoff fallback preservation, action-plan revision, and dry-run preview validation; asserted timing checks for under-5-minute planning and under-10-second preview; manual Revit add-in smoke test after dry-run passes
**Target Platform**: Local Windows workstation with .NET SDK, PowerShell, Conda `scan2bim`, Ollama `qwen3:8b`, and Revit installed separately
**Project Type**: Mixed deterministic C# pipeline + Python local AI bridge + Revit desktop add-in execution bridge
**Performance Goals**: Generate a model-reviewed action plan and dry-run preview for a single-room scan in under 5 minutes; validate/projection preview for tens of v1 create actions in under 10 seconds without Revit
**Constraints**: Offline/local only; no cloud APIs; local model required for Revit planning and user communication; no AI-authored nested Revit execution payloads; no AI direct Revit modification; no projection of review-required or low-confidence fragments; local coordinates allowed only when project context explicitly permits demo placement
**Scale/Scope**: V1 supports walls, one main floor, one main ceiling, review/ignore actions, source metadata, dry-run preview, and Revit add-in command flow. Doors/windows/furniture/hosted families are later phases.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Deterministic execution boundaries**: PASS. `AiRevitReviewArtifactWriter` owns compact candidates; `ml/ollama_revit_sidecar.py` treats local AI as a decision-only reviewer and owns final action-plan serialization, parameter hydration, validation, and deterministic strong-candidate preservation; the planned dry-run executor owns projection/validation preview; the Revit command owns transactions and native element creation after user confirmation.
- **Versioned handoff contracts**: PASS with required updates. Contracts cover the compact review handoff, AI decision plan, final action plan, dry-run execution preview, and Revit add-in command behavior. Durable JSON artifacts include `schema_version`.
- **Fail-fast quality gates**: PASS with implementation tasks. Sidecar liveness without Ollama/model readiness, empty/truncated/malformed AI decision output, unknown action/source ID, duplicate source ID, missing confirmation, missing geometry/type/level, invalid projection mode, non-finite coordinate, disabled category, unsaved corrections, and unresolved coordinate policy must stop trusted action-plan generation, preview, or creation as appropriate.
- **Canonical documentation**: REQUIRED. The feature changes action-plan schema, sidecar behavior, artifacts, and Revit handoff intent, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must stay updated in the same implementation change.
- **Local/offline-safe operation**: PASS. The core pipeline exports compact review handoff JSON as the deterministic shippable fallback without cloud services. Interactive Revit action planning and user communication intentionally require a planning-ready local Ollama model and fail visibly when the model is unavailable. Dry-run preview remains possible from an existing trusted action-plan JSON; generated preview/result files remain disposable.
- **Runtime source-of-truth defaults**: PASS with reconciliation required. Project context remains the source of levels, type names, category rules, confirmation policy, and coordinate placement. Sidecar and quickstart examples must match checked-in defaults and emitted smoke output.

No constitution violations are required. The required local model is scoped to Revit planning/user communication, not to the core point-cloud pipeline export.

## Project Structure

### Documentation (this feature)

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
|-- checklists/
|   `-- requirements.md
`-- tasks.md
```

### Source Code (repository root and Revit add-in workspace)

```text
PointCloudEngine/
|-- IO/
|   |-- AiRevitReviewArtifactWriter.cs
|   `-- ArtifactSchemas.cs
`-- Bim/
    `-- RevitProjectContext.cs

ml/
|-- ollama_revit_sidecar.py
`-- README.md

execution/
`-- revit_execution_preview.py

tests/
|-- ml/
|   |-- test_ollama_revit_sidecar.py
|   `-- test_revit_execution_preview.py
`-- PointCloudPipeline.Tests/

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md

D:/ITI/Revit API/project/src/
`-- [planned Revit add-in command classes]
```

**Structure Decision**: Keep compact candidate generation in `PointCloudEngine`, action planning inside the current repo's Python sidecar, and deterministic dry-run preview in `execution/` before adding Revit document writes. Reuse the existing Revit add-in shape in `D:\ITI\Revit API\project`: `App : IExternalApplication` creates ribbon/panel UI, while `IExternalCommand` classes load, preview, confirm, and execute action plans.

## Phase 0: Research Outputs

Research is captured in [research.md](./research.md). Key decisions:

- Use both `IExternalApplication` and `IExternalCommand`: application startup wires UI; commands do the work.
- Implement a dry-run execution preview before Revit drawing.
- Project geometry deterministically during execution, not in AI.
- Keep Qwen/local AI decision-only and hydrate final action-plan parameters in Python.
- Require the local model for Revit action planning/user communication, with visible failure and no trusted plan when unavailable or malformed.
- Distinguish sidecar process liveness from planning readiness by checking Ollama connectivity and configured-model availability.
- Preserve strong v1 create candidates deterministically after a valid model decision response.
- Keep project context as the source of level/type/threshold/coordinate defaults.

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): project context, Revit candidate, AI decision plan, final sidecar-written action plan, projected geometry, execution preview, execution result, and Revit add-in command state.
- [contracts/ai-action-plan-contract.md](./contracts/ai-action-plan-contract.md): local AI decision schema, final action-plan schema, allowed actions, source ID rules, confirmation requirement, hydration rules, and required-model failure behavior.
- [contracts/revit-execution-preview-contract.md](./contracts/revit-execution-preview-contract.md): dry-run projection, validation, warnings, skipped actions, and preview artifact shape.
- [contracts/revit-addin-command-contract.md](./contracts/revit-addin-command-contract.md): Revit add-in UI/command boundary, transaction rules, confirmation, metadata, and failure handling.
- [quickstart.md](./quickstart.md): commands for producing the handoff, starting the required model/sidecar, saving the action plan, generating dry-run preview, and later running the Revit add-in.

## Implementation Strategy

### Track A: Action Plan Stabilization

1. Keep `/ai/plan-file` as the repeatable file-saving bridge.
2. Add an `AI Decision Plan` schema containing only action, source IDs, confidence, reason, summary, and confirmation state.
3. Change the Ollama prompt and response format so the model cannot emit nested Revit parameters, geometry, projection data, centerlines, or profile bounds.
4. Shrink the model handoff view to candidate summaries rather than full nested Revit geometry/execution payloads.
5. Hydrate final `RevitActionPlan` parameters deterministically from `*_ai_revit_review.json`.
6. Ensure strong wall/floor/ceiling candidates are preserved as create actions after a valid decision response.
7. Make `/health` report planning readiness only when Ollama is reachable and the configured model is available.
8. Fail visibly and save no trusted action plan when Ollama is unavailable, empty, truncated, malformed, or references unknown source IDs, while preserving the compact review handoff as the deterministic fallback deliverable.
9. Add tests/smoke checks for expected create counts on `conferenceRoom_1`.

### Track B: Dry-Run Revit Execution Preview

1. Add a deterministic preview runner that reads `*_ai_revit_action_plan.json`.
2. Validate action schema, source uniqueness, confirmation, geometry, projection policy, Revit metadata, and coordinates.
3. Project create geometry:
   - walls: centerline projected to wall/base plane
   - floors: profile projected to horizontal floor plane
   - ceilings: profile projected to horizontal ceiling plane
4. Write `*_revit_execution_preview.json` with would-create/would-skip/rejected counts and projected geometry.

### Track C: Revit Add-In Bridge

1. Reuse `App : IExternalApplication` to register a Scan-to-BIM ribbon panel and optional dockable review panel.
2. Add `LoadAiPlanCommand : IExternalCommand` for file selection and preview.
3. Add a deterministic action-plan revision service for supported level/type/thickness/review/ignore corrections and save a new validated action plan before creation.
4. Add `CreateFromAiPlanCommand : IExternalCommand` for confirmed native element creation.
5. Use Revit transactions only after validation and user confirmation.
6. Attach segment ID, candidate ID, and action ID metadata to created walls/floors/ceilings.
7. Write `*_revit_execution_result.json` after execution.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| None | N/A | N/A |

## Post-Design Constitution Check

- **Deterministic execution boundaries**: PASS. Design artifacts separate model decisions, Python action-plan hydration, dry-run projection, and Revit transactions.
- **Versioned handoff contracts**: PASS. Contracts document the AI decision shape, final action plan, execution preview, and add-in command behavior.
- **Fail-fast quality gates**: PASS. Required-model failures and malformed model decisions stop action-plan generation; invalid final plans stop preview/execution.
- **Canonical documentation**: REQUIRED in tasks and implementation because behavior and artifact semantics change.
- **Local/offline-safe operation**: PASS. No cloud APIs are introduced; the compact review handoff is the deterministic fallback deliverable, while the local model is required only for the interactive planning/user communication lane.
- **Runtime source-of-truth defaults**: PASS with task coverage for reconciling quickstart/config/docs against runtime values and generated smoke output.
