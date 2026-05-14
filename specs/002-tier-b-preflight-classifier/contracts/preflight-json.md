# Contract: preflight.json

## Producer

`ml/scan_quality_preflight.py`

## Input Artifact

The script consumes a persisted reduced-cloud `.xyz` artifact emitted immediately after Stage 1 density reduction. It must not silently fall back to the raw input scan.

## Consumers

- `PipelineRunner` checks the process exit code and aborts on failure.
- C# classification code consumes `z_bands.floor` and `z_bands.ceiling` for Tier-B classification.
- Structural-only C# runs that do not request classification or building-model export do not require this artifact.

## JSON Shape

```json
{
  "schema_version": "1.0",
  "z_bands": {
    "floor": { "low": 0.0, "high": 0.12 },
    "ceiling": { "low": 2.68, "high": 2.92 }
  },
  "pd_pts_per_m3_p50": 14000.0,
  "pd_pts_per_m3_p10": 4200.0,
  "doc_p50": 0.91,
  "doc_p10": 0.77,
  "passes": {
    "pd_p10_above_threshold": true,
    "doc_p10_above_threshold": true
  }
}
```

## Required Behavior

- `schema_version` must be `"1.0"`.
- Both Z-bands are required on success.
- Floor and ceiling peak centers must be at least 2 meters apart.
- `pd_pts_per_m3_p10` is compared to `pd_pts_per_m3_p10_min`.
- `doc_p10` is compared to `doc_p10_min`.
- `doc_p50` and `doc_p10` are computed from local 3D voxel-subvolume occupancy scores, not XY-column vertical-span ratios.
- If either pass flag is false, the script exits non-zero.
- If valid Z-bands cannot be detected, the script exits non-zero.

## CLI Contract

Required:
- `--input <path>`: reduced `.xyz` cloud emitted after Stage 1 density reduction.
- `--output <path>`: `preflight.json` destination.

Optional:
- `--thresholds <path>`: defaults to `config/scan_quality_thresholds.yaml`.
- `--voxel-size <meters>`: voxel size used for PD/DOC metrics.

## Error Contract

Errors must be printed clearly to stderr and return a non-zero exit code:
- input file missing or unreadable
- malformed threshold file
- fewer than two valid Z peaks
- floor/ceiling peaks less than 2 meters apart
- density threshold failure
- completeness threshold failure
