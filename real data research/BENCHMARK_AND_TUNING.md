# Structural pipeline: benchmarks and tuning (Phase 0)

This document supports **repeatable validation** of the geometric pipeline on real scans before adding optional preprocessors (SOR, DBSCAN) or changing defaults. It complements [PROJECT_ARCHITECTURE_CURRENT_STATE.md](./PROJECT_ARCHITECTURE_CURRENT_STATE.md).

## Recommended benchmark set

Prepare **1–3** ASCII `.xyz` patches (convert from E57/LAZ externally if needed):

| Patch type | What to check |
|------------|----------------|
| Wall + door jamb | Hybrid density preserves opening boundaries; region growing does not shred the wall into unusable fragments. |
| Noisy / reflective zone | Whether SOR (`--sor`) or tuning alone is enough before DBSCAN. |
| Large room | Runtime, memory, segment count, coverage % after region growing. |

Synthetic baseline: generate `room.xyz` with `TestDataGenerator` for regression runs.

## Metrics to record each run

The runner prints a **JSON summary** at the end (point counts, `stageMetrics`). Capture:

- `inputPoints`, `reducedPoints`, `pointsWithNormals`
- `segments` (region count)
- Per-stage `durationMs`, `inputPoints` / `outputPoints` where applicable
- If post-assign is on: log lines for orphans before/after and assigned count

Optional: note **peak RAM** from Task Manager for very large clouds (not in JSON today).

## Parameter sweep order (region growing)

As documented in the architecture file:

1. **`--curvature-threshold`** — increase toward 0.08–0.12 if corners stay unassigned.
2. **`--segment-angle`** — widen toward 8–12° if normals disagree at junctions.
3. **`--segment-k`** — increase to bridge thin gaps between same-surface points.
4. **`--post-assign`** — assign orphan points to nearest compatible segment (see architecture doc).

Then adjust **density**:

- **`--hybrid`** + **`--min-distance`** when voxel size is aggressive or edges matter.
- **`--sor`** (after implementation): use when isolated noise spikes dominate.

## Example commands

```bash
# Baseline (from PointCloudPipeline folder)
dotnet run --project PipelineRunner -- path\to\patch.xyz 0.02 --output-dir .\out_baseline

# Hybrid + post-assign
dotnet run --project PipelineRunner -- path\to\patch.xyz 0.02 --hybrid --min-distance 0.025 --post-assign --output-dir .\out_hybrid

# Optional SOR after downsampling (median+MAD threshold; default mult=2)
dotnet run --project PipelineRunner -- path\to\patch.xyz 0.02 --sor --output-dir .\out_sor

# Optional DBSCAN after normals (defaults: eps 0.12 m, minPoints 4 — tune per scale)
dotnet run --project PipelineRunner -- path\to\patch.xyz 0.02 --dbscan --output-dir .\out_dbscan

# Placeholder segment classification (after PCA)
dotnet run --project PipelineRunner -- path\to\patch.xyz 0.02 --run-segment-classification --write-feature-csv --output-dir .\out_cls
```

## Results table (fill in locally)

| Run ID | Input | Voxel | Mode | Segment params | Post-assign | Points clustered % | Segments | Notes |
|--------|-------|-------|------|----------------|-------------|-------------------|----------|-------|
| | | | | | | | | |

Keep this table in your lab notebook or duplicate this file per milestone so history is preserved.
