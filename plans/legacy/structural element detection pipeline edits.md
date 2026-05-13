# Structural Element Detection Pipeline Edits

> Archived reference. The active architecture source is
> `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.

## T1 BIM-Net++ Sidecar Readiness

This change adds infrastructure for a future Tier-A BIM-Net++ classifier while keeping the current structural pipeline behavior intact. The pipeline still runs the existing geometry stages and segment classification placeholder; sidecar availability is only recorded as runtime readiness for later integration.

## What Changed

- Added `config/pipeline_runtime.yaml` loading with CLI-over-YAML-over-default precedence.
- Added sidecar runtime defaults for BIM-Net endpoint, Conda environment, local port, health poll interval, and health poll timeout.
- Added `TierAConfidenceThreshold` and `ExportMode` to `PipelineConfig`.
- Added `PipelineRunner` sidecar readiness checks before pipeline execution.
- Limited auto-launch to loopback endpoints, normalized `localhost` health polling to `127.0.0.1`, and bound auto-launched uvicorn to `127.0.0.1`.
- Added Tier-B-only fallback logging when the sidecar cannot become ready.
- Made `ml/bimnet_worker.py` treat `GET /health` as model readiness, not process liveness.
- Added SHA-256 validation against `ml/weights/SHA256SUMS` before serving prediction.
- Added `ml/requirements-sidecar.txt` as the tested sidecar runtime while preserving `ml/requirements.txt` as the original handoff pin file.

## What Did Not Change

- No C# HTTP adapter was added to `ISegmentClassifier`.
- No caller-side segment-to-voxel conversion was added.
- No Revit export path was implemented; `revit` and `both` remain Phase-2 stubs.
- IFC/default pipeline behavior remains the active path.

## Operational Notes

Start the sidecar manually for debugging with:

```powershell
conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
```

The runner can auto-launch the same sidecar for loopback endpoints. If weights are missing, checksum validation fails, Conda is unavailable, or the model cannot load, the runner logs a Tier-B-only warning and continues without crashing.
