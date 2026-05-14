# Data Model: Tier-B Preflight Classifier

## Preflight Report

Scan-quality artifact written before classification.

Fields:
- `schema_version`: must be `"1.0"`.
- `z_bands`: contains `floor` and `ceiling` Z-band records.
- `pd_pts_per_m3_p50`: median point density over voxelized cells.
- `pd_pts_per_m3_p10`: 10th percentile point density over voxelized cells.
- `doc_p50`: median DOC occupancy score over local 3D evaluation subvolumes.
- `doc_p10`: 10th percentile DOC occupancy score over local 3D evaluation subvolumes.
- `passes`: contains independent booleans for density and completeness thresholds.

Validation:
- Floor and ceiling bands are both required.
- Floor and ceiling peak centers must be at least 2 meters apart.
- If Z-band detection fails, the script exits non-zero and should not emit a misleading successful report.
- If either pass flag is false, the script exits non-zero and the runner aborts before model output.
- Preflight is required for semantic classification and building-model export paths, but structural-only C# runs skip it.

## Reduced Cloud Artifact

Stage 1 output consumed by preflight.

Fields:
- Path: local `.xyz` file written after density reduction.
- Contents: reduced point coordinates in the same coordinate system as the raw scan.

Validation:
- Artifact must exist before `scan_quality_preflight.py` runs.
- Artifact must be regenerated for each run rather than treated as a durable source of truth.
- Preflight must not substitute the raw input scan when the reduced artifact is missing.

## Z-Band

Height interval used by Tier-B classification.

Fields:
- `low`: lower Z bound in meters.
- `high`: upper Z bound in meters.

Validation:
- `low <= high`.
- Floor band must be below ceiling band.
- Each band uses FWHM around its detected peak with a minimum half-band of 0.10 m.

## Scan Quality Thresholds

Project-owned YAML defaults for preflight gating.

Fields:
- `pd_pts_per_m3_p10_min`: minimum acceptable p10 point density, default `1000`.
- `doc_p10_min`: minimum acceptable p10 local-subvolume occupancy completeness, default `0.5`.

Validation:
- Density threshold must be positive.
- Completeness threshold must be in `[0, 1]`.
- Missing or malformed config must fail with a clear configuration error.

## DOC Evaluation Subvolume

Local 3D voxel block used to compute completeness percentiles.

Fields:
- `occupied_voxels`: occupied voxels within the local evaluation subvolume.
- `possible_voxels`: total voxels in the local evaluation subvolume that lie inside the reduced cloud evaluation bounds.
- `doc_score`: `occupied_voxels / possible_voxels`, constrained to `[0, 1]`.

Validation:
- Subvolumes with zero possible voxels are ignored.
- `doc_p50` and `doc_p10` are percentiles across local `doc_score` values.
- The implementation must not use XY-column vertical-span ratios as DOC.

## Tier-B Thresholds

Project-owned YAML defaults for rule-based classification.

Fields:
- `min_floor_area_m2`: default `4.0`.
- `min_ceiling_area_m2`: default `4.0`.
- `min_wall_height_m`: default `1.5`.
- `horizontal_normal_z_min`: default `0.85`.
- `wall_normal_z_abs_max`: default `0.2`.
- `floor_planarity_min`: default `0.4`.
- `ceiling_planarity_min`: default `0.4`.
- `wall_planarity_min`: default `0.5`.
- `cylinder_linearity_min`: default `0.7`.
- `cylinder_sphericity_max`: default `0.05`.
- `duct_planarity_min`: default `0.5`.
- `duct_linearity_min`: default `0.4`.
- `duct_aspect_min`: default `4.0`.

Validation:
- Area and height thresholds must be positive.
- Normal and PCA descriptor thresholds must be finite.
- Aspect threshold must be greater than or equal to 1.

## Segment Features

Per-segment geometry and PCA measurements used by classification and downstream artifacts.

Existing fields:
- `SegmentIndex`, `PointCount`
- `Linearity`, `Planarity`, `Sphericity`, `Omnivariance`, `Anisotropy`, `SurfaceVariation`, `Verticality`
- `AverageHeight`, `AverageCurvature`
- `SizeX`, `SizeY`, `SizeZ`

New fields:
- `CentroidZ`: mean Z of the segment points.
- `NormalZ`: Z component of the smallest-eigenvalue eigenvector.
- `AreaM2`: projected area on the segment plane.
- `AABBAspectRatio`: longest divided by shortest non-zero AABB edge.

Validation:
- Values must be finite for all segments.
- Degenerate segments must receive safe fallback values and remain classifiable.
- The new fields must be present in feature CSV output and any T2 handoff artifact that serializes `SegmentFeatures`.

## Segment Label

Final Tier-B label for a segment.

Allowed T2 labels:
- `Floor`
- `Ceiling`
- `Wall`
- `HvacCandidate`
- `Clutter`

Validation:
- Tier-B assigns exactly one allowed label to every segment.
- `Unknown` must not remain after Tier-B classification.
- `HvacCandidate` is a candidate state for later HVAC fitting, not a final pipe or duct fit.
