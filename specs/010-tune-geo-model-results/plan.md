# Implementation Plan: Tune Geo-Model Integration Results

**Branch**: `010-tune-geo-model-results` | **Date**: 2026-06-04 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `specs/010-tune-geo-model-results/spec.md`, plus current user report that Studio UI integrated-mode runs are stale, beam behavior appears to reflect the older geometry classifier, and scan-quality preflight threshold failures are blocking backend processing.

## Summary

Reconnect the Studio UI and API upload path to the current integrated-mode runtime. The implementation must make Studio jobs use the same runtime source of truth as validated CLI runs, expose explicit integrated-mode options for classification mode, RandLA endpoint/gates, and scan-quality threshold profile, and surface final fusion evidence from `segment_classifications.csv` plus preflight diagnostics instead of inferring behavior from the colored XYZ alone. Backend fusion remains the deterministic owner for beam/door/wall/window/floor policy; the UI becomes a faithful launcher and reviewer for that policy.

## Technical Context

**Language/Version**: C#/.NET 10 backend API and engine; React 19 + TypeScript/Vite Studio UI; Python preflight/RandLA sidecar scripts already used by the pipeline.  
**Primary Dependencies**: `PointCloudEngine`, ASP.NET Core minimal API, React, Three.js preview, Vitest, xUnit, existing Python preflight script.  
**Storage**: Local file artifacts under API jobs root, currently `.tmp/<Area>/<Room>/IntegratedMode`; browser localStorage for Studio workspace state.  
**Testing**: xUnit via `dotnet test`; Vitest via `npm test`; optional local integrated-mode smoke with `execution/run_classification_modes.ps1` and the RandLA worker.  
**Target Platform**: Local Windows workstation, offline-safe pipeline with optional local RandLA sidecar.  
**Project Type**: Mixed backend API + deterministic pipeline + frontend Studio application.  
**Performance Goals**: No new full-scene processing passes beyond the existing integrated run; Studio artifact parsing should operate on existing classification/preflight artifacts without delaying point-cloud rendering.  
**Constraints**: Local/offline operation; no cloud dependency; `.tmp/` artifacts disposable; scan-quality preflight remains fail-fast unless an explicit, documented threshold profile says otherwise.  
**Scale/Scope**: One Studio upload/integrated-mode workflow, one API job creation contract, existing Area 1 evidence cases EC-001 through EC-009, and focused fusion/API/UI tests.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- Deterministic execution boundaries: Final label routing remains in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`; scan-quality gating remains in `ScanQualityPreflightStage` and `ml/scan_quality_preflight.py`; API job option mapping belongs in `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`; Studio only submits options and renders artifact diagnostics.
- Versioned handoff contracts: Affected contracts are `CreateJobRequest` form/body fields, `PipelineConfig` runtime/default precedence, `segment_classifications.csv`/JSON classification evidence fields, `preflight_json`, and Studio `ArtifactKind`/job option types. Contract docs are added under `specs/010-tune-geo-model-results/contracts/`.
- Fail-fast quality gates: Invalid classification mode, invalid RandLA thresholds, missing threshold profile, malformed preflight report, and missing classification artifacts must fail clearly. Preflight failure remains a backend job failure with actionable density/DOC threshold diagnostics.
- Canonical documentation: Implementation will update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` because API job options, integrated-mode defaults, threshold profile behavior, artifacts, and Studio handoff behavior are affected.
- Local/offline-safe operation: Studio jobs must still work without cloud services. If RandLA is unavailable, backend degraded/fallback behavior must be explicit in artifacts and UI diagnostics rather than presenting geometry fallback as model-supported integration.
- Runtime source-of-truth defaults: API upload jobs must reconcile with `PipelineConfig`, `config/pipeline_runtime.yaml`, `config/scan_quality_thresholds.yaml`, `config/scan_quality_thresholds_evaluation.yaml`, CLI flags, tests, and generated run summaries/artifacts. Studio defaults must not silently override runtime defaults.

**Pre-design gate status**: PASS with required implementation guardrail: API job creation currently bypasses several runtime settings by constructing a fresh `PipelineConfig`; this is the main risk to fix before UI evidence can be trusted.

## Project Structure

### Documentation (this feature)

```text
specs/010-tune-geo-model-results/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- geo-model-integration-policy-contract.md
|   `-- studio-integrated-mode-contract.md
`-- tasks.md
```

### Source Code (repository root)

```text
PointCloudEngine/
|-- Pipeline/
|   |-- PipelineConfig.cs
|   `-- Stages/
|       `-- SegmentClassificationStage.cs
|-- Classification/
`-- IO/

PointCloudPipeline.Api/
|-- Jobs/
|   |-- CreateJobRequest.cs
|   |-- JobModels.cs
|   `-- PipelineJobProcessor.cs
`-- Program.cs

ScanToBim.Studio.Ui/
|-- src/
|   |-- api/
|   |   |-- pipelineApi.ts
|   |   `-- pipelineApi.test.ts
|   |-- domain/
|   |   `-- models.ts
|   |-- state/
|   |   `-- StudioState.tsx
|   |-- viewModels/
|   |   |-- studioViewModels.ts
|   |   `-- studioViewModels.test.ts
|   `-- components/
`-- package.json

tests/
`-- PointCloudPipeline.Tests/
    |-- Pipeline/
    |   |-- PipelineConfigTests.cs
    |   |-- SegmentClassificationStageFusionTests.cs
    |   `-- AreaRunnerCommandTests.cs
    `-- Api/              # add focused API request/config tests if no existing API test project covers this
```

**Structure Decision**: Use the existing mixed C# backend/engine plus React Studio layout. No new top-level docs or projects are required unless API integration tests need a test host; prefer adding tests to existing test projects first.

## Phase 0: Research

Completed in [research.md](research.md). Key decisions:

- Studio upload jobs must use the same runtime defaults and precedence as CLI integrated runs.
- The UI should submit explicit integrated-mode intent and known threshold/profile options rather than relying on hidden backend assumptions.
- Beam/door/wall/window/floor truth must be read from final fusion evidence fields, not from historical geometry classifier expectations or point-level model artifacts.
- Preflight failures should expose concrete metric/threshold details from `preflight_json` when available.

## Phase 1: Design and Contracts

Completed artifacts:

- [data-model.md](data-model.md)
- [contracts/geo-model-integration-policy-contract.md](contracts/geo-model-integration-policy-contract.md)
- [contracts/studio-integrated-mode-contract.md](contracts/studio-integrated-mode-contract.md)
- [quickstart.md](quickstart.md)

## Implementation Ordering

1. Lowest risk: API/runtime parity. Extend `CreateJobRequest` and mapping tests so Studio upload jobs can request `classificationMode=integration`, threshold profile path, RandLA endpoint, and RandLA acceptance gates using the same validation/default precedence as `PipelineConfig`.
2. Low risk: Studio request contract. Add TypeScript job option fields and tests confirming `createUploadJob()` sends integrated-mode defaults and does not omit threshold profile intent.
3. Medium risk: Studio diagnostics. Parse `segment_classifications.csv` into an integration evidence summary that can distinguish accepted model beam priority from geometry-only/review fallback; parse `preflight_json` when available for density/DOC metrics and thresholds.
4. Medium risk: UI presentation. Surface source/fusion/evidence status in inspector/review surfaces without changing final classifications.
5. Validation and documentation: Run focused xUnit/Vitest/build checks; optionally rerun Area 1 evidence smoke; update canonical architecture docs in the implementation slice.

## Post-Design Constitution Check

- Deterministic execution boundaries: PASS. The plan does not move classification decisions into the UI; it makes UI/API launch and diagnostics match backend artifacts.
- Versioned handoff contracts: PASS. New Studio integrated-mode contract documents request fields, artifact expectations, and diagnostics.
- Fail-fast quality gates: PASS. Preflight remains a hard gate; invalid options must fail during API request/config creation.
- Canonical documentation: PASS with implementation task required. `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated when code changes land.
- Local/offline-safe operation: PASS. No cloud dependencies added; RandLA unavailability remains explicit.
- Runtime source-of-truth defaults: PASS if implementation routes API job defaults through existing runtime config or proves equivalent parity in tests.

## Complexity Tracking

No constitution violations are required. The only complexity is contract parity across CLI, API, and UI, and it is necessary to prevent stale integrated-mode behavior.
