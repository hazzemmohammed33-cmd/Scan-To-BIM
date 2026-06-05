# Implementation Plan: Tune Geo-Model Integration Results

**Branch**: `010-tune-geo-model-results` | **Date**: 2026-06-05 | **Spec**: `specs/010-tune-geo-model-results/spec.md`
**Input**: Feature specification from `specs/010-tune-geo-model-results/spec.md`, existing Phase 0/1 artifacts, and the 2026-06-05 clarification about over-merged non-coplanar surfaces.

## Summary

Tune integrated geo-model classification so accepted RandLA evidence can relabel whole geometry segments without creating point-level blotchy boundaries, while preventing upstream region growing from merging adjacent non-coplanar surfaces into one segment. The implementation keeps deterministic fusion in `SegmentClassificationStage`, adds plane-offset/coplanarity compatibility to region growing with defaults of `5 deg` normal angle and `0.05 m` plane offset, preserves source/fusion provenance, and keeps Studio/API upload jobs aligned with the same runtime source of truth and artifact evidence.

## Technical Context

**Language/Version**: C#/.NET pipeline and API, React/TypeScript Studio UI, existing Python RandLA/preflight sidecars  
**Primary Dependencies**: Existing `PointCloudEngine`, `PipelineRunner`, ASP.NET API, Studio UI, xUnit/Vitest tests, local RandLA HTTP sidecar when available  
**Storage**: Local files/artifacts only (`*.xyz`, `*.csv`, `*.json`, YAML config); `.tmp/` remains disposable; Studio may use existing browser state  
**Testing**: `dotnet test` for focused engine/API tests, `npm test` and `npm run build` for Studio changes, optional `execution/run_classification_modes.ps1` smoke when Area 1 data and worker are available  
**Target Platform**: Local Windows workstation running the existing scan-to-BIM pipeline and Studio  
**Project Type**: CLI/pipeline engine plus backend API and Studio launch/review path  
**Performance Goals**: Keep segmentation/fusion deterministic and local; plane-offset checks must use already available point/normal/neighbor data and avoid adding external services  
**Constraints**: Geometry segment boundaries remain the integrated output boundary; RandLA point labels remain model-mode inspection only; sidecar unavailable must keep explicit deterministic fallback  
**Scale/Scope**: Existing Area 1 evidence rooms EC-001 through EC-009, focused synthetic regression samples for segmentation/fusion branches, and the existing Studio integrated-mode upload/review workflow

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- Deterministic execution boundaries: PASS. Runtime owners are `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`, `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`, `PointCloudEngine/Pipeline/PipelineConfig.cs`, `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`, `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`, and Studio request/diagnostic code. Validation commands are documented in `quickstart.md`.
- Versioned handoff contracts: PASS. Fusion provenance and segmentation gate behavior are documented in `contracts/geo-model-integration-policy-contract.md`; Studio/API launch parity remains documented in `contracts/studio-integrated-mode-contract.md`.
- Fail-fast quality gates: PASS. Invalid segmentation thresholds, RandLA thresholds, scan-quality preflight failures, and malformed/missing classification artifacts must fail with clear diagnostics or explicit unavailable status.
- Canonical documentation: REQUIRED. Implementation tasks must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` for new segmentation defaults/CLI/config behavior, integration precedence, artifact provenance, and validation intent.
- Local/offline-safe operation: PASS. Plane-compatible region growing is deterministic local C# logic. RandLA sidecar evidence remains optional; unavailable sidecar does not pretend model authority exists.
- Runtime source-of-truth defaults: PASS WITH REQUIRED IMPLEMENTATION CHECK. Defaults must reconcile code defaults, checked-in config, CLI/API/UI parsing, contract docs, quickstart commands, and smoke output. Required defaults are RandLA gates `0.50/0.55/0.60`, region normal angle `5 deg`, and region plane offset `0.05 m`.

Post-design re-check: PASS. Phase 0/1 artifacts keep deterministic owners, contract paths, validation commands, and canonical-doc obligations aligned. No constitution violations require Complexity Tracking entries.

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
|-- Segmentation/
|   |-- RegionGrowingSegmenter.cs
|   `-- RegionGrowingResult.cs
|-- Pipeline/
|   |-- PipelineConfig.cs
|   `-- Stages/
|       |-- RegionGrowingStage.cs
|       `-- SegmentClassificationStage.cs
`-- Classification/
    `-- RuleBasedSegmentClassifier.cs

PipelineRunner/
`-- Program.cs

PointCloudPipeline.Api/
`-- Jobs/
    |-- CreateJobRequest.cs
    `-- PipelineJobProcessor.cs

ScanToBim.Studio.Ui/
`-- src/
    |-- api/
    |-- state/
    |-- viewModels/
    `-- components/

config/
|-- pipeline_runtime.yaml
|-- scan_quality_thresholds.yaml
`-- scan_quality_thresholds_evaluation.yaml

tests/
`-- PointCloudPipeline.Tests/
    |-- Segmentation/
    `-- Pipeline/

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Use the existing mixed C# pipeline, API, Studio UI, config, and xUnit test structure. No new top-level folders or new runtime services are required.

## Phase 0: Research

Completed in `research.md`. Key decisions:

- Model priority uses runtime acceptance gates and preserves geo segment boundaries.
- Global class policy applies to affected labels rather than room-specific screenshot patches.
- Plane-offset compatibility belongs in region growing before segment-level RandLA aggregation.
- Studio upload jobs must share runtime defaults and submit explicit integrated-mode intent.
- UI diagnostics come from final classification/preflight artifacts, not XYZ color guessing.

## Phase 1: Design and Contracts

Completed artifacts:

- `data-model.md`
- `contracts/geo-model-integration-policy-contract.md`
- `contracts/studio-integrated-mode-contract.md`
- `quickstart.md`

## Implementation Ordering

1. Upstream segmentation guard: add plane-offset/coplanarity compatibility to region growing, defaults/config/CLI validation, effective-value logging, and focused segmentation tests.
2. Low-risk fusion policy: ensure accepted non-clutter RandLA labels for door, beam, column, wall, and window relabel whole geo segments only through configured gates; preserve floors from either source and reject geometry-only false door/window cases.
3. Studio/API runtime parity: map integrated-mode upload options to the same runtime source of truth for classification mode, RandLA endpoint/gates, scan-quality threshold profile, and artifact publication.
4. Diagnostics and provenance: expose final fusion evidence and preflight metrics through existing artifacts/API/UI surfaces without moving classification decisions into Studio.
5. Validation and docs: run focused build/test checks, optional Area 1 smoke if data/worker are available, and update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with defaults, stage behavior, contracts, and validation intent.

## Complexity Tracking

No constitution violations.
