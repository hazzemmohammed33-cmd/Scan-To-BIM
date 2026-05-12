# Implementation Plan: Hybrid Scan-to-BIM Engineering Handoff Review

**Branch**: `001-bimnet-sidecar-handoff` | **Date**: 2026-05-13 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/001-bimnet-sidecar-handoff/spec.md`

## Summary

Complete the T1 BIM-Net++ handoff as a sidecar-readiness and runner-launch feature only. The implementation finishes the Python FastAPI sidecar contract, makes `/health` a truthful model-readiness gate, enforces checksum validation when metadata exists, makes `PipelineRunner` auto-launch only loopback sidecars, parses `config/pipeline_runtime.yaml` with CLI-over-YAML-over-default precedence, records sidecar availability as observed runtime state, and preserves Tier-B fallback when the sidecar cannot become ready. C# `ISegmentClassifier` HTTP adapter wiring and caller-side segment-to-voxel conversion are explicitly deferred to a later ticket.

The dependency packaging decision is now split: `ml/requirements.txt` remains the original engineering handoff pin file, including `ifcopenshell==0.7.0`; `ml/requirements-sidecar.txt` is the tested, executable BIM-Net++ sidecar runtime file for Windows Python 3.11 and excludes IfcOpenShell because `ml/bimnet_worker.py` does not import it.

## Technical Context

**Language/Version**: C# `net10.0`; Python 3.11 Conda environment `scan2bim`  
**Primary Dependencies**: .NET console/library projects; FastAPI, uvicorn, pydantic, and torch 2.1.2 CUDA 12.1 for the tested sidecar runtime; `ml/requirements.txt` preserves the handoff pins for numpy, scipy, open3d, and ifcopenshell; add `YamlDotNet` for .NET runtime config loading
**Storage**: Local config/documentation files plus local model artifact checksum metadata; no database changes  
**Testing**: `dotnet build`, `dotnet run --project PipelineRunner`, Python sidecar smoke tests with HTTP requests, checksum verification  
**Target Platform**: Windows workstation running PowerShell, Conda, .NET SDK, and local FastAPI sidecar  
**Project Type**: Mixed .NET CLI/pipeline plus Python local web service sidecar  
**Performance Goals**: Initial health request timeout 2 seconds; launch readiness polling every 2 seconds for up to 30 seconds  
**Constraints**: Auto-launch only for loopback endpoints; auto-launched uvicorn binds to `127.0.0.1`; `localhost` health polling may normalize to `127.0.0.1`; `SidecarAvailable` is observed pipeline state, not YAML/CLI input; pipeline continues Tier-B-only when sidecar remains unavailable; no C# classifier adapter or voxelizer in T1
**Scale/Scope**: One local sidecar process serving one pipeline runner workflow; Revit and combined export remain Phase-2 stubs

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The constitution file is still the stock template and defines no enforceable gates. Local repository instructions are treated as binding constraints:

- Update the mandated living docs when pipeline behavior, defaults, CLI flags, stages, API options, or layout change.
- The mandated `real data research/` directory is absent in this branch; implementation should create only `real data research/PROJECT_ARCHITECTURE_CURRENT_STATE.md` and `real data research/structural element detection pipeline edits.md` if they remain absent, because AGENTS forbids unrelated new top-level docs.
- Preserve deterministic C# pipeline behavior and keep the Python ML sidecar as a bounded execution component.
- Do not commit model weight binaries; keep checksums and lightweight metadata tracked.

**Initial gate result**: PASS, with documentation updates required during implementation.

## Project Structure

### Documentation (this feature)

```text
specs/001-bimnet-sidecar-handoff/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- bimnet-sidecar.openapi.yaml
|   `-- runtime-options.md
`-- tasks.md
```

### Source Code (repository root)

```text
PipelineRunner/
|-- Program.cs            # Sidecar health, auto-launch, polling, observed availability

PointCloudEngine/
|-- Pipeline/
|   |-- PipelineConfig.cs # Runtime config model, YAML/default/CLI resolution
|   `-- PipelineContext.cs # Observed SidecarAvailable runtime state

ml/
|-- bimnet_worker.py          # FastAPI readiness and prediction behavior
|-- requirements.txt          # Original handoff dependency pins
|-- requirements-sidecar.txt  # Tested BIM-Net++ sidecar runtime dependencies
|-- README.md                 # License, checksum, sidecar run docs
`-- weights/
    |-- SHA256SUMS            # Tracked checksum metadata
    `-- .gitkeep

config/
`-- pipeline_runtime.yaml # Default runtime config values

real data research/
|-- PROJECT_ARCHITECTURE_CURRENT_STATE.md
`-- structural element detection pipeline edits.md
```

**Structure Decision**: Keep the current split: C# pipeline orchestration in `PipelineRunner`/`PointCloudEngine`, Python inference sidecar in `ml`, runtime defaults in `config`, and feature planning artifacts under `specs/001-bimnet-sidecar-handoff`. Add only `ml/requirements-sidecar.txt` for executable sidecar validation. Do not add C# classifier adapter or segment voxelization code in T1.

## Phase 0: Research

Completed in [research.md](./research.md). Decisions lock these implementation choices:

- `/health` is readiness, not liveness; it returns OK only after weights exist, checksum passes when available, and model load/forward check succeeds.
- Auto-launch is limited to loopback endpoints and binds uvicorn to `127.0.0.1`.
- Runtime option precedence is CLI flags, then `config/pipeline_runtime.yaml`, then built-in defaults.
- `SidecarAvailable` is observed runtime state on the pipeline context, not a runtime configuration input.
- `YamlDotNet` is the .NET YAML parser for runtime config.
- `ml/weights/*` is ignored while `SHA256SUMS` and `.gitkeep` remain tracked.
- `ml/requirements.txt` remains the original handoff pin file; `ml/requirements-sidecar.txt` is the tested sidecar runtime file and excludes `ifcopenshell==0.7.0` because that exact package is unavailable for the current Windows Python 3.11 setup and the sidecar does not import it.
- C# `ISegmentClassifier` HTTP adapter wiring and caller-side segment-to-voxel conversion are out of scope for T1.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md) defines runtime config, prediction request/response, model metadata, dependency set, and sidecar availability state.
- [contracts/bimnet-sidecar.openapi.yaml](./contracts/bimnet-sidecar.openapi.yaml) defines `/health` and `/predict_bimnet`.
- [contracts/runtime-options.md](./contracts/runtime-options.md) defines CLI/YAML/default precedence and expected option names.
- [quickstart.md](./quickstart.md) defines verification commands for sidecar environment setup, sidecar health, prediction, runner auto-launch, dead endpoint fallback, loopback bind verification, and checksum validation.

**Post-design gate result**: PASS, with implementation required to update or create only the mandated pipeline living docs when code changes are made.

## Complexity Tracking

No constitution violations are introduced. The `YamlDotNet` dependency is justified by the existing `config/pipeline_runtime.yaml` contract and avoids ad hoc parsing of structured config.
