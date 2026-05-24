# Implementation Plan: RandLA-Net Review and Experimental Pipeline Integration

**Branch**: `006-RandLA-Net-Approach` | **Date**: 2026-05-19 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/006-randla-net-review/spec.md`

## Summary

Integrate the RandLA-Net review findings into the real pipeline by replacing the active BIM-Net-style Tier-A path with a scene-level RandLA worker seam. The deterministic pipeline keeps density reduction, scan-quality preflight, normals, optional DBSCAN, region growing, PCA, and Tier-B fallback. The new learned path exports the reduced scene once, performs point-wise RandLA inference once per scene bundle, preserves reduced-cloud point identity, and aggregates accepted point evidence back onto existing segments.

## Why The Review Changes The Design

- The paper and review notes describe RandLA-Net as a large-scale point-wise semantic segmentation model over raw points with optional RGB, not as a per-segment voxel classifier.
- The current learned path in [BimNetSegmentClassifier.cs](../../PointCloudEngine/Classification/BimNetSegmentClassifier.cs) converts each segment into a `96 x 96 x 96` occupancy grid and sends one request per segment. That shape is appropriate for BIM-Net, but it is the wrong seam for RandLA-Net.
- The current pipeline already has a deterministic identity bridge available in principle: region growing produces `PointClusterId`, and the reduced cloud remains the shared point set across preflight, normals, segmentation, and classification. The missing design step is to preserve that assignment so point-wise RandLA predictions can vote back onto segments.
- The actual RandLA assets in this repository are TensorFlow checkpoint bundles under `Trained Model/RandLA-Net/Area_1`, `Area_2`, and `Area_3`, each with `checkpoint`, `.meta`, `.index`, and `.data-*` files. That does not change the scene-level design, but it does change worker bootstrap, configuration, and health-check planning.

## Paper-Aligned Integration Rules

1. The worker consumes raw point-cloud geometry, not voxel grids.
2. The worker returns point-wise predictions aligned to reduced-cloud point identity.
3. Large scenes may be chunked internally by the worker, but C# still reasons about one reduced-scene bundle and one merged prediction set.
4. Random sampling, local feature aggregation, and most model-backend details stay inside the worker boundary; C# only depends on the local contract, but the worker plan must still reflect the actual TensorFlow checkpoint bundle format we have.

## Target Workflow

1. `ReadPointCloudStage` reads the input `.xyz`.
2. `DensityReductionStage` produces the reduced scene and persists the reduced artifact already used by preflight and later stages.
3. `ScanQualityPreflightStage` runs only when classification is requested, exactly as today.
4. `NormalEstimationStage`, optional `DbscanNoiseRemovalStage`, `RegionGrowingStage`, and `PcaFeatureExtractionStage` continue unchanged in purpose.
5. `RegionGrowingStage` additionally preserves the reduced-cloud point-to-segment assignment in `PipelineContext`.
6. `SegmentClassificationStage` exports one reduced-scene interop bundle using the existing `scene.xyz`-first contract with optional RGB sidecars.
7. A new `RandLaSceneClassifier` posts that bundle to `ml/randla_worker.py`.
8. The worker returns one merged set of point-wise semantic predictions keyed to reduced-cloud point identity.
9. A new `RandLaSegmentAggregator` uses the stored point-to-segment assignment to compute deterministic segment votes.
10. Accepted RandLA votes become final segment labels; rejected evidence falls back to `RuleBasedSegmentClassifier`.
11. Final artifacts and logs show whether each segment came from `randla` or `tier_b`, plus enough detail to debug the choice.

Current implementation note:

- The worker seam, checkpoint validation, scene export, aggregation, and provenance path are now implemented.
- The current worker backend is an experimental geometry-only bridge that preserves the RandLA scene contract until a compatible TensorFlow runtime is installed locally.

## Files Expected to Change

### C# runtime changes

- `PipelineRunner/Program.cs`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PointCloudEngine/Pipeline/PipelineContext.cs`
- `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `PointCloudEngine/Classification/SegmentClassification.cs`
- `PointCloudEngine/Classification/BimNetLabelMapper.cs` or a new generic replacement if renaming is cleaner
- `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- `config/pipeline_runtime.yaml`

### New C# files expected

- `PointCloudEngine/Classification/RandLaSceneClassifier.cs`
- `PointCloudEngine/Classification/RandLaScenePrediction.cs`
- `PointCloudEngine/Classification/RandLaLabelMapper.cs`
- `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`
- `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`

### Python worker changes

- `ml/randla_worker.py`
- Optional helper modules in `ml/` for TensorFlow checkpoint loading, chunk merging, checkpoint discovery, or label mapping

### Documentation and contract changes

- `ml/POINTCLOUD_INTEROP_CONTRACT.md`
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- `specs/006-randla-net-review/quickstart.md`

## Technical Context

**Language/Version**: C# `net10.0` pipeline; local Python sidecar under `ml/`; Markdown specs and contracts  
**Primary Dependencies**: Existing pipeline stages, `System.Net.Http`, `System.Text.Json`, current point-cloud interop contract, local RandLA worker runtime, TensorFlow-style RandLA checkpoint bundles under `Trained Model/RandLA-Net`, and whatever Python runtime is needed to load them behind the worker boundary  
**Storage**: Reduced-scene interop bundle plus final provenance artifacts in the run output directory  
**Testing**: `dotnet build`, worker health check, scene-export smoke test, RandLA-on run, large-scene chunk-handling smoke test when needed, worker-off Tier-B fallback run  
**Target Platform**: Local Windows workstation, offline operation  
**Project Type**: Mixed .NET pipeline plus local Python learned-model sidecar  
**Performance Goals**: One scene-level learned request per run; no active per-segment voxel loop; deterministic full-run completion through Tier-B fallback; preserve one merged prediction set even when the worker internally chunks  
**Constraints**: Current input is `.xyz`; RGB may be absent in the first pass; final labels must stay in the existing downstream vocabulary; the active pipeline must preserve reduced-cloud point identity; the worker must validate TensorFlow checkpoint bundles before reporting healthy; canonical docs must update in the same implementation change  
**Scale/Scope**: One learned prediction set per reduced scene, segment-level aggregation over all discovered segments, no training/fine-tuning in this feature

## Default Acceptance Rules

- Worker health polling stays at the current startup cadence unless runtime config changes it.
- First-pass inference request timeout stays scene-level and configurable through runtime settings.
- Worker readiness requires a complete TensorFlow checkpoint bundle and must report the active area and snapshot in startup or health output.
- Segment vote acceptance starts with these defaults:
  - minimum mapped coverage ratio: `0.60`
  - minimum winning vote ratio: `0.50`
  - minimum mean confidence: `0.50`
- These values remain runtime-configurable so evaluation can tune them without changing code.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- Deterministic execution boundaries: the RandLA worker stays a bounded local sidecar; C# owns scene export, point-to-segment assignment preservation, aggregation, provenance, and fallback.
- Versioned handoff contracts: scene bundle inputs, worker outputs, and aggregation semantics are all documented as explicit contracts before implementation.
- Fail-fast quality gates: invalid bundle shape, incomplete checkpoint sets, unknown label space, non-finite confidences, and worker failures must not produce misleading learned labels; rejected evidence degrades to Tier-B.
- Canonical documentation: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must update because the active learned-model seam changes from BIM-Net segment voxel requests to RandLA scene semantics.
- Local/offline-safe operation: the worker remains local; no cloud services are introduced; Tier-B remains the offline-safe fallback.

**Initial gate result**: PASS, with canonical architecture and interop contract updates required during implementation.

## Project Structure

### Documentation (this feature)

```text
specs/006-randla-net-review/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- randla-predict-contract.md
|   `-- randla-segment-aggregation-contract.md
`-- tasks.md
```

### Source Code (repository root)

```text
PipelineRunner/
`-- Program.cs

PointCloudEngine/
|-- Classification/
|   |-- BimNetLabelMapper.cs
|   |-- BimNetSegmentClassifier.cs
|   |-- RandLaLabelMapper.cs
|   |-- RandLaSceneClassifier.cs
|   |-- RandLaScenePrediction.cs
|   |-- RandLaSegmentAggregator.cs
|   |-- RuleBasedSegmentClassifier.cs
|   |-- SegmentClassification.cs
|   `-- SegmentLabel.cs
|-- IO/
|   |-- SceneInteropArtifactWriter.cs
|   `-- SegmentClassificationArtifactWriter.cs
`-- Pipeline/
    |-- PipelineConfig.cs
    |-- PipelineContext.cs
    `-- Stages/
        |-- RegionGrowingStage.cs
        `-- SegmentClassificationStage.cs

ml/
|-- bimnet_worker.py
|-- randla_worker.py
|-- POINTCLOUD_INTEROP_CONTRACT.md
`-- README.md

config/
`-- pipeline_runtime.yaml
```

**Structure Decision**: Reuse the existing mixed C# plus local Python architecture. The change is at the learned-model seam: export one reduced-scene bundle, preserve point identity, and aggregate learned evidence back to segments.

## Phase 0: Research

Completed in [research.md](./research.md). Key locked decisions:

- RandLA-Net is integrated as a scene-level point-labeling worker, not as a BIM-Net-style per-segment voxel classifier.
- Reduced-cloud point order is the canonical identity bridge between C# and the worker.
- `RegionGrowingResult.PointClusterId` must become an explicitly preserved runtime artifact so aggregation is deterministic.
- Optional RGB remains supported, but geometry-only runs must be logged explicitly.
- Large scenes may be chunked internally by the worker while still returning one merged prediction set for C#.
- The first worker bootstrap path must load TensorFlow checkpoint bundles from the available `Area_1`, `Area_2`, or `Area_3` directories and expose the chosen checkpoint identity in health output.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md): scene bundle, point assignment, worker response, segment vote, and final classification record.
- [contracts/randla-predict-contract.md](./contracts/randla-predict-contract.md): one-scene request and per-point response contract with internal chunk-handling semantics.
- [contracts/randla-segment-aggregation-contract.md](./contracts/randla-segment-aggregation-contract.md): deterministic point-to-segment voting, acceptance rules, and fallback semantics.
- [quickstart.md](./quickstart.md): build, worker health, RandLA-on, geometry-only, and Tier-B fallback validation flow.

Agent context update completed: `AGENTS.md` Spec Kit marker already points to this plan.

**Post-design gate result**: PASS.

## Implementation Workflow

### Step 1: Replace the active runtime wording and sidecar target

- Update `PipelineRunner/Program.cs`, `PipelineConfig.cs`, and `config/pipeline_runtime.yaml` so the startup summary, endpoint config, checkpoint-directory settings, and worker launch target RandLA instead of BIM-Net.

### Step 2: Preserve deterministic point identity across segmentation

- Extend `PipelineContext.cs` and `RegionGrowingStage.cs` so the reduced-cloud point-to-segment assignment survives into final classification.
- This is the critical bridge that lets point-wise RandLA outputs vote back onto existing segments.

### Step 3: Export the reduced-scene bundle once per run

- Add a scene-bundle writer that emits `scene.xyz`, `scene.metadata.json`, and optional RGB sidecar data from the reduced cloud.
- Keep the bundle aligned to reduced-cloud point order.

### Step 4: Add the RandLA worker client

- Create `RandLaSceneClassifier.cs` to call the worker and parse point-wise predictions.
- Ensure the worker contract can report geometry-only mode, active checkpoint identity, and internal chunk handling without breaking point identity.

### Step 5: Aggregate learned evidence back to segments

- Create `RandLaSegmentAggregator.cs` to combine point predictions, point-to-segment assignments, and label mapping rules into segment votes.
- Accept a RandLA vote only when coverage, winning-vote ratio, and confidence thresholds are met.

### Step 6: Preserve Tier-B as the safety net

- If the worker is down, times out, returns unknown label-space data, yields partial coverage, or produces weak evidence, keep the final segment label from `RuleBasedSegmentClassifier`.

### Step 7: Update artifacts and docs

- Emit final classifications with RandLA or Tier-B provenance and debug-friendly evidence summaries.
- Update quickstart, contracts, `ml/POINTCLOUD_INTEROP_CONTRACT.md`, and the canonical architecture doc to match the new active path.

## Complexity Tracking

No constitution violations introduced.
