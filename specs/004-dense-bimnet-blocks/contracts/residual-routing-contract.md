# Contract: Residual Routing and Fragmentation Report

## Artifact

`*_dense_residual_routing.json`

## Shape

```json
{
  "schema_version": "1.0",
  "fallback_policy": "tier_b_geometry_for_residuals",
  "residuals": [
    {
      "reason": "low_confidence",
      "point_count": 1234,
      "recommended_path": "tier_b_geometry"
    },
    {
      "reason": "hvac_like",
      "point_count": 95,
      "recommended_path": "hvac_geometry"
    }
  ],
  "fragmentation": [
    {
      "label": "Wall",
      "component_count": 7,
      "small_component_count": 3,
      "largest_component_point_count": 10123,
      "fragmentation_score": 0.42
    }
  ],
  "warnings": [
    "Wall predictions fragmented across multiple disconnected components."
  ]
}
```

## Residual Reasons

Allowed `reason` values:

- `low_confidence`
- `clutter`
- `uncovered`
- `unknown_class`
- `hvac_like`
- `sidecar_unavailable`
- `malformed_prediction`

## Rules

- Low-confidence, clutter, unknown, and uncovered predictions must remain available to deterministic Tier-B geometry.
- HVAC-like regions must route to geometric HVAC processing, not BIM-Net.
- Fragmentation warnings must be produced for wall, floor, and ceiling when disconnected components suggest unusable final BIM surfaces.
- The artifact is diagnostic and routing-oriented; it is not the final `segments.json` handoff.
