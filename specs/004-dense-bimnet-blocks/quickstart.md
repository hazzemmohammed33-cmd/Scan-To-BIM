# Quickstart: Dense BIM-Net Block Semantic Prior

Run from the repository root on branch `004-dense-bimnet-blocks`.

## 1. Build

```powershell
dotnet build .\PointCloudPipeline.slnx
```

Expected: build succeeds.

## 2. Confirm BIM-Net Sidecar Readiness

```powershell
conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
```

In another shell:

```powershell
Invoke-RestMethod http://localhost:8000/health
```

Expected:

```json
{"status":"ok"}
```

## 3. Dense Endpoint Smoke Test

Send one synthetic 96-cube occupancy block to the new dense endpoint.

Expected:

- response has `schema_version: "1.0"`
- `labels` shape is `96 x 96 x 96`
- `confidences` shape is `96 x 96 x 96`
- all confidence values are in `[0,1]`

## 4. Runner Dense Classification Smoke Test

```powershell
$Scan2BimPython = (& conda run -n scan2bim python -c "import sys; print(sys.executable)").Trim()

dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  "D:\ITI\pco data\converted\s3dis_smoke\Area_1\office_1\scene.xyz" `
  --run-segment-classification `
  --dense-bimnet-blocks `
  --write-feature-csv `
  --output-dir .\.tmp\dense_bimnet_office_1 `
  --python-exe $Scan2BimPython
```

Expected artifacts:

- `scene_dense_semantic_field.json`
- `scene_dense_semantic_labels.xyz`
- `scene_dense_residual_routing.json`
- existing `scene_segment_classifications.csv`
- existing `scene_semantic_labels.xyz`

Expected behavior:

- Dense BIM-Net is the primary architectural classifier when sidecar is ready.
- Clutter, low-confidence, uncovered, deferred door/window/stair, and HVAC-like regions remain routed to deterministic geometry or reviewer attention.
- Overlapping block predictions are merged by confidence-weighted voting.
- Wall, floor, and ceiling predictions receive deterministic semantic candidate IDs when they can be grouped coherently.

## 5. Sidecar-Unavailable Fallback

```powershell
$Scan2BimPython = (& conda run -n scan2bim python -c "import sys; print(sys.executable)").Trim()

dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  "D:\ITI\pco data\converted\s3dis_smoke\Area_1\office_1\scene.xyz" `
  --run-segment-classification `
  --dense-bimnet-blocks `
  --bimnet-endpoint http://127.0.0.1:65530/predict_bimnet_dense `
  --output-dir .\.tmp\dense_bimnet_fallback `
  --python-exe $Scan2BimPython
```

Expected:

- run completes through deterministic Tier-B fallback
- no final architectural labels depend on unavailable dense BIM-Net
- residual routing artifact records sidecar unavailability if emitted

## 6. Inspect QA Outputs

Summarize final segment labels:

```powershell
Import-Csv .\.tmp\dense_bimnet_office_1\scene_segment_classifications.csv |
  Group-Object label,source |
  Sort-Object Count -Descending |
  Select-Object Count,Name
```

Open in CloudCompare:

```text
.\.tmp\dense_bimnet_office_1\scene_dense_semantic_labels.xyz
```

Use column mapping:

```text
X Y Z R G B
```

## 7. Fragmentation Review

Open:

```text
.\.tmp\dense_bimnet_office_1\scene_dense_residual_routing.json
```

Also inspect semantic candidate summaries in:

```text
.\.tmp\dense_bimnet_office_1\scene_dense_semantic_field.json
```

Expected:

- wall/floor/ceiling candidate IDs and component counts are reported when present
- fragmented architectural predictions are either grouped into semantic candidates or flagged
- fallback counts are visible for clutter, low-confidence, uncovered, deferred door/window/stair, and HVAC-like regions
