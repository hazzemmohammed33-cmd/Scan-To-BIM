# Implementation Plan: Tier-A Segment Classification Handoff

**Branch**: `003-bimnet-segment-classifier` | **Date**: 2026-05-15 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/003-bimnet-segment-classifier/spec.md`

## Summary

Implement T3 hybrid segment classification by wiring `SegmentClassificationStage` to attempt Tier-A BIM-Net sidecar inference for eligible segments, then deterministically fall back to Tier-B rules when Tier-A is unavailable or rejected. Eligibility and fallback behavior are explicitly constrained: minimum 64 points, non-degenerate geometry, HVAC-candidate bypass, 5-second per-segment timeout, confidence threshold >= 0.75, unknown class ID rejection to Tier-B, and run-level Tier-A disablement after 3 consecutive failures/timeouts. Classification records must always include final label, provenance tier, and confidence metadata.

## Technical Context

**Language/Version**: C# `net10.0`; Python 3.11 sidecar runtime  
**Primary Dependencies**: Existing .NET projects, `System.Net.Http`, `System.Text.Json`; Python FastAPI sidecar in `ml/bimnet_worker.py`  
**Storage**: Local runtime artifacts in output directory (`*_preflight.json`, stage outputs); local YAML runtime config under `config/`  
**Testing**: `dotnet build`; runner smoke tests with sidecar available/unavailable; forced timeout/failure smoke tests; classification record inspection  
**Target Platform**: Windows workstation, offline-capable local execution  
**Project Type**: Mixed .NET pipeline runner + local Python inference sidecar  
**Performance Goals**: Keep classification stage bounded by a 5-second per-segment Tier-A timeout and preserve full pipeline completion through Tier-B fallback  
**Constraints**: Tier-A optional; Tier-B mandatory fallback; unknown or unsupported Tier-A classes must not leak into downstream labels; preflight path behavior follows clarified configured/unconfigured rules; update canonical architecture doc in same change  
**Scale/Scope**: Single run with per-segment routing over all PCA-derived segment features; no training or model architecture changes in T3

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Validate the feature against the active constitution:

- Deterministic execution boundaries: C# stage owns Tier-A/Tier-B routing and final record emission; sidecar remains a bounded external dependency over documented HTTP contracts.
- Versioned handoff contracts: sidecar request/response and classification-record provenance behavior are documented in `specs/003-bimnet-segment-classifier/contracts/`.
- Fail-fast quality gates: invalid configured preflight path fails fast; per-segment Tier-A faults degrade to Tier-B; repeated Tier-A faults trigger run-level disablement after 3 consecutive failures/timeouts.
- Canonical documentation: this feature changes classification behavior/configuration and must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` in the same change.
- Local/offline-safe operation: pipeline remains runnable without sidecar; Tier-B remains complete fallback path.

**Initial gate result**: PASS, with canonical documentation update required.

## Project Structure

### Documentation (this feature)

```text
specs/003-bimnet-segment-classifier/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- bimnet-predict-contract.md
|   `-- classification-provenance-contract.md
`-- tasks.md
```

### Source Code (repository root)

```text
PipelineRunner/
`-- Program.cs

PointCloudEngine/
|-- Classification/
|   |-- RuleBasedSegmentClassifier.cs
|   |-- SegmentClassification.cs
|   |-- BimNetLabelMapper.cs
|   |-- BimNetSegmentClassifier.cs
|   `-- SegmentLabel.cs
|-- Pipeline/
|   |-- PipelineConfig.cs
|   `-- Stages/
|       `-- SegmentClassificationStage.cs

ml/
`-- bimnet_worker.py

config/
`-- pipeline_runtime.yaml

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Reuse the existing pipeline and sidecar boundaries. T3 is a behavior/wiring enhancement in existing classes, not a new subsystem.

## Phase 0: Research

Completed in [research.md](./research.md). Key locked decisions:

- Tier-A timeout is fixed at 5 seconds per segment.
- Tier-A is disabled for the rest of a run after 3 consecutive failures/timeouts.
- Unknown Tier-A class IDs are treated as Tier-A rejection and rerouted to Tier-B.
- Unconfigured preflight path continues without preflight context; configured-but-invalid path fails fast.
- Tier-A eligibility requires at least 64 points and non-degenerate geometry; HVAC candidates bypass Tier-A.
- Unsupported door/window/stair outputs are mapped to `Clutter` in this sprint.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md): eligibility/routing state, sidecar prediction shape, and provenance record model.
- [contracts/bimnet-predict-contract.md](./contracts/bimnet-predict-contract.md): request/response, timeout, and failure semantics.
- [contracts/classification-provenance-contract.md](./contracts/classification-provenance-contract.md): final label/provenance/confidence invariants.
- [quickstart.md](./quickstart.md): build + smoke flows for sidecar-up, sidecar-down, timeout, and fallback behavior.

Agent context update completed: `AGENTS.md` Spec Kit marker now points to this plan.

**Post-design gate result**: PASS.

## Complexity Tracking

No constitution violations introduced.


