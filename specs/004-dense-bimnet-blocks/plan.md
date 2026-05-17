# Implementation Plan: Dense BIM-Net Block Semantic Prior

**Branch**: `004-dense-bimnet-blocks` | **Date**: 2026-05-17 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/004-dense-bimnet-blocks/spec.md`

## Summary

Replace the current per-segment BIM-Net Tier-A path for architectural classes with dense fixed-resolution scene/block inference. The reduced cloud is partitioned into overlapping 1.92 m blocks sampled at 2 cm into 96 x 96 x 96 occupancy grids. The BIM-Net sidecar must expose dense per-voxel labels/confidences instead of only returning one pooled segment label. C# merges overlapping predictions through deterministic confidence-weighted voting, projects the merged semantic field back to points/segments, groups wall/floor/ceiling predictions into semantic architectural candidates, and routes low-confidence, unlabeled, clutter, deferred, and HVAC-like regions to the existing deterministic geometry/Tier-B path.

This feature is a replacement path for architectural classification when dense BIM-Net is enabled and available, but it must preserve the current Tier-B/offline fallback.

## Technical Context

**Language/Version**: C# `net10.0`; Python 3.11 sidecar runtime  
**Primary Dependencies**: Existing .NET projects, `System.Text.Json`, existing Python FastAPI/Torch BIM-Net sidecar  
**Storage**: Local output artifacts under the configured output directory; config under `config/`; ignored generated `.xyz`, `.csv`, and `.json` QA/intermediate files  
**Testing**: `dotnet build`; sidecar health/dense endpoint smoke tests; runner smoke tests with sidecar available/unavailable; S3DIS room QA artifact inspection  
**Target Platform**: Windows workstation, local/offline execution with optional local BIM-Net sidecar  
**Project Type**: Mixed .NET pipeline runner plus local Python inference sidecar  
**Performance Goals**: Preserve 2 cm physical voxel resolution; process larger scans by increasing block count rather than coarsening voxel size; log block count, occupied coverage, merge statistics, and elapsed dense-inference time for smoke runs; keep deterministic fallback available when dense inference is slow/unavailable
**Constraints**: BIM-Net input remains 96-cube occupancy; block size is 1.92 m; stride is 0.96 m; overlapping predictions use confidence-weighted voting; wall/floor/ceiling can become semantic candidates; door/window/stair stay QA/deferred labels; HVAC remains geometric; canonical architecture docs must be updated in the same change
**Scale/Scope**: Representative indoor rooms and larger scans divided into fixed-size overlapping blocks; no new model training; no final IFC/Revit element reconstruction in this feature beyond deterministic semantic candidate grouping, fragmentation reporting, and fallback routing

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Validate the feature against the active constitution:

- Deterministic execution boundaries: C# owns block generation, world-coordinate mapping, confidence-weighted merge, projection, wall/floor/ceiling candidate grouping, residual routing, and final classification handoff. Python sidecar owns dense BIM-Net inference behind a documented endpoint contract.
- Versioned handoff contracts: dense block request/response, world semantic field, residual routing, and fragmentation report contracts are documented in `specs/004-dense-bimnet-blocks/contracts/`.
- Fail-fast quality gates: invalid block configuration, malformed dense sidecar responses, impossible coordinates, or unsupported schema versions fail clearly or route to Tier-B according to contract.
- Canonical documentation: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated because classification behavior, sidecar API, artifacts, and handoff intent change.
- Local/offline-safe operation: if dense BIM-Net is unavailable or rejected, the current deterministic segmentation and Tier-B classifier remain runnable and produce labels.

**Initial gate result**: PASS, with canonical documentation and contracts required before implementation is complete.

## Project Structure

### Documentation (this feature)

```text
specs/004-dense-bimnet-blocks/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- dense-bimnet-sidecar-contract.md
|   |-- semantic-field-contract.md
|   `-- residual-routing-contract.md
`-- tasks.md
```

### Source Code (repository root)

```text
PointCloudEngine/
|-- Classification/
|   |-- BimNetBlockSemanticClassifier.cs
|   |-- DenseBlockGrid.cs
|   |-- DenseSemanticField.cs
|   |-- SemanticPredictionMerger.cs
|   `-- RuleBasedSegmentClassifier.cs
|-- IO/
|   |-- SegmentClassificationArtifactWriter.cs
|   `-- SemanticFieldArtifactWriter.cs
|-- Pipeline/
|   |-- PipelineConfig.cs
|   |-- PipelineContext.cs
|   `-- Stages/
|       `-- SegmentClassificationStage.cs

ml/
|-- bimnet_worker.py
`-- bimnet_model.py

config/
`-- pipeline_runtime.yaml

plans/
|-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
`-- Segmentation_and_TierB_Classification_Current_State.md
```

**Structure Decision**: Reuse the existing C# pipeline and FastAPI sidecar boundaries. Add dense block semantic inference as a classification subsystem rather than a new top-level application.

## Phase 0: Research

Completed in [research.md](./research.md). Key locked decisions:

- Keep BIM-Net 96-cube input shape and achieve 2 cm resolution via 1.92 m spatial blocks.
- Use 50% overlap, giving a 0.96 m stride.
- Add a new dense sidecar endpoint instead of changing the existing pooled `/predict_bimnet` contract.
- Merge overlapping predictions using confidence-weighted voting by class.
- Group wall, floor, and ceiling predictions into deterministic semantic architectural candidates before later BIM handoff.
- Preserve door, window, and stair dense predictions as QA/deferred labels rather than silently mapping them to Clutter or promoting them to final handoff classes.
- Route clutter, unlabeled, low-confidence, and HVAC-like regions to deterministic geometry/Tier-B.
- Treat dense BIM-Net as the primary architectural path when enabled/available, but preserve Tier-B fallback when unavailable/rejected.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md): scene block, dense prediction, semantic field, residual routing, and fragmentation report entities.
- [contracts/dense-bimnet-sidecar-contract.md](./contracts/dense-bimnet-sidecar-contract.md): dense endpoint request/response and failure semantics.
- [contracts/semantic-field-contract.md](./contracts/semantic-field-contract.md): merged world semantic field artifact contract.
- [contracts/residual-routing-contract.md](./contracts/residual-routing-contract.md): fallback routing and fragmentation report contract.
- [quickstart.md](./quickstart.md): build, sidecar, dense prediction, fallback, and QA inspection flows.

Agent context update completed: `AGENTS.md` Spec Kit marker now points to this plan.

**Post-design gate result**: PASS.

## Complexity Tracking

No constitution violations introduced. The additional dense sidecar endpoint is required because the existing `/predict_bimnet` endpoint deliberately pools dense logits into one segment label and cannot satisfy the dense per-voxel contract.
