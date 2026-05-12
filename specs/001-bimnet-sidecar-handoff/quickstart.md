# Quickstart: Hybrid Scan-to-BIM Engineering Handoff Review

Run commands from the repository root.

## 0. Create the tested sidecar environment

`ml/requirements.txt` preserves the original engineering handoff pins. For T1 sidecar validation on Windows Python 3.11, install the tested sidecar runtime:

```powershell
conda create -n scan2bim -c conda-forge --override-channels python=3.11
conda run -n scan2bim python -m pip install torch==2.1.2 --index-url https://download.pytorch.org/whl/cu121
conda run -n scan2bim python -m pip install -r .\ml\requirements-sidecar.txt
```

PowerShell must be able to find `conda` for runner auto-launch:

```powershell
conda --version
```

## 1. Verify weights checksum

```powershell
Get-FileHash -Algorithm SHA256 .\ml\weights\bim_net_plus_plus_weights.pth
Get-Content .\ml\weights\SHA256SUMS
```

The hash must match the entry for `bim_net_plus_plus_weights.pth`.

## 2. Start the sidecar manually

```powershell
conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
```

In another shell:

```powershell
Invoke-RestMethod http://localhost:8000/health
```

Expected ready response:

```json
{"status":"ok"}
```

## 3. Test synthetic prediction

Use a generated 96 x 96 x 96 all-false grid and confirm the response contains `segment_id`, `labels`, and `confidences`.

```powershell
@'
import json
import urllib.request

payload = {
    "segment_id": 123,
    "voxel_grid": [[[False for _ in range(96)] for _ in range(96)] for _ in range(96)],
}
req = urllib.request.Request(
    "http://localhost:8000/predict_bimnet",
    data=json.dumps(payload).encode("utf-8"),
    headers={"Content-Type": "application/json"},
    method="POST",
)
print(urllib.request.urlopen(req, timeout=30).read().decode("utf-8"))
'@ | conda run -n scan2bim python -
```

## 4. Verify runner auto-launch

Stop any manual sidecar process, then run:

```powershell
dotnet run --project PipelineRunner
```

Expected behavior: the runner checks `/health`, launches the sidecar only for the local endpoint, polls until ready, and prints `BIM-Net sidecar available: True` when ready.

## 5. Verify loopback bind

Confirm the runner launch command uses `--host 127.0.0.1` and does not bind the auto-launched sidecar to `0.0.0.0`.

## 6. Verify dead endpoint fallback

```powershell
dotnet run --project PipelineRunner -- --bimnet-endpoint http://127.0.0.1:65530/predict_bimnet
```

Expected behavior: the runner polls the supplied endpoint, may auto-launch only on the configured local sidecar port, logs a Tier-B-only warning when the supplied endpoint remains unreachable, sets sidecar availability false, and does not crash.

## 7. Verify build

```powershell
dotnet build .\PointCloudPipeline.slnx
```

## 8. Verify scope

Confirm T1 does not require a C# `ISegmentClassifier` HTTP adapter or caller-side segment-to-voxel conversion. Those belong to a later Tier-A integration ticket.

## 9. Verify docs

When implementation changes pipeline behavior, defaults, CLI flags, API job options, stages, or layout, update the mandated living docs named in `AGENTS.md` in the same change.
