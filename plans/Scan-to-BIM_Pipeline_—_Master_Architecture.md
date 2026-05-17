# Scan-to-BIM Pipeline â€” Master Architecture

## Overview

This document is the authoritative architecture reference for the hybrid scan-to-BIM pipeline. It describes what is being built, why each component exists, how the pieces connect, and where the Phase-2 Revit plugin path is reserved. It supersedes any prior feasibility notes for the purposes of implementation.

**One-line goal:** Take a raw `.xyz` point cloud of an indoor space, classify every surface and MEP element, and produce a `building.ifc` (IFC4) that opens in Revit without errors â€” covering walls, floors, ceilings, pipes, and ducts â€” with zero new training data and within a single RTX 4060 Laptop / 16 GB RAM machine.

## Current T2 Implementation State

T2 adds the scan-quality preflight required by semantic handoff paths and the deterministic Tier-B classifier path. Structural-only C# runs that do not request classification or building-model export skip Python preflight so segmentation/PCA diagnostics remain usable without Python/SciPy. The active semantic runner order is:

1. Read `.xyz`.
2. Density-reduce the cloud and persist the reduced artifact as `*_reduced.xyz`.
3. When classification or building-model export is requested, run `ml/scan_quality_preflight.py`; abort immediately on a non-zero exit before classification or downstream model output.
4. Estimate normals, segment regions, extract PCA features, and optionally run Tier-B classification with `--run-segment-classification`.

The preflight script writes `*_preflight.json` with schema version `1.0`, floor/ceiling Z-bands, point-density p50/p10, local-subvolume DOC p50/p10, and pass flags. Thresholds live in `config/scan_quality_thresholds.yaml` and default to `pd_pts_per_m3_p10_min: 1000` and `doc_p10_min: 0.5`. Runner flags for T2 are `--scan-quality-thresholds`, `--preflight-voxel-size`, `--python-exe`, and `--tier-b-thresholds`.

Tier-B is implemented by `RuleBasedSegmentClassifier` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`. It consumes Z-bands from preflight and thresholds from `config/tier_b_thresholds.yaml`, and always returns one of `Floor`, `Ceiling`, `Wall`, `HvacCandidate`, or `Clutter` when classification runs. `SegmentFeatures` now includes `CentroidZ`, `NormalZ`, `AreaM2`, and `AABBAspectRatio`; future `segments.json` and Revit/IFC handoff serializers must carry these fields so downstream review and calibration see the same measurements used by classification.

## System Boundaries

```mermaid
graph TD
    A["Raw .xyz scan"] --> B["C# PointCloudPipeline"]
    B --> C["segments.json (versioned contract)"]
    C --> D["Python sidecars"]
    D --> E["building.ifc"]
    E --> F["Revit IFC import"]
    C -.->|"Phase-2 stub"| G["Revit Add-in (future)"]
    G -.-> H[".rvt (future)"]
```

The `segments.json` file is the **central handoff contract** between the C# pipeline and all downstream consumers. It is versioned (`schema_version: "1.0"`) so that a future Revit add-in can read the same file without any pipeline changes. This is the architectural "leave room" decision: the C# pipeline does not know whether its output goes to IfcOpenShell or to a Revit add-in â€” it only knows it must produce a valid `segments.json`.

## Pipeline Stages

### Stage 1 â€” Ingest & Clean (C#, existing)

**Files:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/DbscanNoiseRemovalStage.cs

Reads the `.xyz` file via `XyzFileHandler`, applies a uniform voxel-grid downsample (default 0.05 m), then optionally runs DBSCAN noise removal. No code changes needed. Configuration knobs: `--voxel-size`, `--dbscan`, `--dbscan-eps`.

### Stage 2 â€” Normals + Region Growing (C#, existing)

**Files:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/NormalEstimationStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs

Estimates per-point normals via PCA on a k-NN neighbourhood (default k=20). Then `RegionGrowingSegmenter` groups points into planar segments by normal similarity and curvature threshold. Output: `List<SegmentCluster>` in `PipelineContext.Segments`. No code changes needed.

**Optional augmenter (behind ****`--cloud2bim-augment`**** flag):** A `Cloud2BimAugmenter` projects the denoised cloud onto a 2D XY occupancy grid at 90% room height, runs Suzukiâ€“Abe contour extraction via `OpenCvSharp4`, and produces `WallOutlineHint` records. These hints are consumed by Stage 4 to merge fragmented wall segments. Default off; adds `OpenCvSharp4` NuGet dependency only when enabled.

### Stage 3 â€” PCA Feature Extraction (C#, existing)

**File:** file:PointCloudPipeline/PointCloudEngine/Features/PcaFeatureExtractor.cs

Computes per-segment PCA descriptors from the covariance matrix eigenvalues (Î»1 â‰¥ Î»2 â‰¥ Î»3):

| Feature | Formula |
| --- | --- |
| Linearity (L) | (Î»1 âˆ’ Î»2) / Î»1 |
| Planarity (P) | (Î»2 âˆ’ Î»3) / Î»1 |
| Sphericity (S) | Î»3 / Î»1 |
| Verticality | 1 âˆ’ \|principaldir.z\| |

Also computes AABB extents (`SizeX/Y/Z`), `AverageHeight`, `CentroidZ`, `NormalZ`, `AreaM2`, and `AABBAspectRatio`. These features feed both the Tier-A and Tier-B classifiers and are emitted in the optional segment feature CSV.

### Stage 4 â€” Semantic Classification (C#, **new**)

**Active T2 file:** file:PointCloudPipeline/PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs

This is the core new stage. It replaces `PlaceholderSegmentClassifier` with a two-tier design:

```mermaid
flowchart TD
    A["SegmentFeatures + points"] --> B{"Is HVAC candidate?\n(L > 0.7 and S < 0.05)\nor (P > 0.5 and L > 0.4 and aspect > 4)"}
    B -- yes --> C["Tier-B: RuleBasedSegmentClassifier\nâ†’ HvacCandidate"]
    B -- no --> D["Tier-A: POST /predict_bimnet\n(BIM-Net++ FastAPI sidecar)"]
    D --> E{"confidence â‰¥ 0.75\nand sidecar reachable?"}
    E -- yes --> F["Map BIM-Net++ class ID\nâ†’ SegmentLabel"]
    E -- no --> G["Tier-B: RuleBasedSegmentClassifier\n(PCA + Z-band cascade)"]
    F --> H["SegmentClassification\n(tier_used = A)"]
    G --> H2["SegmentClassification\n(tier_used = B)"]
```

**Tier-B rule cascade** (always available, no sidecar needed):

| Priority | Condition | Label |
| --- | --- | --- |
| 1 | centroid_z in floor band AND \|n.z\| > 0.85 AND P > 0.4 AND area > 4 mÂ² | Floor |
| 2 | centroid_z in ceiling band AND \|n.z\| > 0.85 AND P > 0.4 AND area > 4 mÂ² | Ceiling |
| 3 | \|n.z\| < 0.2 AND P > 0.5 AND AABB height > 1.5 m | Wall |
| 4 | L > 0.7 AND S < 0.05 OR (P > 0.5 AND L > 0.4 AND aspect > 4) | HvacCandidate |
| 5 | â€” | Clutter |

The Z-bands (floor/ceiling) are derived by the VOX2BIM+ Z-histogram pre-pass (Stage 4.5 below), not hard-coded.

### T3 Hybrid Routing Rules (Implemented)

The active `SegmentClassificationStage` now applies the following Tier-A/Tier-B routing constraints:

- Tier-A is attempted only when the sidecar is available, segment geometry is non-degenerate, and `point_count >= 64`.
- HVAC-candidate segments bypass Tier-A and are always classified via Tier-B.
- Per-segment Tier-A request timeout is 5 seconds.
- If Tier-A fails or times out for 3 consecutive eligible segments, Tier-A is disabled for the remainder of the run.
- Tier-A predictions are accepted only when confidence is at least 0.75.
- Unknown Tier-A class IDs are rejected and routed to Tier-B.
- Door/window/stair Tier-A outputs are mapped to `Clutter` for this sprint.

Classification record provenance is explicit:

- `Source = tier_a` with accepted Tier-A confidence.
- `Source = tier_b` with `Confidence = 0`.

When classification runs, the stage writes two reviewer-facing artifacts in the output directory:

- `*_segment_classifications.csv`: one row per segment with `segment_index,label,source,confidence`.
- `*_semantic_labels.xyz`: point-level XYZRGB visualization colored by final semantic label for CloudCompare inspection. This is a QA artifact, not the downstream `segments.json` handoff contract.

Preflight artifact policy used by classification:

- If a preflight artifact path is explicitly configured and invalid, classification fails fast with a clear configuration error.
- If no explicit preflight artifact path is configured, classification continues and can operate without preflight artifact context.

**`SegmentLabel`**** enum** includes the active T2 vocabulary in file:PointCloudPipeline/PointCloudEngine/Classification/SegmentLabel.cs, including `HvacCandidate`. The `ISegmentClassifier` interface in file:PointCloudPipeline/PointCloudEngine/Classification/ISegmentClassifier.cs is the correct plug-in point.

### T4 Dense BIM-Net Block Routing (Implemented Behind Flag)

The dense BIM-Net replacement path is available behind `--dense-bimnet-blocks`. It keeps the current 96-cube BIM-Net tensor shape but fixes the physical meaning of each voxel: blocks are `1.92 m` cubes sampled at `0.02 m`, with 50% overlap (`0.96 m` stride). Larger scans create more blocks rather than coarser voxels.

Runtime options live in `config/pipeline_runtime.yaml` and can be overridden by CLI:

- `--dense-bimnet-blocks`
- `--dense-bimnet-endpoint`
- `--dense-bimnet-voxel-size`
- `--dense-bimnet-grid-size`
- `--dense-bimnet-overlap`
- `--dense-bimnet-threshold`

When dense mode is enabled and the sidecar is available, `SegmentClassificationStage`:

1. Enumerates fixed-resolution dense scene blocks from the reduced cloud.
2. Calls `POST /predict_bimnet_dense` on `ml/bimnet_worker.py`.
3. Merges overlapping per-voxel labels by deterministic confidence-weighted voting.
4. Projects merged labels back to reduced-cloud points and then to existing segments.
5. Groups wall/floor/ceiling points into deterministic semantic candidates with candidate IDs.
6. Routes low-confidence, uncovered, unknown, deferred door/window/stair, and HVAC-like points to fallback or reviewer attention.
7. Preserves Tier-B classifications if dense BIM-Net is unavailable or fails mid-run.

Dense mode writes reviewer-facing artifacts:

- `*_dense_semantic_field.json`: point-level dense labels, confidence, vote count, and wall/floor/ceiling semantic candidates.
- `*_dense_semantic_labels.xyz`: point-level XYZRGB visualization of dense labels for CloudCompare.
- `*_dense_residual_routing.json`: fallback/deferred/reviewer routing counts plus fragmentation warnings.

Door, window, and stair predictions remain visible in dense QA artifacts as deferred architecture. They are not silently mapped to `Clutter` and are not promoted to final handoff classes in this feature. HVAC remains deterministic/geometric.

### Stage 4.5 â€” VOX2BIM+ Z-Histogram (Python pre-pass, **new**)

**Active T2 file:** file:PointCloudPipeline/ml/scan_quality_preflight.py

Runs before the C# classification stage and before future building-model export stages, but is skipped for structural-only C# runs. Reads the reduced cloud (post-Stage 1), computes a 1D Z-axis histogram with 2 cm bins, Gaussian-smooths it, finds the two dominant peaks (floor and ceiling), and writes `preflight.json` containing the derived Z-bands and scan quality metrics (point density, local-subvolume degree of completeness). The C# pipeline reads this JSON to configure the Tier-B classifier's Z-band thresholds.

Sanity checks: two dominant peaks must exist and be at least 2 m apart. Bands are bracketed by FWHM with a minimum 0.10 m half-band; degenerate histograms fail the preflight rather than silently producing fallback Z-bands.

### Stage 5 â€” Segments JSON Export (C#, **new**)

**File to create:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/BimExportStage.cs

After classification, serialises all `PlanarSegment` records to `segments.json`. This is the versioned handoff contract. Each segment entry includes: `id`, `label`, `tier_used`, `confidence_tier_a`, `plane` (ABCD), `obb` (center + axes + extents), `centroid_world`, `area_m2`, `linearity/planarity/sphericity`, `point_count`, and `points_path` (relative path to a per-segment `.xyz` dump for the downstream Python sidecars).

Schema version is `"1.0"`. The `--export-mode` flag (values: `ifc` | `revit` | `both`) is parsed by `PipelineConfig` but only `ifc` is wired in this sprint. The `revit` path is a documented stub that returns immediately â€” this is the architectural "leave room" for the Phase-2 Revit add-in.

### Stage 6 â€” HVAC Parametric Fit (Python, **new**)

**File to create:** file:PointCloudPipeline/ml/hvac_fit.py

Reads `segments.json`, filters segments with `label == "HvacCandidate"`, and for each:

1. Attempts RANSAC cylinder fit (dist_thresh = 5 mm, max_iter = 5000). If inlier ratio â‰¥ 0.6 â†’ `IfcPipeSegment`.
2. Falls back to OBB rectangular fit â†’ `IfcDuctSegment`.

Writes `hvac_fits.json` with parametric results (axis origin, direction, radius/width/height, length, inlier ratio).

### Stage 7 â€” IFC4 Export (Python, **new**)

**File to create:** file:PointCloudPipeline/ml/ifc_export.py

Reads `segments.json` + `hvac_fits.json`, authors `building.ifc` via `ifcopenshell.api`:

| Segment label / fit | IFC4 entity | Profile |
| --- | --- | --- |
| Wall | `IfcWallStandardCase` | Rectangular from OBB short axis (thickness) Ã— long axis (length) |
| Floor | `IfcSlab` FLOOR | Extruded XY footprint |
| Ceiling | `IfcSlab` ROOF | Extruded XY footprint |
| cylinder fit | `IfcPipeSegment` | `IfcCircleProfileDef(radius)` |
| duct_obb fit | `IfcDuctSegment` | `IfcRectangleProfileDef(width, height)` |

Every element gets an explicit `IfcLocalPlacement` with `IfcAxis2Placement3D` (required for Revit IFC importer). MEP elements are grouped into a single `IfcDistributionSystem`.

## Sidecar Auto-Launch

The C# `PipelineRunner` will auto-launch the BIM-Net++ FastAPI worker via `Process.Start` if it is not already responding on `http://localhost:8000/health`. It polls with a 30-second timeout before proceeding. If the sidecar fails to start, the pipeline continues with Tier-B only and logs a warning. This removes the manual "open two terminals" requirement from the CLI recipe.

The scan-quality preflight sidecar is invoked by the C# runner immediately after density reduction only when classification/export requires `preflight.json`. Future Python sidecars (`hvac_fit.py`, `ifc_export.py`) run later in the handoff chain after classification/export artifacts exist.

## Export Mode Flag (Phase-2 Stub)

`PipelineConfig` gains an `ExportMode` enum (`Ifc`, `Revit`, `Both`). In this sprint only `Ifc` is wired. The `Revit` branch is a documented no-op stub with a `// TODO Phase-2: invoke Revit add-in via segments.json` comment. This makes the architectural intent explicit without blocking Day 1.

## Data Flow Summary

```mermaid
sequenceDiagram
    participant Runner as PipelineRunner (C#)
    participant Engine as PointCloudEngine (C#)
    participant Preflight as scan_quality_preflight.py
    participant BimNet as bimnet_worker.py (FastAPI)
    participant HvacFit as hvac_fit.py
    participant IFCExport as ifc_export.py

    Runner->>BimNet: Auto-launch (Process.Start, poll /health)
    Runner->>Engine: Read + density-reduce cloud
    Runner->>Preflight: If semantic handoff requested, run preflight on reduced cloud â†’ preflight.json (Z-bands + quality)
    Runner->>Engine: Execute normals, segmentation, PCA, classification
    Engine->>BimNet: POST /predict_bimnet_dense when dense mode is enabled, otherwise /predict_bimnet per eligible segment
    Engine->>Engine: Tier-B fallback if dense/Tier-A confidence is low, sidecar fails, or HVAC/residual routing applies
    Engine->>Runner: segments.json written
    Runner->>HvacFit: Run hvac_fit.py â†’ hvac_fits.json
    Runner->>IFCExport: Run ifc_export.py â†’ building.ifc
    Runner->>Runner: ifcopenshell.validate building.ifc
```

## Acceptance Gates

| Gate | Threshold | Failure protocol |
| --- | --- | --- |
| G-1: Architectural IoU | wall â‰¥ 0.70, floor â‰¥ 0.85, ceiling â‰¥ 0.85 | Loosen Tier-A confidence to 0.65; if still red, ship Tier-B only |
| G-2: HVAC fit recall | â‰¥1 pipe + â‰¥1 duct per scan, radius error â‰¤ Â±5 mm | Loosen RANSAC dist_thresh to 0.008 m |
| G-3: IFC validity | `ifcopenshell.validate` returns no errors | Patch missing `IfcLocalPlacement` |
| G-4: Revit ingest | Zero error-level diagnostics in Revit 2024 IFC importer | Fall back to `IfcBuildingElementProxy` for failing MEP elements |
| G-5: Scan quality | PD p10 â‰¥ 1000 pts/mÂ³, local-subvolume DOC p10 â‰¥ 0.5 | Abort run; re-scan |
| G-6: Tier-A vs Tier-B parity | Per-class IoU difference â‰¤ 0.10 | Audit `config/tier_b_thresholds.yaml` |

## Phase-2 Deferral Map

| Item | Trigger |
| --- | --- |
| Revit add-in (Option 3 plugin) | When a deliverable requires native Revit families; reads existing `segments.json` v1.0 |
| AI-Manhattan classifier | After â‰¥5 labelled scenes collected during sprint |
| ILFA-Net fine-tune | After RGB-equipped scanner is procured |
| Multi-storey VOX2BIM+ | When test scans cover â‰¥2 storeys |
| `IfcSpace` room boundaries | When downstream consumer requires room graphs |
| FastAPI production hardening | When sidecar is shared across multiple users |

## Key Files Reference

| Role | File |
| --- | --- |
| Pipeline entry point | file:PointCloudPipeline/PipelineRunner/Program.cs |
| Pipeline config + flags | file:PointCloudPipeline/PointCloudEngine/Pipeline/PipelineConfig.cs |
| Classifier interface | file:PointCloudPipeline/PointCloudEngine/Classification/ISegmentClassifier.cs |
| Label vocabulary | file:PointCloudPipeline/PointCloudEngine/Classification/SegmentLabel.cs |
| PCA features | file:PointCloudPipeline/PointCloudEngine/Features/SegmentFeatures.cs |
| Existing HVAC sidecar prototype | file:PointCloudPipeline/ml/open3d_hvac_sidecar.py |
| Interop contract | file:PointCloudPipeline/ml/POINTCLOUD_INTEROP_CONTRACT.md |
| Conda env + requirements | file:PointCloudPipeline/ml/requirements.txt |

