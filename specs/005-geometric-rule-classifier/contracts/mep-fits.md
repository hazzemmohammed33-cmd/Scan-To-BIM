# Contract: MEP Fit Artifacts

## Artifact

- `*_hvac_fits.json`

## Schema

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "source_ids": ["string"],
  "candidates": [
    {
      "mep_candidate_id": "string",
      "candidate_type": "pipe|duct|elbow|tee|reducer|junction|unresolved_mep",
      "axis": {
        "origin": [0.0, 0.0, 0.0],
        "direction": [0.0, 0.0, 1.0]
      },
      "radius": null,
      "width": null,
      "height": null,
      "length": 0.0,
      "cross_section_metrics": {},
      "support_count": 0,
      "inlier_ratio": 0.0,
      "residual": 0.0,
      "topology_hints": [],
      "source_segment_ids": ["string"],
      "method_ids": ["mep.pipe_cylinder_fit"],
      "status": "candidate|review_required|final|failed"
    }
  ],
  "warnings": []
}
```

## Validation Rules

- Pipe candidates require axis, radius, length, residual, inlier ratio, and support count.
- Duct candidates require profile width/height or OBB/profile equivalent.
- Elbow/joint candidates require source pipe references or topology hints.
- Unsupported candidates remain `review_required`.
- No learned semantic inference is required; external semantic hints are optional and must be precomputed.
- Method IDs must resolve to the spec registry.
