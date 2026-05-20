# ML Workspace

This directory is the architectural boundary for training and evaluation work.

The active C# pipeline is responsible for:

- reading point clouds
- density reduction
- normals / geometric preprocessing
- region growing segmentation
- PCA feature preparation
- future inference-time classifier integration

This `ml/` workspace is the future home for:

- dataset loaders and converters
- feature-generation experiments
- Random Forest / XGBoost training
- evaluation reports and confusion matrices
- saved model artifacts
- later deep-learning training workflows

Keeping training and model-serving assets here, instead of inside `PipelineRunner`, preserves the split documented in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.

## Scan-quality preflight

`scan_quality_preflight.py` is the active T2 quality gate for semantic handoff paths. The C# runner invokes it after Stage 1 density reduction against the persisted `*_reduced.xyz` artifact when classification or model export needs `preflight.json`. Structural-only C# runs skip this Python dependency.

The script computes floor/ceiling Z-bands from a 2 cm smoothed Z histogram plus point-density and DOC metrics, then writes `*_preflight.json`. DOC is reported as p50/p10 over local 3D voxel-subvolume occupancy scores, not XY-column vertical-span ratios.

Manual smoke test:

```powershell
python .\ml\scan_quality_preflight.py `
  --input .\.tmp\t2\valid.xyz `
  --output .\.tmp\t2\valid_preflight.json `
  --thresholds .\config\scan_quality_thresholds.yaml
```

The script exits non-zero with a clear `preflight failed:` message when Z-bands are invalid, p10 density is below `pd_pts_per_m3_p10_min`, or p10 DOC is below `doc_p10_min`. Degenerate Z-band cases do not synthesize fallback floor/ceiling bands.

## Geometric rule artifact validator

`validate_artifacts.py` is the lightweight local validator for the geometric rule classifier contract. It checks generated JSON reports for schema version, method reference IDs, candidate/object list shape, BIM export gate fields, and Revit/BIM QA counts before artifacts are handed to downstream Revit or IFC workflows.

Example:

```powershell
python .\ml\validate_artifacts.py `
  --input-dir .\.tmp\005-geometric-rule-classifier
```

The validator is intentionally deterministic and dependency-light. It is not a geometric correctness test; it catches malformed or incomplete handoff artifacts early.

## Interop contract (C# <-> sidecar)

Use the versioned contract in:

- `POINTCLOUD_INTEROP_CONTRACT.md`
- `pointcloud_interop_schema.json`

Contract v1.0.0 keeps C# geometry compatibility while preserving sidecar RGB/labels for PCL/Open3D experiments:

- `scene.xyz` (required): `X Y Z`
- `scene.rgb.csv` (optional): `point_index,r,g,b`
- `scene.labels.csv` (optional): `point_index,semantic_class,instance_id,source_file`
- `scene.metadata.json` (required for converted S3DIS scenes)

## Tier 2 skeletons (structural pipeline plan)

- **`SEGMENT_FEATURES_CSV.md`** — column contract for `*_segment_features.csv` from the C# pipeline.
- **`train_segment_classifier.py`** — segment-level Random Forest stub (merge with a `labels.csv` keyed by `segment_index`).
- **`craslab_ascii_loader.py`** — minimal labeled ASCII loader (XYZ + label column).
- **`train_pointwise_rf.py`** — per-point neighborhood PCA features + RF (prototype; subsample large clouds).
- **`crf_smooth.py`** — majority-vote smoothing on a kNN graph after pointwise predictions (CRF-like post-step).
- **`requirements.txt`** — optional Python dependencies for these scripts.

## S3DIS converter

`s3dis_converter.py` converts Stanford S3DIS rooms into files that the current C# pipeline can consume without any reader changes.

### What it writes per room

- `scene.xyz`: `X Y Z` only, ready for `PipelineRunner`
- `scene.rgb.csv`: original RGB values keyed by `point_index`
- `scene.labels.csv`: semantic class and instance id keyed by `point_index`
- `scene.metadata.json`: source paths, counts, warnings, and class totals

It also writes a dataset-level `index.csv` at the output root with one row per converted room.

### Expected input structure

The script expects the S3DIS area/room layout, for example:

```text
Stanford3dDataset_v1.2_Aligned_Version/
  Area_1/
    office_1/
      office_1.txt
      Annotations/
        beam_1.txt
        chair_1.txt
```

If the path you pass has one extra wrapper directory, the script will detect that automatically.

### Example conversion

```powershell
python .\ml\s3dis_converter.py `
  --input-root "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version" `
  --output-root "D:\ITI\pco data\converted\s3dis" `
  --areas Area_1 `
  --rooms office_1
```

Convert a quick smoke-test subset:

```powershell
python .\ml\s3dis_converter.py `
  --input-root "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version" `
  --output-root "D:\ITI\pco data\converted\s3dis" `
  --limit 3
```

### Run the pipeline on a converted room

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  "D:\ITI\pco data\converted\s3dis\Area_1\office_1\scene.xyz"
```

### Notes

- The active C# pipeline stays geometry-only for now.
- RGB and labels are preserved in sidecar files for future evaluation and ML work.
- Use `--overwrite` to replace an already converted room.
- Use `--strict` if you want the converter to fail when room points and annotation points do not match exactly.

## Open3D sidecar HVAC prototype

`open3d_hvac_sidecar.py` runs a bounded sidecar chain for fast feasibility testing:

- voxel downsample
- statistical outlier removal
- normal estimation
- RANSAC plane segmentation
- DBSCAN clustering on non-plane points

Example:

```powershell
python .\ml\open3d_hvac_sidecar.py `
  --scene-dir "D:\ITI\pco data\converted\s3dis\Area_1\office_1" `
  --output-dir "D:\ITI\pco data\bench\open3d\office_1"
```

If you only have geometry:

```powershell
python .\ml\open3d_hvac_sidecar.py `
  --scene-xyz "D:\ITI\PCO project\PointCloudPipeline\room.xyz" `
  --output-dir "D:\ITI\pco data\bench\open3d\room"
```

## C# vs Open3D benchmark harness

`benchmark_csharp_vs_open3d.py` executes both paths and writes a single comparison JSON report.

Example:

```powershell
python .\ml\benchmark_csharp_vs_open3d.py `
  --repo-root "D:\ITI\PCO project\PointCloudPipeline" `
  --scene-xyz "D:\ITI\PCO project\PointCloudPipeline\room.xyz" `
  --output-dir "D:\ITI\pco data\bench\csharp_vs_open3d"
```

## Label visualization and MCP testing

`s3dis_visualize_labels.py` reads one converted room and creates:

- `scene_instance_colored.xyz`: `X Y Z R G B` with deterministic colors per labeled instance
- `scene_instances.json`: one grouped record per labeled instance for MCP / Revit testing

### Example usage

```powershell
python .\ml\s3dis_visualize_labels.py `
  --input-room "D:\ITI\pco data\converted\s3dis\Area_1\office_1" `
  --mode instance
```

Optional MCP-focused export with an explicit class filter:

```powershell
python .\ml\s3dis_visualize_labels.py `
  --input-room "D:\ITI\pco data\converted\s3dis\Area_1\office_1" `
  --semantic-filter wall,floor,ceiling,beam,column,door,window
```

### CloudCompare workflow

1. Convert one room with `s3dis_converter.py`.
2. Run `s3dis_visualize_labels.py` on that converted room.
3. Open `scene_instance_colored.xyz` in CloudCompare.
4. Map the ASCII columns as `X Y Z R G B`.

This is a semantic label visualization export, not the geometric region-growing output from the C# pipeline.

### MCP / Revit workflow

Recommended first test:

1. Convert one room.
2. Generate the instance-colored point cloud and JSON summary.
3. Visually confirm the labels in CloudCompare.
4. Feed `scene_instances.json` to your Revit MCP adapter.

By default, the JSON focuses on structural / Revit-relevant classes:

- `wall`
- `floor`
- `ceiling`
- `beam`
- `column`
- `door`
- `window`

The colored point cloud still includes all labeled points so you can inspect furniture and clutter visually.

## BIM-Net++ weights

Place the official BIM-Net++ checkpoint at:

- `ml/weights/bim_net_plus_plus_weights.pth`

The current workstation source copy is:

- `D:\ITI\pco data\trained models\BIM-Net++_HePIC.pth`

Stage that file into the ignored runtime location with:

```powershell
Copy-Item -LiteralPath "D:\ITI\pco data\trained models\BIM-Net++_HePIC.pth" `
  -Destination ".\ml\weights\bim_net_plus_plus_weights.pth"
```

**Download/source:** obtain the weights from the same source / release bundle as the BIM-Net++ paper or project you are licensed to use (do not redistribute the binary in this repository).

**Licence:** BIM-Net++ weights are typically **non-commercial** / research-only. Confirm the licence attached to your download before use in production.

**Integrity:** after downloading, compute SHA-256 and compare it to the recorded digest in `ml/weights/SHA256SUMS`. Example:

```powershell
Get-FileHash -Algorithm SHA256 .\ml\weights\bim_net_plus_plus_weights.pth
Get-Content .\ml\weights\SHA256SUMS
```

## BIM-Net++ sidecar

The FastAPI app in `bimnet_worker.py` exposes `GET /health` and `POST /predict_bimnet` for the C# pipeline (Tier A / BIM-Net path).

**Conda environment:**

PowerShell must be able to find `conda` because `PipelineRunner` auto-launches the sidecar with `Process.Start("conda", ...)`. Check:

```powershell
conda --version
```

If that fails after installing Miniconda, open a new PowerShell or run `conda init powershell` from the Miniconda prompt, then reopen PowerShell.

```powershell
conda create -n scan2bim python=3.11
conda activate scan2bim
pip install torch==2.1.2 --index-url https://download.pytorch.org/whl/cu121
pip install -r ml/requirements.txt
```

Current Windows/Python 3.11 note: `ifcopenshell==0.7.0` is pinned in `requirements.txt` from the T1 handoff, but that exact wheel was not available from pip or conda-forge during local setup. The BIM-Net++ sidecar does not import IfcOpenShell, so the validated T1 sidecar environment uses `requirements-sidecar.txt`:

```powershell
conda create -n scan2bim -c conda-forge --override-channels python=3.11
conda run -n scan2bim python -m pip install torch==2.1.2 --index-url https://download.pytorch.org/whl/cu121
conda run -n scan2bim python -m pip install -r ml\requirements-sidecar.txt
```

Resolve the `ifcopenshell` pin separately before treating `ml/requirements.txt` as a fully reproducible environment file.

**Run the sidecar manually** (from the repository root so `ml` is a package):

```powershell
conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
```

`GET /health` is a readiness check: it returns `{"status":"ok"}` only after the weights file exists, checksum metadata in `ml/weights/SHA256SUMS` matches, and the model has loaded and passed a forward sanity check. Missing weights, checksum mismatch, or model load failure returns HTTP 503.

The **PipelineRunner** console app will try to reach the sidecar health URL first and, if needed for a loopback endpoint, **auto-launch** it via `conda run ... uvicorn ... --host 127.0.0.1`; manual start is only required when debugging Python or when Conda is not on `PATH`. On Windows, `localhost` health polling is normalized to `127.0.0.1` to match that bind address.

**Weights (again):** keep the checkpoint out of Git; verify SHA-256 against `ml/weights/SHA256SUMS` after download, and respect the **non-commercial** licence terms of the weight file.
