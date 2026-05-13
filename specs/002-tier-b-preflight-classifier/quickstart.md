# Quickstart: Tier-B Preflight Classifier

Run from the repository root on branch `002-tier-b-preflight-classifier`.

## 1. Build the C# solution

```powershell
dotnet build
```

Expected: build succeeds with the new feature fields, classifier, and config loading code.

## 2. Run preflight on a valid reduced room cloud

Use a reduced-cloud `.xyz` emitted after Stage 1 density reduction. For manual script testing, a representative reduced fixture may be used.

```powershell
python ml/scan_quality_preflight.py `
  --input room.xyz `
  --output .tmp/t2/preflight.json `
  --thresholds config/scan_quality_thresholds.yaml
```

Expected:
- exit code `0`
- `.tmp/t2/preflight.json` exists
- `z_bands.floor` and `z_bands.ceiling` exist
- the two bands are at least 2 meters apart
- both `passes` values are `true`

## 3. Run preflight on a sparse cloud

Create or reuse a deliberately sparse `.xyz` fixture with p10 density below `1000` points per cubic meter, then run:

```powershell
python ml/scan_quality_preflight.py `
  --input .tmp/t2/sparse.xyz `
  --output .tmp/t2/sparse_preflight.json `
  --thresholds config/scan_quality_thresholds.yaml
```

Expected:
- non-zero exit code
- stderr explains the failed density or completeness gate
- no downstream model output is emitted by the runner

## 4. Run preflight on a degenerate Z-histogram

Create or reuse a fixture with fewer than two valid floor/ceiling peaks or peaks less than 2 meters apart, then run:

```powershell
python ml/scan_quality_preflight.py `
  --input .tmp/t2/degenerate_z.xyz `
  --output .tmp/t2/degenerate_preflight.json `
  --thresholds config/scan_quality_thresholds.yaml
```

Expected:
- non-zero exit code
- stderr explains the Z-band detection failure
- no fallback floor/ceiling bands are treated as successful output

## 5. Run preflight on an incomplete cloud

Create or reuse a deliberately incomplete `.xyz` fixture with p10 completeness below `0.5`, then run:

```powershell
python ml/scan_quality_preflight.py `
  --input .tmp/t2/incomplete.xyz `
  --output .tmp/t2/incomplete_preflight.json `
  --thresholds config/scan_quality_thresholds.yaml
```

Expected:
- non-zero exit code
- stderr explains the failed completeness gate
- no downstream model output is emitted by the runner

## 6. Run Tier-B classification smoke test

```powershell
dotnet run --project PipelineRunner -- room.xyz --run-segment-classification --output-dir .tmp/t2
```

Expected:
- preflight runs before classification
- the runner aborts if preflight fails
- on a valid synthetic indoor scan, classifications include at least one `Floor`, one `Ceiling`, and one `Wall`
- Tier-B leaves zero `Unknown` labels

## 7. Inspect feature CSV when enabled

```powershell
dotnet run --project PipelineRunner -- room.xyz --run-segment-classification --write-feature-csv --output-dir .tmp/t2
```

Expected: any emitted feature CSV includes `centroid_z`, `normal_z`, `area_m2`, and `aabb_aspect_ratio` columns with finite values.
