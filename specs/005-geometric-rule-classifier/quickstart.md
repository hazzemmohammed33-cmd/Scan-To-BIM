# Quickstart: Geometric Rule Segmenter and Classifier

## Prerequisites

- Windows workstation.
- .NET SDK compatible with `net10.0`.
- Python environment with `ml/requirements.txt` installed for deterministic sidecars.
- Local scan input, preferably E57. Existing `.xyz` files remain valid fallback/internal smoke inputs.

Smoke-test output paths under `.tmp/005-geometric-rule-classifier/` are created by the commands below at runtime. They are disposable generated intermediates and must remain untracked.

## 1. Build

```powershell
dotnet build .\PointCloudPipeline.slnx
```

Expected: build succeeds without requiring BIM-Net or cloud services.

## 2. Smoke Run With Existing XYZ Input

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  .\room.xyz `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\xyz-smoke `
  --sor true `
  --sor-mean-k 20 `
  --sor-std-mult 2.0 `
  --dbscan true `
  --write-feature-csv true `
  --run-segment-classification true
```

Expected artifacts:

- reduced/filtered point cloud artifacts.
- scan-quality preflight report when classification is enabled.
- segment feature CSV.
- segment classification artifact.
- structured run summary.

## 3. E57 Ingest Smoke

When an E57 sample is available:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\sample.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\e57-smoke `
  --run-segment-classification true
```

Expected:

- `*_ingest_report.json` identifies E57 as the preferred open/vendor-neutral AEC scan-exchange input.
- `io.e57_input` appears in method IDs.
- RGB/intensity/source metadata preservation status is recorded.
- normalized processing artifact is written for downstream deterministic stages.

## 4. Floor/Zone-Scale Partition Smoke

For inputs above 50M raw points, configure partitioned/bounded-memory processing once implemented:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\floor-or-zone.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\partition-smoke `
  --run-segment-classification true
```

Expected:

- cleaning report includes partition parameters.
- bounded-memory status is recorded.
- no all-pairs neighbor stage is used.

## 5. Layout and BIM Handoff Smoke

After layout and handoff stages are implemented:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\room-or-zone.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\bim-smoke `
  --run-segment-classification true `
  --export-mode ifc
```

Expected artifacts:

- `*_layout_candidates.json`
- `*_layout_graph.json`
- `*_space_candidates.json`
- `*_opening_candidates.json`
- `*_hvac_fits.json`
- `*_bim_handoff.json`
- `building.ifc` when final export is requested and validated high-confidence objects exist.
- `*_revit_bim_qa.json`

## 6. Contract Validation

Run the artifact validator once implemented:

```powershell
python .\ml\validate_artifacts.py `
  --input-dir .\.tmp\005-geometric-rule-classifier\bim-smoke `
  --contracts .\specs\005-geometric-rule-classifier\contracts
```

Expected:

- all durable JSON artifacts include `schema_version`.
- method IDs resolve to the spec registry.
- review-only candidates are excluded from final IFC/Revit elements.
- BIM handoff objects include source coordinate metadata and project/local transform.

## 7. Required Failure Checks

These failures must stop before final BIM export:

- unreadable or unsupported input.
- missing or invalid required config.
- failed mandatory scan-quality gate.
- malformed durable artifact schema.
- low-confidence or unsupported candidate selected for final IFC/Revit export.
- multi-scan registration requested but failed without review status.
