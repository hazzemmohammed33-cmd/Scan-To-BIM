# RandLA Implemenation Plan

## Scope

Implemented feature `006-randla-net-review` by replacing the active BIM-Net per-segment learned path with a scene-level RandLA-style worker seam, while preserving Tier-B deterministic fallback.

## What This Process Is About

This process is about changing the learned semantic-classification part of the pipeline from the old "classify one segment at a time" idea into a newer "look at the reduced scene as one point-cloud bundle" idea.

The important shift is this:

- the old path thought in terms of already-cut segments
- the new path thinks in terms of points in the reduced scene first
- then it maps those point predictions back to the segments we already trust from the deterministic geometry pipeline

So this feature is not replacing the whole pipeline. It is only replacing the learned semantic seam while keeping the geometry pipeline stable.

## Why We Are Applying It

We are applying this because RandLA-style semantics are naturally point-based and scene-level, not voxel-grid-per-segment based.

That matters because:

1. the reduced cloud already exists in the pipeline and is the cleanest shared representation between C# and Python
2. region growing already gives us useful geometric segments, so we should reuse them instead of throwing them away
3. point-wise predictions can carry richer scene context than isolated per-segment requests
4. we still need the pipeline to finish even when the learned path is weak or unavailable, so Tier-B fallback must stay

In short, this feature is applied to make the learned path closer to how RandLA-style models are supposed to be used, while still fitting our existing project structure.

## The Core Part We Should Understand

The core idea in this implementation is the identity bridge.

The identity bridge means:

- every point in the reduced cloud keeps its order
- region growing stores which segment each reduced-cloud point belongs to
- the worker returns predictions using the same point indices
- the pipeline can then vote those predictions back onto the correct segment deterministically

This is the most important part to understand because without it:

- the worker predictions would not map back safely
- the learned result would become approximate or unstable
- fallback decisions would be harder to explain

Everything else in this feature depends on this bridge being preserved correctly.

## Why The Order Of Work Matters

This part had to be implemented in a specific order because later steps depend on earlier ones.

What had to happen first:

1. understand the real checkpoint format and the current runner seam
2. expose the right runtime config and health information
3. preserve point-to-segment assignments
4. create the scene export contract
5. add the worker request/response models
6. only then replace the classification flow

If we had tried to replace the classification stage first, we would have had no stable point identity, no valid worker contract, and no safe fallback logic.

## Whole Process Explanation

The full process for this part works like this:

1. the pipeline reads the raw input cloud
2. it reduces density so the learned path works on a lighter but still meaningful scene
3. if classification is requested, the scan-quality preflight checks whether the scene is good enough to continue
4. normals are estimated so geometric reasoning can continue
5. optional DBSCAN can remove noise
6. region growing creates deterministic geometric segments
7. the pipeline stores which reduced-cloud point belongs to which segment
8. PCA features are extracted so Tier-B always has enough information to classify deterministically
9. the reduced cloud is exported as one scene bundle
10. the worker receives that scene bundle and predicts point labels
11. the pipeline gathers those point predictions and groups them back by segment
12. each segment gets a learned vote
13. if the learned vote is strong enough, the segment becomes `randla`
14. if the learned vote is weak, missing, unmappable, partial, or the worker is unavailable, the segment becomes `tier_b`
15. final artifacts are written with provenance so another developer can understand what happened

## Workflow Of Applying It In Code

This is the workflow the code follows to achieve the process:

### 1. Runner startup and config loading

`PipelineRunner/Program.cs` and `PointCloudEngine/Pipeline/PipelineConfig.cs` now:

- load RandLA endpoint settings
- load checkpoint root and area settings
- load acceptance thresholds
- print a runtime summary so the operator knows what model seam is active

This step is first because the rest of the pipeline needs to know where the worker is, which checkpoint area is selected, and which thresholds will be used.

### 2. Worker readiness check

Before classification, the runner checks whether the worker is reachable and healthy.

The worker is considered ready only when the checkpoint bundle is complete:

- `checkpoint`
- `.meta`
- `.index`
- `.data-*`

This is done early so the pipeline knows whether it can attempt the learned path or should plan for Tier-B only.

### 3. Deterministic geometry pipeline

The geometry stages still run first:

- read cloud
- density reduction
- preflight
- normals
- optional DBSCAN
- region growing
- PCA feature extraction

This is done before learned classification because the final system still depends on deterministic segmentation and deterministic fallback.

### 4. Preserve segment membership

`PipelineContext.cs` and `RegionGrowingStage.cs` keep the point-to-segment assignment array.

This is the key prerequisite for safe aggregation later.

### 5. Export one reduced-scene bundle

`SceneInteropArtifactWriter.cs` writes:

- `scene.xyz`
- `scene.metadata.json`

This happens before the worker request because the worker needs a stable, versioned bundle as input.

### 6. Send one scene-level request

`RandLaSceneClassifier.cs` sends one request to `POST /predict_randla`.

This is different from the old flow because we no longer send one request per segment.

### 7. Receive point predictions and validate them

The response is checked for:

- point count consistency
- checkpoint identity
- label-space availability
- duplicate point indices
- non-finite confidences

This validation is important because bad learned evidence must not silently become final output.

### 8. Aggregate learned evidence back to segments

`RandLaSegmentAggregator.cs` groups predictions by the stored segment assignment and computes:

- coverage ratio
- winning vote ratio
- mean confidence

This is the decision point where the pipeline decides whether a learned result is trustworthy enough.

### 9. Apply fallback when needed

`SegmentClassificationStage.cs` compares the learned vote against the configured thresholds.

If the vote is rejected, the stage uses the already-available Tier-B result for that segment.

This is how the pipeline stays operational even when the learned path is not good enough.

### 10. Write traceable final artifacts

The final CSV and semantic XYZ artifacts are written with provenance fields so the output is reviewable and explainable.

## What Is Done First, What Is Done Second, And Why

The simplest way to understand the execution order is:

1. configure and check the worker
2. prepare the geometry pipeline output
3. preserve segment membership
4. export one reduced scene
5. request point predictions
6. validate the response
7. aggregate back to segments
8. accept or reject learned evidence
9. fall back to Tier-B where needed
10. write final artifacts

Why this order is correct:

- worker readiness must be known before learned inference is attempted
- geometry must exist before semantic aggregation has anything to map onto
- point membership must be preserved before the worker result comes back
- aggregation must happen before final output can be written
- fallback must happen before the run is allowed to complete

## The Steps The Code Follows Internally

Inside the code, the important path is:

1. `Program.cs` loads config and checks worker health
2. `ReadPointCloudStage` reads the cloud
3. `DensityReductionStage` reduces the cloud
4. `ScanQualityPreflightStage` checks scan quality when classification is enabled
5. `NormalEstimationStage` computes normals
6. `DbscanNoiseRemovalStage` optionally filters noise
7. `RegionGrowingStage` builds segments and stores point assignments
8. `PcaFeatureExtractionStage` prepares deterministic features
9. `SegmentClassificationStage` computes Tier-B first so fallback is always ready
10. `SceneInteropArtifactWriter` exports the reduced-scene bundle
11. `RandLaSceneClassifier` sends the scene request
12. `RandLaSegmentAggregator` computes the learned vote per segment
13. `SegmentClassificationStage` chooses `randla` or `tier_b`
14. `SegmentClassificationArtifactWriter` writes final artifacts

This order is important because Tier-B is prepared before learned acceptance is decided. That means fallback is not a separate recovery job later; it is part of the normal path.

## Sitbacks And What Can Happen

The main setbacks or limitations in this part are:

1. the current worker is checkpoint-aware but still uses an experimental geometry-only backend, so it is not yet true TensorFlow checkpoint inference
2. the default scan-quality preflight can stop the run before classification if the scene quality is below threshold
3. the learned worker can be unavailable, unhealthy, misconfigured, or pointed at the wrong endpoint
4. the checkpoint bundle can be incomplete or the wrong area can be selected
5. the learned response can have weak coverage, conflicting votes, unmappable labels, or non-finite confidences
6. some reduced-cloud points may be unassigned to final kept segments, so they cannot help a segment vote
7. geometry-only mode may reduce learned quality compared with a future RGB-aware path

These setbacks are exactly why the fallback path is not optional in this implementation.

## Why This Design Is Safe For The Project

This design is safe because it does not make the pipeline depend completely on the learned model.

What stays safe:

- deterministic segmentation still exists
- Tier-B still exists
- the run can finish when the worker is off
- the output still records how each final label was chosen

So even though the learned path is experimental, the pipeline behavior stays controlled, reviewable, and recoverable.

## What Was Done

1. Reviewed the active runtime seam, feature package, and checkpoint layout under `Trained Model/RandLA-Net/Area_1..Area_3`.
2. Switched the active runtime configuration and runner logging from BIM-Net wording to RandLA wording.
3. Preserved reduced-cloud point-to-segment assignments from region growing inside the pipeline context.
4. Added reduced-scene bundle export so the worker receives one scene-level request instead of one request per segment.
5. Added RandLA request/response models, label-space mapping, HTTP client, and deterministic point-to-segment vote aggregation.
6. Replaced the old per-segment Tier-A call path in `SegmentClassificationStage` with one scene-level request and per-segment acceptance/fallback logic.
7. Extended final classification artifacts with provenance, checkpoint identity, and evidence summaries.
8. Added `ml/randla_worker.py` with:
   - checkpoint bundle validation
   - health reporting
   - scene-level prediction endpoint
   - internal chunk-preserving prediction merge
9. Updated the active interop, quickstart, feature, and architecture docs to describe the new workflow.
10. Marked all tasks in `specs/006-randla-net-review/tasks.md` as complete after validation.

## Files Added

- `PointCloudEngine/Classification/RandLaLabelMapper.cs`
- `PointCloudEngine/Classification/RandLaSceneClassifier.cs`
- `PointCloudEngine/Classification/RandLaScenePrediction.cs`
- `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`
- `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`
- `ml/randla_worker.py`
- `plans/executed/RandLA Implemenation Plan.md`

## Files Updated

- `.gitignore`
- `PipelineRunner/Program.cs`
- `PointCloudEngine/Classification/SegmentClassification.cs`
- `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PointCloudEngine/Pipeline/PipelineContext.cs`
- `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`
- `ml/POINTCLOUD_INTEROP_CONTRACT.md`
- `ml/README.md`
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- `specs/006-randla-net-review/spec.md`
- `specs/006-randla-net-review/plan.md`
- `specs/006-randla-net-review/quickstart.md`
- `specs/006-randla-net-review/contracts/randla-predict-contract.md`
- `specs/006-randla-net-review/tasks.md`

## Key Behavioral Changes

- The active learned-model endpoint is now `POST /predict_randla`.
- The pipeline exports one reduced-scene bundle per run in `*_scene_bundle/`.
- The worker returns point-wise predictions keyed to reduced-cloud point order.
- The pipeline aggregates those point labels back to the existing region-growing segments.
- Final segment output now records:
  - `source`
  - `randla_label_space`
  - `checkpoint_area`
  - `checkpoint_snapshot`
  - `evidence_summary`
- `BimNetSegmentClassifier.cs`, `BimNetLabelMapper.cs`, and `ml/bimnet_worker.py` remain archived reference paths and are no longer the active learned-model seam.

## Validation Performed

### Build

```powershell
dotnet build PointCloudPipeline.slnx
```

Result: passed.

### Worker health check

Used the `scan2bim` Conda environment and confirmed the worker reports:

- `status: ok`
- `checkpoint_area: Area_1`
- `checkpoint_snapshot: snap-26001`
- `checkpoint_format: tensorflow_checkpoint`
- `backend: experimental_geometry_bridge`

### RandLA-on smoke run

```powershell
dotnet run --project PipelineRunner -- room.xyz --run-segment-classification true --output-dir .tmp\randla-smoke --scan-quality-thresholds .tmp\randla_smoke_thresholds.yaml
```

Observed:

- reduced-scene bundle exported
- worker health detected
- one scene-level request
- one merged prediction set
- checkpoint identity surfaced in logs and summary
- final segment classifications written with `randla` provenance

### Geometry-only verification

Observed in the same successful smoke run:

- `geometry_only=True` logged in the request metadata
- worker backend reported as `experimental_geometry_bridge`

### Worker-off fallback smoke run

```powershell
dotnet run --project PipelineRunner -- room.xyz --run-segment-classification true --output-dir .tmp\randla-fallback --scan-quality-thresholds .tmp\randla_smoke_thresholds.yaml --randla-endpoint http://192.0.2.1:8999/predict_randla
```

Observed:

- non-loopback endpoint skipped auto-launch
- RandLA worker reported unavailable
- pipeline still completed
- final segment classifications written with full `tier_b` provenance

## Important Notes

- The checked-in implementation is checkpoint-aware and fully scene-level, but the worker backend is still an experimental geometry-only bridge until a compatible TensorFlow runtime is installed locally.
- The sample `room.xyz` failed the default scan-quality preflight gate with the repository thresholds, so the smoke validation used a temporary disposable threshold file in `.tmp/randla_smoke_thresholds.yaml`. The checked-in default thresholds were not weakened.
- The auto-launched local worker process was stopped after validation so no background `uvicorn` process was left running on port `8000`.

## End State

Feature `006-randla-net-review` now has:

- active RandLA scene-level runtime wiring
- preserved reduced-point identity bridge
- deterministic aggregation back to segments
- explicit Tier-B fallback
- updated operator-facing docs
- completed task checklist
