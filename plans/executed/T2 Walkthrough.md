# T2 — VOX2BIM+ Z-histogram Preflight & Tier-B Rule-Based Classifier

## Summary

Implemented the complete T2 ticket: the Python scan quality preflight script and the C# Tier-B rule-based segment classifier. The pipeline now has an always-on classification path that works without the BIM-Net++ sidecar.

## Changes Made

### C# — Domain Model Extensions

| File | Change |
|---|---|
| [SegmentLabel.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Classification/SegmentLabel.cs) | Added `HvacCandidate = 10` enum value |
| [SegmentFeatures.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Features/SegmentFeatures.cs) | Added `CentroidZ`, `NormalZ`, `AreaM2`, `AABBAspectRatio` properties |
| [PipelineContext.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Pipeline/PipelineContext.cs) | Added `PreflightJsonPath` property |

### C# — Feature Extraction

| File | Change |
|---|---|
| [PcaFeatureExtractor.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Features/PcaFeatureExtractor.cs) | Computes all 4 new features: `CentroidZ` from centroid, `NormalZ` from SVD smallest-eigenvalue eigenvector, `AreaM2` from principal axis projections, `AABBAspectRatio` from AABB edges. Both degenerate (< 3 pts) and normal paths updated. |

### C# — Classification

| File | Change |
|---|---|
| [RuleBasedSegmentClassifier.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs) | **NEW** — Contains `ZBand`, `ZBands`, `TierBThresholds`, `PreflightReader`, and `RuleBasedSegmentClassifier`. Implements the priority cascade: Floor → Ceiling → Wall → HvacCandidate → Clutter. |
| [SegmentClassificationStage.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs) | Replaced `PlaceholderSegmentClassifier` with `RuleBasedSegmentClassifier`. Loads Z-bands from `preflight.json` or falls back to defaults. Logs per-label distribution. |

### C# — Pipeline Runner

| File | Change |
|---|---|
| [Program.cs](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/PipelineRunner/Program.cs) | Split stages into Group A (Read → PCA) and Group B (Classification). Added `PreflightRunner` nested class that invokes `scan_quality_preflight.py` synchronously between groups. Aborts pipeline on preflight failure. |

### Python — Scan Quality Preflight

| File | Change |
|---|---|
| [scan_quality_preflight.py](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/ml/scan_quality_preflight.py) | **NEW** — Z-histogram with Gaussian smoothing + `scipy.signal.find_peaks`, voxel-based point density (PD), degree of completeness (DOC). Outputs `preflight.json` with schema v1.0. Exits non-zero when quality gates fail. |

### Config Files

| File | Change |
|---|---|
| [scan_quality_thresholds.yaml](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/config/scan_quality_thresholds.yaml) | **NEW** — PD/DOC gate defaults |
| [tier_b_thresholds.yaml](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/config/tier_b_thresholds.yaml) | **NEW** — 14 Tier-B rule thresholds (§8.3.3 defaults) |

## Architecture

```mermaid
flowchart TD
    A["Stage Group A<br/>Read → Density → Normals → DBSCAN → RegionGrow → PCA"] --> B["PreflightRunner<br/>scan_quality_preflight.py"]
    B -->|"preflight.json<br/>(Z-bands + PD/DOC)"| C["Stage Group B<br/>SegmentClassificationStage"]
    C --> D["RuleBasedSegmentClassifier<br/>(Tier-B)"]
    D --> E["Floor / Ceiling / Wall / HvacCandidate / Clutter"]
    B -->|"exit ≠ 0"| F["Pipeline ABORT"]
```

## Verification

- **Build**: `dotnet build` — **0 warnings, 0 errors** across all 4 projects (PointCloudEngine, PipelineRunner, TestDataGenerator, PointCloudPipeline.Api)
