# PointCloudEngine/Legacy — Archived Engine Components

> **Status:** ARCHIVED — Nothing in this directory is called by the active pipeline.  
> **Preserved for:** reference, audit, and reversibility.  
> **Namespace prefix:** `PointCloudEngine.Legacy.*` (distinguishes from active `PointCloudEngine.*`)

---

## Contents

### `Fitting/RansacPlaneFitter.cs`  (`PointCloudEngine.Legacy.Fitting`)

**What it was:** Stage 5 of the old pipeline. Ran RANSAC plane fitting on every Region Growing cluster (Stage 4 output) to produce `List<DetectedPlane>`. Classified each detected plane as `Wall`, `Floor`, or `Unknown` based on normal direction.

**Why archived:**
- RANSAC bounding-box heuristic classification is superseded by the **PCA + Random Forest stack** (Tier 2 ML baseline).
- The active `PipelineRunner/Program.cs` no longer calls this class.
- The active architecture now uses `PointCloudEngine/Features/` and `PointCloudEngine/Classification/` as the Stage 5 preparation seam.

**To restore:**
1. Move this file back to `PointCloudEngine/Fitting/`
2. Revert namespace to `PointCloudEngine.Fitting`
3. Remove `[Obsolete]` attribute
4. Re-add the call in `PipelineRunner/Program.cs` after Stage 4

---

### `Models/DetectedPlane.cs`  (`PointCloudEngine.Legacy.Models`)

**What it was:** The output data model for Stage 5. Represented a RANSAC-detected planar surface with its plane equation (`Ax + By + Cz + D = 0`), inlier point list, confidence score, and semantic label.

**Why archived:** Paired with `RansacPlaneFitter` — archived together as they form one data contract.

**To restore:** Move back to `PointCloudEngine/Models/`, revert namespace, remove `[Obsolete]`.

---

## Active Engine Structure

The current active engine modules are:

| Directory | Purpose |
|-----------|---------|
| `Filters/` | Stage 2 — `VoxelGridFilter` (→ future: HybridDownsampleStage) |
| `IO/` | Stage 1 — `XyzFileHandler` (streaming I/O target in Phase 2) |
| `Models/` | `PointCloud`, `PointWithNormal` (active value-type data contracts) |
| `Normals/` | Stage 3 — `NormalEstimator`, `KdTree` |
| `Segmentation/` | Stage 4 — `RegionGrowingSegmenter` |
| `Pipeline/` | Active stage orchestration contracts, config, context, and stage implementations |
| `Features/` | Stage 5 preparation — PCA segment descriptors for Region -> PCA -> RF |
| `Classification/` | Future inference contracts for RF now and model-backed inference later |
