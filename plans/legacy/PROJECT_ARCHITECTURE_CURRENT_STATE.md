# Project Architecture Current State

> Archived reference. The active architecture source is
> `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.

## Runtime Shape

The active pipeline remains a .NET console runner plus `PointCloudEngine` library. `PipelineRunner` reads `PipelineConfig`, logs effective settings, checks the BIM-Net++ sidecar readiness endpoint, optionally auto-launches the local Python sidecar, then executes the existing structural preprocessing stages.

Runtime options resolve in this order:

1. CLI flags
2. `config/pipeline_runtime.yaml`
3. built-in defaults

The T1 runtime options are:

- `classification.bimnet_endpoint` / `--bimnet-endpoint`, default `http://localhost:8000/predict_bimnet`
- `classification.tier_a_confidence_threshold` / `--tier-a-threshold`, default `0.75`
- `sidecar.conda_env` / `--conda-env`, default `scan2bim`
- `sidecar.port`, default `8000`
- `sidecar.health_poll_interval_seconds`, default `2`
- `sidecar.health_poll_timeout_seconds`, default `30`
- `export.mode` / `--export-mode`, default `ifc`

`revit` and `both` export modes are parsed only as Phase-2 stubs and do not change IFC behavior.

## BIM-Net++ Sidecar Boundary

The Python sidecar lives under `ml/` and exposes:

- `GET /health`: model readiness only, returning `{"status":"ok"}` after weights exist, checksum metadata matches when present, and model load plus forward sanity check succeeds.
- `POST /predict_bimnet`: accepts one `96 x 96 x 96` boolean voxel grid and `segment_id`, returning `segment_id`, `labels`, and `confidences`.

Auto-launch is limited to loopback endpoints. `localhost` endpoints are polled through `127.0.0.1` so they match the sidecar bind address on Windows. When launch is needed, `PipelineRunner` starts:

```powershell
conda run -n <env> uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port <sidecar.port>
```

If readiness never succeeds, `PipelineContext.SidecarAvailable` remains false and the pipeline continues Tier-B-only.

## Artifact Policy

`ml/weights/bim_net_plus_plus_weights.pth` is a local, ignored binary artifact. `ml/weights/SHA256SUMS` is tracked and records the checksum used by the sidecar readiness check. BIM-Net++ weights are documented as non-commercial / research-only unless the downloaded artifact's licence says otherwise.

`ml/requirements.txt` preserves the original engineering handoff pins, including `ifcopenshell==0.7.0`. The tested T1 sidecar runtime is `ml/requirements-sidecar.txt`, which excludes IfcOpenShell because `ml/bimnet_worker.py` does not import it and the exact handoff pin is unavailable for the current Windows Python 3.11 setup.

## T1 Scope Guardrail

This ticket does not add a C# `ISegmentClassifier` HTTP adapter and does not add caller-side segment-to-voxel conversion. Those belong to a later Tier-A integration ticket.
