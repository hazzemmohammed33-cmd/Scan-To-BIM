# Quickstart: Tier-B Preflight Classifier

Run from the repository root on branch `002-tier-b-preflight-classifier`.

## 0. Generate smoke-test fixtures

The `.tmp/` directory is ignored and disposable. Generate these fixtures before running the smoke commands on a fresh checkout.

```powershell
$dir = Join-Path (Get-Location) '.tmp/t2'
New-Item -ItemType Directory -Force -Path $dir | Out-Null

function Write-PlanePair($path, [int]$n, [double]$topZ, [double]$spacing = 0.016) {
  $writer = [System.IO.StreamWriter]::new($path, $false, [System.Text.Encoding]::ASCII)
  try {
    for ($i = 0; $i -lt $n; $i++) {
      $x = $i * $spacing
      for ($j = 0; $j -lt $n; $j++) {
        $y = $j * $spacing
        $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, $y, 0.0))
        $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, $y, $topZ))
      }
    }
  } finally {
    $writer.Dispose()
  }
}

Write-PlanePair (Join-Path $dir 'valid.xyz') 120 3.0
Write-PlanePair (Join-Path $dir 'sparse.xyz') 10 3.0 0.20
Write-PlanePair (Join-Path $dir 'incomplete.xyz') 120 5.0
Write-PlanePair (Join-Path $dir 'degenerate_z.xyz') 120 1.0

$path = Join-Path $dir 'synthetic_indoor_zup_dense.xyz'
$writer = [System.IO.StreamWriter]::new($path, $false, [System.Text.Encoding]::ASCII)
try {
  $step = 0.02
  $width = 3.98
  $depth = 3.98
  $height = 2.98
  for ($i = 0; $i -le [int]($width / $step); $i++) {
    $x = $i * $step
    for ($j = 0; $j -le [int]($depth / $step); $j++) {
      $y = $j * $step
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, $y, 0.0))
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, $y, $height))
    }
  }
  for ($i = 0; $i -le [int]($width / $step); $i++) {
    $x = $i * $step
    for ($k = 0; $k -le [int]($height / $step); $k++) {
      $z = $k * $step
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, 0.0, $z))
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $x, $depth, $z))
    }
  }
  for ($j = 0; $j -le [int]($depth / $step); $j++) {
    $y = $j * $step
    for ($k = 0; $k -le [int]($height / $step); $k++) {
      $z = $k * $step
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f 0.0, $y, $z))
      $writer.WriteLine(('{0:F4} {1:F4} {2:F4}' -f $width, $y, $z))
    }
  }
} finally {
  $writer.Dispose()
}
```

## 1. Build the C# solution

```powershell
dotnet build
```

Expected: build succeeds with the new feature fields, classifier, and config loading code.

## 2. Run preflight on a valid reduced room cloud

Use a reduced-cloud `.xyz` emitted after Stage 1 density reduction. For manual script testing, a representative reduced fixture may be used.

```powershell
python ml/scan_quality_preflight.py `
  --input .tmp/t2/valid.xyz `
  --output .tmp/t2/preflight.json `
  --thresholds config/scan_quality_thresholds.yaml
```

Expected:
- exit code `0`
- `.tmp/t2/preflight.json` exists
- `z_bands.floor` and `z_bands.ceiling` exist
- the two bands are at least 2 meters apart
- both `passes` values are `true`
- `doc_p50` and `doc_p10` are local 3D voxel-subvolume occupancy percentiles, not XY-column vertical-span ratios

## 2a. Verify structural-only runs skip Python preflight

```powershell
dotnet run --project PipelineRunner -- .tmp/t2/synthetic_indoor_zup_dense.xyz `
  --output-dir .tmp/t2/structural_only `
  --python-exe python-does-not-exist
```

Expected:
- exit code `0`
- no `*_preflight.json` is required or emitted
- normal C# structural stages still run
- Python/SciPy availability is not required unless classification or export needs preflight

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

Use a Z-up synthetic room for this feature. The repository's historical `room.xyz` fixture uses Y-up coordinates, so it is useful for legacy pipeline checks but not for validating T2 floor/ceiling Z-bands.

```powershell
dotnet run --project PipelineRunner -- .tmp/t2/synthetic_indoor_zup_dense.xyz `
  --run-segment-classification `
  --output-dir .tmp/t2/runner `
  --python-exe python
```

Expected:
- preflight runs before classification
- the runner aborts if preflight fails
- on a valid synthetic indoor scan, classifications include at least one `Floor`, one `Ceiling`, and one `Wall`
- Tier-B leaves zero `Unknown` labels

## 7. Inspect feature CSV when enabled

```powershell
dotnet run --project PipelineRunner -- .tmp/t2/synthetic_indoor_zup_dense.xyz `
  --run-segment-classification `
  --write-feature-csv `
  --output-dir .tmp/t2/runner `
  --python-exe python
```

Expected: any emitted feature CSV includes `centroid_z`, `normal_z`, `area_m2`, and `aabb_aspect_ratio` columns with finite values.
