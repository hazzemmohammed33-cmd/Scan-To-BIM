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

## Active learned-model path

The active learned-model seam is now the local scene-level RandLA worker.

- `randla_worker.py` exposes `GET /health` and `POST /predict_randla`
- C# exports one reduced-scene bundle per run
- the worker returns point-wise predictions aligned to reduced-cloud point order
- C# aggregates those point labels back to segments and falls back to Tier-B when learned evidence is rejected

Current implementation note:

- the worker validates the TensorFlow checkpoint bundle we have on disk
- checkpoint identity is surfaced in health output and final classification artifacts
- the worker now supports both the validated learned `custom_tf1_xyzrgb_bridge` and the explicit fallback `experimental_geometry_bridge`
- the C# scene export can now emit `scene.rgb.csv` plus `rgb_available=true` metadata when the reduced cloud carries RGB

## Ollama Revit AI bridge

`ollama_revit_sidecar.py` is the local action-planning bridge for the compact
`*_ai_revit_review.json` artifact emitted by the integrated pipeline. It does
not create Revit elements. It asks a local Ollama model for compact action
decisions, validates them, and hydrates trusted Revit parameters from the
deterministic handoff. If Ollama is unavailable or returns invalid JSON, no
trusted action plan is saved; the compact review handoff remains available.

Default model:

- `qwen3:8b`

Environment overrides:

- `OLLAMA_URL` (default `http://127.0.0.1:11434`)
- `OLLAMA_REVIT_MODEL` (default `qwen3:8b`)
- `OLLAMA_TIMEOUT_SECONDS` (default `300`)

Start Ollama and pull the model:

```powershell
ollama pull qwen3:8b
```

Run the bridge from the repository root:

```powershell
python -m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765
```

Health check:

```powershell
curl http://127.0.0.1:8765/health
```

Primary endpoint:

```text
POST /ai/plan-from-compact
```

File-saving endpoint:

```text
POST /ai/plan-file
```

Body:

```json
{
  "input_path": "D:/path/to/room_ai_revit_review.json"
}
```

If `output_path` is omitted, the sidecar writes beside the input using:

```text
*_ai_revit_action_plan.json
```

Send the full contents of an integrated run's compact handoff, for example:

```text
.tmp/mode_runs/conferenceRoom_1/conferenceRoom_1/integration run/conferenceRoom_1_ai_revit_review.json
```

The response schema is:

```json
{
  "schema_version": "1.0",
  "artifact_type": "ai_revit_action_plan",
  "message_to_user": "Review summary",
  "needs_user_confirmation": true,
  "actions": [
    {
      "action_id": "action_0001",
      "action": "create_wall",
      "source_ids": ["segment_000001"],
      "confidence": 0.95,
      "reason": "Full-height wall candidate.",
      "parameters": {
        "candidate_id": "revit_segment_000001",
        "revit": {},
        "geometry_for_revit": {},
        "projection": {}
      }
    }
  ]
}
```

The sidecar rejects unknown actions, unknown source IDs, model-authored nested
parameters, or any decision plan with `needs_user_confirmation: false`.
Unavailable, empty, truncated, or malformed model output returns a visible
error and saves no `*_ai_revit_action_plan.json`.

Strong candidate handling is deterministic in the bridge: `strong_wall_candidate`
becomes `create_wall`, `strong_floor_candidate` becomes `create_floor`, and
`strong_ceiling_candidate` becomes `create_ceiling`. The local model still helps
with review/ignore recommendations and user-facing explanation, but the bridge
does not let model conservatism suppress strong v1 creation candidates.

Create actions include a deterministic `projection` policy in `parameters`.
Generate a no-Revit preview with:

```powershell
conda run -n scan2bim python .\execution\revit_execution_preview.py `
  --action-plan "D:\path\room_ai_revit_action_plan.json"
```

This writes `*_revit_execution_preview.json`. The Revit add-in in
`D:\ITI\Revit API\project` adds **Load AI Plan** and **Create from AI Plan**
commands for validation, explicit confirmation, and native element creation.

## Scan-quality preflight

`scan_quality_preflight.py` is the active T2 quality gate for semantic handoff paths. The C# runner invokes it after Stage 1 density reduction against the persisted `*_reduced.xyz` artifact when classification or model export needs `preflight.json`. Structural-only C# runs skip this Python dependency.

The script computes floor/ceiling Z-bands from a 2 cm smoothed Z histogram plus point-density and DOC metrics, then writes `*_preflight.json`. DOC is reported as p50/p10 over local 3D voxel-subvolume occupancy scores, not XY-column vertical-span ratios.

Threshold profiles:

- `config/scan_quality_thresholds.yaml`
  - shared default density/DOC gate
  - currently requires `pd_pts_per_m3_p10_min: 50` and `doc_p10_min: 0.5`
- `config/scan_quality_thresholds_evaluation.yaml`
  - learned-evaluation profile
  - stable script profile path for RandLA experimentation; currently uses the same `50` p10 density floor and DOC gate as the shared default

Manual smoke test:

```powershell
python .\ml\scan_quality_preflight.py `
  --input .\.tmp\t2\valid.xyz `
  --output .\.tmp\t2\valid_preflight.json `
  --thresholds .\config\scan_quality_thresholds.yaml
```

The script exits non-zero with a clear `preflight failed:` message when Z-bands are invalid, p10 density is below `pd_pts_per_m3_p10_min`, or p10 DOC is below `doc_p10_min`. Degenerate Z-band cases do not synthesize fallback floor/ceiling bands.

Evaluation-profile example:

```powershell
python .\ml\scan_quality_preflight.py `
  --input .\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt `
  --output .\.tmp\t040\office_1_preflight_eval.json `
  --thresholds .\config\scan_quality_thresholds_evaluation.yaml
```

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

- The active C# pipeline can now preserve RGB into the reduced-scene sidecar bundle when the input cloud includes color.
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

## RandLA worker

The FastAPI app in `randla_worker.py` exposes `GET /health` and `POST /predict_randla` for the active scene-level learned-model path.

### RandLA TF1 environment

The official RandLA checkpoint path is validated with a dedicated TensorFlow 1.x Conda environment. Create it with:

```powershell
conda create -n randla-tf1 python=3.7 -y
conda run -n randla-tf1 python -m pip install --upgrade "pip<24"
conda run -n randla-tf1 python -m pip install "tensorflow==1.15.0" "numpy==1.19.5" "protobuf==3.20.3" "scipy==1.7.3" "scikit-learn==1.0.2"
```

Validate the environment before running checkpoint restore or observation commands:

```powershell
conda run -n randla-tf1 python -c "import tensorflow as tf; import numpy; import scipy; import sklearn; print(tf.__version__)"
```

The expected TensorFlow version is `1.15.0`. CUDA warnings are acceptable on CPU-only machines.

### Official S3DIS observation categories

`randla_official_s3dis_observe.py` reports the raw S3DIS 13-category label space before project-label mapping:

| ID | S3DIS category | Project label |
|----|----------------|---------------|
| 0 | ceiling | ceiling |
| 1 | floor | floor |
| 2 | wall | wall |
| 3 | beam | beam |
| 4 | column | column |
| 5 | window | window |
| 6 | door | door |
| 7 | table | clutter |
| 8 | chair | clutter |
| 9 | sofa | clutter |
| 10 | bookcase | clutter |
| 11 | board | clutter |
| 12 | clutter | clutter |

Observation commands require explicit `--room-id` and `--observation-role` values. For an official S3DIS baseline that should match the saved RandLA Area results, prefer `--annotation-dir <room>\Annotations`; the script uses the annotation files' XYZRGB rows as the room source and keeps labels only for optional accuracy reporting. Annotation labels are not added to model input features. Use `--input-room <room>.txt` when you specifically want to test the merged deployment-style room text order.

Current runtime behavior:

- validates the configured TensorFlow checkpoint bundle under `Trained Model/RandLA-Net/<Area_N>`
- reports the active checkpoint area and snapshot in health output
- preserves the scene-level point-order contract expected by `SegmentClassificationStage`
- supports both `experimental_geometry_bridge` and `custom_tf1_xyzrgb_bridge`
- accepts RGB-backed scene bundles from the C# export path for the custom TF1 bridge
- runs the custom TF1 backend through the 006-compatible custom multi-block
  bridge (`ml.randla_multiblock_room_infer`) against the RGB-backed scene bundle.
  The default query order is distance-sorted (`--query-order distance`) to match
  the validated 006 runtime before any geometry/fusion comparison is accepted.
- the C# handoff now requires one schema-compatible prediction for every
  requested reduced-scene point before learned evidence is available for
  segment fusion. Partial worker coverage is rejected with explicit degraded
  learned-inference provenance instead of being treated as a weak successful
  model run.
- the 008 validation profile uses pipeline voxel `0.02`, RandLA multiblock
  coverage target `100%`, RandLA winning vote ratio `0.70`, and request timeout
  `180s`. CLI values override `config/pipeline_runtime.yaml`, and YAML overrides
  built-in defaults.

## Custom bridge phases 1-2

The first two phases of the `office_1.txt` custom bridge now live in `randla_custom_bridge.py`.

What this implements:

- a strict room reader for whitespace-delimited `x y z r g b` `.txt` files
- deterministic validation of finite XYZ and integer-like RGB values in `0..255`
- deterministic feature preparation that emits `float32` `N x 6` features in `[x, y, z, r, g, b]` order
- room-local XYZ translation by subtracting the per-axis room minimum
- RGB normalization to `0..1`

What this does not implement yet:

- official S3DIS preprocessing
- C++ helper modules
- hierarchical RandLA feed construction
- live TensorFlow checkpoint inference
- direct worker integration from the standalone phase-1/phase-2 module by itself

Manual contract check against the local `office_1.txt` room:

```powershell
python -m ml.randla_custom_bridge `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --pretty
```

This custom bridge path is intentionally frozen to `.txt` input for now so the room contract stays stable while later phases add the TF1 graph feed and worker integration.

## Custom bridge phase 3

The phase-3 offline hierarchy builder now lives in `randla_phase3_builder.py`.

What it does:

- loads the same strict `office_1.txt` room contract from phase 1
- reuses the phase-2 RGB normalization work
- samples one deterministic `40960`-point query block using the room point nearest to the bounding-box center
- recenters the block XYZ around that query point, which is closer to the official RandLA local-region flow
- builds the minimum 5-layer hierarchy tensors expected by the RandLA graph:
  - `xyz`
  - `neigh_idx`
  - `sub_idx`
  - `interp_idx`
- prints a shape summary and can save the tensors as `.npz`

What it still does not do:

- official S3DIS preprocessing
- helper-module compilation
- TF1 checkpoint inference
- sidecar integration

Example run:

```powershell
python -m ml.randla_phase3_builder `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --output-npz ".\ml\artifacts\office_1_phase3.npz" `
  --summary-json ".\ml\artifacts\office_1_phase3_summary.json" `
  --pretty
```

The default hierarchy settings match the official S3DIS configuration we are targeting:

- `num_points=40960`
- `k_neighbors=16`
- `sub_sampling_ratio=4,4,4,4,2`

## Custom bridge phase 4

The phase-4 offline TF1 scripts now live in:

- `randla_phase4_tf1_inspect.py`
- `randla_phase4_tf1_infer.py`

These scripts keep the work offline. They do not touch the worker or the C# pipeline yet.

The inspection step reports:

- what the saved checkpoint meta graph exposes directly
- what shapes exist in the phase-3 `.npz` artifact
- what explicit placeholder feed plan we will use for rebuilt-graph inference

Example inspection:

```powershell
C:\Users\KTS\miniconda3\Scripts\conda.exe run -n randla-tf1 python .\ml\randla_phase4_tf1_inspect.py `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --phase3-npz ".\ml\artifacts\office_1_phase3.npz" `
  --summary-json ".\ml\artifacts\office_1_phase4_inspect.json" `
  --pretty
```

The inference step:

- rebuilds the official RandLA graph with explicit placeholders
- restores the checkpoint weights
- runs one offline forward pass on the saved phase-3 block
- can save summary, raw probabilities/logits, and point-indexed prediction rows

Example inference:

```powershell
C:\Users\KTS\miniconda3\Scripts\conda.exe run -n randla-tf1 python .\ml\randla_phase4_tf1_infer.py `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --phase3-npz ".\ml\artifacts\office_1_phase3.npz" `
  --summary-json ".\ml\artifacts\office_1_phase4_summary.json" `
  --output-npz ".\ml\artifacts\office_1_phase4_outputs.npz" `
  --predictions-json ".\ml\artifacts\office_1_phase4_predictions.json" `
  --pretty
```

## Custom bridge phase 5

The phase-5 scene packager now lives in `randla_phase5_scene_packager.py`.

It takes the offline phase-4 outputs and packages them into a JSON object shaped
like the existing `RandLaScenePrediction` worker response:

- `schema_version`
- `label_space`
- `point_count`
- `checkpoint_area`
- `checkpoint_snapshot`
- `chunked_internally`
- `predictions`

What it currently does:

- preserves original point indices from phase 4
- merges duplicate point predictions deterministically by highest confidence
- stamps the full room `point_count`
- produces a scene-level response artifact ready for the current C# contract checks

Current limitation:

- coverage may still be partial because phase 4 currently runs on one sampled block
- so the packaged response is contract-shaped, but it does not yet cover every room point

Example packaging step:

```powershell
python -m ml.randla_phase5_scene_packager `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --phase4-outputs ".\ml\artifacts\office_1_phase4_outputs.npz" `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --scene-prediction-json ".\ml\artifacts\office_1_phase5_scene_prediction.json" `
  --summary-json ".\ml\artifacts\office_1_phase5_summary.json" `
  --pretty
```

## Multi-block coverage extension

The single-block path proves the checkpoint works, but it only covers one
sampled block. The multi-block extension broadens room coverage for diagnostic
bridge experiments. It is no longer the production worker path because the
official-style S3DIS runner gives full projected coverage and sharper learned
boundaries.

Use `randla_multiblock_room_infer.py` to:

- choose multiple deterministic block centers across one room
- run TF1 RandLA inference for each selected block
- merge per-point probabilities across overlapping blocks
- package the merged scene prediction in the existing worker response shape

Example:

```powershell
C:\Users\KTS\miniconda3\Scripts\conda.exe run -n randla-tf1 python .\ml\randla_multiblock_room_infer.py `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001" `
  --merged-phase4-outputs ".\ml\artifacts\office_1_multiblock_phase4_outputs.npz" `
  --run-summary-json ".\ml\artifacts\office_1_multiblock_run_summary.json" `
  --scene-prediction-json ".\ml\artifacts\office_1_multiblock_scene_prediction.json" `
  --scene-summary-json ".\ml\artifacts\office_1_multiblock_scene_summary.json" `
  --profile balanced `
  --query-order distance `
  --pretty
```

Coverage presets:

- `fast`
  - `coverage_target=0.40`
  - `max_blocks=8`
  - `center_voxel_size=1.50`
  - `min_new_points=4096`
- `balanced`
  - `coverage_target=1.00`
  - `max_blocks=64`
  - `center_voxel_size=0.75`
  - `min_new_points=1`
  - current full-coverage diagnostic default
- `deep`
  - `coverage_target=1.00`
  - `max_blocks=64`
  - `center_voxel_size=0.75`
  - `min_new_points=1`

`office_1` benchmark summary from `.tmp/t041/office_1_profile_matrix.json`:

- `fast`: about `37.01%` coverage in `22.03s` with `8` selected blocks
- `balanced`: about `62.27%` coverage in `28.14s` with `14` selected blocks
- `deep`: about `82.38%` coverage in `35.42s` with `20` selected blocks

Why `balanced` was useful during bridge diagnostics:

- it adds about `25` extra coverage points over `fast` with only about `6` extra seconds on `office_1`
- it avoids the steeper runtime and overlap cost of `deep`
- it is the best general-purpose tradeoff for the current reduced-scene workflow

Optional explicit overrides:

- `--center-voxel-size` controls how densely candidate centers are generated
- `--max-blocks` limits total block count
- `--coverage-target` stops selection once enough unique room points are covered
- `--min-new-points` rejects blocks that add too little new coverage
- explicit numeric overrides win over the chosen `--profile`

## Phase 6 sidecar backend

`randla_worker.py` now supports two explicit backends selected by environment:

- `experimental_geometry_bridge`
- `custom_tf1_xyzrgb_bridge`

Select the custom backend with:

```powershell
$env:RANDLA_BACKEND="custom_tf1_xyzrgb_bridge"
$env:RANDLA_TF1_CONDA_EXE="conda"
$env:RANDLA_TF1_ENV_NAME="randla-tf1"
```

Important current limitation:

- the custom TF1 backend requires an RGB-backed scene bundle with:
  - `scene.xyz`
  - `scene.rgb.csv`
  - `scene.metadata.json` where `rgb_available=true`
- the current end-to-end learned path is validated with RGB-backed rooms, but scan-quality gating and segment-level fusion thresholds still affect how much learned evidence is accepted per run
- `RANDLA_MULTIBLOCK_*` environment variables are still passed by
  `PipelineRunner` for diagnostic bridge runs and local comparisons. The
  boundary-sensitive production worker path remains the official-style
  S3DIS/voting path with deterministic voxel-membership projection.

### Nested RandLA reference checkout

The parent repository tracks `tmp/randla_official_reference/RandLA-Net` as a
gitlink-like nested checkout for reference code. If the parent repo shows this
path as changed, inspect it non-destructively:

```powershell
git status --porcelain=v2 tmp/randla_official_reference/RandLA-Net
git -C tmp/randla_official_reference/RandLA-Net status --short
```

Do not stage nested checkout artifacts into the parent repository. Generated
child files such as `__pycache__/` can make the parent show a dirty gitlink;
clean them only when they are clearly disposable and inside the nested checkout.

Run the worker manually from the repository root:

```powershell
conda run -n randla-tf1 python -m uvicorn ml.randla_worker:app --host 127.0.0.1 --port 8000
```

The `randla-tf1` environment is Python 3.7 because TensorFlow 1.15 is the
checkpoint runtime. Install the tested worker/runtime pins with:

```powershell
conda run -n randla-tf1 python -m pip install --upgrade "pip<24"
conda run -n randla-tf1 python -m pip install -r ml\requirements-randla-tf1-worker.txt
```

`GET /health` returns ready only when the selected area-specific checkpoint bundle contains:

- `checkpoint`
- one matching `.meta`
- one matching `.index`
- one matching `.data-*`

The **PipelineRunner** console app can auto-launch this worker through the local Conda executable configured in `config/pipeline_runtime.local.yaml`.

## Archived BIM-Net++ sidecar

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
