# Implementation Plan: RandLA Geometric Fusion

**Branch**: `007-randla-geometric-fusion` | **Date**: 2026-05-28 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/007-randla-geometric-fusion/spec.md`

## Summary

This feature turns RandLA from a direct segment-label authority into scene-level learned evidence that is aggregated onto the existing deterministic geometric segments. The final classifier will keep reduced-scene point identity as the segment-voting source of truth, accept learned labels only when coverage, vote, confidence, and geometry plausibility gates pass, and otherwise fall back to deterministic Tier-B geometry with explicit provenance.

The current repository already has a RandLA scene request path and basic point-to-segment aggregation from feature 006. The 007 implementation will harden that path into a named fusion policy: moderate default thresholds (`0.50` coverage, `0.60` winning vote ratio, `0.70` mean confidence), richer learned evidence summaries, geometry plausibility checks before learned acceptance, board completion seeded by raw RandLA board evidence, restored beam/column geometric rules, furniture categories preserved as raw learned provenance rather than final labels, official-style RandLA observation artifacts for `office_1` plus one configurable second representative room, explicit observation identity CLI arguments, a dedicated xUnit .NET test project, and source-of-truth reconciliation across code, config, docs, CLI, tests, and validation reports.

## Technical Context

**Language/Version**: C# `net10.0`; Python `3.7` for TensorFlow 1.x RandLA observation/inference; Python sidecar environment remains separate from the TF1 runtime  
**Primary Dependencies**: Existing .NET pipeline types; `System.Text.Json`; xUnit in `tests/PointCloudPipeline.Tests`; local FastAPI RandLA worker; TensorFlow `1.15.0`, `numpy`, `scipy`, `scikit-learn`, `protobuf` in `randla-tf1`; existing official RandLA reference checkout under `tmp/randla_official_reference/RandLA-Net`  
**Storage**: Local files only; scene bundle artifacts, classification CSV/JSON, `.tmp/` observation outputs, `ml/artifacts/` smoke outputs, ignored checkpoint binaries under `Trained Model/RandLA-Net`  
**Testing**: `dotnet build PipelineRunner/PipelineRunner.csproj`; xUnit tests under `tests/PointCloudPipeline.Tests`; Python `py_compile`; checkpoint restore probe before observation; RandLA official-style observation smoke for `office_1` plus one configurable second representative room; worker-contract official-style scene prediction smoke; pipeline run with worker available; pipeline run with worker unavailable  
**Target Platform**: Local Windows workstation with .NET SDK and Miniconda  
**Project Type**: Mixed deterministic C# pipeline plus local Python sidecar and offline observation scripts  
**Performance Goals**: One scene-level learned request per classified run; per-segment aggregation over all reduced-scene segments; no manual steps required after artifacts exist; fallback run completes when learned inference is unavailable  
**Constraints**: Offline-safe operation; no cloud services; no model retraining; final classification remains per existing segment; learned predictions never bypass deterministic validation; runtime TF1 worker predictions must use official-style S3DIS 0.04m subcloud inference and deterministic voxel-membership projection rather than the legacy raw multi-block diagnostic path; generated observation outputs remain disposable  
**Scale/Scope**: `office_1` plus one configurable second representative S3DIS-style room for observation; reduced-scene bundles sized by existing density reduction and `randla_max_points_per_pass`; all segments produced by region growing in a classified run

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- **Deterministic execution boundaries**: PASS. C# owns final segment aggregation, geometry plausibility validation, fusion decisions, fallback, and artifact writing. Python owns bounded RandLA observation/inference scripts and worker response contracts. Validation commands are required in quickstart and tasks.
- **Versioned handoff contracts**: PASS with required updates. Contracts are needed for scene prediction, learned segment evidence, fusion policy thresholds, final classification records, observation artifacts, and validation outputs. JSON artifacts that become durable handoffs must include `schema_version`.
- **Fail-fast quality gates**: PASS with required implementation gates. Missing segment assignments, mismatched point counts, unmappable label spaces, duplicate point indices, non-finite confidences, impossible threshold values, incompatible schemas, and failed checkpoint restore validation must reject learned evidence or observation before misleading output.
- **Canonical documentation**: REQUIRED. The feature changes label routing, thresholds, artifacts, observation workflow, and validation structure, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated in the same implementation change.
- **Local/offline-safe operation**: PASS. All inference and observation paths remain local. Checkpoints and generated artifacts stay untracked. Tier-B deterministic fallback remains the shippable path.
- **Runtime source-of-truth defaults**: PASS with implementation follow-up. The spec clarifies initial defaults as `coverage=0.50`, `winning_vote=0.60`, `mean_confidence=0.70`; current checked-in config/code defaults are `0.60`, `0.50`, `0.50`. Implementation must reconcile `PipelineConfig.cs`, `config/pipeline_runtime.yaml`, CLI examples, contracts, canonical docs, .NET test expectations, and smoke output.

**Current gate result**: PASS for planning. The runtime-default mismatch, explicit observation identity flags, and missing xUnit test project are implementation tasks, not planning blockers, because the clarified spec now states the target defaults, CLI behavior, and validation harness.

## Project Structure

### Documentation (this feature)

```text
specs/007-randla-geometric-fusion/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- randla-observation-contract.md
|   |-- segment-fusion-contract.md
|   `-- runtime-defaults-contract.md
|-- checklists/
|   `-- requirements.md
`-- tasks.md
```

### Source Code (repository root)

```text
PointCloudEngine/
|-- Classification/
|   |-- RandLaLabelMapper.cs
|   |-- RandLaSceneClassifier.cs
|   |-- RandLaScenePrediction.cs
|   |-- RandLaSegmentAggregator.cs
|   |-- RandLaGeometryPlausibility.cs
|   |-- RuleBasedSegmentClassifier.cs
|   `-- SegmentClassification.cs
|-- IO/
|   |-- SceneInteropArtifactWriter.cs
|   |-- SegmentClassificationArtifactWriter.cs
|   `-- SemanticFieldArtifactWriter.cs
`-- Pipeline/
    |-- PipelineConfig.cs
    |-- PipelineContext.cs
    `-- Stages/
        |-- RegionGrowingStage.cs
        `-- SegmentClassificationStage.cs

PipelineRunner/
`-- Program.cs

config/
|-- pipeline_runtime.yaml
`-- geometric_rules.yaml

ml/
|-- randla_worker.py
|-- randla_official_s3dis_observe.py
|-- randla_multiblock_room_infer.py
|-- randla_phase5_scene_packager.py
`-- README.md

tests/
|-- PointCloudPipeline.Tests/
|   |-- Classification/
|   |-- Pipeline/
|   `-- IO/
`-- ml/
```

**Structure Decision**: Continue the existing mixed C# + Python architecture. Do not introduce a new model-serving shape. C# remains the owner of final segment labels; Python remains a learned-evidence producer and observation runtime. C# classifier, fusion, artifact, and fallback behavior will be validated in a dedicated xUnit .NET test project under `tests/PointCloudPipeline.Tests`.

## Phase 0: Research Outputs

Research is captured in [research.md](./research.md). Key decisions:

- Keep RandLA scene-level and aggregate onto reduced-scene segments.
- Use moderate initial learned-evidence thresholds: `0.50` coverage, `0.60` vote ratio, `0.70` mean confidence.
- Add geometry plausibility as a separate gate before learned evidence can correct weak geometry.
- Restore deterministic beam and column geometric classifier rules so learned beam/column evidence can be fused with explicit geometric support checks and geometric segment boundaries.
- Preserve raw RandLA furniture categories in learned provenance while keeping final project labels conservative (`Clutter` or `ReviewRequired`) until furniture labels are explicitly added.
- Add board completion as a deterministic post-fusion refinement: raw RandLA `board` evidence can seed a rectangular wall-mounted region, and geometry fills gaps or incomplete board extents for review.
- Reuse official-style S3DIS preprocessing and deterministic voxel-membership projection inside the runtime sidecar contract so worker point boundaries match the sharp standalone observation path without nearest-centroid cross-surface blur.
- Require `office_1` as the fixed observation baseline plus one configurable second representative room before fusion authority is finalized.
- Require explicit `--room-id` and `--observation-role` arguments for RandLA-only observation commands.
- Create a dedicated xUnit .NET test project for classifier, fusion, artifact, and pipeline fallback behavior.
- Reconcile runtime defaults before implementation is considered complete.

## Phase 1: Design Outputs

- [data-model.md](./data-model.md): entities, fields, validation rules, and state transitions for scene prediction, learned segment evidence, fusion policy, final classification, observation summaries, validation harness, and degraded operation.
- [contracts/randla-observation-contract.md](./contracts/randla-observation-contract.md): observation input/output contract for RandLA-only room evaluation and the two-room observation gate.
- [contracts/segment-fusion-contract.md](./contracts/segment-fusion-contract.md): segment evidence and final classification artifact contract.
- [contracts/runtime-defaults-contract.md](./contracts/runtime-defaults-contract.md): source-of-truth default and precedence contract for thresholds and routing.
- [quickstart.md](./quickstart.md): commands for checkpoint restore validation, observation, source-of-truth checks, xUnit tests, worker-on classification, worker-off fallback, and validation artifacts.

## Implementation Strategy

### Track A: Observation Baseline

Use `ml/randla_official_s3dis_observe.py` to produce RandLA-only room observation artifacts when annotation folders are available. Observation labels may be used for evaluation metrics but must not be model input features. Store generated outputs under `.tmp/` or `ml/artifacts/` and keep them untracked. The observation gate requires `office_1` plus one configurable second representative room, and both room identities and roles must be passed explicitly via `--room-id` and `--observation-role` and preserved in observation summaries.

### Track B: Segment Evidence Aggregation

Extend `RandLaSegmentAggregator` so every segment receives a learned evidence summary even when rejected. The summary must include coverage, winning raw class, mapped label, vote ratio, mean confidence, top competing classes, checkpoint identity, and status. Aggregation uses reduced-scene points with existing `ReducedPointSegmentAssignments`.

The worker-side `custom_tf1_xyzrgb_bridge` must produce those point predictions via the official-style S3DIS loop: build a 0.04m subcloud from the RGB scene bundle, run the official spatial sampling/voting graph, then project predictions back to every requested worker scene point through the original point-to-voxel membership. The older raw multi-block bridge remains useful for diagnostics, but it is not the default source for production fusion boundaries.

### Track C: Geometry Plausibility Gate

Add a deterministic plausibility check between learned evidence and final label selection. Learned evidence can correct weak geometric classification only when:

1. learned coverage, winning vote ratio, and confidence pass effective thresholds
2. the learned class maps into the project vocabulary
3. deterministic geometry marks the learned label physically plausible for the segment

If plausibility fails, final classification uses geometry fallback or review-required according to the fusion policy.

Beam and column must be restored as deterministic geometric classifier labels. RandLA evidence for beam or column may improve semantics, but the final segment extent and acceptance must be checked against geometric support rather than raw learned boundaries.

Furniture remains learned-owned for semantics but not for final project labels. Raw RandLA `table`, `chair`, `sofa`, and `bookcase` categories are preserved in provenance and artifacts while the final label remains `Clutter` or `ReviewRequired`.

Board is handled as a special learned-seeded geometry completion case. Raw RandLA `board` evidence may identify a partial board region; deterministic geometry should use rectangularity and wall-plane association to fill gaps or incomplete board extents before review/export.

### Track D: Final Artifact Provenance

Extend final classification CSV/JSON records to expose learned evidence, geometry evidence, decision outcome, effective thresholds, checkpoint identity, and rejection/fallback reason. Existing artifact names may remain, but schema/version fields must make contract changes explicit.

### Track E: Runtime Defaults Reconciliation

Update source-of-truth defaults and examples to match clarified thresholds:

- coverage ratio: `0.50`
- winning vote ratio: `0.60`
- mean confidence: `0.70`

Verify these values in code defaults, `config/pipeline_runtime.yaml`, CLI help/examples, contracts, canonical docs, xUnit tests, and a smoke run artifact.

### Track F: Validation Harness

Create `tests/PointCloudPipeline.Tests` as the dedicated xUnit .NET test project for classifier, fusion, artifact, threshold precedence, and fallback behavior. Build and smoke runs remain required, but they are not sufficient validation for this feature because final label routing and artifact contracts are changing.

## Constitution Check - Post-Design

- **Deterministic execution boundaries**: PASS. All final decisions remain in deterministic C# logic; Python outputs learned point evidence and observation artifacts only.
- **Versioned handoff contracts**: PASS. Contracts are planned for observation, segment fusion, and runtime defaults; data model identifies schema fields and validation rules.
- **Fail-fast quality gates**: PASS. Invalid learned evidence is rejected before final labels; checkpoint restore validation is required before observation; degraded learned-unavailable mode is explicitly specified.
- **Canonical documentation**: PASS with required task. The plan includes canonical architecture updates for changed thresholds, fusion routing, artifacts, observation path, validation project, and fallback behavior.
- **Local/offline-safe operation**: PASS. The worker-off quickstart validates deterministic fallback.
- **Runtime source-of-truth defaults**: PASS with required task. Mismatch is identified and must be reconciled during implementation, including xUnit test expectations in `tests/PointCloudPipeline.Tests`.

## Complexity Tracking

No constitution violations are required. The design uses the existing architecture and adds contracts/provenance around the current RandLA seam instead of introducing a new service or training workflow.
