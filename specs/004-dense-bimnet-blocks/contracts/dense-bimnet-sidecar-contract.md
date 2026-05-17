# Contract: Dense BIM-Net Sidecar Endpoint

## Endpoint

`POST /predict_bimnet_dense`

## Request

```json
{
  "schema_version": "1.0",
  "block_id": "block_000123",
  "voxel_size_m": 0.02,
  "origin_world": { "x": -21.12, "y": 33.71, "z": 0.04 },
  "voxel_grid": [[[false, true]]]
}
```

Rules:

- `voxel_grid` is exactly `96 x 96 x 96`.
- `voxel_size_m` is `0.02`.
- `origin_world` identifies the world-space minimum corner of the block.
- Empty blocks should not be sent.

## Response

```json
{
  "schema_version": "1.0",
  "block_id": "block_000123",
  "labels": [[[0, 1]]],
  "confidences": [[[0.91, 0.84]]],
  "class_names": {
    "0": "wall",
    "1": "floor",
    "2": "roof",
    "3": "door",
    "4": "window",
    "5": "beam",
    "6": "column",
    "7": "stair"
  }
}
```

Rules:

- `labels` and `confidences` are each exactly `96 x 96 x 96`.
- Confidence values are finite and in `[0,1]`.
- Unknown labels are residual/fallback, not final architectural labels.
- Door, window, and stair stay visible dense QA predictions and must be marked as deferred architecture by the C# routing layer. They are not promoted to final handoff classes in this feature.

## Failure Semantics

- HTTP error, timeout, malformed JSON, shape mismatch, non-finite confidence, unsupported schema version, or missing model means dense BIM-Net is unavailable for that block/run.
- The C# pipeline must route affected points/regions to deterministic Tier-B/fallback rather than crash after partial output.
- Configuration errors such as invalid voxel size or block shape should fail fast before inference.
