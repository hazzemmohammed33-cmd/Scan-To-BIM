# Scan-to-BIM Pipeline — Master Architecture

## Overview

This document is the authoritative architecture reference for the hybrid scan-to-BIM pipeline. It describes what is being built, why each component exists, how the pieces connect, and where the Phase-2 Revit plugin path is reserved. It supersedes any prior feasibility notes for the purposes of implementation.

**One-line goal:** Take a raw `.xyz` point cloud of an indoor space, classify every surface and MEP element, and produce a `building.ifc` (IFC4) that opens in Revit without errors — covering walls, floors, ceilings, pipes, and ducts — with zero new training data and within a single RTX 4060 Laptop / 16 GB RAM machine.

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

The `segments.json` file is the **central handoff contract** between the C# pipeline and all downstream consumers. It is versioned (`schema_version: "1.0"`) so that a future Revit add-in can read the same file without any pipeline changes. This is the architectural "leave room" decision: the C# pipeline does not know whether its output goes to IfcOpenShell or to a Revit add-in — it only knows it must produce a valid `segments.json`.

## Pipeline Stages

### Stage 1 — Ingest & Clean (C#, existing)

**Files:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/DbscanNoiseRemovalStage.cs

Reads the `.xyz` file via `XyzFileHandler`, applies a uniform voxel-grid downsample (default 0.05 m), then optionally runs DBSCAN noise removal. No code changes needed. Configuration knobs: `--voxel-size`, `--dbscan`, `--dbscan-eps`.

### Stage 2 — Normals + Region Growing (C#, existing)

**Files:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/NormalEstimationStage.cs, file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs

Estimates per-point normals via PCA on a k-NN neighbourhood (default k=20). Then `RegionGrowingSegmenter` groups points into planar segments by normal similarity and curvature threshold. Output: `List<SegmentCluster>` in `PipelineContext.Segments`. No code changes needed.

**Optional augmenter (behind ****`--cloud2bim-augment`**** flag):** A `Cloud2BimAugmenter` projects the denoised cloud onto a 2D XY occupancy grid at 90% room height, runs Suzuki–Abe contour extraction via `OpenCvSharp4`, and produces `WallOutlineHint` records. These hints are consumed by Stage 4 to merge fragmented wall segments. Default off; adds `OpenCvSharp4` NuGet dependency only when enabled.

### Stage 3 — PCA Feature Extraction (C#, existing)

**File:** file:PointCloudPipeline/PointCloudEngine/Features/PcaFeatureExtractor.cs

Computes per-segment PCA descriptors from the covariance matrix eigenvalues (λ1 ≥ λ2 ≥ λ3):

| Feature | Formula |
| --- | --- |
| Linearity (L) | (λ1 − λ2) / λ1 |
| Planarity (P) | (λ2 − λ3) / λ1 |
| Sphericity (S) | λ3 / λ1 |
| Verticality | 1 − \|principaldir.z\| |

Also computes AABB extents (`SizeX/Y/Z`) and `AverageHeight`. These features feed both the Tier-A and Tier-B classifiers. No code changes needed.

### Stage 4 — Semantic Classification (C#, **new**)

**File to create:** file:PointCloudPipeline/PointCloudEngine/Classification/BimNetSegmentClassifier.cs

This is the core new stage. It replaces `PlaceholderSegmentClassifier` with a two-tier design:

```mermaid
flowchart TD
    A["SegmentFeatures + points"] --> B{"Is HVAC candidate?\n(L > 0.7 and S < 0.05)\nor (P > 0.5 and L > 0.4 and aspect > 4)"}
    B -- yes --> C["Tier-B: RuleBasedSegmentClassifier\n→ HvacCandidate"]
    B -- no --> D["Tier-A: POST /predict_bimnet\n(BIM-Net++ FastAPI sidecar)"]
    D --> E{"confidence ≥ 0.75\nand sidecar reachable?"}
    E -- yes --> F["Map BIM-Net++ class ID\n→ SegmentLabel"]
    E -- no --> G["Tier-B: RuleBasedSegmentClassifier\n(PCA + Z-band cascade)"]
    F --> H["SegmentClassification\n(tier_used = A)"]
    G --> H2["SegmentClassification\n(tier_used = B)"]
```

**Tier-B rule cascade** (always available, no sidecar needed):

| Priority | Condition | Label |
| --- | --- | --- |
| 1 | centroid_z in floor band AND \|n.z\| > 0.85 AND P > 0.4 AND area > 4 m² | Floor |
| 2 | centroid_z in ceiling band AND \|n.z\| > 0.85 AND P > 0.4 AND area > 4 m² | Ceiling |
| 3 | \|n.z\| < 0.2 AND P > 0.5 AND AABB height > 1.5 m | Wall |
| 4 | L > 0.7 AND S < 0.05 OR (P > 0.5 AND L > 0.4 AND aspect > 4) | HvacCandidate |
| 5 | — | Clutter |

The Z-bands (floor/ceiling) are derived by the VOX2BIM+ Z-histogram pre-pass (Stage 4.5 below), not hard-coded.

**`SegmentLabel`**** enum** already has the right vocabulary in file:PointCloudPipeline/PointCloudEngine/Classification/SegmentLabel.cs. The `ISegmentClassifier` interface in file:PointCloudPipeline/PointCloudEngine/Classification/ISegmentClassifier.cs is the correct plug-in point.

### Stage 4.5 — VOX2BIM+ Z-Histogram (Python pre-pass, **new**)

**File to create:** file:PointCloudPipeline/ml/scan_quality_preflight.py

Runs before the C# classification stage. Reads the reduced cloud (post-Stage 1), computes a 1D Z-axis histogram with 2 cm bins, Gaussian-smooths it, finds the two dominant peaks (floor and ceiling), and writes `preflight.json` containing the derived Z-bands and scan quality metrics (point density, degree of completeness). The C# pipeline reads this JSON to configure the Tier-B classifier's Z-band thresholds.

Sanity checks: peaks must be ≥ 2 m apart; if degenerate, falls back to fixed ±0.10 m half-bands.

### Stage 5 — Segments JSON Export (C#, **new**)

**File to create:** file:PointCloudPipeline/PointCloudEngine/Pipeline/Stages/BimExportStage.cs

After classification, serialises all `PlanarSegment` records to `segments.json`. This is the versioned handoff contract. Each segment entry includes: `id`, `label`, `tier_used`, `confidence_tier_a`, `plane` (ABCD), `obb` (center + axes + extents), `centroid_world`, `area_m2`, `linearity/planarity/sphericity`, `point_count`, and `points_path` (relative path to a per-segment `.xyz` dump for the downstream Python sidecars).

Schema version is `"1.0"`. The `--export-mode` flag (values: `ifc` | `revit` | `both`) is parsed by `PipelineConfig` but only `ifc` is wired in this sprint. The `revit` path is a documented stub that returns immediately — this is the architectural "leave room" for the Phase-2 Revit add-in.

### Stage 6 — HVAC Parametric Fit (Python, **new**)

**File to create:** file:PointCloudPipeline/ml/hvac_fit.py

Reads `segments.json`, filters segments with `label == "HvacCandidate"`, and for each:

1. Attempts RANSAC cylinder fit (dist_thresh = 5 mm, max_iter = 5000). If inlier ratio ≥ 0.6 → `IfcPipeSegment`.
2. Falls back to OBB rectangular fit → `IfcDuctSegment`.

Writes `hvac_fits.json` with parametric results (axis origin, direction, radius/width/height, length, inlier ratio).

### Stage 7 — IFC4 Export (Python, **new**)

**File to create:** file:PointCloudPipeline/ml/ifc_export.py

Reads `segments.json` + `hvac_fits.json`, authors `building.ifc` via `ifcopenshell.api`:

| Segment label / fit | IFC4 entity | Profile |
| --- | --- | --- |
| Wall | `IfcWallStandardCase` | Rectangular from OBB short axis (thickness) × long axis (length) |
| Floor | `IfcSlab` FLOOR | Extruded XY footprint |
| Ceiling | `IfcSlab` ROOF | Extruded XY footprint |
| cylinder fit | `IfcPipeSegment` | `IfcCircleProfileDef(radius)` |
| duct_obb fit | `IfcDuctSegment` | `IfcRectangleProfileDef(width, height)` |

Every element gets an explicit `IfcLocalPlacement` with `IfcAxis2Placement3D` (required for Revit IFC importer). MEP elements are grouped into a single `IfcDistributionSystem`.

## Sidecar Auto-Launch

The C# `PipelineRunner` will auto-launch the BIM-Net++ FastAPI worker via `Process.Start` if it is not already responding on `http://localhost:8000/health`. It polls with a 30-second timeout before proceeding. If the sidecar fails to start, the pipeline continues with Tier-B only and logs a warning. This removes the manual "open two terminals" requirement from the CLI recipe.

The Python sidecars (`scan_quality_preflight.py`, `hvac_fit.py`, `ifc_export.py`) are invoked sequentially by the C# runner after the main pipeline completes, also via `Process.Start`, using the activated Conda environment path from config.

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
    Runner->>Preflight: Run preflight → preflight.json (Z-bands + quality)
    Runner->>Engine: Execute pipeline stages 1–5
    Engine->>BimNet: POST /predict_bimnet (per segment, Tier-A)
    Engine->>Engine: Tier-B fallback if confidence < 0.75 or sidecar offline
    Engine->>Runner: segments.json written
    Runner->>HvacFit: Run hvac_fit.py → hvac_fits.json
    Runner->>IFCExport: Run ifc_export.py → building.ifc
    Runner->>Runner: ifcopenshell.validate building.ifc
```

## Acceptance Gates

| Gate | Threshold | Failure protocol |
| --- | --- | --- |
| G-1: Architectural IoU | wall ≥ 0.70, floor ≥ 0.85, ceiling ≥ 0.85 | Loosen Tier-A confidence to 0.65; if still red, ship Tier-B only |
| G-2: HVAC fit recall | ≥1 pipe + ≥1 duct per scan, radius error ≤ ±5 mm | Loosen RANSAC dist_thresh to 0.008 m |
| G-3: IFC validity | `ifcopenshell.validate` returns no errors | Patch missing `IfcLocalPlacement` |
| G-4: Revit ingest | Zero error-level diagnostics in Revit 2024 IFC importer | Fall back to `IfcBuildingElementProxy` for failing MEP elements |
| G-5: Scan quality | PD p10 ≥ 1000 pts/m³, DOC p10 ≥ 0.5 | Abort run; re-scan |
| G-6: Tier-A vs Tier-B parity | Per-class IoU difference ≤ 0.10 | Audit `config/tier_b_thresholds.yaml` |

## Phase-2 Deferral Map

| Item | Trigger |
| --- | --- |
| Revit add-in (Option 3 plugin) | When a deliverable requires native Revit families; reads existing `segments.json` v1.0 |
| AI-Manhattan classifier | After ≥5 labelled scenes collected during sprint |
| ILFA-Net fine-tune | After RGB-equipped scanner is procured |
| Multi-storey VOX2BIM+ | When test scans cover ≥2 storeys |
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