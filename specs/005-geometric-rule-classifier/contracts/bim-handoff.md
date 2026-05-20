# Contract: BIM Handoff

## Artifact

- `*_bim_handoff.json`

## Schema

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "units": "m",
  "source_ids": ["string"],
  "project_local_transforms": [
    {
      "transform_id": "string",
      "source_coordinate_system": "string",
      "project_coordinate_system": "string",
      "matrix_4x4": [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]],
      "origin_policy": "source_origin|project_origin|configured",
      "status": "final|review_required"
    }
  ],
  "objects": [
    {
      "bim_object_id": "string",
      "category": "Wall",
      "ifc_entity": "IfcWallStandardCase",
      "revit_hint": "Wall",
      "placement": {},
      "source_coordinates": {},
      "project_local_transform_id": "string",
      "geometry": {},
      "parameters": {},
      "confidence": 1.0,
      "status": "final|candidate|review_required|blocked",
      "promotion_status": "final_export|review_only|blocked",
      "source_candidate_ids": ["string"],
      "source_provenance": {},
      "method_ids": ["bim.ifc_revit_handoff"],
      "standard_references": ["buildingSMART IFC/ISO 16739"]
    }
  ],
  "warnings": []
}
```

## Validation Rules

- Every object must reference a project/local transform.
- Source coordinate metadata must remain available.
- `promotion_status=final_export` requires high-confidence validated geometry and `status=final`.
- Unless overridden by `config/bim_export.yaml`, `promotion_status=final_export` requires `confidence >= 0.85`, required object-type fit/support metrics, and no review-required or blocked flags.
- `review_only` and `blocked` objects must not appear as final IFC/Revit elements.
- Method IDs must resolve to the spec registry.
- IFC4/buildingSMART/ISO reference must be recorded when IFC export is requested.
