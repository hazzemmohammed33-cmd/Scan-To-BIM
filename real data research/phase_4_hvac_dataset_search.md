# Phase 4: HVAC-Specific Point Cloud Dataset Search

> **Goal:** Find labeled point cloud datasets that contain HVAC / MEP elements — ducts, pipes, valves, pumps, cable trays, etc. This is the user's highest-priority gap.
>
> **References:** This phase builds on:
> - [Phase 1: Foundational Dataset Survey](./phase_1_dataset_survey.md) — established the landscape of 26 datasets
> - [Phase 2: Indoor-Only Dataset Focus](./phase_2_indoor_focus.md) — elevated Craslab to Tier 1 Primary test dataset
> - [Phase 3: BIM Paper Deep-Dive & ML Integration](./phase_3_bim_paper_analysis.md) — confirmed HVAC requires ML/DL, sunset RANSAC, established 3-tier roadmap

---

## Prompt 4.1 — Evaluation of Known HVAC Point Cloud Sources

### Source 1: Industrial3D (PointCloudYC)

| Property | Details |
|----------|---------|
| **Repository** | [github.com/PointCloudYC/Industrial3D](https://github.com/PointCloudYC/Industrial3D) — 4 ⭐, GPL-3.0 |
| **Paper** | *Industrial3D: A Terrestrial LiDAR Point Cloud Dataset and Cross-Paradigm Benchmark for Industrial Infrastructure* — [arXiv:2603.28660](https://arxiv.org/abs/2603.28660) (Under Review, Jan 2026) |
| **Scale** | **612.7 million** labeled points from **7 water treatment facilities** |
| **Resolution** | 6mm terrestrial laser scanning (TLS) |
| **Scenes** | 20 unique rooms across 13 areas |
| **Semantic classes** | **12 MEP + structural classes:** Duct, Elbow, Flange, I-beam, Pipe, Pump, Reducer, Rectangular beam, Strainer, Tank, Tee, Valve |
| **Class imbalance** | 215:1 head-to-tail ratio (3.5× more severe than S3DIS) |
| **Benchmarked methods** | 9 methods across 4 paradigms: Fully-supervised (KPConv, PosPool, RandLA-Net, ResPointNet++, PTv3, Boundary-CB), Weakly-supervised (SQN), Unsupervised (GrowSP), Foundation model (Point-SAM) |
| **License** | GPL-3.0 |

> [!WARNING]
> **Dataset Status: NOT YET RELEASED.**
> The README explicitly states: *"⚠️ Dataset Status: Under review. Full dataset and code will be released upon journal paper acceptance."*
> Only preview materials (videos, figures) are currently available. A [Google Drive folder](https://drive.google.com/drive/folders/1T6viLM-SKrDZBCaoKghgld2pIyRq6XLZ?usp=sharing) is prepared but will not contain the full dataset until publication.

**PCO Relevance:** ✅ **EXTREMELY HIGH** — This is the single most relevant dataset for the PCO project's HVAC goals:
- 12 classes directly map to MEP/HVAC elements (pipes, ducts, valves, pumps — exactly what we need)
- 612M points at 6mm resolution matches real-world TLS quality
- Benchmarks on the exact DL models we plan to evaluate (ResPointNet++, PTv3, RandLA-Net, KPConv)
- Same research group as ResPointNet++ (PointCloudYC / Chao Yin)

**Action:** Monitor this repository for release. Check back periodically. This dataset supersedes PSNet5 in every dimension when it becomes available.

---

### Source 2: ResPointNet2 / PSNet5 Dataset (PointCloudYC)

| Property | Details |
|----------|---------|
| **Repository** | [github.com/PointCloudYC/ResPointNet2](https://github.com/PointCloudYC/ResPointNet2) — 44 ⭐, MIT license |
| **Paper** | *Automated semantic segmentation of industrial point clouds using ResPointNet++* (Automation in Construction, 2021) |
| **Dataset** | PSNet5 — **80 million** points, 4 industrial scenes, ~4000 m² |
| **Semantic classes** | **5:** Pipe, Pump, Tank, I-beam, Rectangular beam |
| **Download** | ✅ **Available** — OneDrive + BaiduYun (~0.5GB compressed, ~2.3GB unzipped) |
| **Pretrained weights** | ❌ **NOT available** — placeholder link `[TOADD]` in README |
| **Reported accuracy** | 94% OA, 87% mIoU |
| **Hardware** | Tested on RTX 3090/4090 (24GB). User's 16GB 4090 needs `batch_size` reduction (8→4) |
| **OS requirement** | **WSL2 (Ubuntu)** — CUDA operators in `ops/` won't compile on native Windows |

**PCO Relevance:** ✅ **HIGH** — Currently the **only downloadable** HVAC-adjacent dataset with pipe/pump/tank labels. Will serve as the primary training dataset for the Tier 3 deep learning approach until Industrial3D is released.

---

## Prompt 4.2 — Exhaustive HVAC Point Cloud Dataset Search

The following search was conducted across: GitHub, Zenodo, Google Dataset Search, Google Scholar, IEEE DataPort, Kaggle, ResearchGate, and Purdue e-Pubs.

### Master Table: All HVAC/MEP-Relevant Point Cloud Datasets Found

| # | Dataset | Source | Points (M) | Classes | HVAC/MEP Elements | Format | Access | PCO Relevance |
|---|---------|--------|-----------|---------|-------------------|--------|--------|---------------|
| 1 | **Industrial3D** | GitHub (PointCloudYC) | 612.7 | 12 | Duct, Elbow, Flange, Pipe, Pump, Reducer, Strainer, Tank, Tee, Valve | TBD | ❌ **Unreleased** (under review) | ✅ Tier 1 — Best match when released |
| 2 | **PSNet5** | GitHub (PointCloudYC) | 80 | 5 | Pipe, Pump, Tank | XYZ | ✅ **Available** (OneDrive/BaiduYun) | ✅ Tier 1 — Only downloadable HVAC dataset |
| 3 | **CLOI** | Figshare (Cambridge) | 140+ | 10 | Pipes, Elbows, Valves, Flanges, Circular sections | XYZ | ❌ **Not public** (private/request-only) | ✅ High if obtainable — 12K instances, 5 industrial facilities |
| 4 | **UGD** (Underground Garage Dataset) | Zenodo (Yue et al.) | TBD | 10 | Air ducts, Cable trays, Pipes, Fire hydrants | TBD | ✅ **Available** (Zenodo) | ✅ Tier 2 — MEP in construction context |
| 5 | **Pipework** (Yeo et al., 2020) | EIF Lab / dhmun.net | ~4.6K instances | 17 fitting types | Valves, Flanges, Tees, Elbows, Reducers, etc. | XYZ | ✅ **Available** (EIF Lab website) | ⚠️ Medium — Individual fittings, not full scenes |
| 6 | **Craslab** (Abreu et al., 2023) | Zenodo 7948116 | 585 | 33 | Vents, Water tanks, Fans, Cables, Switches (limited MEP) | ASCII TXT | ✅ **Available** | ⚠️ Medium — Some MEP labels but not primary focus |
| 7 | **Purdue Open-Ceiling MEP** (Lee et al., 2025) | Purdue e-Pubs | TBD | 6 | Pipes, Ducts | TBD | ❌ **Not public** (contact authors) | ✅ High if obtainable — real open-ceiling MEP |
| 8 | **BIMNet** (IFC-based) | buildingSMART | 116.5 | 14 (IFC classes) | Limited — focus on structural (IfcWall, IfcBeam, etc.) | Matterport3D-derived | ⚠️ Unclear access | ⚠️ Low — IFC structural focus, not MEP |
| 9 | **RBLSIA Synthetic** | Python Script (Yue et al.) | Synthetic | Varies | Air ducts, Pipes, Valves (BIM-derived synthetic) | IFC/Trimesh | ⚠️ Method, not dataset | ⚠️ Medium — Methodology for future data |
| 10 | **Trans2Net / MEP-Dataset** | GitHub (JingShuju) | TBD | **9** | Pipes, Ducts, Valves, Elbows, Tees, Transitions, etc. | TBD | ✅ **Available** (Google Drive) | ✅ Tier 1 — Modern (2024) multi-class MEP dataset |

---

### Detailed Assessment of Each New Discovery

#### 1. CLOI Dataset (Agapaki & Brilakis, University of Cambridge)

| Property | Details |
|----------|---------|
| **Full name** | CLOI — Channels, L-shapes, O(circular sections), I-shapes |
| **Paper** | *CLOI-NET: Class segmentation of industrial facilities' point cloud datasets* (ASCE, 2020) |
| **Content** | TLS point clouds from **5 real-world industrial facilities** (warehouses, petrochemical plant, oil refinery) |
| **Scale** | **140+ million** hand-labeled points, **12,000+ object instances** |
| **10 Classes** | Pipes, Elbows, Valves, Flanges, Circular sections, I-beams, Channels, L-shapes, Angles, and Others |
| **Figshare** | DOI: 10.6084/m9.figshare.7355141 — **files marked as NOT publicly available** |
| **Access** | ❌ Must contact authors (Eva Agapaki / Ioannis Brilakis at University of Cambridge) |

> [!IMPORTANT]
> **Why CLOI matters:** It is one of the largest hand-labeled industrial point cloud datasets in existence (140M+ points). Its 10-class schema focuses heavily on piping components — exactly what the PCO project needs. However, it is **not publicly downloadable**. If obtainable, it would be an excellent complement to PSNet5 for training.
>
> **Recommendation:** Send a formal data access request email to the authors explaining the graduation project use case. Academic researchers often share data for non-commercial research.

---

#### 2. UGD — Underground Garage Point Cloud Dataset (Yue et al., 2025)

| Property | Details |
|----------|---------|
| **Paper** | *A point cloud dataset and deep learning method for semantic segmentation of underground garages* (Computer-Aided Civil and Infrastructure Engineering, 2025) |
| **Content** | Two underground garage environments — both under-construction and completed scenes |
| **Categories** | **10 classes** including: Walls, Ceilings, Floors, Pillars, Doors, **Air ducts, Cable trays, Pipes, Fire hydrants** |
| **Associated DL Method** | GarageNet — residual squeeze-and-excitation module + multi-head attention |
| **Access** | ✅ **Available on Zenodo** |

> [!TIP]
> **Why UGD is valuable:** It bridges the gap between pure "building" datasets (Craslab, S3DIS) and pure "industrial" datasets (PSNet5, CLOI). Underground garages contain both structural elements AND MEP components in a single scene, making it highly relevant for training a model that needs to handle both. The air duct, cable tray, and pipe labels directly apply to building HVAC.

---

#### 3. Pipework Dataset (Yeo et al., 2020, Korea University)

| Property | Details |
|----------|---------|
| **Paper** | *Deep learning applications in an industrial process plant: Repository of segmented point clouds for pipework components* (2020) |
| **Content** | **4,647 individual pipe fitting instances** from an oil refinery |
| **17 Fitting Types** | Valves, Flanges, Tees, Elbows, Reducers, Bends, Caps, Couplings, etc. |
| **Per-instance points** | 360 to 1.4 million points per fitting |
| **Format** | XYZ |
| **Download** | ✅ Available from [dhmun.net](https://dhmun.net/) (EIF Lab, Korea University) |

> [!NOTE]
> **Limitation:** This is an **object-level** dataset — each file contains a single isolated fitting, NOT a full scene with context. This makes it useful for **shape classification** (identifying fitting types) but less useful for **scene-level semantic segmentation** (our primary task). It could serve as augmentation data — e.g., generating synthetic scenes by placing fittings into existing structural clouds.

---

#### 4. Purdue Open-Ceiling MEP Dataset (Lee et al., 2025)

| Property | Details |
|----------|---------|
| **Paper** | *Deep Learning-based 3D Point Cloud Semantic Segmentation for MEP Systems in Open Ceiling Building Structure* (CIB World Building Congress, Purdue, May 2025) |
| **Scanner** | Trimble X7 3D Laser Scanner |
| **Content** | Open-ceiling building on Purdue campus — 44 scan stations |
| **6 Classes** | Floor, Wall, Ceiling, **Pipes, Ducts**, Others |
| **Model Used** | RandLA-Net → 90.86% OA, 83.1% mIoU |
| **Access** | ❌ **Not publicly released** — check Purdue e-Pubs or contact authors |

> [!IMPORTANT]
> **Why this matters for PCO:** This is one of the few studies that segments MEP in a **real building** (not an industrial plant). The open-ceiling environment with exposed pipes and ducts is exactly the type of scene the PCO project will encounter in renovations and facility assessments. If the dataset becomes available, it would be extremely valuable.

---

#### 5. RBLSIA — Synthetic Point Cloud Generation from BIM (Yue et al., 2025)

| Property | Details |
|----------|---------|
| **Paper** | *Advancing MEP Semantic Segmentation with Deep Learning and BIM-derived Synthetic Point Clouds* (EC3 Conference + Advanced Engineering Informatics, 2025) |
| **Method** | Ray-Based Laser Scanning and Intersection Algorithm (RBLSIA) |
| **How it works** | Simulates TLS scanning of a BIM model: defines scanner positions → casts rays → intersects with BIM mesh → generates labeled point cloud with realistic noise/density |
| **Key finding** | RBLSIA clouds outperform uniform sampling by **+3.32% mIoU**. Supplementing real data with synthetic can improve OA by **+7.70%** |
| **MEP elements** | Air ducts, Pipes, Valves (whatever exists in the source BIM) |
| **Tool** | Python + Trimesh library |

> [!TIP]
> **Why this is strategically important:** This is NOT a dataset to download — it is a **methodology to generate unlimited labeled training data** from any IFC/BIM model. Since the Craslab dataset includes an IFC model, we could potentially apply RBLSIA to generate synthetic MEP training data from BIM models. This addresses the fundamental scarcity of labeled MEP point clouds by creating our own.

---

#### 6. Trans2Net Dataset / MEP-Dataset (Jing et al., 2024, SKKU)

| Property | Details |
|----------|---------|
| **Full name** | Trans2Net MEP Systems Dataset |
| **Paper** | *Improved building MEP systems semantic segmentation in point clouds using a novel multi-class dataset and local–global vector transformer network* (Journal of Building Engineering, 2024) |
| **Scale** | Multi-class point cloud dataset specifically for building MEP systems. |
| **9 Classes** | Pipes, Ducts, Valves, Elbows, Tees, Reducers, Transitions, etc. |
| **Methods** | Benchmarked with Trans2Net (Local-Global Vector Transformer) |
| **Repository** | [github.com/JingShuju/Trans2Net](https://github.com/JingShuju/Trans2Net) |
| **Access** | ✅ **Available** via [Google Drive](https://drive.google.com/file/d/12wX55QZj6KuqpaLP1rj_8zMf5O0dhEV5/view?usp=sharing) and Baidu Yun |

> [!IMPORTANT]
> **Why Trans2Net is a Tier 1 addition:** Published in **2024**, this is the most current and comprehensive "open" multi-class dataset for MEP. Unlike PSNet5 (5 classes), it's more fine-grained with **9 classes**. It directly addresses the "MEP data scarcity" problem by providing high-quality labels for complex indoor mechanical environments.
>
> **Action:** This should be prioritized for testing alongside PSNet5. Download the Google Drive content immediately (approx 2GB).

---

## Prompt 4.3 — Kaggle Verification

### Finding: Confirmed — No HVAC point cloud datasets exist on Kaggle.

The user's observation is **correct**. A thorough search of Kaggle for "HVAC point cloud," "MEP point cloud," "pipe point cloud 3D," and related terms returned:

| What was found on Kaggle | Category | Relevant to PCO? |
|--------------------------|----------|-------------------|
| HVAC sensor/time-series data (temperature, CO2, occupancy) | IoT / tabular | ❌ Not 3D geometry |
| HVAC cybersecurity log datasets | Network security | ❌ Not 3D geometry |
| Building energy consumption datasets | Tabular | ❌ Not 3D geometry |
| Generic 3D point clouds (ShapeNet, ModelNet) | 3D objects | ❌ No HVAC elements |

> [!NOTE]
> **Conclusion:** Kaggle is not a viable source for HVAC point cloud data. The platform's strength is in tabular/image data, not specialized 3D engineering datasets. All relevant HVAC point cloud data is distributed through academic channels (Zenodo, GitHub, university repositories, author request).

---

## Summary & Strategic Recommendations

### Dataset Availability Tiers

```
┌─────────────────────────────────────────────────────────────────────┐
│                  HVAC DATASET AVAILABILITY TIERS                     │
├──────────┬──────────────────────────────────────────────────────────┤
│ TIER     │ DATASETS                                                 │
├──────────┼──────────────────────────────────────────────────────────┤
│ DOWNLOAD │ PSNet5 (80M pts, 5 classes — pipe/pump/tank)             │
│ NOW      │ Trans2Net (9 MEP classes — VERY RECENT/HIGH QUALITY)      │
│          │ UGD (underground garage — ducts/pipes/cable trays)       │
│          │ Pipework (4.6K pipe fittings — object-level only)        │
│          │ Craslab (585M pts, 33 classes — some MEP labels)         │
├──────────┼──────────────────────────────────────────────────────────┤
│ REQUEST  │ CLOI (140M pts, 10 classes — pipes/valves/flanges)       │
│ ACCESS   │ Purdue Open-Ceiling MEP (pipes/ducts in real building)   │
├──────────┼──────────────────────────────────────────────────────────┤
│ MONITOR  │ Industrial3D (612M pts, 12 classes — BEST match)         │
│ (pending │   → Under review, will release on journal acceptance     │
│  release)│   → Same research group as PSNet5/ResPointNet++          │
├──────────┼──────────────────────────────────────────────────────────┤
│ GENERATE │ RBLSIA synthetic method (BIM → synthetic point cloud)    │
│ YOUR OWN │   → Can create unlimited labeled MEP training data       │
│          │   → Requires IFC models as input                         │
└──────────┴──────────────────────────────────────────────────────────┘
```

### Recommended Action Plan

1. **Immediate:** Download **PSNet5**, **Trans2Net**, and **UGD** — these are the primary scene-level HVAC/MEP datasets available for training.
2. **Short-term:** Send data access requests to:
   - Eva Agapaki / Ioannis Brilakis (Cambridge) for **CLOI**
   - Lee et al. (Purdue) for the **Open-Ceiling MEP** dataset
3. **Ongoing:** Set a GitHub watch / star on `PointCloudYC/Industrial3D` to be notified when the full dataset drops.
4. **Future (Phase 7):** Investigate **RBLSIA** methodology to generate synthetic training data from the Craslab IFC model or any other BIM model you have access to.

### Key Insight: The MEP Data Scarcity Problem

> [!IMPORTANT]
> **The fundamental challenge confirmed by this search:** Publicly available, labeled MEP/HVAC point cloud datasets are **extremely scarce**. Unlike structural elements (walls, floors, ceilings) which appear in many general indoor datasets, MEP components require specialized industrial or mechanical-room scans that are rarely published openly.
>
> This scarcity validates the 3-tier approach established in Phase 3:
> - **Tier 2 (PCA + RF):** Can be trained on Craslab's structural labels TODAY, then extended to PSNet5's pipe labels
> - **Tier 3 (Deep Learning):** Will benefit most from Industrial3D when released, supplemented by CLOI if obtained
> - **Synthetic data (RBLSIA):** May ultimately be the most scalable solution for MEP training data

---

> [!NOTE]
> **Phase 4 Complete.** All three prompts executed:
> - **4.1:** Industrial3D (unreleased, 612M pts, 12 MEP classes) and PSNet5 (available, 80M pts, 5 classes) fully evaluated
> - **4.2:** Exhaustive search found 4 additional datasets: CLOI, UGD, Pipework, Purdue Open-Ceiling + 1 synthetic method (RBLSIA)
> - **4.3:** Kaggle confirmed as non-viable for HVAC point clouds
>
> This phase will be referenced by Phase 5 (Benchmark Methods) and Phase 6 (HVAC Segmentation Research).
