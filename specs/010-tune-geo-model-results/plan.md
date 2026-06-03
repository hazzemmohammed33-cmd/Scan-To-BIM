# Implementation Plan: Tune Geo-Model Integration Results

**Branch**: `010-tune-geo-model-results` | **Date**: 2026-06-03 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/010-tune-geo-model-results/spec.md`

## Summary

This feature tunes final geo-model integration so accepted learned/model evidence controls global class policy for doors, beams, walls, and windows, while floor labels from either source are preserved. The implementation will adjust the deterministic C# final fusion stage, keep the existing runtime acceptance gate as the first authority, and add regression anchors for the observed Area 1 failures. If those anchors prove the current gate is too strict, the plan allows a validated, explicitly documented loosening toward model-favoring behavior for the affected classes only. The blind-covered window case stays review-first unless strong non-color boundary evidence supports completion.

## Technical Context

**Language/Version**: C# `net10.0`; existing local Python/RandLA sidecar remains unchanged  
**Primary Dependencies**: Existing `PointCloudEngine` classification/fusion classes, RandLA segment vote contracts, `System.Text.Json`, xUnit test project  
**Storage**: Local files only; `.tmp/` validation artifacts remain disposable and untracked  
**Testing**: `dotnet test` for focused fusion regressions; `dotnet build` for pipeline compile validation; optional Area 1 mode-run smoke checks when local data and learned worker are available  
**Target Platform**: Local Windows workstation with existing .NET SDK and local RandLA runtime  
**Project Type**: Mixed deterministic C# pipeline with local learned-evidence sidecar  
**Performance Goals**: No extra learned inference call; policy decisions run inside existing per-segment final fusion pass  
**Constraints**: Do not retrain RandLA; do not add cloud services; do not hard-code room-specific evidence cases; keep source/fusion provenance auditable; preserve learned-unavailable fallback semantics  
**Scale/Scope**: Global class-policy fusion adjustment for doors, beams, floors, walls, and windows, validated against EC-001 through EC-009 plus focused synthetic regression tests

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Deterministic execution boundaries**: PASS. `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` owns final label routing, conflict resolution, review fallback, and provenance. `PointCloudEngine/Classification/RandLaSegmentAggregator.cs` owns learned vote acceptance metadata. Tests in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs` validate the deterministic fusion behavior.
- **Versioned handoff contracts**: PASS with required update. Final classification artifacts already expose source, outcome, learned evidence, geometry plausibility, fallback, and evidence summary fields. The feature must update the feature contract and canonical architecture for new or changed `FusionOutcome`, review reason, and model-favoring loosened gate behavior if introduced.
- **Fail-fast quality gates**: PASS. Implementation must fail focused tests if source evidence, accepted-vote metadata, or expected fusion provenance is missing. Runtime prediction validation and segment-vote validation remain the upstream fail-fast guards.
- **Canonical documentation**: REQUIRED. This changes final integration behavior and possibly thresholds/label-routing defaults, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated in the implementation change.
- **Local/offline-safe operation**: PASS. Learned/model authority applies only when learned evidence is available and accepted. Geometry-only and learned-unavailable paths must remain explicit degraded/fallback behavior, not silently treated as accepted learned evidence.
- **Runtime source-of-truth defaults**: PASS with required verification. Existing runtime acceptance gates are the starting source of truth. Any loosening must identify code/config owner, CLI/config precedence impact, artifact impact, and regression evidence before it becomes active.
- **Analysis findings**: No `/speckit-analyze` findings exist yet because tasks are not generated at plan time. `/speckit-analyze` must run after `tasks.md` is created.

## Project Structure

### Documentation (this feature)

```text
specs/010-tune-geo-model-results/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   `-- geo-model-integration-policy-contract.md
|-- checklists/
|   `-- requirements.md
`-- tasks.md
```

### Source Code (repository root)

```text
PointCloudEngine/
|-- Classification/
|   |-- RandLaGeometryPlausibility.cs
|   |-- RandLaSegmentAggregator.cs
|   `-- SegmentClassification.cs
`-- Pipeline/
    `-- Stages/
        `-- SegmentClassificationStage.cs

tests/
`-- PointCloudPipeline.Tests/
    `-- Pipeline/
        `-- SegmentClassificationStageFusionTests.cs

config/
`-- pipeline_runtime.yaml

execution/
`-- run_classification_modes.ps1

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Reuse the existing final fusion stage, learned vote acceptance metadata, and focused fusion test suite. Do not introduce a new pipeline stage, learned endpoint, room-specific patch table, top-level documentation file, or new persisted artifact unless implementation proves an existing final classification field cannot carry the required provenance.

## Phase 0: Research Outputs

Research is captured in [research.md](./research.md). Key decisions:

- Use existing runtime acceptance gates first, with any model-favoring loosened gate treated as a validated fallback decision.
- Apply source-preference behavior as global class policy, using EC-001 through EC-009 as regression anchors.
- Implement policy in final fusion, not in the geometry classifier or learned worker.
- Preserve floors from either source before they fall through to clutter.
- Keep blind-covered window completion review-first unless strong non-color boundary support exists.

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): source classification, accepted learned/model evidence, conflict resolution policy, review reason, and evidence case anchor entities.
- [contracts/geo-model-integration-policy-contract.md](./contracts/geo-model-integration-policy-contract.md): final classification behavior, provenance, acceptance-gate handling, review-first window behavior, and validation requirements.
- [quickstart.md](./quickstart.md): focused tests, build validation, optional Area 1 smoke workflow, and git hygiene.

## Implementation Strategy

### Track A: Source-Policy Regression Tests

Add failing focused tests before behavior changes for:

- geometry-only door false positives becoming non-door when learned evidence does not support door
- accepted learned/model door labels surviving geometry misses
- accepted learned/model beam labels surviving geometry misses or geometry relabeling
- accepted model wall overriding geometry review-required
- geometry-only false window not overriding an accepted model wall
- floor labels from either source avoiding clutter fallback

### Track B: Fusion Policy Changes

Adjust `BuildFinalClassifications` so it:

- applies accepted model/learned votes globally for the affected classes through the existing runtime acceptance gate
- routes geometry-only door and false-window candidates away from final door/window when accepted learned evidence disagrees or does not support them
- keeps accepted model doors, beams, walls, and windows from being demoted by geometry review/fallback
- preserves floors from either source when the source passes the existing runtime acceptance gate
- records explicit source, `FusionOutcome`, `FallbackReason`, `GeometryPlausibilityStatus`, and `EvidenceSummary` values for policy decisions

### Track C: Occluded Window Review-First Handling

Keep existing anchor-constrained completion behavior conservative:

- use completion only with strong non-color boundary evidence
- otherwise produce review-required output with an occlusion reason for uncertain blind-covered spans
- do not promote by color evidence alone or proximity alone

### Track D: Docs And Runtime Source-of-Truth

Update contracts, quickstart, and canonical architecture with:

- class-policy precedence rules
- accepted gate and optional loosened-gate decision path
- final artifact provenance expectations
- validation commands and evidence-case smoke guidance

## Validation

1. `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests`
2. `dotnet build .\PipelineRunner\PipelineRunner.csproj`
3. Optional evidence smoke run when local Area 1 data and learned worker are available:
   `.\execution\run_classification_modes.ps1 -Area Area_1 -Rooms conferenceRoom_1,conferenceRoom_2,hallway_1,hallway_2,hallway_4,hallway_5,office_1,office_10`
4. `git status --short` to confirm generated `.tmp/`, nested RandLA checkout, checkpoint, and visualization artifacts are not staged.
5. `/speckit-analyze` after `tasks.md` exists and before implementation.

## Constitution Check - Post-Design

- **Deterministic execution boundaries**: PASS. All final policy changes stay in deterministic C# fusion with tests.
- **Versioned handoff contracts**: PASS. The feature contract documents final classification field semantics; no learned worker response schema change is planned.
- **Fail-fast quality gates**: PASS. Missing or malformed learned predictions continue to reject learned evidence; tests and optional smoke output validate final label routing.
- **Canonical documentation**: PASS with required implementation task. Master architecture update is part of the generated task list.
- **Local/offline-safe operation**: PASS. No external dependency is introduced; geometry-only and learned-unavailable fallbacks remain explicit.
- **Runtime source-of-truth defaults**: PASS with required implementation task. Existing gates remain authoritative unless a validated, documented loosened gate is introduced for affected classes.

## Complexity Tracking

No constitution violations are required.
