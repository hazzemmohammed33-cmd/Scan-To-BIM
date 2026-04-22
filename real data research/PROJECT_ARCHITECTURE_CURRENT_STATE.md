# PointCloudPipeline — Current Architecture (as implemented)

This document describes **how the codebase works today**: projects, pipeline stages, data flow, and where logic lives. It is meant for onboarding and day-to-day navigation.

**See also:** [Structural element detection pipeline edits](./structural%20element%20detection%20pipeline%20edits.md) — planned vs. implemented structural/Tier-2 changes and checklist.

---

## 1. Project overview

### What this repository is

**PointCloudPipeline** is a **.NET solution** focused on **batch processing** of 3D point clouds for structural / MEP-oriented workflows. The core is a **deterministic, staged pipeline** written in C#: read a point cloud, reduce density, estimate normals, segment regions, and compute **per-segment geometric features** (PCA-based descriptors) suitable for downstream **machine learning** (for example Random Forest / XGBoost in the separate `ml/` area).

### What it currently does

- **Primary entry:** a **console application** (`PipelineRunner`) that runs **ordered pipeline stages** (read → density → normals → optional DBSCAN → region growing → PCA → optional segment classification) and optionally writes **intermediate `.xyz` files**, an optional **feature `.csv`**, console logs, and a **JSON summary** at the end of the run.
- **Secondary entry:** `TestDataGenerator` produces a synthetic `room.xyz` for testing.
- **Optional HTTP host:** `PointCloudPipeline.Api` can **enqueue jobs** that run the **same** stage list in a **background worker**, using a server-controlled work directory (prototype service wrapper).

### What the active pipeline is trying to achieve

Produce **stable geometric segments** (region-growing clusters) and **tabular features per segment** (linearity, planarity, sphericity, etc.) so that a future **classifier** (not yet the main product of the C# run) can assign semantic labels (wall, pipe, duct, …). The in-code comment in `PipelineRunner` states that **classifier inference** is reserved for later; **training** is intentionally scoped to the `ml/` workspace per `ml/README.md`.

---

## 2. High-level architecture

### Solution projects (active)

| Project | Type | Responsibility |
|--------|------|----------------|
| **PointCloudEngine** | Class library (`net10.0`) | All **domain logic**: pipeline stages, config, models, filters, normals, segmentation, PCA features, I/O helpers. **No** HTTP. |
| **PipelineRunner** | Console exe | **Orchestration**: parse CLI → build `PipelineConfig` → create `PipelineContext` → run `PipelineExecutor` with the five stages → print summary. |
| **TestDataGenerator** | Console exe | Generates synthetic `room.xyz` using shared `PointCloudEngine` I/O. |
| **PointCloudPipeline.Api** | ASP.NET Core web app | **Optional** job API + in-memory queue + `PipelineJobProcessor` that invokes the same engine stages (thin adapter around the library). |

Solution file: `PointCloudPipeline.slnx` references the four projects above.

### Major folders under `PointCloudEngine`

| Area | Role |
|------|------|
| `Pipeline/` | `PipelineConfig`, `PipelineContext`, `PipelineExecutor`, `IPipelineStage`, logging contracts. |
| `Pipeline/Stages/` | Concrete stages (read, density, normals, region growing, PCA). |
| `Models/` | `PointCloud`, `Point3D`, `PointWithNormal`, `SegmentCluster`, etc. |
| `Filters/` | Density reduction (`VoxelGrid`, `Hybrid`, …), optional **SOR** and **DBSCAN** helpers. |
| `Normals/` | Normal estimation, `KdTree` for neighborhoods. |
| `Segmentation/` | Region-growing implementation. |
| `Features/` | `PcaFeatureExtractor`, `SegmentFeatures`, feature extractor interface. |
| `IO/` | `XyzFileHandler`, `SegmentFeatureCsvWriter`. |
| `Classification/` | **Contracts only** (`ISegmentClassifier`, labels): prepared for future inference, **not** wired into the default stage list. |
| `Legacy/` | Older / reference code under the engine (see local README there). |
| `Scalability/` | Notes from performance experiments (e.g. streaming spike), not runtime code. |

### Research and docs (not runtime)

- **`real data research/`** — research write-ups, dataset notes, roadmaps (this file lives here).
- **`ml/`** — intentional **boundary** for future Python/training work; described in `ml/README.md` (currently no training code required for the C# pipeline to run).

### Archived / legacy (repository-level)

- **`Legacy/`** — archived experiments (e.g. Rhino `BimGenerator`, old scripts). The root `.gitignore` includes `Legacy/` so new local content there is not picked up by Git by default; see `Legacy/README.md` for what was archived and why.

---

## 3. Current pipeline flow

### Mental model

1. **Input:** one **ASCII `.xyz`** file (points; see §4).
2. **In memory:** the pipeline passes a single **`PipelineContext`** from stage to stage; each stage **reads** previous properties and **writes** the next ones.
3. **Output:** optional **files** under `OutputDirectory` (see §4) plus **console** logs and a **JSON** run summary from `PipelineRunner`.

### Diagram (stage order)

```mermaid
flowchart LR
  subgraph inputs [Input]
    xyz[".xyz file"]
  end
  subgraph stages [Pipeline stages]
    s1[ReadPointCloudStage]
    s2[DensityReductionStage]
    s3[NormalEstimationStage]
    s3b[DbscanNoiseRemovalStage]
    s4[RegionGrowingStage]
    s5[PcaFeatureExtractionStage]
    s6[SegmentClassificationStage]
  end
  subgraph context [Shared state]
    ctx[PipelineContext]
  end
  subgraph outputs [Outputs]
    art["Optional .xyz / .csv artifacts"]
    log[Console + JSON summary]
  end
  xyz --> s1
  s1 --> ctx
  ctx --> s2 --> s3 --> s3b --> s4 --> s5 --> s6
  s6 --> art
  s6 --> log
```

### Step-by-step (what each stage does)

1. **Read input point cloud** (`ReadPointCloudStage`)  
   - Reads `Config.InputFilePath` via `XyzFileHandler.ReadXyz`.  
   - Sets **`context.InputCloud`**.

2. **Density reduction** (`DensityReductionStage`)  
   - Input: `InputCloud`.  
   - Strategy from config: **voxel grid** or **hybrid** (`HybridDensityReducer` / `VoxelGridDensityReducer`).  
   - Optional **statistical outlier removal** (`StatisticalOutlierRemovalFilter`) when `DensityReduction.SorEnabled` — runs **after** voxel/hybrid on the reduced cloud. Uses a **median + MAD** threshold (not mean + σ) so dense walls are not punctured when the global distance distribution is skewed by clutter or sparsity.  
   - Sets **`context.ReducedCloud`**, clears spatial index cache.  
   - Optional file: `{basename}_filtered.xyz`.

3. **Normal estimation** (`NormalEstimationStage`)  
   - Input: `ReducedCloud`.  
   - Builds or reuses **`KdTree`** on reduced points (`GetOrCreateReducedCloudSpatialIndex`).  
   - Sets **`context.PointsWithNormals`**.  
   - Optional file: `{basename}_normals.xyz` (XYZ + Nx Ny Nz).

3b. **DBSCAN noise removal** (`DbscanNoiseRemovalStage`, no-op unless enabled)  
   - Input: `ReducedCloud` + `PointsWithNormals` (same cardinality).  
   - Runs 3D DBSCAN (`DbscanNoiseFilter`); **drops noise** points and keeps core/border points; updates both cloud and normals; clears the KD-tree cache. Defaults favor **sparse voxelized sheets**: larger `DbscanEps` and lower `DbscanMinPoints` than a naive choice, to avoid punching random holes in surfaces.  
   - Config: `SpatialFiltering.DbscanEnabled`, `DbscanEps`, `DbscanMinPoints`.

4. **Region growing segmentation** (`RegionGrowingStage`)  
   - Input: `PointsWithNormals` + same KD-tree.  
   - Produces clusters via **`RegionGrowingSegmenter`**; rejected regions smaller than `MinClusterSize` **release their points** back to the pool so they can join other seeds (avoids orphaning).  
   - Optional **post-assign** pass (`SegmentationPostAssigner`): orphan points (never assigned to a kept cluster) can be merged into the nearest segment whose kNN passes a **normal dot** gate, with an optional fallback to the nearest assigned neighbor.  
   - Wraps each cluster in **`SegmentCluster`**; sets **`context.Segments`**.  
   - Optional file: `{basename}_segmented.xyz` (RGB-colored segments for visualization).

5. **PCA feature preparation** (`PcaFeatureExtractionStage`)  
   - Input: `Segments` (skipped if `--skip-pca`).  
   - Uses **`PcaFeatureExtractor`** (MathNet for linear algebra); optional **`--parallel-pca`**.  
   - Sets **`context.SegmentFeatures`**.  
   - Optional file: `{basename}_segment_features.csv` if `--write-feature-csv`.

6. **Segment classification** (`SegmentClassificationStage`, no-op unless enabled)  
   - Input: `SegmentFeatures`.  
   - Runs **`ISegmentClassifier`** (default **`PlaceholderSegmentClassifier`** — all `Unknown`) when `FeatureExtraction.RunSegmentClassification` is true.  
   - Sets **`context.SegmentClassifications`**.

**Orchestration:** `PipelineExecutor.Execute` loops stages in order, logs each stage name, runs `stage.Execute(context)`, and records **`StageExecutionMetric`** (duration, point counts, approximate memory delta).

---

## 4. Pipeline inputs and outputs

### Input file type

- **Format:** ASCII **`.xyz`**, one point per line: `X Y Z` (whitespace-separated).  
- **Reader behavior:** skips blank lines and lines starting with `#` or `//`; malformed lines are reported via optional warnings.  
- **Path:** must exist on disk; `PipelineConfig` normalizes to a full path and validates existence.

### CLI configuration (runner)

- **Positional arguments:**  
  - `[0]` optional: input `.xyz` path (else default discovery of `room.xyz` / `PointCloudPipeline/room.xyz` upward from CWD).  
  - `[1]` optional: voxel size (meters).  
- **Flags** (non-exhaustive; see `PipelineConfig.FromArgs`): `--hybrid`, `--density-mode`, `--min-distance`, `--sor`, `--sor-mean-k`, `--sor-std-mult`, `--normal-k`, `--segment-k`, `--segment-angle`, `--segment-min-size`, `--segment-max-size`, `--curvature-threshold`, `--post-assign`, `--post-assign-k`, `--post-assign-min-normal-dot`, `--post-assign-fallback`, `--dbscan`, `--dbscan-eps`, `--dbscan-min-points`, `--output-dir`, `--skip-pca`, `--parallel-pca`, `--run-segment-classification`, `--no-artifacts`, `--write-feature-csv`.

#### Region growing: corner tuning and post-assign

- **Why gaps at corners:** Region growing prefers **low-curvature** seeds and only expands through neighbors below `CurvatureThreshold`, so junctions and edges are often left **unassigned**; `*_segmented.xyz` only contains points in **kept** clusters, so coverage can look lower than `*_normals.xyz`.  
- **Sweep order (manual tuning):** increase **`--curvature-threshold`** first (e.g. toward 0.08–0.12), then widen **`--segment-angle`** (e.g. 8–12°), then increase **`--segment-k`**. Validate on real scans—too much merging attaches unrelated geometry. Lower **`--segment-min-size`** only with care.  
- **Post-assign (optional):** `--post-assign` enables a second pass that assigns orphans to the nearest segment using kNN + **`--post-assign-min-normal-dot`** (default 0.88). Use **`--post-assign-fallback true`** only if you accept occasional wrong-wall attachments. **`--post-assign-k`** controls neighbor count (default 12).  
- **HTTP API:** `CreateJobRequest` exposes the same post-assign fields on `RegionGrowing` in `ToPipelineConfig`.

### Intermediate / final file outputs (optional)

All artifact paths: **`{OutputDirectory}/{InputBasename}_{suffix}`** (output directory is created if needed; path escape is guarded).

| Suffix | Content | Typical use |
|--------|---------|-------------|
| `filtered.xyz` | Downsampled point cloud | Debug / inspection |
| `normals.xyz` | Points + normals | Debug / inspection |
| `segmented.xyz` | Points + per-segment RGB | Visualization |
| `segment_features.csv` | One row per segment, PCA descriptors | **Downstream ML** (primary structured export today) |

Default: first three artifacts **on**; CSV **off** unless `--write-feature-csv`. `--no-artifacts` disables all file writes from stages.

### Console outputs

- Human-readable logs via `IPipelineLogger` (`ConsolePipelineLogger` in the runner).  
- Final **pipeline summary** + **indented JSON** (`System.Text.Json`) with counts and `stageMetrics`.

### `.gitignore` and generated files

The repository ignores common **generated** patterns: `*_filtered.xyz`, `*_normals.xyz`, `*_segmented.xyz`, `*_segment_features.csv` (regenerate with `dotnet run --project PipelineRunner`).

---

## 5. Data flow and stage responsibilities

### Who owns what

| Stage | Primary types produced | Core implementation |
|-------|------------------------|---------------------|
| Read | `PointCloud` | `IO/XyzFileHandler`, `Models/` |
| Density | `PointCloud` (reduced) | `Filters/*` |
| Normals | `List<PointWithNormal>`, `KdTree` | `Normals/NormalEstimator`, `Normals/KdTree` |
| Region growing | `List<SegmentCluster>` | `Segmentation/RegionGrowingSegmenter`, optional `Segmentation/SegmentationPostAssigner` |
| Optional DBSCAN | filtered `ReducedCloud` + `PointsWithNormals` | `Filters/DbscanNoiseFilter`, `Pipeline/Stages/DbscanNoiseRemovalStage` |
| PCA features | `IReadOnlyList<SegmentFeatures>` | `Features/PcaFeatureExtractor`, `IO/SegmentFeatureCsvWriter` |
| Optional segment classification | `IReadOnlyList<SegmentClassification>` | `Classification/PlaceholderSegmentClassifier`, `Pipeline/Stages/SegmentClassificationStage` |

### How the runner orchestrates

- **`PipelineRunner/Program.cs`** is the **composition root** for the CLI: it **instantiates** the five stages in a fixed `List<IPipelineStage>`, constructs **`PipelineContext(config, logger)`**, and calls **`new PipelineExecutor(stages).Execute(context)`**.

### Where core processing lives

- **All** heavy logic is in **`PointCloudEngine`**. `PipelineRunner` should stay thin (wiring + UX).

### Active vs legacy separation

- **Active path:** `Pipeline` + `Stages` + supporting namespaces above.  
- **Not in the default pipeline:** `Classification/*` (interfaces for future inference).  
- **Engine `Legacy/`:** explicitly older/reference material.  
- **Repo `Legacy/`:** archived projects/scripts; not part of the default solution beyond what maintainers choose to restore.

### API path (same engine)

- **`PipelineJobProcessor`** builds the **same** five stages and `PipelineExecutor`, with `PipelineConfig` supplied from HTTP job payload + work directory. Job state is **in-memory** in the current prototype.

---

## 6. Key architectural decisions

| Decision | Rationale |
|----------|-----------|
| **Batch / CLI first** | Deterministic, easy to debug, no server required for core science work. |
| **Engine vs runner** | `PointCloudEngine` is reusable (CLI, tests, API worker); avoids duplicating algorithms. |
| **Shared `PipelineContext`** | Simple handoff between stages; one place for config, logger, and intermediate results. |
| **`IPipelineStage` + `PipelineExecutor`** | Ordered pipeline with a clear extension point: add a stage by implementing the interface and inserting it in the list (with care for dependencies). |
| **Optional file artifacts** | Keeps I/O explicit; supports “compute only in memory” via `--no-artifacts` where applicable. |
| **PCA at segment level** | Aligns with research direction: **segments as rows**, features as columns, ready for classical ML in `ml/`. |
| **Classification contracts without wiring** | Keeps the door open for `ISegmentClassifier` without forcing a model into the C# repo yet. |

**Likely future extension points:** new `IPipelineStage` after segmentation; implement `ISegmentClassifier` and a stage that consumes `SegmentFeatures`; additional I/O formats in `IO/`; training/inference in `ml/` or a separate service consuming CSV or future API.

---

## 7. Current limitations and notes

- **Single-process, in-memory:** very large clouds are limited by RAM; there is no full streaming pass through all stages in the active path.  
- **Input format:** production scans often arrive as E57/LAZ; the **active** reader is **`.xyz` only** (conversion is out of scope here but relevant for real deployments).  
- **No trained semantic classifier in the default run:** output is geometric segmentation + features; optional **`--run-segment-classification`** only runs a **placeholder** (`Unknown` labels). Real training lives under `ml/`.  
- **`PointCloudPipeline.Api`** is a **prototype** (in-memory jobs, API key auth, local disk paths for inputs in current shape)—useful for integration experiments, not a full production service spec.  
- **`.gitignore` + `Legacy/`:** teammates should read `Legacy/README.md` before assuming anything under `Legacy/` is part of the active build.

---

## Stage quick reference table

| # | Stage name | Main input (context) | Main output (context) | Module |
|---|------------|----------------------|------------------------|--------|
| 1 | Read input point cloud | `Config.InputFilePath` | `InputCloud` | `Pipeline/Stages/ReadPointCloudStage.cs` |
| 2 | Density reduction | `InputCloud` | `ReducedCloud` | `Pipeline/Stages/DensityReductionStage.cs` |
| 3 | Normal estimation | `ReducedCloud` | `PointsWithNormals`, `KdTree` | `Pipeline/Stages/NormalEstimationStage.cs` |
| 4 | DBSCAN noise removal (optional) | `ReducedCloud`, `PointsWithNormals` | same (filtered) | `Pipeline/Stages/DbscanNoiseRemovalStage.cs` |
| 5 | Region growing segmentation | `PointsWithNormals` | `Segments` | `Pipeline/Stages/RegionGrowingStage.cs` |
| 6 | PCA feature preparation | `Segments` | `SegmentFeatures` | `Pipeline/Stages/PcaFeatureExtractionStage.cs` |
| 7 | Segment classification (optional) | `SegmentFeatures` | `SegmentClassifications` | `Pipeline/Stages/SegmentClassificationStage.cs` |

---

## How to run the CLI (reminder)

From the solution root:

```bash
dotnet run --project PipelineRunner -- [input.xyz] [voxelSize] [options]
```

See `PipelineConfig.FromArgs` for the full option set.

---

*Document generated to reflect the repository layout and code paths as of the date of writing; prefer the source files listed above for authoritative behavior.*
