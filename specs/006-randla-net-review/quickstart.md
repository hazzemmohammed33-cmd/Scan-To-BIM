# Quickstart: RandLA-Net Review and Experimental Pipeline Integration

Run commands from the `PointCloudPipeline` repository root.

## 1. Build the C# pipeline

```powershell
dotnet build PointCloudPipeline.slnx
```

Expected result:
- The pipeline builds with the RandLA-related config, export, aggregation, and provenance changes.

## 2. Start the RandLA worker

```powershell
conda run -n scan2bim uvicorn ml.randla_worker:app --host 127.0.0.1 --port 8000
```

Expected result:
- The worker starts locally and exposes a health endpoint plus the RandLA prediction endpoint.
- Startup logs describe the active TensorFlow checkpoint bundle, selected area, resolved snapshot, and the current point-budget behavior.
- The current implementation reports an experimental geometry-only backend until a compatible TensorFlow runtime is installed.

## 3. Verify the worker health endpoint

```powershell
Invoke-WebRequest http://127.0.0.1:8000/health | Select-Object -ExpandProperty Content
```

Expected result:
- Health output identifies the RandLA worker as ready and reports the active checkpoint identity.

## 4. Run the pipeline with segment classification enabled

```powershell
dotnet run --project PipelineRunner -- room.xyz --run-segment-classification true
```

Expected result:
- The pipeline exports one reduced-scene bundle for the run.
- The learned-model path performs one scene-level RandLA request.
- If the scene exceeds the worker point budget, logs show internal chunk handling without changing the final scene-level prediction identity.
- Final `segment_classifications.csv` is still produced.
- The CSV includes provenance and checkpoint identity fields for review.

## 4a. Verify checkpoint bundle readiness

Confirm that the selected area-specific model folder contains:

- `checkpoint`
- one matching `snap-*.meta`
- one matching `snap-*.index`
- one matching `snap-*.data-*`

Expected result:
- The worker does not report healthy until all required TensorFlow checkpoint files are present and loadable.

## 5. Verify reduced-scene export, learned evidence, and provenance

```powershell
rg -n "RandLA|geometry-only|chunk|tier_b|randla" . -g "*.json" -g "*.csv" -g "*.log"
```

Expected result:
- The run contains scene-level interop artifacts.
- Logs show whether RGB was available or geometry-only mode was used.
- Final classification outputs show `randla` or `tier_b` provenance.

## 6. Verify fallback behavior with the worker off

1. Stop the RandLA worker.
2. Re-run the pipeline command from step 4.

Expected result:
- The run still completes.
- Final segment classifications are produced from Tier-B.
- Logs make it clear that the RandLA worker was unavailable.
