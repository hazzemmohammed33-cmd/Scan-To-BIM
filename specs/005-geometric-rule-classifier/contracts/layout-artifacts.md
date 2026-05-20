# Contract: Registration and Layout Artifacts

## Artifacts

- `*_registration_report.json`
- `*_slab_candidates.json`
- `*_storey_cloud_index.json`
- `*_layout_candidates.json`
- `*_layout_graph.json`
- `*_space_candidates.json`
- `*_opening_candidates.json`

## Registration Report

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "status": "skipped|final|review_required|failed",
  "source_ids": ["string"],
  "transforms": [
    {
      "registration_id": "string",
      "source_scan_id": "string",
      "target_scan_id": "string",
      "transform_matrix_4x4": [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]],
      "error_metrics": {},
      "method_ids": ["registration.icp_refinement"]
    }
  ],
  "warnings": []
}
```

Single-scan runs must emit `status=skipped`.

## Layout Candidate

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "candidates": [
    {
      "layout_candidate_id": "string",
      "candidate_type": "slab|storey|wall|floor|ceiling|line|zone|opening",
      "geometry": {},
      "support_count": 0,
      "fit_metrics": {},
      "topology_warnings": [],
      "source_segment_ids": ["string"],
      "source_ids": ["string"],
      "method_ids": ["layout.plane_surface_fit"],
      "status": "final|candidate|review_required|failed"
    }
  ]
}
```

## Validation Rules

- Plane/surface candidates must include fit metrics.
- Line candidates must include support counts and merge/topology decisions.
- Zone/opening candidates must carry review/final status.
- Non-Manhattan geometry must not be forced to orthogonal topology.
- Method IDs must resolve to the spec registry.
