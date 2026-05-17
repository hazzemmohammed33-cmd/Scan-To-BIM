# Segmentation and Tier-B Classification - Current Implemented State

## Purpose

This document explains how the pipeline currently turns an input `.xyz` point cloud into segmented geometry and semantic segment labels. It is based on the implemented source code on the T3 branch, not on the older handoff plan.

It focuses on three practical questions:

- How are elements segmented today?
- How does the Tier-B classifier assign labels after segmentation?
- Why are we seeing over-segmentation, wrong labels, and weak BIM-Net results?

## Important Corrections to Older Notes

The older placeholder-era description is no longer accurate.

- `PlaceholderSegmentClassifier` is not the active classifier path when classification is requested.
- `RuleBasedSegmentClassifier` is implemented and wired into `SegmentClassificationStage`.
- T3 adds a BIM-Net Tier-A sidecar path, but that path currently sends one region-growing segment at a time and reduces BIM-Net dense voxel output to one segment label.
- The active classification stage writes QA artifacts:
  - `*_segment_classifications.csv`
  - `*_semantic_labels.xyz`

## Current Runner Order

The active runner is `PipelineRunner/Program.cs`.

When running structural-only, use:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- input.xyz --output-dir .\.tmp\run
```

When running semantic classification, use:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- input.xyz `
  --run-segment-classification `
  --output-dir .\.tmp\run `
  --python-exe python
```

With classification enabled, the implemented stage order is:

1. Read input `.xyz`.
2. Density-reduce the cloud.
3. Run scan-quality preflight on the reduced cloud.
4. Estimate normals.
5. Optionally run DBSCAN noise removal.
6. Region-grow segments.
7. Extract PCA features per segment.
8. Classify segments through Tier-A/Tier-B routing.

## Step 1 - Read XYZ

**Implemented in:** `PointCloudEngine/IO/XyzFileHandler.cs`

The reader parses each non-comment, non-blank line as whitespace-separated coordinates:

```text
X Y Z
```

Only the first three columns are used. Extra columns such as RGB or labels are ignored by this reader.

Output:

```text
PointCloud -> List<Point3D>
```

## Step 2 - Density Reduction

**Implemented in:** `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs`

Default density mode is voxel-grid reduction.

Defaults from `PipelineConfig`:

| Setting | Default |
| --- | --- |
| `voxelSize` positional arg | `0.02` m |
| `--density-mode` | `voxel` |
| `--min-distance` for hybrid mode | `0.025` m |
| `--sor` | off |
| `--sor-mean-k` | `20` |
| `--sor-std-mult` | `2.0` |

The reduced cloud is saved as:

```text
*_reduced.xyz
```

when artifacts are enabled.

## Step 3 - Scan-Quality Preflight

**Implemented in:** `PointCloudEngine/Pipeline/Stages/ScanQualityPreflightStage.cs` and `ml/scan_quality_preflight.py`

This stage runs only when classification is requested. Structural-only runs skip it.

The runner saves the reduced cloud and invokes the Python preflight script. The preflight script computes:

- floor Z-band
- ceiling Z-band
- point-density metrics
- degree-of-completeness metrics
- pass/fail flags

The output is:

```text
*_preflight.json
```

`RuleBasedSegmentClassifier.LoadPreflightReport` requires:

- `schema_version == "1.0"`
- passing density gate
- passing DOC gate
- valid floor and ceiling Z-bands
- floor and ceiling centers at least 2 meters apart

If preflight fails, the semantic classification run stops before classification.

## Step 4 - Normal Estimation

**Implemented in:** `PointCloudEngine/Normals/NormalEstimator.cs`

Every reduced point gets a local normal and curvature.

Default from `PipelineConfig`:

| Setting | Default |
| --- | --- |
| `--normal-k` | `20` |

The output point shape becomes:

```text
X Y Z Nx Ny Nz Curvature
```

Normals are used by region growing. Curvature is used to sort seed candidates and decide whether a point can continue growing a region.

## Step 5 - Optional DBSCAN Noise Removal

**Implemented in:** `PointCloudEngine/Filters/DbscanNoiseFilter.cs`

DBSCAN only runs when enabled by:

```powershell
--dbscan
```

Defaults:

| Setting | Default |
| --- | --- |
| `--dbscan-eps` | `0.12` |
| `--dbscan-min-points` | `4` |

This is a spatial noise filter. It is not the main segmentation algorithm.

## Step 6 - Region Growing Segmentation

**Implemented in:** `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`

This is the current element segmentation step. It groups points into smooth regions based on normal similarity.

Defaults:

| Setting | Default |
| --- | --- |
| `--segment-k` | `30` |
| `--segment-angle` | `5.0` degrees |
| `--segment-min-size` | `50` |
| `--segment-max-size` | `1,000,000` |
| `--curvature-threshold` | `0.05` |

Algorithm:

1. Build or reuse a KD-tree over the reduced cloud.
2. Mark every point as unassigned.
3. Sort points by curvature, lowest first.
4. Start a new region from the next unassigned low-curvature point.
5. For each point in the region queue:
   - find its `k` nearest neighbors
   - compare normal dot product
   - accept a neighbor if `abs(dot) >= cos(segmentAngle)`
   - enqueue that neighbor only if its curvature is below `curvatureThreshold`
6. Keep the cluster if it has at least `segmentMinSize` points.
7. If the cluster is too small, mark those points unassigned again so they may be claimed later.

The default angle threshold is tight:

```text
cos(5 degrees) ~= 0.996
```

That means neighboring points need very similar normals to join the same segment.

Output:

```text
List<SegmentCluster>
```

Each `SegmentCluster` contains:

- segment index
- points with normals
- point count
- axis-aligned bounding box
- average Z height

The visual random-color segment artifact is:

```text
*_segmented.xyz
```

That file shows region-growing segment IDs by random color. It does not show semantic labels.

## Optional Post-Assignment

**Implemented in:** `PointCloudEngine/Segmentation/SegmentationPostAssigner.cs`

This only runs when enabled:

```powershell
--post-assign
```

Defaults:

| Setting | Default |
| --- | --- |
| `--post-assign-k` | `12` |
| `--post-assign-min-normal-dot` | `0.88` |
| `--post-assign-fallback` | off |

Post-assignment tries to attach orphan points to nearby assigned clusters if their normals are compatible. It does not merge whole over-segmented planes into larger objects.

## Step 7 - PCA Feature Extraction

**Implemented in:** `PointCloudEngine/Features/PcaFeatureExtractor.cs`

For every `SegmentCluster`, the pipeline computes PCA descriptors from the segment point covariance matrix.

The output type is:

```text
PointCloudEngine/Features/SegmentFeatures.cs
```

Fields used by classification include:

| Field | Meaning |
| --- | --- |
| `SegmentIndex` | Segment ID from region growing |
| `PointCount` | Number of points in the segment |
| `Linearity` | `(lambda1 - lambda2) / lambda1`; high means elongated |
| `Planarity` | `(lambda2 - lambda3) / lambda1`; high means flat |
| `Sphericity` | `lambda3 / lambda1`; high means blob-like |
| `Verticality` | `1 - abs(principalDirection.z)` |
| `AverageHeight` | Mean Z from segment points |
| `CentroidZ` | PCA centroid Z |
| `NormalZ` | Z component of the smallest-variance PCA direction |
| `AreaM2` | Projected area in the first two PCA axes |
| `AABBAspectRatio` | Longest AABB dimension divided by shortest meaningful AABB dimension |
| `SizeX`, `SizeY`, `SizeZ` | Axis-aligned extents |

If enabled with:

```powershell
--write-feature-csv
```

the stage writes:

```text
*_segment_features.csv
```

This file is important for debugging wrong classifications.

## Step 8 - Segment Classification Routing

**Implemented in:** `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`

Classification runs only when:

```powershell
--run-segment-classification
```

The stage loads:

- Tier-B thresholds from `config/tier_b_thresholds.yaml`
- Z-bands from the runtime preflight report, unless an explicit preflight artifact is configured

The stage creates:

```text
RuleBasedSegmentClassifier
BimNetSegmentClassifier
```

The important detail: Tier-B is computed first for each segment. If Tier-A is not allowed or not accepted, the precomputed Tier-B result becomes the final result.

Per segment:

1. Compute Tier-B classification.
2. Check whether Tier-A may be used.
3. If Tier-A is not allowed, keep Tier-B.
4. If Tier-A is allowed, send the segment points to BIM-Net.
5. Accept Tier-A only if:
   - sidecar is available
   - segment has at least 64 points
   - segment bounds are non-degenerate
   - segment is not an HVAC candidate according to Tier-B thresholds
   - BIM-Net returns a known class ID
   - confidence is at least `0.75`
6. Otherwise keep Tier-B.

The final record is:

```text
SegmentClassification
```

with:

- `SegmentIndex`
- `Label`
- `Confidence`
- `Source`

`Source` is:

- `tier_a`
- `tier_b`

## Tier-B Classifier: What It Actually Does

**Implemented in:** `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`

Threshold file:

```text
config/tier_b_thresholds.yaml
```

Current defaults:

| Threshold | Value |
| --- | --- |
| `min_floor_area_m2` | `4.0` |
| `min_ceiling_area_m2` | `4.0` |
| `min_wall_height_m` | `1.5` |
| `horizontal_normal_z_min` | `0.85` |
| `wall_normal_z_abs_max` | `0.2` |
| `floor_planarity_min` | `0.4` |
| `ceiling_planarity_min` | `0.4` |
| `wall_planarity_min` | `0.5` |
| `cylinder_linearity_min` | `0.7` |
| `cylinder_sphericity_max` | `0.05` |
| `duct_planarity_min` | `0.5` |
| `duct_linearity_min` | `0.4` |
| `duct_aspect_min` | `4.0` |

The actual rule cascade is first-match-wins:

```text
1. Floor
2. Ceiling
3. Wall
4. HvacCandidate
5. Clutter
```

### Rule 1 - Floor

A segment is labelled `Floor` when all are true:

```text
centroid_z inside floor Z-band
abs(NormalZ) > horizontal_normal_z_min
Planarity > floor_planarity_min
AreaM2 > min_floor_area_m2
```

With current defaults:

```text
centroid_z in floor band
abs(NormalZ) > 0.85
Planarity > 0.4
AreaM2 > 4.0
```

### Rule 2 - Ceiling

A segment is labelled `Ceiling` when all are true:

```text
centroid_z inside ceiling Z-band
abs(NormalZ) > horizontal_normal_z_min
Planarity > ceiling_planarity_min
AreaM2 > min_ceiling_area_m2
```

With current defaults:

```text
centroid_z in ceiling band
abs(NormalZ) > 0.85
Planarity > 0.4
AreaM2 > 4.0
```

### Rule 3 - Wall

A segment is labelled `Wall` when all are true:

```text
abs(NormalZ) < wall_normal_z_abs_max
Planarity > wall_planarity_min
SizeZ > min_wall_height_m
```

With current defaults:

```text
abs(NormalZ) < 0.2
Planarity > 0.5
SizeZ > 1.5
```

### Rule 4 - HVAC Candidate

A segment is labelled `HvacCandidate` when either of these branches is true:

```text
Linearity > cylinder_linearity_min
Sphericity < cylinder_sphericity_max
```

or:

```text
Planarity > duct_planarity_min
Linearity > duct_linearity_min
AABBAspectRatio > duct_aspect_min
```

With current defaults:

```text
Linearity > 0.7 AND Sphericity < 0.05
```

or:

```text
Planarity > 0.5 AND Linearity > 0.4 AND AABBAspectRatio > 4.0
```

This rule is currently too broad for wall-like strips. A long, thin, flat wall fragment can satisfy the duct-like branch and become `HvacCandidate`.

### Rule 5 - Clutter

If no earlier rule matches, the segment is labelled:

```text
Clutter
```

## BIM-Net Tier-A: What It Actually Does Today

**Implemented in:** `PointCloudEngine/Classification/BimNetSegmentClassifier.cs` and `ml/bimnet_worker.py`

The current T3 path is not whole-scene BIM-Net inference.

Current behavior:

1. The C# stage takes one `SegmentCluster`.
2. It voxelises that segment into one `96 x 96 x 96` boolean occupancy grid.
3. It sends that grid to:

```text
POST /predict_bimnet
```

4. The Python sidecar runs BIM-Net.
5. BIM-Net returns dense logits internally with shape like:

```text
B, C, D, H, W
```

6. The sidecar currently collapses those dense logits into one label by occupancy-weighted spatial averaging.
7. C# maps the returned class ID to `SegmentLabel`.
8. If confidence is at least `0.75`, Tier-A overrides Tier-B.

This means BIM-Net is currently used as:

```text
one segmented crop -> one label
```

That is a major source of misclassification when the model needs scene context.

## Classification Outputs You Can Inspect

When classification runs, `SegmentClassificationStage` now writes:

```text
*_segment_classifications.csv
*_semantic_labels.xyz
```

The CSV contains:

```text
segment_index,label,source,confidence
```

The semantic XYZ is a point-level visualization colored by final segment label:

| Label | Color |
| --- | --- |
| Wall | red |
| Floor | green |
| Ceiling | blue |
| Beam | orange |
| Column | purple |
| HvacCandidate | cyan |
| Clutter | gray |

Open it in CloudCompare as:

```text
X Y Z R G B
```

## Diagnosing the Current Problems

## 1. Over-Segmentation

The current segmentation output is a set of smooth normal-consistent patches, not complete BIM objects.

The strongest over-segmentation causes are:

- `--segment-angle` default is `5` degrees, which is strict for noisy real scans.
- Region growing stops at normal discontinuities.
- Corners naturally split surfaces.
- Wall strips with changing normals or occlusions become multiple segments.
- Optional post-assignment attaches orphan points, but does not merge planar fragments into one object.

So a real wall can become many `SegmentCluster` records. The current pipeline does not yet have a coplanar/adjacent segment merge stage.

## 2. Wrong Tier-B Classifications

Tier-B depends on per-segment PCA features. If a wall is fragmented, each fragment gets its own AABB, PCA axes, area, centroid, and normal.

That can break the rules:

- Floor/ceiling fragments below `4.0 m2` become `Clutter`.
- Wall fragments with `Planarity <= 0.5` fail the wall rule.
- Short wall fragments with `SizeZ <= 1.5` fail the wall rule.
- Long planar wall strips can match the duct-like HVAC rule:

```text
Planarity > 0.5 AND Linearity > 0.4 AND AABBAspectRatio > 4.0
```

This is exactly why an S3DIS office scene with no HVAC can produce many `HvacCandidate` labels.

## 3. BIM-Net Low Accuracy in the Current Path

The problem is not only that BIM-Net uses a `96^3` grid.

The current implemented problem is more specific:

- We send one region-growing segment at a time.
- The sidecar collapses dense voxel logits into one segment label.
- The segment crop loses room context.
- Thin or wide surfaces are normalized into the same fixed grid shape.
- A wall-sized vertical plane can be accepted as `Column` if BIM-Net returns class ID `6` with confidence over `0.75`.

Example from the S3DIS office test:

```text
segment 1
label: Column
source: tier_a
confidence: 0.857773
size_x: 5.107834
size_y: 0.060501
size_z: 3.133000
```

This geometry is wall-like, not column-like, but Tier-A was accepted because there is no post-Tier-A geometry sanity guard yet.

## Practical Conclusions

The current pipeline has a working deterministic Tier-B classifier, but it is still a first-pass rule cascade. It is useful for QA and debugging, not yet final BIM-quality classification.

The current highest-impact issues are:

1. Add a segment-merge stage for coplanar/adjacent fragments before final BIM element generation.
2. Tighten the HVAC candidate rule so wall strips do not become HVAC.
3. Add geometry sanity guards after Tier-A predictions.
4. Treat BIM-Net as an experimental semantic prior until dense scene/block inference is proven.
5. Continue using the CSV and semantic XYZ QA artifacts to inspect every classification run.

## Proposed Solution Direction

The proposed replacement for the current per-segment BIM-Net call is:

```text
1. Voxelise the reduced scene, or fixed-size spatial scene blocks, into uniform occupancy grids.
2. Send those grids to BIM-Net.
3. Use BIM-Net dense per-voxel class predictions instead of collapsing each response to one segment label.
4. Project voxel labels and confidence back onto points and existing/future segments.
5. Run geometric segmentation/classification on residual regions:
   - clutter
   - unlabeled voxels/points
   - low-confidence predictions
   - HVAC candidates, because BIM-Net is not intended to own HVAC
```

This is directionally correct, but it needs two modifications before it should become the active architecture.

### Modification 1 - Use Fixed-Resolution Blocks, Not One Whole-Scene Grid

BIM-Net currently expects `96 x 96 x 96` input. If an entire scan is squeezed into one 96-cube grid, voxel size grows with scan size:

```text
6 m room  -> about 6 cm voxels
20 m hall -> about 21 cm voxels
50 m scan -> about 52 cm voxels
```

That is not reproducible. Large scans would erase thin walls, openings, and smaller elements.

The safer design is fixed physical resolution:

```text
2 cm voxel size
96 voxels per axis
1.92 m block size
overlapping spatial blocks
```

This keeps the meaning of a voxel stable across small and large scans. Larger scans produce more blocks, not coarser voxels.

### Modification 2 - Add a Reconstruction/Merge Layer After BIM-Net

Dense block predictions are semantic evidence, not final BIM objects.

Because fixed-size blocks can cut through walls, floors, ceilings, doors, and windows, the pipeline still needs a reconstruction layer that can:

- merge coplanar wall patches across block boundaries
- merge floor and ceiling patches into continuous slabs
- suppress duplicate predictions caused by block overlap
- tolerate openings split across block boundaries
- hand low-confidence or clutter regions back to deterministic geometry

Without this merge/reconstruction step, dense BIM-Net could replace one problem with another: many semantically labelled fragments that are still not usable BIM elements.

## Recommended Architecture for the Next Feature

The next feature should be treated as a spike or prototype before replacing the active T3 classifier:

```text
Reduced cloud
-> fixed-size overlapping 96^3 occupancy blocks at 2 cm
-> BIM-Net dense voxel logits
-> world-space semantic voxel field
-> projection back to points/segments
-> coplanar merge / reconstruction for architectural classes
-> residual Tier-B/HVAC geometry path
```

Decision rule:

- If dense block BIM-Net improves wall/floor/ceiling labelling without creating unusable fragmentation, promote it from experimental semantic prior to active Tier-A.

## Implemented Dense BIM-Net Block Path

The dense block path is now wired behind `--dense-bimnet-blocks`.

When enabled, the pipeline:

1. Builds overlapping `96 x 96 x 96` occupancy blocks from the reduced cloud.
2. Uses `0.02 m` voxels, so each block covers `1.92 m`.
3. Uses 50% overlap, so neighboring blocks stride by `0.96 m`.
4. Calls `POST /predict_bimnet_dense` for per-voxel labels and confidences.
5. Merges overlapping predictions by confidence-weighted voting.
6. Projects merged labels back to reduced-cloud points and existing segments.
7. Groups wall/floor/ceiling dense predictions into deterministic semantic candidates.
8. Routes low-confidence, uncovered, unknown, deferred door/window/stair, and HVAC-like regions to Tier-B geometry or reviewer attention.

This is not final IFC/Revit reconstruction. It is a semantic candidate and QA layer that tests whether dense BIM-Net can produce better architectural evidence than the old per-segment Tier-A call.

Generated dense QA artifacts:

- `*_dense_semantic_field.json`
- `*_dense_semantic_labels.xyz`
- `*_dense_residual_routing.json`

Door, window, and stair predictions are preserved as deferred QA labels. They are not mapped to `Clutter` in the dense semantic field, and they are not promoted to final handoff classes until the downstream IFC/Revit scope owns them.
- If it remains unstable, keep the geometric pipeline as the backbone and use BIM-Net only for diagnostics or retire it from the active path.

## Useful Debug Commands

Run with classification and feature CSV:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- input.xyz `
  --run-segment-classification `
  --write-feature-csv `
  --output-dir .\.tmp\classification_debug `
  --python-exe python
```

Summarize labels:

```powershell
Import-Csv .\.tmp\classification_debug\scene_segment_classifications.csv |
  Group-Object label,source |
  Sort-Object Count -Descending |
  Select-Object Count,Name
```

Inspect features for a suspicious segment:

```powershell
Import-Csv .\.tmp\classification_debug\scene_segment_features.csv |
  Where-Object { $_.segment_index -eq "1" } |
  Format-List
```

Open the semantic label visualization in CloudCompare:

```text
.\.tmp\classification_debug\scene_semantic_labels.xyz
```

Use column mapping:

```text
X Y Z R G B
```
