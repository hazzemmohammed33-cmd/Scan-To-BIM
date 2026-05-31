# Quickstart: RandLA Geometric Fusion

Run commands from the repository root.

## 1. Verify the active feature

```powershell
Get-Content .\.specify\feature.json
```

Expected result:

- `feature_directory` points to `specs/007-randla-geometric-fusion`

## 2. Verify the C# pipeline builds

```powershell
dotnet build .\PipelineRunner\PipelineRunner.csproj
```

Expected result:

- Build succeeds before changing fusion behavior.

## 3. Verify the dedicated .NET test project

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj
```

Expected result:

- Focused xUnit classifier, fusion, artifact, threshold-precedence, and fallback tests pass.
- This test project is required; build and smoke runs alone are not sufficient for 007.

## 4. Verify the RandLA TF1 environment

```powershell
conda run -n randla-tf1 python -c "import tensorflow as tf; import numpy; import scipy; import sklearn; print(tf.__version__)"
```

Expected result:

- TensorFlow prints `1.15.0`.
- CUDA no-device warnings are acceptable on CPU-only runs.

## 5. Verify checkpoint restore before observation

```powershell
conda run -n randla-tf1 python -m ml.randla_tf1_restore_probe `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001"
```

Expected result:

- `meta_import=success`
- `restore=success`

## 6. Run official-style RandLA observation on `office_1`

```powershell
New-Item -ItemType Directory -Force ".tmp\randla_observe\office_1_official_s3dis" | Out-Null

conda run -n randla-tf1 python -m ml.randla_official_s3dis_observe `
  --annotation-dir "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\Annotations" `
  --room-id "office_1" `
  --observation-role "fixed_baseline" `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --output-dir ".\.tmp\randla_observe\office_1_official_s3dis" `
  --val-batch-size 4 `
  --val-steps 20 `
  --num-votes 1 `
  --pretty
```

Expected result:

- Observation summary is written.
- Full colored PLY is written.
- Observation artifact records `room_id=office_1` and `observation_role=fixed_baseline`.
- Annotation accuracy is reported only because annotation files are available.
- Annotation labels are not used as model input features.

Inspect:

- `.tmp/randla_observe/office_1_official_s3dis/official_s3dis_summary.json`
- `.tmp/randla_observe/office_1_official_s3dis/official_s3dis_full_colored.ply`

## 7. Run official-style RandLA observation on a second representative room

Choose a second room that is available locally and representative of the categories you want to compare against `office_1`.

```powershell
$secondRoom = "conferenceRoom_1"
$secondAnnotationDir = "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\conferenceRoom_1\Annotations"
$secondOutputDir = ".\.tmp\randla_observe\${secondRoom}_official_s3dis"
New-Item -ItemType Directory -Force $secondOutputDir | Out-Null

conda run -n randla-tf1 python -m ml.randla_official_s3dis_observe `
  --annotation-dir $secondAnnotationDir `
  --room-id $secondRoom `
  --observation-role "configurable_second_room" `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --output-dir $secondOutputDir `
  --val-batch-size 4 `
  --val-steps 20 `
  --num-votes 1 `
  --pretty
```

Expected result:

- Observation summary is written for the chosen second room.
- Observation artifact records the selected room identity and `observation_role=configurable_second_room`.
- Fusion authority remains unresolved until both `office_1` and this second-room summary exist.

## 8. Reconcile threshold defaults before implementation completion

Check current source values:

```powershell
Select-String -Path .\config\pipeline_runtime.yaml -Pattern "randla_min_coverage|randla_min_winning|randla_min_mean"
Select-String -Path .\PointCloudEngine\Pipeline\PipelineConfig.cs -Pattern "MinimumCoverageRatio|MinimumWinningVoteRatio|MinimumMeanConfidence"
```

Expected target defaults for this feature:

- coverage ratio: `0.50`
- winning vote ratio: `0.60`
- mean confidence: `0.70`

Implementation must update code/config/docs/examples/tests together and record the effective values in a run artifact.

## 9. Start the RandLA worker for pipeline fusion

```powershell
$env:RANDLA_BACKEND="custom_tf1_xyzrgb_bridge"
$env:RANDLA_TF1_ENV_NAME="randla-tf1"

conda run -n randla-tf1 python -m uvicorn ml.randla_worker:app --host 127.0.0.1 --port 8000
```

Expected result:

- Worker starts locally.
- `GET /health` reports a valid checkpoint and active backend.
- The `custom_tf1_xyzrgb_bridge` detail reports official-style S3DIS 0.04m
  subcloud inference with deterministic voxel-membership projection back to
  scene points.

Health check:

```powershell
Invoke-WebRequest http://127.0.0.1:8000/health | Select-Object -ExpandProperty Content
```

## 10. Run a fusion-enabled pipeline smoke

Use an evaluation scan-quality profile when validating S3DIS rooms that fail the strict density floor.

```powershell
dotnet run --project .\PipelineRunner -- `
  "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\007_fusion_smoke" `
  --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml" `
  --randla-min-coverage 0.50 `
  --randla-min-vote 0.60 `
  --randla-min-confidence 0.70
```

Expected result:

- Scene bundle is exported.
- RandLA prediction is requested once for the scene.
- Final segment classifications are written.
- Artifacts show effective thresholds and learned/geometric decision outcomes.

Inspect:

- `.tmp/007_fusion_smoke/*_segment_classifications.csv`
- `.tmp/007_fusion_smoke/*_segment_classifications.json`
- `.tmp/007_fusion_smoke/*_scene_bundle/scene.metadata.json`

## 11. Verify worker-off fallback

Stop the RandLA worker, then rerun the same pipeline command.

Expected result:

- Classification still completes using deterministic geometry.
- Artifacts record degraded learned-unavailable operation.
- No final segment label is `Unknown`.

## 12. Validation checklist for implementation

Before `/speckit-implement` is considered complete:

- `dotnet build .\PipelineRunner\PipelineRunner.csproj` passes.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj` passes using xUnit.
- Python changed files compile with `conda run -n randla-tf1 python -m py_compile ...`.
- Checkpoint restore probe reports `restore=success`.
- `office_1` observation produces colored PLY and summary with `observation_role=fixed_baseline`.
- Second representative room observation produces colored PLY and summary with `observation_role=configurable_second_room`.
- Worker-on pipeline run produces segment classifications with learned evidence summaries.
- Worker-off pipeline run produces deterministic fallback classifications.
- Runtime defaults agree across code, config, CLI examples, tests, contracts, canonical docs, and smoke artifacts.
