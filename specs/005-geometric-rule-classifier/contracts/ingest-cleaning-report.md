# Contract: Ingest and Cleaning Reports

## Artifacts

- `*_ingest_report.json`
- `*_cleaning_report.json`
- `*_cleaned.xyz` or equivalent normalized cloud.
- `*_reduced.xyz` or equivalent reduced cloud.

## Ingest Report Schema

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "input_path": "string",
  "input_format": "e57",
  "standard_reference": "ASTM E2807/E57",
  "source_ids": ["string"],
  "units": "m",
  "point_count_raw": 0,
  "bounds_source": {
    "min": [0.0, 0.0, 0.0],
    "max": [0.0, 0.0, 0.0]
  },
  "has_rgb": true,
  "has_intensity": true,
  "metadata_preservation_status": "preserved|partial|missing",
  "normalized_artifacts": ["string"],
  "method_ids": ["io.e57_input"],
  "warnings": []
}
```

## Cleaning Report Schema

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "input_point_count": 0,
  "output_point_count": 0,
  "filters": [
    {
      "method_id": "clean.statistical_outlier",
      "enabled": true,
      "parameters": {},
      "input_point_count": 0,
      "output_point_count": 0,
      "removed_point_count": 0
    }
  ],
  "partitioning": {
    "enabled": false,
    "partition_size_points": 0,
    "partition_count": 0,
    "bounded_memory_status": "not_required|used|failed"
  },
  "timings_ms": {},
  "method_ids": [
    "clean.statistical_outlier",
    "clean.radius_outlier",
    "clean.conditional_passthrough",
    "downsample.voxel_grid"
  ],
  "warnings": []
}
```

## Validation Rules

- `schema_version` is required.
- `input_format=e57` must include ASTM E57/E2807 standard reference.
- Runs above 50M raw points must set `partitioning.enabled=true` or fail.
- Point counts must be internally consistent.
- RGB/intensity preservation status must not be silently dropped.
- Filter method IDs must resolve to the spec registry.
