# Quickstart: Integrate Corrected RandLA Runtime

Run these commands from the repository root.

## 1. Confirm Active Feature

```powershell
.specify\scripts\powershell\check-prerequisites.ps1 -Json -PathsOnly
```

Expected active feature:

```text
specs/008-integrate-randla-runtime
```

## 2. Inspect Migration Source

```powershell
git show --stat --oneline 8e7d228
git diff --name-status 007-randla-geometric-fusion..006-randla-net-review -- PipelineRunner PointCloudEngine config ml specs/006-randla-net-review plans
```

Use the diff to build a port inventory before editing behavior.

## 3. Diagnose Nested RandLA Checkout

```powershell
git status --porcelain=v2 tmp/randla_official_reference/RandLA-Net
git -C tmp/randla_official_reference/RandLA-Net status --short
```

This is diagnose-only. Do not clean, delete, deinitialize, or stage nested checkout files unless the user explicitly asks.

## 4. Validate Worker Route

```powershell
Invoke-RestMethod http://127.0.0.1:8000/health
```

Health must be paired with a compatible prediction route before the pipeline treats RandLA as learned-available.

## 5. Single-Room Validation Commands

Use reduced-scene semantic output as the primary review artifact. Full-room projection is optional.

For the first 006-compatibility gate, isolate from any stale worker already
running on `8000` by using a fresh endpoint port:

```powershell
dotnet run --project PipelineRunner -- "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_5\office_5.txt" 0.02 --input-format txt --run-segment-classification true --output-dir "D:\ITI\PCO project\PointCloudPipeline\.tmp\006_exact_runtime_in_008\office_5" --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml" --randla-endpoint "http://127.0.0.1:8002/predict_randla" --randla-min-vote 0.70
```

Expected worker-side proof:

- `office_5_scene_bundle/_randla_custom_bridge/worker_multiblock_run_summary.json`
  records `query_order: "distance"` and
  `compatibility.matches_006_multiblock_order: true`.
- `office_5_scene_bundle/_randla_custom_bridge/worker_scene_summary.json`
  records `coverage_ratio: 1.0`.
- Primary review artifact: `office_5_semantic_labels.xyz`.

```powershell
dotnet run --project PipelineRunner -- "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1.txt" 0.02 --input-format txt --run-segment-classification true --output-dir "D:\ITI\PCO project\PointCloudPipeline\.tmp\008_runtime_migration\office_1" --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml" --randla-endpoint "http://127.0.0.1:8000/predict_randla" --randla-min-vote 0.70
```

```powershell
dotnet run --project PipelineRunner -- "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_5\office_5.txt" 0.02 --input-format txt --run-segment-classification true --output-dir "D:\ITI\PCO project\PointCloudPipeline\.tmp\008_runtime_migration\office_5" --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml" --randla-endpoint "http://127.0.0.1:8000/predict_randla" --randla-min-vote 0.70
```

Verified smoke output should include:

- `RandLA response: predictions=<reduced point count>` with the same value as the run's reduced point count.
- `learnedInferenceDegraded: false`.
- `randLaFusion.multiblockCoverageTarget: 1`.
- Primary review artifact: `<room>_semantic_labels.xyz`.

Implementation tasks must ensure the emitted run summaries show voxel `0.02`, coverage target `100%`, vote ratio `0.70`, endpoint, timeout, learned status, and fallback/degraded reason if applicable.

## 6. Area Runner Dry-Run

```powershell
.\execution\run_area_integration.ps1 -AreaPath "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1" -OutputRoot "D:\ITI\PCO project\PointCloudPipeline\.tmp\008_runtime_migration\area_1" -ProjectPath "D:\ITI\PCO project\PointCloudPipeline" -VoxelSize 0.02 -RandLaMinVote 0.70 -DryRun
```

The dry-run output must generate pasteable PowerShell commands with per-room output folders and corrected learned-runtime defaults.

## 7. Build And Tests

```powershell
dotnet build .\PipelineRunner\PipelineRunner.csproj
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj
```

If `ml/` scripts are touched:

```powershell
python -m py_compile .\ml\randla_worker.py .\ml\randla_multiblock_room_infer.py
```
