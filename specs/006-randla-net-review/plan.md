# Implementation Plan: RandLA-Net Review, Custom Bridge, and Pipeline Integration

**Branch**: `006-randla-net-review` | **Date**: 2026-05-24 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/006-randla-net-review/spec.md`

## Summary

This feature is no longer only a proposal. The main RandLA integration path has been implemented and validated across seven phases:

1. strict `office_1.txt` reader
2. deterministic `XYZRGB` feature contract preparation
3. offline RandLA hierarchical input builder
4. offline TensorFlow 1.x checkpoint inference
5. point-indexed scene prediction packaging
6. worker integration behind `POST /predict_randla`
7. RGB-enabled C# export plus end-to-end pipeline validation

The purpose of this refreshed plan is to organize the completed work and define the remaining productionization tracks in one place so the branch can be continued without relying on chat history.

## Current Status Snapshot

### Implemented and validated

- Scene-level RandLA request path replaced the active BIM-Net per-segment voxel seam.
- Reduced-cloud point order is the canonical identity bridge from C# to Python and back.
- Point-to-segment assignment is preserved through region growing and reused during semantic aggregation.
- The worker supports:
  - `experimental_geometry_bridge`
  - `custom_tf1_xyzrgb_bridge`
- A custom offline bridge now supports:
  - strict `office_1.txt` parsing
  - deterministic `XYZRGB` feature preparation
  - RandLA hierarchy generation
  - TensorFlow 1.x checkpoint restore/inference
  - multi-block room coverage
  - worker-contract packaging
- The C# scene export can emit `scene.xyz`, `scene.rgb.csv`, and `scene.metadata.json`.
- End-to-end validation succeeded on `office_1` with the custom TF1 backend and RGB-enabled bundle export.

### Still open

- default backend promotion and runtime defaults
- worker auto-launch environment propagation strategy
- scan-quality threshold tuning for learned evaluation runs
- multi-block coverage tuning for broader room coverage
- broader validation across additional rooms/scenes
- final stale-wording cleanup in docs/config where needed

## Technical Context

**Language/Version**: C# `net10.0`; Python `3.11`; TensorFlow 1.x runtime inside a dedicated Conda environment  
**Primary Dependencies**: `.NET` `System.Net.Http`, `System.Text.Json`; Python `fastapi==0.110.0`, `pydantic`, `uvicorn`, `numpy`, `scipy` (`cKDTree`), TensorFlow 1.x-compatible runtime in `randla-tf1`  
**Storage**: local files only; `scene.xyz`, `scene.rgb.csv`, `scene.metadata.json`, `ml/artifacts/`, `.tmp/` validation folders  
**Testing**: `dotnet build`, Python `py_compile`, worker `GET /health`, offline phase-3/4/5 commands, multi-block inference command, end-to-end pipeline smoke runs  
**Target Platform**: local Windows workstation with Miniconda, .NET SDK, and local file-based execution  
**Project Type**: mixed deterministic C# pipeline plus local Python sidecar and offline helper scripts  
**Performance Goals**: one scene-level learned request per run; deterministic fallback when learned evidence is rejected; one merged point prediction set per scene; practical local runtime on workstation hardware  
**Constraints**: offline-safe operation; no switch to upstream S3DIS runtime path; no dependency on the C++ helper-module path; preserve existing pipeline stages and Tier-B fallback; keep generated `.tmp/` artifacts disposable  
**Scale/Scope**: reduced scenes up to local worker limits; multi-block coverage over large rooms; segment-level aggregation over all discovered segments

## Libraries and Runtimes Used

### C# runtime

- `System.Net.Http` for sidecar calls
- `System.Text.Json` for request/response and artifact serialization
- existing point-cloud pipeline code in `PointCloudEngine/`

### Python runtime for the worker (`scan2bim`)

- `fastapi`
- `pydantic`
- `uvicorn`

### Python runtime for offline RandLA restore/inference (`randla-tf1`)

- TensorFlow 1.x-compatible stack
- `numpy`
- `scipy`

### Why two Python environments exist

- `scan2bim` hosts the FastAPI worker and general sidecar utilities
- `randla-tf1` is isolated for checkpoint restore and TF1-specific inference compatibility

## System Requirements

- Windows workstation
- Miniconda installed at `C:\Users\KTS\miniconda3`
- `scan2bim` Conda environment for the FastAPI worker
- `randla-tf1` Conda environment for TensorFlow 1.x checkpoint inference
- .NET SDK capable of building `net10.0`
- local access to `Trained Model/RandLA-Net/Area_*`
- enough disk space for `.tmp/` and `ml/artifacts/` validation outputs

## Constitution Check

*GATE: Must pass before any remaining hardening work proceeds. Re-check after any config/default promotion work.*

- **Deterministic execution boundaries**: C# owns scene export, point assignment preservation, aggregation, provenance, fallback, and runner orchestration. Python owns bounded worker contracts and offline bridge execution.
- **Versioned handoff contracts**: scene bundle files, worker request/response shape, checkpoint identity, and segment provenance remain explicit contracts.
- **Fail-fast quality gates**: invalid checkpoint bundles, malformed scene bundle files, non-finite confidences, missing rows, and worker failures stop learned acceptance and fall back safely.
- **Canonical documentation**: this feature changes active runtime behavior and therefore must keep `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` aligned.
- **Local/offline-safe operation**: all validated paths stay local; Tier-B preserves a shippable fallback path; generated artifacts remain disposable.

**Current gate result**: PASS, with remaining hardening work required to keep defaults, docs, and validation evidence aligned.

## Project Structure

### Documentation (this feature)

```text
specs/006-randla-net-review/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- randla-predict-contract.md
|   `-- randla-segment-aggregation-contract.md
|-- tasks.md
`-- Implementation Plans/
    |-- Custom Bridge From office_1.txt To RandLA Sidecar Workflow.md
    |-- RandLA Implemenation Plan.md
    `-- ...
```

### Source Code (repository root)

```text
PipelineRunner/
`-- Program.cs

PointCloudEngine/
|-- Classification/
|   |-- RandLaLabelMapper.cs
|   |-- RandLaSceneClassifier.cs
|   |-- RandLaScenePrediction.cs
|   |-- RandLaSegmentAggregator.cs
|   |-- RuleBasedSegmentClassifier.cs
|   `-- SegmentClassification.cs
|-- Filters/
|   `-- VoxelGridFilter.cs
|-- IO/
|   |-- SceneInteropArtifactWriter.cs
|   `-- XyzFileHandler.cs
|-- Models/
|   `-- PointCloud.cs
`-- Pipeline/
    |-- PipelineConfig.cs
    |-- PipelineContext.cs
    `-- Stages/
        |-- RegionGrowingStage.cs
        `-- SegmentClassificationStage.cs

ml/
|-- randla_worker.py
|-- randla_custom_bridge.py
|-- randla_phase3_builder.py
|-- randla_phase4_tf1_inspect.py
|-- randla_phase4_tf1_infer.py
|-- randla_phase5_scene_packager.py
|-- randla_multiblock_room_infer.py
|-- README.md
`-- artifacts/

config/
|-- pipeline_runtime.yaml
`-- scan_quality_thresholds.yaml
```

**Structure Decision**: Keep the existing mixed C# + Python architecture, but document the custom offline bridge and the worker seam as first-class parts of the feature instead of treating them as temporary experiments.

## Workflow Overview

### High-level runtime workflow

1. `ReadPointCloudStage` loads the scene.
2. `DensityReductionStage` builds the reduced cloud.
3. `ScanQualityPreflightStage` optionally evaluates reduced-cloud quality.
4. `NormalEstimationStage` and optional DBSCAN run unchanged.
5. `RegionGrowingStage` segments the reduced cloud and preserves point-to-segment assignment.
6. `PcaFeatureExtractionStage` prepares Tier-B descriptors.
7. `SegmentClassificationStage` exports one reduced-scene bundle.
8. `RandLaSceneClassifier` sends one request to `ml/randla_worker.py`.
9. `randla_worker.py` selects a backend and returns point-wise predictions.
10. `RandLaSegmentAggregator` maps point evidence back to segments.
11. Accepted learned votes become final segment labels; rejected evidence falls back to Tier-B.

### Custom bridge workflow

1. Strictly read `office_1.txt`
2. Build deterministic `XYZRGB` features
3. Build RandLA hierarchical tensors
4. Restore and run TF1 checkpoint
5. Package worker-contract scene predictions
6. Extend from single-block to multi-block coverage
7. Surface the validated path behind the worker seam

## Phase Map

### Phase 1: Strict `office_1.txt` reader

**Purpose**: Freeze the raw room input contract.  
**Primary inputs**: `office_1.txt` with `x y z r g b` rows  
**Primary outputs**: validated room matrix and XYZ/RGB arrays  
**Key file**: `ml/randla_custom_bridge.py`

### Phase 2: `XYZRGB` feature contract preparation

**Purpose**: Emit deterministic `float32 [x, y, z, r, g, b]` features for the checkpoint path.  
**Primary inputs**: validated room matrix  
**Primary outputs**: normalized features and identity metadata  
**Key file**: `ml/randla_custom_bridge.py`

### Phase 3: RandLA hierarchy builder

**Purpose**: Build the neighborhood and hierarchy tensors the model actually expects.  
**Primary inputs**: phase-2 feature output  
**Primary outputs**: `xyz`, `neigh_idx`, `sub_idx`, `interp_idx`, block metadata  
**Key file**: `ml/randla_phase3_builder.py`

### Phase 4: Offline TF1 checkpoint inference

**Purpose**: Prove the checkpoint accepts the custom feed path.  
**Primary inputs**: phase-3 `.npz` hierarchy artifact plus checkpoint bundle  
**Primary outputs**: logits/probabilities/class IDs/confidences  
**Key files**: `ml/randla_phase4_tf1_inspect.py`, `ml/randla_phase4_tf1_infer.py`

### Phase 5: Point-indexed packaging

**Purpose**: Reattach predictions to original point identity and shape them like the worker contract.  
**Primary inputs**: phase-4 outputs and source room point indices  
**Primary outputs**: worker-contract scene prediction JSON and summary  
**Key file**: `ml/randla_phase5_scene_packager.py`

### Phase 5 Extension: Multi-block coverage

**Purpose**: Move beyond single-block partial coverage to broader room coverage.  
**Primary inputs**: original room, checkpoint, bridge config  
**Primary outputs**: merged point predictions with multi-block coverage statistics  
**Key file**: `ml/randla_multiblock_room_infer.py`

### Phase 6: Worker integration

**Purpose**: Put the validated bridge behind `POST /predict_randla`.  
**Primary inputs**: scene bundle and worker runtime env vars  
**Primary outputs**: worker-contract response for the pipeline  
**Key file**: `ml/randla_worker.py`

### Phase 7: RGB-enabled C# export and end-to-end validation

**Purpose**: Drive the validated worker path from the real pipeline seam.  
**Primary inputs**: reduced cloud, optional RGB, worker endpoint  
**Primary outputs**: scene bundle files, learned segment classifications, final provenance artifacts  
**Key files**:
- `PointCloudEngine/Models/PointCloud.cs`
- `PointCloudEngine/IO/XyzFileHandler.cs`
- `PointCloudEngine/Filters/VoxelGridFilter.cs`
- `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`

## Dependencies and Execution Graph

### Completed dependency chain

- Phase 1 -> Phase 2 -> Phase 3 -> Phase 4 -> Phase 5 -> Phase 6 -> Phase 7

### Why this order mattered

- Phase 1 and 2 froze the raw data contract.
- Phase 3 recreated the model’s true feed shape.
- Phase 4 proved the checkpoint could run.
- Phase 5 made the output usable by the current pipeline.
- Phase 6 exposed the working path through the existing sidecar contract.
- Phase 7 removed the RGB export blocker and proved the full pipeline seam.

## Test Inputs and Validation Artifacts

### Primary test input

- `Test Data Stanford for RandLA/Stanford Scene from Noran/office_1.txt`

### Offline validation artifacts

- `ml/artifacts/office_1_phase3_summary.json`
- `ml/artifacts/office_1_phase4_summary.json`
- `ml/artifacts/office_1_phase5_summary.json`
- `ml/artifacts/office_1_multiblock_run_summary.json`
- `ml/artifacts/office_1_multiblock_scene_summary.json`

### End-to-end pipeline validation artifacts

- `.tmp/phase7_full_run_relaxed_v2/office_1_scene_bundle/scene.xyz`
- `.tmp/phase7_full_run_relaxed_v2/office_1_scene_bundle/scene.rgb.csv`
- `.tmp/phase7_full_run_relaxed_v2/office_1_scene_bundle/scene.metadata.json`
- `.tmp/phase7_full_run_relaxed_v2/office_1_segment_classifications.csv`
- `.tmp/phase7_full_run_relaxed_v2/office_1_preflight.json`

### Validation commands used

- `python -m ml.randla_custom_bridge --input-room ... --pretty`
- `python -m ml.randla_phase3_builder --input-room ...`
- `python -m ml.randla_phase4_tf1_inspect ...`
- `python -m ml.randla_phase4_tf1_infer ...`
- `python -m ml.randla_phase5_scene_packager ...`
- `python -m ml.randla_multiblock_room_infer ...`
- `dotnet build PointCloudPipeline.slnx`
- `dotnet run --project PipelineRunner -- ... --run-segment-classification true`

## Code Change Inventory

### Python worker and bridge files

- `ml/randla_worker.py`
- `ml/randla_custom_bridge.py`
- `ml/randla_phase3_builder.py`
- `ml/randla_phase4_tf1_inspect.py`
- `ml/randla_phase4_tf1_infer.py`
- `ml/randla_phase5_scene_packager.py`
- `ml/randla_multiblock_room_infer.py`
- `ml/README.md`

### C# runtime integration files

- `PipelineRunner/Program.cs`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PointCloudEngine/Pipeline/PipelineContext.cs`
- `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `PointCloudEngine/Classification/RandLaSceneClassifier.cs`
- `PointCloudEngine/Classification/RandLaScenePrediction.cs`
- `PointCloudEngine/Classification/RandLaLabelMapper.cs`
- `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`
- `PointCloudEngine/Classification/SegmentClassification.cs`
- `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`

### RGB-preservation support files

- `PointCloudEngine/Models/PointCloud.cs`
- `PointCloudEngine/IO/XyzFileHandler.cs`
- `PointCloudEngine/Filters/VoxelGridFilter.cs`

### Documentation and contract files

- `specs/006-randla-net-review/spec.md`
- `specs/006-randla-net-review/plan.md`
- `specs/006-randla-net-review/tasks.md`
- `specs/006-randla-net-review/research.md`
- `specs/006-randla-net-review/data-model.md`
- `specs/006-randla-net-review/quickstart.md`
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- `ml/README.md`

## Remaining Execution Tracks

### Track A: Default runtime promotion

- Decide whether `custom_tf1_xyzrgb_bridge` becomes the default backend or remains opt-in.
- Ensure runner auto-launch can pass the needed backend and TensorFlow environment settings.

### Track B: Threshold tuning

- Decide whether the current scan-quality thresholds are the right defaults for RandLA validation.
- Document recommended threshold profiles for strict production gating versus evaluation runs.

### Track C: Coverage tuning

- Tune multi-block coverage target, max block count, and minimum-new-points settings.
- Capture accuracy-versus-runtime tradeoffs across more than one room.

### Track D: Broader validation

- Validate additional Stanford rooms or internal scenes.
- Compare learned evidence acceptance rates, fallback rates, and class distributions across runs.

### Track E: Documentation cleanup

- Remove stale wording that still implies the learned path is only geometry-only or only placeholder-backed where that is no longer true.
- Keep the canonical architecture doc and `006` package aligned after every tuning change.

## Suggested Next Execution Order

1. Decide backend-default strategy and auto-launch env propagation.
2. Decide whether to keep the current scan-quality gate defaults or publish a separate evaluation profile.
3. Tune multi-block coverage defaults with at least one more room.
4. Record a small validation matrix in docs.
5. Re-run end-to-end validation with the chosen defaults and update canonical docs.

## Complexity Tracking

No constitution violations are currently justified. Remaining work is hardening and default selection, not architectural expansion.
