# Contract: RandLA Scene Prediction

## Purpose

Define the request/response contract between the C# pipeline and the local RandLA worker.

## Schema

**Schema version**: `1.1.0`

## Request

The pipeline sends one request per reduced-scene bundle.

### Required fields

- `scene_dir`
- `scene_xyz_path`
- `scene_metadata_path`

### Optional fields

- `scene_rgb_path`
- `label_space`
- `max_points_per_pass`
- `checkpoint_area`

## Response

### Required fields

- `schema_version`
- `label_space`
- `point_count`
- `checkpoint_area`
- `checkpoint_snapshot`
- `predictions`

### Optional fields

- `chunked_internally`

Each `predictions` entry contains:

- `point_index`
- `class_id`
- `confidence`

## Operational Rules

1. This contract is scene-level and point-wise. It is not a per-segment BIM-Net voxel endpoint.
2. `scene.xyz` row order is the canonical reduced-cloud point order. The response must align predictions to that same identity.
3. The worker may internally chunk or window the scene when the point budget requires it, but it must still return one merged prediction set keyed to the original point indices.
4. If RGB is missing, the worker may continue in geometry-only mode, but logs and metadata must state that downgrade explicitly.
5. The worker must declare its effective `label_space` so C# can apply the correct mapping rules.
6. The worker health path must fail until a complete TensorFlow checkpoint bundle is present and loadable.

## Current Implementation Note

The current repository implementation already uses this scene-level contract,
validates the TensorFlow checkpoint bundle, and returns merged point
predictions with checkpoint identity. The validated path now includes the
custom TF1 XYZRGB bridge, RGB-backed C# scene export, and multi-block room
coverage. Geometry-only execution remains a supported downgrade mode when RGB is
absent, not the only learned-path implementation.

## Failure Semantics

- Health-check failure means the pipeline must skip RandLA and continue with Tier-B only.
- Missing `checkpoint`, `.meta`, `.index`, or matching `.data-*` files means the worker is not healthy and the pipeline must skip RandLA.
- Invalid request shape, path mismatch, or point-count mismatch must be treated as a failed RandLA attempt for the run.
- Unknown `label_space`, unmappable `class_id` values, duplicate point indices, or non-finite confidences must not be emitted as accepted learned evidence.
- Partial predictions may be returned only if the worker leaves point identity intact and the aggregation layer treats missing points as reduced coverage.
