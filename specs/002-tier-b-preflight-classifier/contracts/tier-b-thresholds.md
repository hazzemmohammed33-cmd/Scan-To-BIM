# Contract: config/tier_b_thresholds.yaml

## Purpose

Durable tuning surface for the deterministic Tier-B classifier.

## YAML Shape

```yaml
min_floor_area_m2: 4.0
min_ceiling_area_m2: 4.0
min_wall_height_m: 1.5
horizontal_normal_z_min: 0.85
wall_normal_z_abs_max: 0.2
floor_planarity_min: 0.4
ceiling_planarity_min: 0.4
wall_planarity_min: 0.5
cylinder_linearity_min: 0.7
cylinder_sphericity_max: 0.05
duct_planarity_min: 0.5
duct_linearity_min: 0.4
duct_aspect_min: 4.0
```

## Decision Cascade

First match wins:

1. Floor: centroid Z in floor band, abs(normal Z) above `horizontal_normal_z_min`, planarity above `floor_planarity_min`, and area above `min_floor_area_m2`.
2. Ceiling: centroid Z in ceiling band, abs(normal Z) above `horizontal_normal_z_min`, planarity above `ceiling_planarity_min`, and area above `min_ceiling_area_m2`.
3. Wall: abs(normal Z) below `wall_normal_z_abs_max`, planarity above `wall_planarity_min`, and AABB height above `min_wall_height_m`.
4. HvacCandidate: either cylinder-like (`Linearity` above `cylinder_linearity_min` and `Sphericity` below `cylinder_sphericity_max`) or duct-like (`Planarity` above `duct_planarity_min`, `Linearity` above `duct_linearity_min`, and `AABBAspectRatio` above `duct_aspect_min`).
5. Clutter: default label.

## Validation

- Every configured numeric value must be finite.
- Area and height thresholds must be positive.
- Aspect threshold must be at least 1.
- Malformed config fails clearly before classification.
