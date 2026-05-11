I have created the following plan after thorough exploration and analysis of the codebase. Follow the below plan verbatim. Trust the files and references. Do not re-verify what's written in the plan. Explore only when absolutely necessary. First implement all the proposed file changes and then I'll review all the changes together at the end.

## Observations

The pipeline is a C# (.NET 10) project with a clean stage-based architecture. `PipelineConfig` is a large immutable record parsed from CLI args. `SegmentClassificationStage` currently hard-wires `PlaceholderSegmentClassifier`. `ISegmentClassifier` is the correct plug-in point. `ml/requirements.txt` uses loose version pins and is missing the FastAPI/uvicorn/torch/ifcopenshell stack entirely. No sidecar management code exists anywhere in `PipelineRunner/Program.cs`.

## Approach

T1 is purely infrastructure: pin the Python environment, scaffold the FastAPI sidecar, and wire C# auto-launch + config. No ML model logic is touched yet — that is T3. The plan follows the ticket's five work items in dependency order: Python env → sidecar → C# config additions → auto-launch logic.

---

## Implementation Steps

### 1. Pin `ml/requirements.txt`

Replace the current loose pins in `file:PointCloudPipeline/ml/requirements.txt` with the exact versions mandated by the ticket:

| Package | Pinned version |
|---|---|
| `torch` | `2.1.2` (CUDA 12.1 wheel — add `--index-url` comment) |
| `fastapi` | `0.110.0` |
| `uvicorn[standard]` | `0.29.0` |
| `pydantic` | `2.6.4` |
| `numpy` | `1.26.4` |
| `scipy` | `1.12.0` |
| `open3d` | `0.18.0` |
| `ifcopenshell` | `0.7.0` |
| `scikit-learn` | keep existing `>=1.3` |
| `pandas` | keep existing `>=2.0` |

Add a comment block at the top explaining the Conda env name (`scan2bim`) and the torch CUDA wheel index URL.

---

### 2. Create `ml/weights/` directory and SHA256SUMS

- Create `ml/weights/` as a directory (add a `.gitkeep` placeholder).
- Add `ml/weights/` to `file:PointCloudPipeline/.gitignore` so the actual `.pth` file is never committed.
- Create `ml/weights/SHA256SUMS` as a text file with a placeholder line: `<sha256-hash>  bim_net_plus_plus_weights.pth` — to be filled in on Day 1 after the weights are downloaded.
- In `file:PointCloudPipeline/ml/README.md`, add a **"BIM-Net++ weights"** section documenting:
  - Where to download the weights.
  - The non-commercial licence restriction.
  - How to verify the SHA-256 against `ml/weights/SHA256SUMS`.

---

### 3. Create `ml/bimnet_worker.py` — FastAPI sidecar

Create a new file `file:PointCloudPipeline/ml/bimnet_worker.py`. Key design points:

- **Lifespan context** (`@asynccontextmanager` passed to `FastAPI(lifespan=...)`): load the BIM-Net++ model once at startup from `ml/weights/bim_net_plus_plus_weights.pth`; move to CUDA if available, else CPU. Store the model in a module-level variable accessible to route handlers.

- **`GET /health`** route: returns `{"status": "ok"}` with HTTP 200. No model dependency — responds even during warm-up if the server is up.

- **`POST /predict_bimnet`** route:
  - Request body (Pydantic model): `segment_id: int`, `voxel_grid: list[list[list[bool]]]` (96×96×96).
  - Validate grid shape is exactly `[96][96][96]`; raise HTTP 422 if not.
  - Convert the grid to a `torch.FloatTensor` of shape `(1, 1, 96, 96, 96)`, run through the loaded model.
  - Response body: `{"segment_id": int, "labels": [int], "confidences": [float]}`.
  - If the model is not loaded (weights file missing), return HTTP 503 with a clear message.

- **Startup invocation** (documented in the file's docstring):
  ```
  conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 0.0.0.0 --port 8000
  ```

---

### 4. Add new properties to `PipelineConfig`

In `file:PointCloudPipeline/PointCloudEngine/Pipeline/PipelineConfig.cs`:

**4a. Add `ExportMode` enum** (at the top of the file, alongside `DensityReductionMode`):
```
Ifc = 0, Revit = 1, Both = 2
```

**4b. Add new top-level properties to `PipelineConfig`**:

| Property | Type | Default |
|---|---|---|
| `BimNetEndpoint` | `Uri` | `http://localhost:8000/predict_bimnet` |
| `TierAConfidenceThreshold` | `float` | `0.75f` |
| `ExportMode` | `ExportMode` | `ExportMode.Ifc` |
| `CondaEnvName` | `string` | `"scan2bim"` |
| `SidecarAvailable` | `bool` | `true` (mutable — not `init`-only, set by runner) |

**4c. Parse new CLI flags in `FromArgs`**:

| Flag | Parses into |
|---|---|
| `--bimnet-endpoint <url>` | `BimNetEndpoint` via `new Uri(value)` |
| `--conda-env <name>` | `CondaEnvName` |
| `--export-mode <ifc\|revit\|both>` | `ExportMode` |
| `--tier-a-threshold <float>` | `TierAConfidenceThreshold` |

For `--export-mode revit` and `--export-mode both`, the value is parsed and stored but the runner logs `"Phase-2 stub, skipping"` — no other action.

**4d. Add a `SidecarConfig` sub-config** (following the existing pattern of `DensityReductionConfig`, etc.) to group sidecar-related settings:

```
SidecarConfig { BimNetEndpoint, CondaEnvName, SidecarPort (int, default 8000) }
```

Wire it into `PipelineConfig` as `public SidecarConfig Sidecar { get; init; } = new();`.

---

### 5. Create `config/pipeline_runtime.yaml`

Create `file:PointCloudPipeline/config/pipeline_runtime.yaml` as a documentation/default-values file (not parsed by C# in T1 — CLI flags take precedence). Document all new config keys:

```yaml
sidecar:
  conda_env: scan2bim
  port: 8000
  health_poll_interval_seconds: 2
  health_poll_timeout_seconds: 30

classification:
  tier_a_confidence_threshold: 0.75
  bimnet_endpoint: http://localhost:8000/predict_bimnet

export:
  mode: ifc   # ifc | revit | both
```

---

### 6. Add sidecar auto-launch logic to `PipelineRunner/Program.cs`

In `file:PointCloudPipeline/PipelineRunner/Program.cs`, add a `SidecarManager` static helper class (or inline methods) called **before** `pipeline.Execute(context)`:

```mermaid
sequenceDiagram
    participant Runner as Program.Main
    participant Health as GET /health
    participant Conda as Process.Start (conda run)

    Runner->>Health: HttpClient.GetAsync (2 s timeout)
    alt responds 200
        Health-->>Runner: {"status":"ok"}
        Runner->>Runner: SidecarAvailable = true, continue
    else no response
        Runner->>Conda: Process.Start("conda run -n {env} uvicorn ml.bimnet_worker:app ...")
        loop every 2 s, up to 30 s
            Runner->>Health: poll /health
            alt 200 OK
                Health-->>Runner: ok
                Runner->>Runner: SidecarAvailable = true, break
            end
        end
        alt still unreachable after 30 s
            Runner->>Runner: log warning "Sidecar unreachable — Tier-B only"
            Runner->>Runner: config.SidecarAvailable = false
        end
    end
```

Implementation notes:
- Use `System.Net.Http.HttpClient` with a 2-second `Timeout` for each poll attempt.
- The health URL is derived from `config.Sidecar.BimNetEndpoint` host+port + `/health`.
- `Process.Start` arguments: `"conda"` as the executable, `"run -n {condaEnv} uvicorn ml.bimnet_worker:app --host 0.0.0.0 --port {port}"` as arguments. Set `UseShellExecute = false`, `CreateNoWindow = true`.
- Since `PipelineConfig` uses `init`-only setters, make `SidecarAvailable` a regular `{ get; set; }` property (the only mutable one), or pass it via a wrapper/context field. The cleanest approach given the existing pattern: add `SidecarAvailable` as a mutable property on `PipelineContext` (not `PipelineConfig`), set it in the runner before calling `Execute`.
- Add `SidecarAvailable` to `PipelineContext` alongside the existing mutable state fields (`InputCloud`, `ReducedCloud`, etc.).

**Update `PrintConfigurationSummary`** to log the BIM-Net endpoint and export mode.

**Update `PrintSummary`** to log whether the sidecar was available.

---

### 7. Update `ml/README.md`

Add a **"BIM-Net++ sidecar"** section documenting:
- How to create the Conda environment: `conda create -n scan2bim python=3.11`.
- How to install dependencies: `pip install -r ml/requirements.txt`.
- How to start the sidecar manually: `conda run -n scan2bim uvicorn ml.bimnet_worker:app --port 8000`.
- That the C# runner auto-launches it — manual start is only needed for debugging.
- The weights licence restriction and SHA-256 verification step.

---

### 8. Update living documentation

Per `AGENTS.md` instructions, update the two living docs in the same change:

- **`d:\ITI\pco data\researches\research files\PROJECT_ARCHITECTURE_CURRENT_STATE.md`**: add the new `SidecarConfig` block, `ExportMode` enum, `SidecarAvailable` context field, and the auto-launch flow to the architecture section.
- **`d:\ITI\pco data\researches\research files\structural element detection pipeline edits.md`**: note that `SegmentClassificationStage` now has a live sidecar endpoint wired (even though the classifier itself is still `PlaceholderSegmentClassifier` until T3).