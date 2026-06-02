# Implementation Plan: Window Anchor Completion

**Branch**: `009-window-anchor-completion` | **Date**: 2026-06-02 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/009-window-anchor-completion/spec.md`

## Summary

This feature adds conservative window extent completion for scans where blinds or occlusion hide part of a window. The final fusion path will allow a non-window fragment to become `Window` only when validated learned window evidence anchors the window and deterministic geometry shows a touching vertical opening boundary or wall-plane offset cue in the same plausible window envelope. Proximity alone remains insufficient.

## Technical Context

**Language/Version**: C# `net10.0`; existing local Python/RandLA sidecar remains unchanged  
**Primary Dependencies**: Existing `PointCloudEngine`, RandLA prediction aggregation contracts, `System.Text.Json`, xUnit test project  
**Storage**: Local files only; `.tmp/` validation artifacts remain disposable and untracked  
**Testing**: `dotnet build`; focused xUnit tests in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`; optional conference 1 smoke run when learned worker/data are available  
**Target Platform**: Local Windows workstation with existing .NET SDK and local RandLA runtime  
**Project Type**: Mixed deterministic C# pipeline with local learned-evidence sidecar  
**Performance Goals**: No extra learned inference call; completion operates over existing segment features and votes during fusion  
**Constraints**: Do not retrain RandLA; do not promote by proximity alone; preserve geometry-only fallback; keep final outputs segment-based and auditable  
**Scale/Scope**: One conservative fusion enhancement plus tests, contracts, quickstart, and canonical architecture documentation

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Deterministic execution boundaries**: PASS. The learned worker remains only an evidence producer. C# fusion owns final label completion, gating, provenance, artifact writing, and validation.
- **Versioned handoff contracts**: PASS with required update. No worker response schema changes are needed; final classification artifacts must document the new completion `FusionOutcome`, source, and evidence summary.
- **Fail-fast quality gates**: PASS. Completion is prevented when anchor evidence is weak, learned evidence is unavailable, adjacency is missing, geometry is not vertical/plausible, or candidate extents exceed the window envelope.
- **Canonical documentation**: REQUIRED. This changes final window fusion behavior, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must describe anchor-constrained completion and clarify that proximity alone still cannot promote non-window fragments.
- **Local/offline-safe operation**: PASS. Geometry-only mode and learned-unavailable fallback continue to work; no cloud service or paid inference is introduced.
- **Runtime source-of-truth defaults**: PASS. The implementation should reuse existing window/opening thresholds where possible and document any threshold behavior in code/config/docs/tests. No new CLI defaults are planned.

## Project Structure

### Documentation (this feature)

```text
specs/009-window-anchor-completion/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   `-- window-anchor-completion-contract.md
|-- checklists/
|   `-- requirements.md
`-- tasks.md
```

### Source Code (repository root)

```text
PointCloudEngine/
|-- Classification/
|   `-- SegmentClassification.cs
`-- Pipeline/
    `-- Stages/
        `-- SegmentClassificationStage.cs

tests/
`-- PointCloudPipeline.Tests/
    `-- Pipeline/
        `-- SegmentClassificationStageFusionTests.cs

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Reuse the existing fusion stage and artifact contract. Do not introduce a new segmentation stage, learned endpoint, projection artifact, or top-level documentation file.

## Phase 0: Research Outputs

Research is captured in [research.md](./research.md). Key decisions:

- Use anchor-constrained completion, not global window expansion.
- Reuse existing window/opening thresholds instead of adding new CLI/config knobs.
- Implement completion during final fusion so learned evidence, Tier-B labels, and segment geometry are available together.
- Record provenance as completion-specific rather than direct learned authority.
- Validate with targeted unit tests and an optional conference 1 smoke command.

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): learned window anchor, completion candidate fragment, opening boundary cue, completed extent, and completion provenance.
- [contracts/window-anchor-completion-contract.md](./contracts/window-anchor-completion-contract.md): final label/provenance behavior for completed fragments and negative candidates.
- [quickstart.md](./quickstart.md): focused tests, build validation, and conference 1 smoke workflow.

## Implementation Strategy

### Track A: Regression Tests

Add tests that prove:

- a wall/finish/review fragment touching a learned window anchor can be completed when geometry is vertical and plausible
- a nearby fragment without touching/overlap or without plausible geometry is not promoted
- geometry-only or learned-unavailable paths do not use anchor completion
- completed fragments expose completion-specific source/outcome/evidence fields

### Track B: Fusion Rule

Add a deterministic completion check after learned votes and existing geometry-window-near-anchor handling, before final Tier-B fallback. The check should:

- require existing RandLA window anchors from accepted or strong soft window evidence
- reject the anchor segment itself and any candidate already handled as a direct window
- require verticality, planarity, height/width/sill/area bounds compatible with existing window thresholds
- require side-touching or near-touching bounding-box adjacency plus vertical overlap with the learned anchor
- require enough geometric support to distinguish an opening boundary/offset continuation from plain proximity

### Track C: Provenance And Docs

Use explicit provenance such as:

- `Source = "fusion"`
- `FusionOutcome = "randla_window_anchor_geometry_completion"`
- `GeometryPlausibilityStatus = "plausible_window_anchor_completion"`
- `EvidenceSummary` naming anchor distance, overlap, and threshold-driven reason

Update the canonical architecture and feature contract after behavior is implemented.

## Validation

1. `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests`
2. `dotnet build .\PipelineRunner\PipelineRunner.csproj`
3. Optional conference 1 integration run when the local RandLA worker and input data are available.
4. `git status --short` to confirm generated `.tmp/` artifacts are not staged.

## Constitution Check - Post-Design

- **Deterministic execution boundaries**: PASS. Completion stays inside deterministic final fusion.
- **Versioned handoff contracts**: PASS. Contract documents final classification fields; no worker schema changes.
- **Fail-fast quality gates**: PASS. Completion requires anchor evidence plus deterministic geometry support.
- **Canonical documentation**: PASS with required implementation task. Master architecture update is part of the task list.
- **Local/offline-safe operation**: PASS. No external dependency is introduced and fallback remains valid.
- **Runtime source-of-truth defaults**: PASS. Existing thresholds remain the source of truth unless implementation proves a documented adjustment is required.

## Complexity Tracking

No constitution violations are required.
