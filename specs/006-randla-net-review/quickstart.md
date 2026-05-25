# Quickstart: RandLA-Net Review, Custom Bridge, and Pipeline Integration

Run commands from the `PointCloudPipeline` repository root.

## 1. Build the C# pipeline

```powershell
dotnet build PointCloudPipeline.slnx
```

Expected result:
- The pipeline builds with the RandLA-related config, export, aggregation, RGB, and provenance changes.

## 2. Validate the worker environment

Recommended editor/runtime interpreter:

```powershell
C:\Users\KTS\miniconda3\envs\scan2bim\python.exe -c "import fastapi; print(fastapi.__version__)"
```

Expected result:
- FastAPI imports successfully from the `scan2bim` environment.

## 3. Select the custom worker backend

In PowerShell:

```powershell
$env:RANDLA_BACKEND="custom_tf1_xyzrgb_bridge"
$env:RANDLA_TF1_CONDA_EXE="C:\Users\KTS\miniconda3\Scripts\conda.exe"
$env:RANDLA_TF1_ENV_NAME="randla-tf1"
$env:RANDLA_MULTIBLOCK_PROFILE="balanced"
```

Optional multi-block tuning:

```powershell
$env:RANDLA_MULTIBLOCK_PROFILE="fast"
# or:
$env:RANDLA_MULTIBLOCK_PROFILE="deep"
#
# If needed, explicit numeric overrides still win over the chosen profile:
$env:RANDLA_MULTIBLOCK_COVERAGE_TARGET="0.65"
$env:RANDLA_MULTIBLOCK_MAX_BLOCKS="18"
```

## 4. Start the RandLA worker

```powershell
conda run -n scan2bim uvicorn ml.randla_worker:app --host 127.0.0.1 --port 8000
```

Expected result:
- The worker starts locally and exposes `GET /health` plus `POST /predict_randla`.
- Startup resolves the active checkpoint bundle.
- Health reports the selected backend and checkpoint identity.

## 5. Verify the worker health endpoint

```powershell
Invoke-WebRequest http://127.0.0.1:8000/health | Select-Object -ExpandProperty Content
```

Expected result:
- Health output shows:
  - `status = ok`
  - `checkpoint_area`
  - `checkpoint_snapshot`
  - `checkpoint_format = tensorflow_checkpoint`
  - `backend = custom_tf1_xyzrgb_bridge`

## 6. Validate the custom bridge offline phases (optional but recommended)

### Phase 1-2

```powershell
python -m ml.randla_custom_bridge `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --pretty
```

### Phase 3

```powershell
python -m ml.randla_phase3_builder `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --pretty
```

### Multi-block coverage

```powershell
python -m ml.randla_multiblock_room_infer `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --merged-phase4-outputs ".\ml\artifacts\office_1_multiblock_phase4_outputs.npz" `
  --run-summary-json ".\ml\artifacts\office_1_multiblock_run_summary.json" `
  --scene-prediction-json ".\ml\artifacts\office_1_multiblock_scene_prediction.json" `
  --scene-summary-json ".\ml\artifacts\office_1_multiblock_scene_summary.json" `
  --profile balanced
```

Expected result:
- Offline artifacts appear in `ml/artifacts/`.

## 7. Verify checkpoint bundle readiness

Confirm that the selected area-specific model folder contains:

- `checkpoint`
- one matching `snap-*.meta`
- one matching `snap-*.index`
- one matching `snap-*.data-*`

Expected result:
- The worker does not report healthy until all required TensorFlow checkpoint files are present and loadable.

## 8. Run the end-to-end pipeline

### Strict production-like thresholds

```powershell
dotnet run --project PipelineRunner -- `
  ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\randla_run"
```

Expected result:
- The pipeline may stop at scan-quality preflight if the default threshold profile rejects the room.

### Threshold profiles

- `config/scan_quality_thresholds.yaml`
  - strict shared default
  - use when you want the normal quality gate
- `config/scan_quality_thresholds_evaluation.yaml`
  - learned-evaluation profile
  - use when validating RandLA on rooms such as `office_1` that are geometrically valid but fail the strict density floor

### Final recommended learned run for `office_1`

```powershell
dotnet run --project PipelineRunner -- `
  ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\t049_final_run" `
  --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

Expected result:
- The pipeline exports one RGB-backed scene bundle.
- The learned-model path performs one scene-level RandLA request.
- The worker returns one merged prediction set.
- Final `segment_classifications.csv` is still produced.
- The CSV includes provenance and checkpoint identity fields.
- In the validated final run:
  - `scene point_count = 15402`
  - `17` segments use accepted `randla`
  - `1` segment falls back to `tier_b`

## 9. Verify reduced-scene export and learned evidence

Look at:

- `.tmp/t049_final_run/office_1_scene_bundle/scene.metadata.json`
- `.tmp/t049_final_run/office_1_segment_classifications.csv`
- `.tmp/t049_final_run/office_1_t049_summary.json`

Expected result:
- `scene.metadata.json` shows:
  - `rgb_available = true`
  - `geometry_only = false`
- `office_1_segment_classifications.csv` contains `randla` provenance rows and checkpoint identity.
- `office_1_t049_summary.json` records the final backend, threshold profile, preflight, and source counts.

## 9a. Validate the threshold policy directly on `office_1`

Strict profile:

```powershell
python .\ml\scan_quality_preflight.py `
  --input ".\.tmp\phase7_full_run\office_1_reduced.xyz" `
  --output ".\.tmp\t040\office_1_preflight_strict.json" `
  --thresholds ".\config\scan_quality_thresholds.yaml"
```

Expected result:
- the command fails because `office_1` does not satisfy the strict density floor

Evaluation profile:

```powershell
python .\ml\scan_quality_preflight.py `
  --input ".\.tmp\phase7_full_run\office_1_reduced.xyz" `
  --output ".\.tmp\t040\office_1_preflight_eval.json" `
  --thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

Expected result:
- the command succeeds and writes the evaluation-profile preflight artifact

## 10. Verify fallback behavior with the worker off

1. Stop the RandLA worker.
2. Re-run the pipeline command from step 8.

Expected result:
- The run still completes.
- Final segment classifications are produced from Tier-B.
- Logs make it clear that the RandLA worker was unavailable.

## 11. Recommended follow-up checks

- Inspect `ml/artifacts/office_1_multiblock_run_summary.json`
- Inspect `ml/artifacts/office_1_reduced_scene_balanced_summary.json`
- Inspect `.tmp/t049_final_run/office_1_preflight.json`
- Compare accepted `randla` versus `tier_b` rows in `.tmp/t049_final_run/office_1_segment_classifications.csv`

## 12. Review the additional validated scene artifact

The repository currently ships one raw Stanford room input, `office_1.txt`. To validate one additional scene on the same learned path, we also recorded the worker result for the RGB-backed reduced-scene bundle exported by the phase-7 pipeline run.

Look at:

- `ml/artifacts/office_1_reduced_scene_balanced_health.json`
- `ml/artifacts/office_1_reduced_scene_balanced_summary.json`
- `ml/artifacts/office_1_reduced_scene_balanced_prediction.json`

Expected result:

- the backend is `custom_tf1_xyzrgb_bridge`
- the checkpoint is `Area_1 / snap-26001`
- `point_count = 15402`
- `prediction_count = 15402`
- `coverage_ratio = 1.0`
- `chunked_internally = true`

This additional-scene validation confirms that the real worker contract also succeeds on the reduced-scene bundle shape the C# pipeline exports, not only on the full raw `office_1.txt` room.
