# Contract: BIM-Net Predict Endpoint (T3)

## Endpoint

`POST /predict_bimnet`

## Request

```json
{
  "segment_id": 123,
  "voxel_grid": [[[false, true, ...]]]
}
```

Rules:
- `segment_id` identifies the segment in the current run.
- `voxel_grid` is exactly `96 x 96 x 96` boolean occupancy.

## Response

```json
{
  "segment_id": 123,
  "labels": [2],
  "confidences": [0.91]
}
```

Rules:
- `labels` and `confidences` arrays contain one prediction for current stage usage.
- Confidence is expected in `[0,1]`.

## Runtime Semantics

- Per-segment request timeout is 5 seconds.
- Timeout, HTTP error, malformed JSON, or shape mismatch is treated as Tier-A failure and triggers Tier-B fallback for that segment.
- After 3 consecutive Tier-A failures/timeouts in one run, Tier-A is disabled for remainder of run.

## Class Mapping Policy (T3)

- Supported architectural class IDs are mapped to existing `SegmentLabel` values.
- Door/window/stair predictions are mapped to `Clutter` in this sprint.
- Unknown class IDs are treated as Tier-A rejection and reclassified via Tier-B.
