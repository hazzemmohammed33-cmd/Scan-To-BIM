# Structural Element Detection Pipeline Edits

This document tracks **structural** (Tier 1 / early Tier 2) pipeline enhancements: density reduction, segmentation quality, and the handoff toward **classical ML** for labeling—**without** relying on the later HVAC deep-learning track (Phases 6–7).

**Scope:** Scan-to-BIM–relevant **walls, floors, ceilings, openings context**, and clean segments for downstream use. It is **not** a substitute for MEP-specific training.

**Living document:** Keep this aligned with the **active C# pipeline** (`PipelineRunner` + `PointCloudEngine`) and with [Phase 3: BIM Paper Analysis](./phase_3_bim_paper_analysis.md).

**See also:** [Current architecture (as implemented)](./PROJECT_ARCHITECTURE_CURRENT_STATE.md) — onboarding map of projects, stages, and data flow.

---

## Status vs. the active codebase (read this first)

| Topic | What this file used to say | Actual state (current repo) |
|--------|----------------------------|-----------------------------|
| Hybrid density (voxel + min-distance) | “Planned” | **Implemented.** `HybridDensityReducer` runs `VoxelGridFilter` then `MinimumDistanceFilter`. Selected when `PipelineConfig.DensityReduction.Mode` is `Hybrid` (`--hybrid` or `--density-mode hybrid`). |
| Voxel-only reduction | “Current = simple voxel” | **Still the default** when mode is `VoxelGrid`. |
| Stages 4–5 + RANSAC / bbox heuristics | Described as current | **Out of date.** The **active** pipeline has **five** stages: Read → Density → Normals → **Region growing** → **PCA feature extraction per segment**. RANSAC / old Stage-5 classification is **sunset** (see Phase 3 Prompt 3.3). |
| PCA + Random Forest | “After region growing, PCA on blob + RF” | **Partially true.** C# already computes **segment-level** PCA descriptors (`PcaFeatureExtractor` → `SegmentFeatures`, optional CSV). A **trained Random Forest** is **not** in the C# repo yet; Phase 3 positions Tier 2 training in **`ml/`** (e.g. Craslab), often as **per-point** features—see §3 for the important segment vs. per-point distinction. |

**Verdict:** The **direction** of the old doc (hybrid density + move from brittle heuristics toward ML features) remains **valid**. The old text was **incomplete** (missing implemented hybrid) and **misaligned** on stage numbering and “current vs. planned.” This revision fixes that.

---

## 1. Hybrid density reduction (Stage 2 in the active pipeline)

### Goal

Reduce extreme density for speed and memory while **limiting** voxel grid artifacts on **sharp boundaries** (door/window jambs, wall–ceiling edges) that matter for Scan-to-BIM.

### What Phase 3 supports

From [Phase 3 — Prompt 3.3](./phase_3_bim_paper_analysis.md):

- **Voxelization:** fast, uniform, O(N); can **blur** edges if voxel size is too large.
- **Minimum distance (Poisson-disk–style thinning):** **preserves point positions** better and helps **edges**; slower (spatial indexing); **recommended as optional second pass**.

That matches the **implemented** design: voxel first, then minimum-distance pass.

### Implementation reference (current)

- `PointCloudEngine/Filters/HybridDensityReducer.cs` — voxel → optional `MinimumDistanceFilter`.
- `DensityReductionStage` chooses `VoxelGridDensityReducer` vs `HybridDensityReducer` from config.
- CLI: `--hybrid`, `--density-mode voxel|hybrid`, `--min-distance`, plus positional/flags for voxel size (see `PipelineConfig`).

### Practical guidance (structural)

- **Default voxel** in `PipelineConfig` is **0.02 m** (positional `[1]` or implicit default); Phase 3 suggests **0.02–0.05 m** as a sweet spot for indoor BIM-style work; **0.01 m** when you need **high fidelity** (larger files).
- **Hybrid** is most useful when voxel size is **aggressive** or when you care about **opening boundaries**; measure visually (e.g. CloudCompare) on a **wall with door** patch.
- **Not in C# yet (optional, from Phase 3 / Craslab workflow):** **statistical outlier removal** (e.g. glass reflections, floating noise) before or after downsampling—worth adding as a **separate optional stage** if raw scans are noisy; the Craslab paper emphasizes manual glass cleanup for release data.

### Optional refinement (research, not required for “good enough” structural runs)

Phase 3 also mentions **targeted** min-distance only near high-curvature or boundary regions. The **current** implementation applies min-distance **globally** after voxel. Region-scoped second pass remains a **future optimization** if profiling shows need.

---

## 2. Region growing as the structural segmentation core (Stage 4)

### Goal

Produce **coherent 3D blobs** (segments) dominated by **surface-like** structure in indoor scenes, without RANSAC plane chasing through clutter.

### Fit with Phase 3

- **RANSAC + Manhattan-world** was the old **indirect** structural path; Phase 3 records that it **degrades with clutter** and is **insufficient for non-planar MEP**—hence **sunset for classification**.
- **Region growing** (smoothness-constrained clustering using **normals** and **curvature**) remains a **reasonable structural front-end**: it groups points into **locally similar** patches suitable for **per-segment** descriptors.

### Limitations (honest, structural-only)

- Region growing is **not** a semantic classifier: segments can span **wall + nearby shelf** or split walls at **texture gaps**.
- **Opening detection** (door/window **instances**) is **not** solved by region growing alone; BIM relevance often needs **later** geometric/semantic steps (ML or rule-based refinement on segments or points).

---

## 3. Features and classical ML handoff (structural path toward Tier 2)

### Two valid Tier 2 shapes (do not confuse them)

| Approach | What the **current C# pipeline** does | What **Phase 3** emphasizes for Craslab / Scan-to-BIM research |
|----------|----------------------------------------|------------------------------------------------------------------|
| **Segment-level** | After region growing: **one feature vector per segment** (`SegmentFeatures` → optional CSV). Natural match to **region growing**. | Less common in Phase 3 text for **per-point** labeled datasets; good for **blob-level** coarse labeling or prototyping. |
| **Per-point** | Not emitted as a full point cloud of features in C# today (normals exist per point; segment PCA is **per cluster**). | **Per-point classification** on labeled ASCII (e.g. Craslab) with PCA in **local neighborhoods** + RF/XGBoost; aligns with Phase 3 Prompt 3.4 (**preferred** to avoid superpoint boundary issues for fine classes). |

**Recommendation for this project:**

- **Near term (structural, minimal new C#):** Keep exporting **segment CSV**; train a **simple segment-level** classifier in `ml/` if the goal is **coarse** labels per blob (fast to demo).
- **Near term (structural + best research alignment):** Add **`ml/`** pipelines that compute **per-point** PCA (or reuse eigenfeatures from neighborhoods) on **downsampled** Craslab (or similar) and train **RF / XGBoost** per Phase 3—this matches the paper dataset model and Scan-to-BIM label vocabulary.
- **Post-processing (after any pointwise classifier exists):** Phase 3 recommends **CRF** (or equivalent smoothing) to enforce spatial consistency—**not** a substitute for a classifier.

### Algorithms from Phase 3 worth remembering (structural-relevant)

- **XGBoost / LightGBM:** strong alternative to RF on tabular features (Phase 3.4).
- **DBSCAN:** **noise / outlier** isolation; optional **pre**-region-growing cleanup (Phase 3.4).
- **K-Means as sole classifier:** **not** recommended (Phase 3.4); optional superpixels only if you accept boundary issues.
- **Deep learning:** explicitly **out of scope** for *this* structural edits doc; Phase 6–7.

### What the old §2 got wrong

- It implied **bbox rules** (`dz < dx` …) were still the **current** C# path. They are **not** part of the active five-stage C# pipeline.
- It bundled **“pipes”** into the failure mode; for **structural-only** scope, the main issue is **clutter, furniture, and non-planar attachments**, not MEP taxonomy.

---

## 4. Data formats (Scan-to-BIM context, from Phase 3)

- **Labeled research data** (Craslab, etc.): often **ASCII** with label column—E57 lacks standard per-point labels.
- **Production scans:** prefer **E57 / LAZ**; avoid massive E57→ASCII in production (Phase 3.2–3.3).
- The **current C# reader** is **`.xyz`-style** (XYZ; comments skipped). Training on Craslab may need a **small loader** in `ml/` or a thin converter—this is **orthogonal** to the geometric stages above.

---

## 5. Checklist: “Are we done with structural pipeline edits?”

| Item | Status |
|------|--------|
| Voxel downsampling | **Done** (default path). |
| Hybrid voxel + min-distance | **Done** (optional mode). |
| Normal estimation | **Done**. |
| Region growing | **Done**. |
| Segment-level PCA + CSV | **Done** (optional `--write-feature-csv`). |
| Tier 2 **trained** classifier in repo | **Skeleton** — `ml/train_segment_classifier.py`, `train_pointwise_rf.py`; **trained weights** still external / TBD. |
| Optional SOR / DBSCAN preprocessing | **Optional in C#** — `--sor` after density reduction; `--dbscan` after normals (drops DBSCAN noise only). Tune on real data. |
| Per-point RF on Craslab | **Skeleton in `ml/`** (`train_pointwise_rf.py`, `craslab_ascii_loader.py`) — align with Phase 3 when labeled ASCII is available. |

---

## 6. Summary recommendation (structural phase)

1. **Keep** hybrid density as the **primary optional enhancement** for edge-sensitive structural work—it is **already implemented**; tune voxel size and `--min-distance` with real scans.
2. **Keep** region growing + **segment** PCA as the **in-engine** handoff to ML.
3. **Plan** Tier 2 in **`ml/`**: prefer **per-point** (or hybrid) strategies per Phase 3 when using **per-point labels**; use **segment-level** models only with eyes open on **boundaries**.
4. **Do not** resurrect RANSAC/Manhattan **classification** for structural production without a strong reason—Phase 3 already documents limitations and the project’s ML direction.

---

*Revised to match the active `PointCloudEngine` pipeline and Phase 3 evidence. HVAC / deep learning remains out of scope for this document.*
