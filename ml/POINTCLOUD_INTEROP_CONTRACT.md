## Point Cloud Interop Contract (v1.0.0)

This document freezes the minimal interchange contract between the current C# pipeline and an external PCL/Open3D sidecar.

### Goals

- Preserve geometry required by the current C# engine (`X Y Z`).
- Preserve RGB and optional labels for color-aware and semantic experiments.
- Keep exchange format line-based and CSV-based for low-friction debugging.
- Avoid hard coupling to one runtime (C#, C++, Python).

### Contract Scope

- **Producer examples:** `ml/s3dis_converter.py`, any future C# exporter.
- **Consumer examples:** `PipelineRunner` (geometry-only), Open3D/PCL prototype scripts.

### Directory Layout (Per Scene)

Required:

- `scene.xyz`
- `scene.metadata.json`

Optional but strongly recommended:

- `scene.rgb.csv`
- `scene.labels.csv`

### File Contracts

#### `scene.xyz` (required)

- UTF-8 text, one point per line.
- Columns: `X Y Z` (whitespace-separated, invariant culture decimal point).
- No header required.
- Point index is implicit by line order starting at `0`.

#### `scene.rgb.csv` (optional)

- UTF-8 CSV with header:
  - `point_index,r,g,b`
- `point_index` must align with `scene.xyz` row index.
- `r,g,b` are integer color channels in `[0,255]`.

#### `scene.labels.csv` (optional)

- UTF-8 CSV with header:
  - `point_index,semantic_class,instance_id,source_file`
- `point_index` must align with `scene.xyz` row index.
- `semantic_class` is a lowercase class token when possible.
- `instance_id` can be empty if unknown.
- `source_file` can be empty if unavailable.

#### `scene.metadata.json` (required)

- Must validate against `ml/pointcloud_interop_schema.json`.
- Must include at least:
  - `interop_contract_version`
  - `point_count`
  - source traceability fields
  - conversion warnings

### Alignment Rules

- If `scene.rgb.csv` is present, it must contain exactly `point_count` rows.
- If `scene.labels.csv` is present, it must contain exactly `point_count` rows.
- Consumers may proceed without RGB/labels, but must log capability downgrade.

### C# Compatibility Notes

- Current C# reader (`PointCloudEngine/IO/XyzFileHandler.cs`) reads only first three columns from each line.
- This contract intentionally keeps `scene.xyz` geometry-only to avoid reader changes.
- RGB/labels remain sidecar files for experiments and future integration.

### Sidecar Processing Expectations

- Open3D/PCL sidecars should read `scene.xyz` as the canonical geometry source.
- If available, attach `scene.rgb.csv` to enable color-aware segmentation methods.
- If available, use `scene.labels.csv` only for evaluation/benchmarking, not as runtime assumptions.

### Versioning

- Current version: `1.0.0`.
- Backward-compatible additions may add optional fields only.
- Breaking changes require bumping major version and converter/consumer updates.
