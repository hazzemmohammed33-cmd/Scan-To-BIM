# Segment feature CSV contract

This document is the **stable contract** between the C# pipeline export and Tier 2 training in this folder.

## Producer

- [`PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`](../PointCloudEngine/IO/SegmentFeatureCsvWriter.cs) writes UTF-8 CSV with **one row per region-growing segment**.
- Enabled with `--write-feature-csv` on [`PipelineRunner`](../PipelineRunner/Program.cs).

## Header (exact column order)

```text
segment_index,point_count,linearity,planarity,sphericity,omnivariance,anisotropy,surface_variation,verticality,average_height,average_curvature,size_x,size_y,size_z
```

All numeric fields use **invariant culture** (`.` decimal separator) with **six** fractional digits in the writer.

## Semantics (summary)

| Column | Meaning |
|--------|---------|
| `segment_index` | Zero-based index matching `SegmentCluster.Index` / pipeline order. |
| `point_count` | Number of points in the segment. |
| `linearity` … `verticality` | PCA-derived shape descriptors (see `PcaFeatureExtractor`). |
| `average_height` | Mean Z of segment points (project coordinates). |
| `average_curvature` | Mean curvature from normal estimation. |
| `size_x`, `size_y`, `size_z` | Axis-aligned bounding box extent. |

## Training usage

- **Segment-level labels** are **not** produced by the C# pipeline. Join this CSV with externally supplied labels (e.g. by `segment_index` after manual annotation or heuristic matching).
- For **per-point** labeled data (e.g. Craslab ASCII), use [`train_pointwise_rf.py`](train_pointwise_rf.py) instead of treating this CSV as point labels.

## Versioning

If columns are added in the future, append to the **right** and bump a `schema_version` note in this file and in the writer.
