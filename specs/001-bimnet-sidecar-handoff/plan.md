# Implementation Plan: Hybrid Scan-to-BIM Engineering Handoff Review

**Branch**: `001-bimnet-sidecar-handoff` | **Date**: 2026-05-12 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/001-bimnet-sidecar-handoff/spec.md`

## Summary

Complete the T1 BIM-Net++ sidecar handoff by repairing the existing partial implementation: keep the Python sidecar and dependency pins, make `/health` represent model readiness, enforce checksum validation when metadata exists, make the C# runner auto-launch only loopback sidecars, parse `config/pipeline_runtime.yaml` with CLI-over-YAML-over-default precedence, and preserve Tier-B fallback when the sidecar cannot become ready.

## Technical Context

**Language/Version**: C# `net10.0`; Python 3.11 Conda environment `scan2bim`  
**Primary Dependencies**: .NET console/library projects, FastAPI, uvicorn, pydantic, torch 2.1.2, numpy, scipy, open3d, ifcopenshell; add a YAML parser for .NET runtime config loading  
**Storage**: Local config/documentation files plus local model artifact checksum metadata; no database changes  
**Testing**: `dotnet build`, `dotnet run --project PipelineRunner`, Python sidecar smoke tests with HTTP requests, checksum verification  
**Target Platform**: Windows workstation running PowerShell, Conda, .NET SDK, and local FastAPI sidecar  
**Project Type**: Mixed .NET CLI/pipeline plus Python local web service sidecar  
**Performance Goals**: Initial health request timeout 2 seconds; launch readiness polling every 2 seconds for up to 30 seconds  
**Constraints**: Auto-launch only for loopback endpoints; auto-launched uvicorn binds to `127.0.0.1`; pipeline continues Tier-B-only when sidecar remains unavailable  
**Scale/Scope**: One local sidecar process serving one pipeline runner workflow; Revit and combined export remain Phase-2 stubs

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The constitution file is still the stock template and defines no enforceable gates. Local repository instructions are treated as binding constraints:

- Update existing living docs when pipeline behavior, defaults, CLI flags, stages, API options, or layout change; if the named docs are absent, record that as an implementation blocker or create only those mandated paths.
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
`-- tasks.md              # Created later by /speckit-tasks
```

### Source Code (repository root)

```text
PipelineRunner/
|-- Program.cs            # Sidecar health, auto-launch, polling, CLI behavior

PointCloudEngine/
|-- Pipeline/
|   `-- PipelineConfig.cs # Runtime config model, YAML/default/CLI resolution

ml/
|-- bimnet_worker.py      # FastAPI readiness and prediction behavior
|-- requirements.txt      # Pinned Python dependencies
|-- README.md             # License, checksum, sidecar run docs
`-- weights/
    |-- SHA256SUMS        # Tracked checksum metadata
    `-- .gitkeep

config/
`-- pipeline_runtime.yaml # Default runtime config values
```

**Structure Decision**: Keep the current split: C# pipeline orchestration in `PipelineRunner`/`PointCloudEngine`, Python inference sidecar in `ml`, and feature planning artifacts under `specs/001-bimnet-sidecar-handoff`.

## Phase 0: Research

Completed in [research.md](./research.md). Decisions lock these implementation choices:

- `/health` is readiness, not liveness; it returns OK only after weights exist, checksum passes when available, and model load/forward check succeeds.
- Auto-launch is limited to loopback endpoints and binds uvicorn to `127.0.0.1`.
- Runtime option precedence is CLI flags, then `config/pipeline_runtime.yaml`, then built-in defaults.
- `ml/weights/*` is ignored while `SHA256SUMS` and `.gitkeep` remain tracked.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md) defines runtime config, prediction request/response, model metadata, and sidecar availability state.
- [contracts/bimnet-sidecar.openapi.yaml](./contracts/bimnet-sidecar.openapi.yaml) defines `/health` and `/predict_bimnet`.
- [contracts/runtime-options.md](./contracts/runtime-options.md) defines CLI/YAML/default precedence and expected option names.
- [quickstart.md](./quickstart.md) defines verification commands for sidecar health, prediction, runner auto-launch, dead endpoint fallback, and checksum validation.

**Post-design gate result**: PASS, with implementation required to update the mandated pipeline living docs when code changes are made.

## Complexity Tracking

No constitution violations are introduced. The YAML parser dependency is justified by the existing `config/pipeline_runtime.yaml` contract and avoids ad hoc parsing of structured config.
