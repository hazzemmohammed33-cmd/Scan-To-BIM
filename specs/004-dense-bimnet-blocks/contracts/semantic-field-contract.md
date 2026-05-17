# Contract: World Semantic Field Artifact

## Artifact

`*_dense_semantic_field.json`

## Shape

```json
{
  "schema_version": "1.0",
  "voxel_size_m": 0.02,
  "block_size_m": 1.92,
  "stride_m": 0.96,
  "merge_strategy": "confidence_weighted_vote",
  "points": [
    {
      "point_index": 42,
      "x": -20.1,
      "y": 34.2,
      "z": 1.7,
      "label": "Wall",
      "confidence": 0.88,
      "source": "dense_bimnet",
      "vote_count": 4
    }
  ]
}
```

## Rules

- `schema_version` is required and must be `1.0`.
- Every covered reduced-cloud point has at most one merged record.
- If multiple blocks predict a point/voxel, confidence-weighted voting by class determines the label.
- `vote_count` records how many block predictions contributed.
- Points absent from `points` are considered uncovered residuals unless a separate sparse residual artifact records them explicitly.

## Label Mapping

Dense BIM-Net class IDs map through the same architectural vocabulary used by the active pipeline:

- `0 wall -> Wall`
- `1 floor -> Floor`
- `2 roof -> Ceiling`
- `3 door -> Clutter or deferred opening class depending on active IFC scope`
- `4 window -> Clutter or deferred opening class depending on active IFC scope`
- `5 beam -> Beam`
- `6 column -> Column`
- `7 stair -> Clutter or deferred stair class depending on active IFC scope`

## QA Visualization

The runner should also emit a visual QA artifact:

`*_dense_semantic_labels.xyz`

Columns:

```text
X Y Z R G B
```

Colors must be stable by label so reviewers can compare runs.
