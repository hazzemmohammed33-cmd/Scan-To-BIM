# Contract: IFC/Revit QA Report

## Artifacts

- `building.ifc` when IFC export is requested and final objects exist.
- `*_revit_bim_qa.json`

## QA Schema

```json
{
  "schema_version": "1.0",
  "run_id": "string",
  "export_mode": "ifc|revit|both|json_only",
  "ifc_schema": "IFC4",
  "standard_references": [
    "buildingSMART IFC/ISO 16739",
    "Autodesk ReCap/Revit point-cloud documentation"
  ],
  "final_object_count": 0,
  "review_only_count": 0,
  "blocked_count": 0,
  "export_gate_config": {
    "min_confidence": 0.85,
    "required_fit_metrics": true,
    "exclude_review_required": true
  },
  "warnings": [],
  "errors": [],
  "blocked_candidates": [
    {
      "candidate_id": "string",
      "reason": "low_confidence|unsupported_geometry|schema_error|quality_gate_failed"
    }
  ],
  "revit_point_cloud_link_status": {
    "raw_input_format": "e57",
    "requires_recap_indexing": true,
    "rcp_rcs_available": false,
    "method_id": "io.recap_rcp_rcs_link"
  }
}
```

## Validation Rules

- IFC export must identify schema/version.
- Final IFC/Revit objects must match handoff objects with `promotion_status=final_export`.
- Low-confidence, unsupported, and `review_required` objects must be counted and explained.
- Revit point-cloud link status must distinguish raw E57 from ReCap `.rcp`/`.rcs`.
- Errors block final export-ready status.
