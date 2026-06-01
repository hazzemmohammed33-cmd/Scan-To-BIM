# Implementation Plan: Integrate Corrected RandLA Runtime

**Branch**: `008-integrate-randla-runtime` | **Date**: 2026-06-01 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/008-integrate-randla-runtime/spec.md`

## Summary

This feature ports the corrected RandLA runtime behavior from the 006 branch state including commit `8e7d228` into the current 007 geometric fusion branch. The migration keeps the 007 rule that RandLA is scene-level point-wise evidence aggregated onto existing geometric segments, while reconciling runtime defaults and scripts around the desired review profile: pipeline voxel `0.02`, learned coverage target `100%`, winning vote ratio `0.70`, reduced-scene semantic output as the primary review artifact, and optional full-room projection only when explicitly requested.

The implementation should be a controlled migration rather than a broad merge. First compare the relevant 006 and 007 files, then port only the runtime, coverage, default, command, and artifact behavior needed for corrected model execution. Geometry plausibility, segment boundaries, fallback routing, and fusion provenance remain owned by the 007 path.

## Technical Context

**Language/Version**: C# `net10.0`; Python sidecar and helper scripts using the existing project environments  
**Primary Dependencies**: Existing `PointCloudEngine`, `PipelineRunner`, `System.Text.Json`, local FastAPI RandLA worker, existing Python RandLA scripts, existing xUnit project under `tests/PointCloudPipeline.Tests`  
**Storage**: Local files only; `.tmp/` run artifacts; checked-in config under `config/`; generated RandLA/reference outputs remain untracked  
**Testing**: `dotnet build`; `dotnet test tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`; Python compile checks for touched `ml/` scripts; worker health and prediction-route checks; `office_1`, `office_5`, and area-runner dry-run validation  
**Target Platform**: Local Windows workstation with .NET SDK, PowerShell, Miniconda/Python RandLA environments, and local RandLA checkpoint assets  
**Project Type**: Mixed deterministic C# pipeline plus local Python learned-evidence sidecar and PowerShell batch runner  
**Performance Goals**: One complete prediction status for 100% of requested reduced-scene points; no unintended Tier-B fallback when worker is healthy and compatible; full-coverage settings stay visible in run summaries  
**Constraints**: BIM-Net is retired; no model retraining; no cloud services; 007 fusion authority remains deterministic; projection is optional; nested RandLA checkout is diagnose/document-only and must not be cleaned automatically  
**Scale/Scope**: Migrate corrected runtime behavior for single-room `office_1` and `office_5` validation, plus a dry-run of the sequential area runner to prove command/default consistency

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Deterministic execution boundaries**: PASS. C# keeps final segment classification, aggregation validation, geometry plausibility, fallback, and artifact writing. Python remains a bounded learned-evidence producer. PowerShell area execution only orchestrates deterministic commands.
- **Versioned handoff contracts**: PASS with required updates. Worker prediction responses, effective runtime settings, reduced-scene semantic output, run summaries, and area batch summaries need documented contracts.
- **Fail-fast quality gates**: PASS with implementation tasks. Missing prediction rows, duplicate point identities, incompatible worker routes, non-finite confidences, impossible threshold values, stale defaults, and incomplete learned coverage must reject learned evidence or stop misleading learned use.
- **Canonical documentation**: REQUIRED. The feature changes runtime defaults, CLI examples, scripts, validation expectations, and artifact guidance, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated in the same implementation change.
- **Local/offline-safe operation**: PASS. Learned inference remains local. Deterministic fallback remains available when RandLA is unavailable or invalid. Generated artifacts and nested checkout files remain untracked.
- **Runtime source-of-truth defaults**: PASS with required reconciliation. Code defaults, checked-in config, CLI examples, area-runner parameters, contracts, quickstart commands, and emitted run summaries must agree on voxel `0.02`, coverage target `100%`, vote ratio `0.70`, confidence/timeout/endpoint behavior, and optional projection.

No constitution violations are required. Unresolved implementation risks are captured as research and contract tasks.

## Project Structure

### Documentation (this feature)

```text
specs/008-integrate-randla-runtime/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- corrected-randla-runtime-contract.md
|   |-- runtime-defaults-contract.md
|   `-- area-runner-contract.md
|-- checklists/
|   `-- requirements.md
`-- tasks.md
```

### Source Code (repository root)

```text
PipelineRunner/
`-- Program.cs

PointCloudEngine/
|-- Classification/
|   |-- RandLaSceneClassifier.cs
|   |-- RandLaScenePrediction.cs
|   |-- RandLaSegmentAggregator.cs
|   `-- SegmentClassification.cs
|-- IO/
|   |-- SceneInteropArtifactWriter.cs
|   |-- SegmentClassificationArtifactWriter.cs
|   `-- SemanticFieldArtifactWriter.cs
`-- Pipeline/
    |-- PipelineConfig.cs
    |-- PipelineContext.cs
    `-- Stages/
        `-- SegmentClassificationStage.cs

config/
`-- pipeline_runtime.yaml

execution/
`-- run_area_integration.ps1

ml/
|-- randla_worker.py
|-- randla_multiblock_room_infer.py
`-- README.md

tests/
`-- PointCloudPipeline.Tests/

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Continue the existing mixed C# + Python + PowerShell architecture. Do not introduce a new serving mechanism or a new projection-first artifact path. The implementation should use file-level comparison against the corrected 006 branch and port changes into the current 008/007 structure only where they support corrected runtime behavior.

## Phase 0: Research Outputs

Research is captured in [research.md](./research.md). Key decisions:

- Use corrected 006 branch state including `8e7d228` as the migration baseline.
- Compare before porting; do not broad-merge the branch.
- Preserve 007 geometric fusion authority and final segment boundaries.
- Treat reduced-scene semantic output as the primary review artifact; full-room projection remains optional.
- Reconcile default values through code, config, CLI, runner scripts, docs, and run summaries.
- Diagnose the nested RandLA checkout state without cleanup.

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): migration source, effective runtime settings, full-coverage prediction set, reduced-scene semantic output, area batch summary, and nested checkout state.
- [contracts/corrected-randla-runtime-contract.md](./contracts/corrected-randla-runtime-contract.md): worker prediction completeness, point identity, route compatibility, and degraded rejection behavior.
- [contracts/runtime-defaults-contract.md](./contracts/runtime-defaults-contract.md): required default values and precedence across built-ins, config, CLI, scripts, docs, and summaries.
- [contracts/area-runner-contract.md](./contracts/area-runner-contract.md): sequential runner command generation, dry-run expectations, per-room output isolation, and failure reporting.
- [quickstart.md](./quickstart.md): commands for comparison, single-room validation, area dry-run, and nested checkout diagnosis.

## Implementation Strategy

### Track A: Baseline Diff And Migration Inventory

Use the corrected 006 branch state including `8e7d228` as the source of truth. Compare the 006 files changed by the corrected runtime work against the current branch before editing:

- `PipelineRunner/Program.cs`
- `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `config/pipeline_runtime.yaml`
- `ml/randla_multiblock_room_infer.py`
- `ml/README.md`
- relevant 006 contracts and quickstart examples
- canonical architecture doc sections affected by runtime defaults and artifacts

The migration inventory should separate "port as behavior", "port as documentation", "already covered by 007", and "do not port".

### Track B: Runtime Defaults And Coverage

Reconcile effective defaults:

- pipeline voxel size: `0.02`
- learned coverage target: `100%`
- winning vote ratio: `0.70`
- confidence, timeout, endpoint, max-block, and coverage-support values visible in config and summaries

Config and CLI precedence must stay explicit: CLI overrides config; config overrides built-ins. The runner and area script must print or write the resolved values.

### Track C: Worker Compatibility And Point Identity

Require a healthy RandLA worker to expose a compatible prediction route before learned availability is assumed. The worker response must validate:

- exactly one prediction status per requested reduced-scene point
- stable point identity or order-preserving response
- no duplicate point indices
- finite confidence values in range
- compatible label space and checkpoint metadata

Invalid learned evidence must be rejected with clear fallback provenance, not treated as a weak successful model run.

### Track D: Preserve 007 Fusion Behavior

After corrected runtime evidence is available, keep the 007 path responsible for:

- aggregating point-wise predictions onto existing reduced-scene segment assignments
- applying coverage, vote, confidence, and geometry plausibility gates
- preserving final geometric segment extents
- routing learned rejection to deterministic fallback or review
- writing final provenance

Do not reintroduce per-segment RandLA classification or projection-first review as the main flow.

### Track E: Area Runner And PowerShell Ergonomics

Update `execution/run_area_integration.ps1` only if needed so generated commands match the corrected defaults and are copy-paste safe. A dry-run is required before any full-area execution. Each room output must stay isolated under a per-room folder and the summary must record learned status and fallback/degraded reason.

### Track F: Documentation And Validation

Update canonical architecture and local docs after behavior changes. Validate with:

1. build and focused tests for changed C# behavior
2. Python compile checks for touched `ml/` scripts
3. worker route/health check
4. `office_1` run
5. `office_5` run
6. area-runner dry-run
7. nested checkout diagnosis command

Generated `.tmp/`, checkpoint, TensorBoard, and nested checkout artifacts must remain unstaged.

## Constitution Check - Post-Design

- **Deterministic execution boundaries**: PASS. Final labels stay in C# fusion; Python only returns learned evidence; PowerShell only sequences commands.
- **Versioned handoff contracts**: PASS. Contracts define runtime prediction completeness, default precedence, and batch-run summaries.
- **Fail-fast quality gates**: PASS. Invalid prediction coverage, worker route mismatch, config drift, and malformed evidence reject learned use before final labels.
- **Canonical documentation**: PASS with required implementation task. The canonical architecture update is a required task for any behavior/default/script/artifact change.
- **Local/offline-safe operation**: PASS. Worker-off fallback remains valid and generated artifacts stay ignored.
- **Runtime source-of-truth defaults**: PASS with required validation. Defaults must be proven through code/config/CLI/script/docs and emitted summaries.

## Complexity Tracking

No constitution violations are required.
