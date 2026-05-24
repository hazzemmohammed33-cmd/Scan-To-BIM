## Point Cloud Interop Contract (v1.1.0)

This document defines the active scene-level contract between the C# pipeline and
the local RandLA worker.

### Goals

- Preserve reduced-cloud point order as the canonical point identity.
- Keep the required geometry handoff lightweight and line-based.
- Allow optional RGB sidecars without making RGB mandatory.
- Surface checkpoint identity and geometry-only downgrade information explicitly.

### Scene Bundle Layout

Required per run:

- `scene.xyz`
- `scene.metadata.json`

Optional:

- `scene.rgb.csv`

### File Contracts

#### `scene.xyz` (required)

- UTF-8 text, one point per line.
- Columns: `X Y Z`, whitespace-separated, invariant-culture decimals.
- Point identity is the zero-based row index.

#### `scene.rgb.csv` (optional)

- UTF-8 CSV with header `point_index,r,g,b`
- `point_index` must align with `scene.xyz` row order.
- If absent, the worker must log geometry-only mode.

#### `scene.metadata.json` (required)

Must include at least:

- `interop_contract_version`
- `point_count`
- `rgb_available`
- `geometry_only`

Validation rules:

- `point_count` must match the number of rows in `scene.xyz`.
- If `rgb_available=true`, `scene.rgb.csv` must exist and align to the same point order.

### Request Contract

The pipeline sends one request per reduced scene.

Required fields:

- `scene_dir`
- `scene_xyz_path`
- `scene_metadata_path`

Optional fields:

- `scene_rgb_path`
- `label_space`
- `max_points_per_pass`
- `checkpoint_area`

Operational rules:

1. The active learned-model contract is scene-level, not per-segment voxel inference.
2. The worker may internally chunk large scenes, but it must return one merged prediction set keyed to the original point indices.
3. Geometry-only operation is allowed, but the downgrade must be explicit in logs or metadata.
4. The worker must report checkpoint identity back to C#.

### Response Contract

Required fields:

- `schema_version`
- `label_space`
- `point_count`
- `checkpoint_area`
- `checkpoint_snapshot`
- `predictions`

Optional fields:

- `chunked_internally`

Each prediction contains:

- `point_index`
- `class_id`
- `confidence`

Validation rules:

- `point_count` must match the exported scene bundle.
- `point_index` values must be unique and within range.
- `confidence` must be finite.

### Worker Readiness Contract

`GET /health` is ready only when the selected checkpoint bundle contains:

- `checkpoint`
- one matching `.meta`
- one matching `.index`
- one matching `.data-*`

Health output must include:

- `checkpoint_area`
- `checkpoint_snapshot`
- `checkpoint_format`
- `backend`

### Current Backend Note

The current repo implementation validates the TensorFlow checkpoint bundle shape
and preserves the full scene-level RandLA contract, but the point-labeling backend
is still the local experimental geometry bridge until a TensorFlow runtime is
installed on the target workstation.
