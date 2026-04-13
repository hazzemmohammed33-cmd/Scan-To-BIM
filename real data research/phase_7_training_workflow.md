# Phase 7: Complete HVAC Model Training Workflow

> **Goal:** Design a complete, end-to-end workflow for training a model to recognize HVAC systems from point cloud data — covering all three tiers of the algorithm roadmap.
>
> **References:** This phase builds on ALL prior research:
> - [Phase 3: BIM Paper Analysis](./phase_3_bim_paper_analysis.md) — 3-tier roadmap, production vs. training pipeline concept, format strategy, RANSAC sunset
> - [Phase 4: HVAC Dataset Search](./phase_4_hvac_dataset_search.md) — PSNet5 available, Industrial3D pending, CLOI request-only, UGD available, RBLSIA synthetic method
> - [Phase 5: Benchmark Methods](./phase_5_benchmark_methods.md) — 9 DL methods benchmarked, classical ML assessed, Boundary-CB identified as critical
> - [Phase 6: HVAC Segmentation Research](./phase_6_hvac_segmentation_research.md) — model training confirmed mandatory, ResPointNet++ 94% OA / 87% mIoU, CLOI-NET validates PointNet++ family, WSSS-ST enables 1%-label training, KPConv outperforms ResPointNet++ on Industrial3D by 1.2%
> - [Structural Element Detection Pipeline Edits](./structural%20element%20detection%20pipeline%20edits.md) — planned Tier 1/2 enhancements to existing pipeline
> - Existing PCO project: `d:\ITI\PCO project\PointCloudPipeline\`

> [!WARNING]
> **Scope acknowledgment:** The user acknowledges this is ambitious: *"I'm gonna suggest something crazy... yes I'm insane, do it."*
> This document is **conceptual** — a high-level workflow blueprint that can be expanded into implementation-ready tasks later. It is NOT a step-by-step tutorial.

---

## Master Architecture: The Two-Phase Pipeline

Before diving into the three tiers, it is essential to understand the overarching pipeline architecture (established in [Phase 3, Prompt 3.6](./phase_3_bim_paper_analysis.md)):

```
┌─────────────────────────────────────────────────────────────────────────┐
│                    PCO PIPELINE: MASTER ARCHITECTURE                     │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ╔════════════════════════════════════════════════════════════════════╗   │
│  ║  PHASE A — TRAINING (done once, or retrained periodically)        ║   │
│  ║  ─────────────────────────────────────────────────────            ║   │
│  ║  Input:   Labeled ASCII datasets (Craslab, S3DIS, PSNet5)        ║   │
│  ║  Process: Train the model to recognize building + HVAC elements  ║   │
│  ║  Output:  Trained model artifact                                  ║   │
│  ║           → .pkl (Random Forest / XGBoost — Tier 2)              ║   │
│  ║           → .pth (ResPointNet++ / KPConv — Tier 3)               ║   │
│  ╚════════════════════════════════════════════════════════════════════╝   │
│                              │                                           │
│                    model file (.pkl / .pth)                               │
│                              │                                           │
│  ╔════════════════════════════════════════════════════════════════════╗   │
│  ║  PHASE B — PRODUCTION (done on every new scan from job sites)     ║   │
│  ║  ─────────────────────────────────────────────────────            ║   │
│  ║  Input:   Raw E57/LAZ scan from scanner                          ║   │
│  ║  Process: libE57/PDAL → XYZ array → voxel downsample             ║   │
│  ║           → model inference → per-point labels (PREDICTED)       ║   │
│  ║  Output:  Labeled point cloud → geometry extraction → Revit BIM  ║   │
│  ║                                                                    ║   │
│  ║  ⚠️ NO manual labeling in production — the model labels for you   ║   │
│  ╚════════════════════════════════════════════════════════════════════╝   │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

> [!IMPORTANT]
> **The model file is the bridge.** Whether it's a `.pkl` (scikit-learn) or `.pth` (PyTorch), the trained model file is the single artifact that connects Phase A (training) to Phase B (production). Everything in this document is about creating that artifact.

---

## Prompt 7.1 — End-to-End HVAC Recognition Training Workflow

### Workflow Overview: Three Tiers, One Goal

```mermaid
graph TD
    subgraph "Tier 1: Rule-Based (ARCHIVED for HVAC)"
        T1A[RANSAC Plane Fitting] --> T1B[Manhattan-World Filter]
        T1B --> T1C[Bounding Box Heuristics]
        T1C --> T1D["Output: Walls, Floors, Ceilings ONLY"]
    end

    subgraph "Tier 2: Classical ML (NEXT — No GPU)"
        T2A[PCA Feature Extraction] --> T2B[Random Forest / XGBoost]
        T2B --> T2C[CRF Post-processing]
        T2C --> T2D["Output: Structural + Coarse HVAC"]
    end

    subgraph "Tier 3: Deep Learning (GOAL — GPU Required)"
        T3A["ResPointNet++ / KPConv"] --> T3B[Boundary-CB Loss]
        T3B --> T3C[Spatial Consistency]
        T3C --> T3D["Output: ALL Elements incl. Fine HVAC"]
    end

    T1D -.->|"Structural labels feed Tier 2"| T2A
    T2D -.->|"Baseline comparison"| T3A
    T2D -.->|"Feature insights"| T3A

    style T1A fill:#ccc,stroke:#999
    style T1B fill:#ccc,stroke:#999
    style T1C fill:#ccc,stroke:#999
    style T1D fill:#ccc,stroke:#999
    style T2A fill:#adf,stroke:#38c
    style T2B fill:#adf,stroke:#38c
    style T2C fill:#adf,stroke:#38c
    style T2D fill:#adf,stroke:#38c
    style T3A fill:#fad,stroke:#c38
    style T3B fill:#fad,stroke:#c38
    style T3C fill:#fad,stroke:#c38
    style T3D fill:#fad,stroke:#c38
```

---

## Tier 1: Rule-Based Enhancement (Already Implemented — Structural Only)

### Current State

The existing PCO pipeline (`d:\ITI\PCO project\PointCloudPipeline\`) implements Stages 1–4:

| Stage | Operation | Status |
|-------|-----------|--------|
| Stage 1 | Voxel Grid Downsample | ✅ Implemented |
| Stage 2 | Statistical Outlier Removal | ✅ Implemented |
| Stage 3 | Normal Estimation | ✅ Implemented |
| Stage 4 | Region Growing Segmentation | ✅ Implemented |
| Stage 5 | RANSAC + Heuristic Classification | ⚠️ **ARCHIVED** (sunsetted per Phase 3) |

### Planned Tier 1 Enhancements

These enhancements improve the base pipeline **without requiring ML**. They serve as preprocessing for Tiers 2 and 3.

#### Enhancement 1.1: Hybrid Density Reduction (Stage 1)

> As documented in [Structural Element Detection Pipeline Edits](./structural%20element%20detection%20pipeline%20edits.md):

```
Pass 1 (Voxel Grid):  Fast global density reduction (0.01m voxels)
                       → Removes extreme point density uniformly
                       → O(N) complexity, handles millions of points

Pass 2 (Min-Distance): Shape-preserving refinement
                        → Preserves crisp edges at door/window frames
                        → O(N log N) with KD-tree spatial index
                        → Apply selectively to boundary regions
```

**Implementation location:** `extract_segments.py` or new `preprocessing.py` module in the PCO project.

**Why:** Voxelization alone blurs sharp corners where door/window frames meet walls. The min-distance pass (Phase 3 recommendation) preserves these edges, which are critical for accurate BIM modeling. PCA features computed at these preserved edges will show strong **linearity** signatures that help Tier 2 classification.

#### Enhancement 1.2: Surface Normal Quality Check (Stage 3)

Add a post-normal-estimation validation step:

- **Consistency check:** Flag points where the estimated normal is inconsistent with its neighbors (angle > 60°). These are likely at geometric transitions (pipe-wall junctions, duct corners) — valuable boundary information for Tier 2/3.
- **Verticality histogram:** Compute the distribution of normal Z-components. Walls cluster near 0 (horizontal normals), floors/ceilings near ±1 (vertical normals). Points outside these clusters are candidates for non-structural (HVAC) elements.

#### Enhancement 1.3: Cylinder Fitting via RANSAC Variant

While RANSAC is archived for **plane-based classification**, a separate **cylinder-fitting RANSAC** can detect basic pipe runs:

```
Algorithm: RANSAC Cylinder Fitting
  1. Sample 2 random points + their normals
  2. Compute candidate cylinder axis (cross product of normals)
  3. Estimate radius from distances to axis
  4. Count inliers within distance threshold
  5. Repeat N iterations, keep best cylinder
  6. Remove inliers, repeat for next cylinder

Limitations:
  - Only detects straight pipe runs (not elbows, tees, reducers)
  - Cannot distinguish pipes from handrails or cable trays
  - Fails at junctions where multiple cylinders intersect
  → USE AS: supplementary pre-labeling hint for Tier 2/3, NOT as primary classifier
```

**When to use:** As a quick pre-scan to identify "probably a pipe" segments before feeding into RF or deep learning. Reduces the search space for the ML model.

> [!NOTE]
> **Tier 1 is NOT the HVAC solution.** It detects walls, floors, ceilings (structural) and provides preprocessing for Tiers 2 and 3. HVAC segmentation requires model training (confirmed in [Phase 6, Prompt 6.1](./phase_6_hvac_segmentation_research.md)).

---

## Tier 2: Classical ML Pipeline (PCA + Random Forest — No GPU Required)

### Why Tier 2 Exists

Tier 2 provides a **functional classification system** that:
- Requires **no GPU, no WSL2, no CUDA** — runs on any machine with Python + scikit-learn
- Can be developed and tested **immediately** using available labeled datasets
- Establishes a **quantitative baseline** (mIoU score) to justify the investment in deep learning
- Validates the **feature engineering pipeline** — the PCA features computed here are also used as input features for Tier 3

### Tier 2 End-to-End Workflow

```
┌─────────────────────────────────────────────────────────────────────────┐
│              TIER 2: CLASSICAL ML TRAINING WORKFLOW                      │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 1: DATA ACQUISITION                                        │   │
│  │  Download labeled datasets:                                       │   │
│  │    → PSNet5 (OneDrive, ~0.5GB) — 80M pts, 5 industrial classes   │   │
│  │    → Craslab (Zenodo 7948116, 4.3GB) — 585M pts, 33 BIM classes  │   │
│  │    → UGD (Zenodo) — underground garage, 10 classes incl. MEP     │   │
│  │  All are ASCII format (X Y Z [R G B] [Intensity] Label)          │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 2: DATA LOADING & SUBSAMPLING                               │   │
│  │  → Load ASCII files via numpy.loadtxt() or pandas.read_csv()     │   │
│  │  → PSNet5: 80M points → subsample to 500K–1M for RF training    │   │
│  │  → Craslab: 585M points → subsample to 1–2M                     │   │
│  │  → Stratified subsampling to preserve class distribution         │   │
│  │  → 32GB RAM is sufficient for 1–2M point feature matrices        │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 3: FEATURE ENGINEERING                                      │   │
│  │  Per-point feature vector (9–15 features):                        │   │
│  │                                                                    │   │
│  │  PCA Eigenvalue Features (from point neighborhood, k=30):         │   │
│  │    1. Linearity    = (λ₁ - λ₂) / λ₁  → pipes, beams             │   │
│  │    2. Planarity    = (λ₂ - λ₃) / λ₁  → walls, floors            │   │
│  │    3. Sphericity   = λ₃ / λ₁          → valves, junctions        │   │
│  │    4. Omnivariance = (λ₁·λ₂·λ₃)^⅓    → general spread           │   │
│  │    5. Anisotropy   = (λ₁ - λ₃) / λ₁  → directional structure    │   │
│  │    6. Surface Var  = λ₃/(λ₁+λ₂+λ₃)   → curvature/roughness     │   │
│  │                                                                    │   │
│  │  Geometric Features:                                               │   │
│  │    7. Normal Z-component → verticality (wall=~0, floor=~1)       │   │
│  │    8. Height (Z coord)   → floor proximity                        │   │
│  │    9. Local density      → scan pattern indicator                 │   │
│  │                                                                    │   │
│  │  Optional Features (if available in dataset):                     │   │
│  │    10-12. R, G, B        → color (material hints)                 │   │
│  │    13. Intensity         → surface reflectance                    │   │
│  │    14. Curvature estimate → surface smoothness                    │   │
│  │    15. Distance to floor → HVAC elements are typically elevated   │   │
│  │                                                                    │   │
│  │  ⏱ ~10–30 min for 500K points (KD-tree bottleneck)               │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 4: TRAIN/VALIDATION/TEST SPLIT                              │   │
│  │  → 70% train / 15% validation / 15% test                         │   │
│  │  → Stratified by class to preserve imbalance distribution        │   │
│  │  → For PSNet5: split by scene (not random) to test               │   │
│  │    generalization across different rooms                          │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 5: MODEL TRAINING                                           │   │
│  │                                                                    │   │
│  │  Primary: Random Forest                                           │   │
│  │    RandomForestClassifier(                                        │   │
│  │      n_estimators=200,                                            │   │
│  │      max_depth=None,                                              │   │
│  │      min_samples_leaf=5,                                          │   │
│  │      class_weight='balanced',  # handles class imbalance          │   │
│  │      n_jobs=-1,                # use all CPU cores                │   │
│  │      random_state=42                                              │   │
│  │    )                                                              │   │
│  │    ⏱ ~3–5 minutes on 500K points                                 │   │
│  │                                                                    │   │
│  │  Secondary: XGBoost (often +2–5% mIoU over RF)                    │   │
│  │    XGBClassifier(                                                 │   │
│  │      n_estimators=200,                                            │   │
│  │      max_depth=8,                                                 │   │
│  │      learning_rate=0.1,                                           │   │
│  │      n_jobs=-1,                                                   │   │
│  │      random_state=42                                              │   │
│  │    )                                                              │   │
│  │    ⏱ ~2–3 minutes on 500K points                                 │   │
│  │                                                                    │   │
│  │  Output: model.pkl (saved via joblib.dump)                        │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 6: EVALUATION                                               │   │
│  │  → Per-class IoU, mIoU, OA, precision, recall, F1                │   │
│  │  → Feature importance ranking (which PCA features matter most)   │   │
│  │  → Confusion matrix visualization                                 │   │
│  │  → Expected: ~55–68% mIoU on PSNet5 (5 classes)                  │   │
│  │  → Compare to ResPointNet++ benchmark: 87% mIoU (Tier 3 target) │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                              ↓                                           │
│  ┌──────────────────────────────────────────────────────────────────┐   │
│  │  STEP 7 (OPTIONAL): CRF POST-PROCESSING                          │   │
│  │  → Apply pydensecrf to smooth per-point predictions              │   │
│  │  → Enforces spatial consistency (pipe segment doesn't have       │   │
│  │    random "wall" labels sprinkled in)                             │   │
│  │  → Expected: +2–5% mIoU improvement                              │   │
│  └──────────────────────────────────────────────────────────────────┘   │
│                                                                          │
│  OUTPUT: trained RF/XGBoost model (.pkl) + baseline mIoU score          │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

### Tier 2 Dataset Strategy

| Dataset | Points | Classes | HVAC Content | Use For |
|---------|--------|---------|--------------|---------|
| **PSNet5** | 80M → 500K subsample | 5 | Pipe, Pump, Tank | Primary HVAC training — validates PCA linearity for pipe detection |
| **Craslab** | 585M → 1M subsample | 33 | Vents, Fans, Water tanks (limited) | Structural element training + some MEP |
| **UGD** | TBD | 10 | Air ducts, Cable trays, Pipes, Fire hydrants | Supplementary HVAC training in building context |

### Expected Tier 2 Results

| Metric | Random Forest (est.) | XGBoost (est.) | Target (Tier 3) |
|--------|---------------------|----------------|-----------------|
| **mIoU** | ~55–65% | ~58–68% | 87% (ResPointNet++) |
| **OA** | ~70–80% | ~73–83% | 94% (ResPointNet++) |
| **Pipe class IoU** | ~80–90% | ~82–92% | ~95% |
| **Pump class IoU** | ~30–50% | ~35–55% | ~80% |
| **Training time** | ~5 min (CPU) | ~3 min (CPU) | ~6–12 hr (GPU) |
| **Hardware** | Any CPU | Any CPU | RTX 4090, WSL2 |

> [!TIP]
> **The mIoU gap between Tier 2 (~60%) and Tier 3 (~87%) is the quantitative justification for investing in deep learning.** If Tier 2 unexpectedly achieves >75% mIoU, the urgency of Tier 3 is reduced. If Tier 2 achieves <50%, Tier 3 becomes critical.

### Tier 2 Production Integration

Once trained, the RF/XGBoost model integrates into production:

```
Production (Tier 2):
  E57 scan → libE57/PDAL → XYZ array
    → Voxel downsample (Stage 1)
    → Normal estimation (Stage 3)
    → PCA feature extraction (per-point, k=30)
    → model.predict(features) → per-point labels
    → CRF smoothing (optional)
    → Geometry extraction → Revit BIM elements
```

---

## Tier 3: Deep Learning Pipeline (GPU Required — Production Target)

### Why Tier 3 Is the Production Target

Phase 6 research conclusively established:
- **All HVAC elements require learned models** — rule-based methods fail ([Phase 6, Prompt 6.1](./phase_6_hvac_segmentation_research.md))
- **Deep learning achieves 87–94% accuracy on industrial data** — no classical method matches this
- **Boundary-CB solves class imbalance** — the single most impactful technique for HVAC (3–6% mIoU improvement on ANY backbone)
- **WSSS-ST enables training with 1% labels** — critical fallback for data scarcity

### Tier 3 End-to-End Workflow

```mermaid
graph TD
    subgraph "1. Data Collection"
        D1["PSNet5 (80M pts, 5 cls)"]
        D2["Craslab (585M pts, 33 cls)"]
        D3["S3DIS (215M pts, 13 cls)"]
        D4["Industrial3D (612M pts, 12 cls)\n⚠️ PENDING RELEASE"]
        D5["UGD (ducts/pipes)\n✅ Available"]
    end

    subgraph "2. Preprocessing"
        P1[Voxel Downsample]
        P2[Noise Removal]
        P3[Coordinate Normalization]
        P4[Data Augmentation]
    end

    subgraph "3. Model Training"
        M1["ResPointNet++ + Boundary-CB\n(PRIMARY)"]
        M2["KPConv + Boundary-CB\n(ALTERNATIVE)"]
        M3["RandLA-Net\n(SPEED PRIORITY)"]
    end

    subgraph "4. Evaluation"
        E1[mIoU / Per-class IoU]
        E2[Compare vs Tier 2 Baseline]
        E3[Visualization]
    end

    subgraph "5. Production Deployment"
        PR1["E57 → XYZ array"]
        PR2["Model Inference"]
        PR3["Geometry Extraction"]
        PR4["Revit BIM Elements"]
    end

    D1 & D2 & D3 & D4 & D5 --> P1
    P1 --> P2 --> P3 --> P4
    P4 --> M1 & M2 & M3
    M1 & M2 & M3 --> E1
    E1 --> E2 --> E3
    E3 -->|"Best model .pth"| PR1
    PR1 --> PR2 --> PR3 --> PR4

    style D4 fill:#ff9,stroke:#cc6
    style M1 fill:#fad,stroke:#c38
```

---

### Step 1: Data Collection & Preparation

#### 1.1 Training Data Sources

| Priority | Dataset | Availability | Points | Classes | HVAC Content | Format |
|----------|---------|-------------|--------|---------|--------------|--------|
| 🥇 1 | **PSNet5** | ✅ Download now | 80M | 5 | Pipe, Pump, Tank, I-beam, R-beam | ASCII XYZ |
| 🥈 2 | **Craslab** | ✅ Download now | 585M | 33 | Vents, Fans, Water tanks + structural | ASCII TXT |
| 🥉 3 | **S3DIS** | ✅ Applied for access | 215M | 13 | Structural only (walls, floors, etc.) | ASCII/HDF5 |
| 4 | **UGD** | ✅ Download now | TBD | 10 | Air ducts, Pipes, Cable trays | TBD |
| 5 | **Industrial3D** | ❌ Pending release | 612M | 12 | Full MEP vocabulary (12 classes) | TBD |
| 6 | **CLOI** | ❌ Request access | 140M | 10 | Pipes, Elbows, Valves, Flanges | XYZ |

#### 1.2 Data Format Strategy

```
┌───────────────────────────────────────────────────────────────────────┐
│                      DATA FORMAT FLOW                                  │
├───────────────────────────────────────────────────────────────────────┤
│                                                                        │
│  TRAINING (Phase A):                                                   │
│    ASCII TXT files (X Y Z [R G B] [Intensity] Label)                  │
│      → numpy.loadtxt() / pandas.read_csv()                            │
│      → Convert to PyTorch Dataset / DataLoader                        │
│      → Used ONLY during training                                      │
│                                                                        │
│  PRODUCTION (Phase B):                                                 │
│    E57 / LAZ files from job site scanners                             │
│      → Read via libE57 / PDAL → XYZ array IN MEMORY                  │
│      → Feed directly to trained model                                 │
│      → NO conversion to ASCII files                                   │
│      → Labels are PREDICTED, not read from file                       │
│                                                                        │
│  KEY DISTINCTION:                                                      │
│    Training reads LABELS from files (supervised learning)              │
│    Production GENERATES labels via model inference                     │
│                                                                        │
└───────────────────────────────────────────────────────────────────────┘
```

#### 1.3 Labeling Strategy for Custom Data

When the project needs to label its own job site scans for fine-tuning:

| Strategy | Labels Needed | When to Use | Tool |
|----------|--------------|-------------|------|
| **Fully supervised** | 100% of points | Maximum accuracy, when time/budget allows | CloudCompare / Cyclone 3DR |
| **WSSS-ST (Phase 6, Prompt 6.4)** | **1% of points** | Rapid iteration, data-scarce scenarios | Label 1% → self-train → pseudo-labels |
| **Active learning (CLOI-NET concept)** | System-selected subset | Deploying to new facility types | Model identifies most informative points to label |
| **Synthetic (RBLSIA method)** | 0% manual | Unlimited BIM-derived training data | IFC model → ray-casting → synthetic point cloud |

> [!IMPORTANT]
> **Recommended labeling flow for new job sites:**
> 1. Run the pre-trained model (trained on PSNet5/Industrial3D) on the new scan
> 2. Review predictions visually — if accuracy is acceptable, deploy as-is
> 3. If accuracy is poor, manually label **1% of points** (a few hundred per class)
> 4. Retrain using WSSS-ST self-training → deploy improved model
> 5. Repeat if needed (each round improves accuracy)

#### 1.4 Data Augmentation for Point Clouds

Point cloud data augmentation expands the effective training set without collecting new scans:

| Augmentation | How It Works | Effect | Apply To |
|-------------|-------------|--------|----------|
| **Random rotation** | Rotate entire cloud around Z-axis (0–360°) | Orientation invariance | All datasets |
| **Random scaling** | Scale XYZ by factor 0.8–1.2 | Size invariance (pipe diameters vary) | All datasets |
| **Random jitter** | Add Gaussian noise (σ=0.01m) to XYZ | Robustness to scanner noise | Training only |
| **Random flip** | Mirror along X or Y axis | Left-right invariance | All datasets |
| **Random dropout** | Remove 5–20% of points randomly | Robustness to occlusion | Training only |
| **Elastic distortion** | Apply smooth spatial deformation | Robustness to registration errors | Training only |
| **Color jitter** | Perturb RGB values | Lighting invariance | If RGB features used |

---

### Step 2: Preprocessing Pipeline

#### 2.1 Preprocessing Flow

```
Raw labeled ASCII data
    │
    ├─► 1. DENSITY REDUCTION
    │      → Voxel grid filter (primary): voxel_size = 0.02–0.05m
    │      → Min-distance refinement (optional): for edge preservation
    │      → Reduces 80M → ~2–5M points per scene
    │
    ├─► 2. NOISE REMOVAL
    │      → Statistical Outlier Removal (SOR): k=30, std_ratio=2.0
    │      → Removes scanning artifacts, glass reflections, stray points
    │      → DBSCAN (optional): isolate and remove small noise clusters
    │
    ├─► 3. COORDINATE NORMALIZATION
    │      → Center cloud at origin: subtract centroid
    │      → Scale to unit sphere (optional, model-dependent)
    │      → For multi-room datasets: normalize per room/block
    │      → Store normalization parameters for inverse transform
    │
    ├─► 4. BLOCK PARTITIONING (for large-scale training)
    │      → Divide scene into overlapping 3D blocks (e.g., 5m × 5m × 5m)
    │      → Overlap: 0.5m to avoid boundary artifacts
    │      → Each block becomes one training sample
    │      → CLOI-NET validated this approach for industrial scenes
    │
    ├─► 5. FEATURE COMPUTATION
    │      → Surface normals (already in Stage 3 of existing pipeline)
    │      → PCA eigenvalue features (shared with Tier 2)
    │      → RGB color (if available in dataset)
    │      → Intensity (if available)
    │
    └─► 6. DATA FORMATTING
           → Convert to model-specific format:
              ResPointNet++: .npy arrays (N × [XYZ + features + label])
              KPConv: custom dataset class
              RandLA-Net: .ply files or numpy arrays
```

#### 2.2 Preprocessing Parameters

| Parameter | Value | Rationale |
|-----------|-------|-----------|
| Voxel size | 0.02–0.05m | Balance between memory and detail (Phase 3) |
| SOR neighbors (k) | 30 | Standard for TLS data |
| SOR std ratio | 2.0 | Moderate aggressiveness |
| Block size | 5m × 5m × floor-to-ceiling | Large enough for context, small enough for GPU memory |
| Block overlap | 0.5m | Prevents edge-of-block classification errors |
| Points per sample | 40,960 (or 20,480 for 16GB VRAM) | ResPointNet++ default; reduce if OOM |
| PCA neighborhood (k) | 30 | Standard for indoor TLS |

---

### Step 3: Model Architecture Selection

#### 3.1 Architecture Comparison (from Phase 5/6 Benchmarks)

| Model | mIoU (Industrial3D) | mIoU (PSNet5) | HVAC Suitability | Setup Complexity | Status |
|-------|--------------------:|:-------------:|-----------------|-----------------|--------|
| **KPConv + Boundary-CB** | **~57%** (est.) | — | ✅ Best overall on 12-class industrial | Medium | Available |
| **ResPointNet++ + Boundary-CB** | **~56%** (est.) | **87%** | ✅ Purpose-built for pipes/pumps | Medium-High | Available (codebase compatible with PSNet5) |
| **RandLA-Net** | 39.83% | — | ✅ Fastest on large scans | Low | Available (Open3D built-in) |
| **PTv3** | 41.90% | — | ⚠️ Underperforms on industrial data | High | Available but **demoted** |
| **SQN (0.1% labels)** | ~35-40% | — | ⚠️ Strategic for sparse labeling | Medium | Available |

#### 3.2 Recommended Model Selection Order

> [!IMPORTANT]
> **Updated recommendation (incorporating Phase 6 Industrial3D benchmarks):**
>
> 1. **ResPointNet++ + Boundary-CB** — **practical first choice**
>    - Same codebase as PSNet5 (our only available HVAC training data)
>    - Same research group (PointCloudYC) maintains model + data → seamless integration
>    - 87% mIoU on PSNet5's 5 industrial classes
>    - The 1.2% mIoU gap to KPConv on Industrial3D may close when both use Boundary-CB
>
> 2. **KPConv + Boundary-CB** — **if ResPointNet++ underperforms**
>    - Highest mIoU on Industrial3D's 12 classes (53.65% → ~57% with BC)
>    - Deformable kernels adapt to irregular junction geometry
>    - Evaluate after Industrial3D release provides full 12-class training data
>
> 3. **RandLA-Net** — **if inference speed is critical**
>    - 200× faster than FPS-based methods (ResPointNet++, KPConv)
>    - Processes millions of points in single forward pass
>    - Open3D includes built-in implementation
>    - Purdue MEP study: 90.86% OA, 83.1% mIoU on real building HVAC
>
> 4. **WSSS-ST** — **for labeling our own data**
>    - Not a replacement for the primary model
>    - Used when we need to label custom job site scans with only 1% manual effort

#### 3.3 ResPointNet++ Architecture Reference

```
┌─────────────────────────────────────────────────────────────────────────┐
│                    ResPointNet++ ARCHITECTURE                            │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  ENCODER (hierarchical downsampling):                                    │
│                                                                          │
│  Input (N points × [XYZ + features])                                     │
│    ↓                                                                     │
│  SA₁ (Set Abstraction: FPS sample → ball query → PointNet per group)     │
│    ↓                                                                     │
│  [Res₁] (Residual: 1×1 conv → local aggregation → 1×1 conv + skip)      │
│    ↓                                                                     │
│  SA₂ → [Res₂] → SA₃ → [Res₃] → SA₄ → [Res₄]                           │
│    ↓                                                                     │
│  (Bottleneck: most abstract features, largest receptive field)           │
│                                                                          │
│  DECODER (hierarchical upsampling):                                      │
│                                                                          │
│  FP₄ (Feature Propagation: distance-based interpolation + skip concat)   │
│    ↓                                                                     │
│  FP₃ → FP₂ → FP₁                                                        │
│    ↓                                                                     │
│  MLP Head (shared MLP → dropout → softmax → per-point class probs)      │
│    ↓                                                                     │
│  Output (N points × C classes)                                           │
│                                                                          │
│  Loss: Standard CE → REPLACE with Boundary-CB + Density-CB              │
│                                                                          │
│  Layer depth key insight (Phase 6.5):                                    │
│    Layer 1-2: Local surface curvature → pipe vs. wall                   │
│    Layer 3-4: Junction detection → elbow vs. straight pipe              │
│    Layer 5-6: Long-range context → pipe vs. handrail                    │
│    Layer 7-8: Scene semantics → pump inlet vs. drain pipe               │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

---

### Step 4: Training Strategy

#### 4.1 Loss Functions

| Loss Function | Standard | Recommended |
|---------------|----------|-------------|
| **Standard Cross-Entropy** | ✅ Default | ❌ Fails with extreme class imbalance (215:1 for HVAC) |
| **Weighted Cross-Entropy** | ✅ Basic fix | ⚠️ Fixes statistical imbalance but not geometric ambiguity |
| **Boundary-CB + Density-CB** | — | ✅ **USE THIS** — addresses both imbalance AND primitive-sharing ambiguity |

**Boundary-CB integration (drop-in replacement):**
```python
# Standard training loop:
# loss = CrossEntropyLoss()(predictions, labels)

# Replace with Boundary-CB:
# loss = BoundaryCBLoss()(predictions, labels, neighbor_predictions)
#   → neighbor_predictions: model outputs for each point's K neighbors
#   → CBLoss weighs tail classes higher (based on effective sample number)
#   → Boundary term emphasizes high-entropy boundary regions
#   → Density term compensates for scan density variation
```

#### 4.2 Training/Validation/Test Split

| Strategy | Method | Rationale |
|----------|--------|-----------|
| **PSNet5 (4 scenes)** | 3 scenes train, 1 scene test | Tests generalization across rooms |
| **Craslab (4 rooms + hallway)** | Leave-one-room-out cross-validation | Tests generalization across room types |
| **Industrial3D (7 facilities)** | K-fold over facilities | Tests generalization across buildings |

> [!WARNING]
> **Never split randomly across scenes.** Random splitting creates test data that is spatially adjacent to training data, inflating accuracy. Always split by room/scene/facility to measure true generalization.

#### 4.3 Hyperparameter Starting Points

| Parameter | ResPointNet++ Default | Adjusted for 16GB VRAM |
|-----------|----------------------|------------------------|
| Batch size | 8 | **4** (halves VRAM usage) |
| Points per sample | 40,960 | 40,960 (or **20,480** if OOM) |
| Learning rate | 0.001 | **0.001 / √2 ≈ 0.0007** (compensate for smaller batch) |
| LR scheduler | Cosine annealing | Same |
| Optimizer | Adam (β1=0.9, β2=0.999) | Same |
| Weight decay | 0.0001 | Same |
| Epochs | 100 | Same (with early stopping patience=15) |
| Dropout | 0.5 | Same |

#### 4.4 Hardware Configuration

| Resource | Available | Required Adjustment |
|----------|-----------|---------------------|
| **GPU** | RTX 4090 (16GB VRAM) | ✅ Sufficient — reduce batch_size to 4 |
| **System RAM** | 32GB | ✅ Sufficient — handles 80M+ point datasets with chunked loading |
| **OS** | Windows 11 | ❌ **Must use WSL2** (Ubuntu 22.04) for CUDA operator compilation |
| **CUDA** | 12.x (native driver) | ⚠️ Install CUDA **11.7 toolkit** inside WSL2 (repo requirement) |
| **Python** | — | Install **3.10** via conda in WSL2 |
| **PyTorch** | — | Install **1.13.1+cu117** via pip in WSL2 |
| **Training time** | — | ~6–12 hours on single RTX 4090 for PSNet5 |

#### 4.5 WSL2 Environment Setup (Conceptual)

```bash
# 1. Install WSL2 with Ubuntu 22.04
wsl --install -d Ubuntu-22.04

# 2. Inside WSL2, install CUDA 11.7 toolkit
wget https://developer.download.nvidia.com/compute/cuda/11.7.1/local_installers/cuda_11.7.1_515.65.01_linux.run
sudo sh cuda_11.7.1_515.65.01_linux.run --toolkit --silent

# 3. Create conda environment
conda create -n respointnet python=3.10 -y
conda activate respointnet

# 4. Install PyTorch 1.13.1 + CUDA 11.7
pip install torch==1.13.1+cu117 torchvision==0.14.1+cu117 \
    -f https://download.pytorch.org/whl/torch_stable.html

# 5. Clone ResPointNet2 repo
git clone https://github.com/PointCloudYC/ResPointNet2.git
cd ResPointNet2

# 6. Compile custom CUDA operators
cd ops && bash init.sh && cd ..

# 7. Download PSNet5 data
# → OneDrive link from README → place in data/ directory

# 8. Start training (with reduced batch size)
python train.py --batch_size 4 --num_points 40960 --epochs 100
```

> [!NOTE]
> **The above is a conceptual reference**, not a tested installation script. Exact commands will depend on the repo's current state and README instructions at the time of execution.

---

### Step 5: Evaluation Metrics

#### 5.1 Primary Metrics

| Metric | What It Measures | Target |
|--------|-----------------|--------|
| **mIoU (mean Intersection over Union)** | Average per-class overlap between predicted and true labels | >80% on PSNet5 (5 classes) |
| **Per-class IoU** | IoU for each individual class | Pipe: >85%, Pump: >70%, Tank: >75% |
| **Overall Accuracy (OA)** | Percentage of correctly classified points | >90% on PSNet5 |
| **Precision / Recall / F1 (per-class)** | Balance between false positives and false negatives | F1 >0.75 for all HVAC classes |

#### 5.2 Tier Comparison Framework

| Metric | Tier 1 (Rule-Based) | Tier 2 (RF Baseline) | Tier 3 (DL Target) | Tier 3 + BC |
|--------|--------------------:|---------------------:|-------------------:|------------:|
| **mIoU (PSNet5, 5-class)** | N/A (no HVAC support) | ~55–65% | ~87% | ~89% (est.) |
| **mIoU (Industrial3D, 12-class)** | N/A | ~30% (est.) | ~52% | ~56% |
| **Pipe IoU** | N/A | ~80–90% | ~95% | ~95% |
| **Valve IoU** | N/A | ~10–20% | ~25% | ~40% (est.) |
| **Reducer IoU** | N/A | ~0% | ~0% | ~21% (BC only) |
| **Training time** | N/A | ~5 min | ~6–12 hr | ~6–12 hr |
| **Inference speed** | N/A | ~1K pts/sec | ~50K pts/sec | ~50K pts/sec |

> [!IMPORTANT]
> **The tail-class problem is the defining challenge.** Without Boundary-CB, ALL methods — including deep learning — achieve 0% IoU on reducers and strainers (Phase 6 finding). Boundary-CB is not optional for production-quality HVAC segmentation.

#### 5.3 Visualization of Predictions

Visualize results using standard point cloud viewers:

```python
# Save predictions as colored point cloud for visualization
# Color map: each class gets a distinct color
class_colors = {
    0: [255, 0, 0],    # Pipe → Red
    1: [0, 255, 0],    # Pump → Green
    2: [0, 0, 255],    # Tank → Blue
    3: [255, 255, 0],  # I-beam → Yellow
    4: [255, 0, 255],  # R-beam → Magenta
}

# Write to ASCII for CloudCompare visualization
# X Y Z R G B (color = predicted class)
```

Tools for visualization:
- **CloudCompare** (open-source, handles massive point clouds)
- **Open3D** (`o3d.visualization.draw_geometries()`)
- **PyVista** (for programmatic rendering and comparisons)

---

### Step 6: Integration with PCO Pipeline (Production Deployment)

#### 6.1 Production Inference Flow

```
┌─────────────────────────────────────────────────────────────────────────┐
│              PRODUCTION PIPELINE (PHASE B)                               │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  1. SCAN ACQUISITION                                                     │
│     Scanner (Leica, Faro, etc.) → .e57 file                             │
│                                                                          │
│  2. FORMAT INGESTION                                                     │
│     .e57 file → libE57 / PDAL reader → XYZ array in memory             │
│     ⚠️ NO intermediate ASCII file — read directly to numpy array        │
│     Additional data extracted: RGB, Intensity, Normals (if available)   │
│                                                                          │
│  3. PREPROCESSING (same as training, but faster)                         │
│     XYZ array → Voxel downsample (0.02–0.05m)                          │
│               → Statistical Outlier Removal                              │
│               → Coordinate normalization (using stored parameters)       │
│               → Block partitioning (if cloud > GPU memory limit)        │
│               → Feature computation (normals, PCA — if model needs)     │
│                                                                          │
│  4. MODEL INFERENCE                                                      │
│     Load trained model:                                                  │
│       Tier 2: model = joblib.load("rf_model.pkl")                       │
│       Tier 3: model = torch.load("respointnet_best.pth")               │
│                                                                          │
│     Run prediction:                                                      │
│       Tier 2: labels = model.predict(features)  [CPU, ~1K pts/sec]     │
│       Tier 3: labels = model(point_tensor)       [GPU, ~50K pts/sec]   │
│                                                                          │
│     Per-point output:                                                    │
│       [X, Y, Z, predicted_class, confidence_score]                      │
│                                                                          │
│  5. POST-PROCESSING                                                      │
│     → CRF spatial smoothing (enforce neighbor consistency)              │
│     → Confidence thresholding (flag low-confidence regions)             │
│     → Connected component analysis (group same-class clusters)          │
│     → Small-component removal (discard noise-sized segments)            │
│                                                                          │
│  6. GEOMETRY EXTRACTION                                                  │
│     From labeled segments → extract geometric primitives:                │
│       Wall segments     → fit planes → wall faces                       │
│       Floor/Ceiling     → fit horizontal planes                         │
│       Pipe segments     → fit cylinders → centerline + diameter         │
│       Duct segments     → fit boxes or cylinders                        │
│       Valve/Fitting     → bounding box + type classification            │
│                                                                          │
│  7. BIM ELEMENT CREATION (via Revit API / IFC)                          │
│     Geometric primitives → Revit families:                               │
│       Plane (wall)     → IfcWall / Revit Wall                           │
│       Cylinder (pipe)  → IfcPipeSegment / Revit Pipe                    │
│       Box (duct)       → IfcDuctSegment / Revit Duct                    │
│       Fitting          → IfcPipeFitting / Revit Pipe Fitting            │
│                                                                          │
│  8. OUTPUT                                                               │
│     → Revit .rvt model with auto-generated BIM elements                 │
│     → IFC export for interoperability                                   │
│     → Quality report: confidence per element, flagged low-accuracy     │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

#### 6.2 Model Deployment Artifacts

The trained model produces several artifacts that bridge training (Phase A) and production (Phase B):

| Artifact | File | Purpose |
|----------|------|---------|
| **Tier 2 model** | `rf_model.pkl` or `xgb_model.pkl` | scikit-learn / XGBoost classifier weights |
| **Tier 3 model** | `respointnet_best.pth` | PyTorch model weights (state_dict) |
| **Normalization params** | `norm_params.json` | Mean/std/centroid used during training — apply same transform in production |
| **Class mapping** | `class_map.json` | `{0: "Pipe", 1: "Pump", 2: "Tank", ...}` |
| **Feature config** | `feature_config.json` | Which features were used, PCA k-value, voxel size — ensure consistency |
| **Training log** | `training_log.csv` | Epoch, loss, mIoU — for reproducibility |
| **Evaluation report** | `eval_report.md` | Per-class IoU, confusion matrix, comparison to baseline |

#### 6.3 Model Versioning & Retraining

```
Model Lifecycle:
  v1.0: Trained on PSNet5 only (5 classes: pipe, pump, tank, beams)
    → Deploy for industrial facilities

  v1.1: Fine-tuned with Craslab data (adds 33 structural classes)
    → Deploy for general building scans

  v2.0: Retrained on Industrial3D (when released — 12 HVAC classes)
    → Major accuracy improvement on elbows, valves, flanges, tees
    → Production-quality Scan-to-BIM for MEP

  v2.1+: Fine-tuned with WSSS-ST on customer-specific facility scans
    → Adapts to specific building types (hospitals, data centers, etc.)
```

---

## Cross-Tier Integration: The Complete Picture

### How the Three Tiers Work Together

The three tiers are not separate pipelines — they build on each other:

```
┌─────────────────────────────────────────────────────────────────────────┐
│                    CROSS-TIER INTEGRATION MAP                            │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│  TIER 1 (Base Pipeline — Stages 1–4)                                     │
│  ═══════════════════════════════════                                     │
│  Provides: Preprocessed point cloud (downsampled, denoised, normals)    │
│  Used by: Both Tier 2 and Tier 3                                        │
│  Enhancement: Hybrid density reduction + cylinder fitting hints         │
│                                                                          │
│          ┌─────────────────┐                                             │
│          │ Preprocessed    │                                             │
│          │ Point Cloud     │                                             │
│          └────────┬────────┘                                             │
│                   │                                                      │
│         ┌─────────┴─────────┐                                           │
│         ▼                   ▼                                            │
│  ┌──────────────┐    ┌──────────────┐                                   │
│  │   TIER 2     │    │   TIER 3     │                                   │
│  │  PCA + RF    │    │  Deep Learn  │                                   │
│  └──────┬───────┘    └──────┬───────┘                                   │
│         │                   │                                            │
│         │    ┌──────────────┘                                            │
│         │    │                                                           │
│         ▼    ▼                                                           │
│  ┌────────────────────────┐                                              │
│  │  SHARED OUTPUTS:       │                                              │
│  │  • Per-point labels    │                                              │
│  │  • Confidence scores   │                                              │
│  │  • Feature importance  │                                              │
│  └───────────┬────────────┘                                              │
│              │                                                           │
│              ▼                                                           │
│  ┌────────────────────────────────┐                                      │
│  │  POST-PROCESSING              │                                      │
│  │  • CRF spatial smoothing      │                                      │
│  │  • Connected components       │                                      │
│  │  • Geometry extraction        │                                      │
│  │  • BIM element creation       │                                      │
│  └────────────────────────────────┘                                      │
│                                                                          │
│  CROSS-TIER SYNERGIES:                                                   │
│  1. Tier 2's PCA features → input features for Tier 3 (normals,        │
│     eigenvalue ratios enrich the raw XYZ input)                         │
│  2. Tier 2's mIoU baseline → quantitative justification for Tier 3     │
│  3. Tier 2's feature importance → guides which features Tier 3 should  │
│     prioritize (e.g., if linearity dominates, focus on pipe-like       │
│     point neighborhoods in the DL architecture)                         │
│  4. Tier 1's cylinder hints → pre-labels for semi-supervised           │
│     Tier 3 training (points inside detected cylinders are              │
│     "probably pipe" → pseudo-labels for WSSS-ST)                        │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

### Deployment Decision Matrix

| Scenario | Deploy Tier | Rationale |
|----------|-------------|-----------|
| **Quick structural audit** (walls, floors only) | Tier 1 | No ML needed; existing pipeline handles it |
| **Moderate accuracy needed, no GPU available** | Tier 2 | RF provides ~60% mIoU on CPU; sufficient for coarse MEP detection |
| **Production Scan-to-BIM with HVAC** | Tier 3 | ~87% mIoU; handles fine-grained HVAC components |
| **New facility type, poor accuracy** | Tier 3 + WSSS-ST | Retrain with 1% labels from new facility |
| **Speed-critical, real-time scanning** | Tier 3 (RandLA-Net) | 200× faster than FPS-based models |
| **No HVAC training data at all** | Tier 2 → Tier 3 (GrowSP) | Unsupervised pre-segmentation, then manual review |

---

## Implementation Roadmap

### Timeline & Dependencies

```
┌─────────────────────────────────────────────────────────────────────────┐
│                    IMPLEMENTATION TIMELINE                                │
├─────────────┬──────────────────────────────────────────────┬────────────┤
│ MILESTONE   │ TASKS                                        │ DEPENDS ON │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M1: DATA    │ 1. Download PSNet5 from OneDrive             │ None       │
│             │ 2. Download Craslab from Zenodo              │ None       │
│             │ 3. Download UGD from Zenodo                  │ None       │
│             │ 4. Request CLOI access from Cambridge        │ None       │
│             │ 5. Star/watch Industrial3D on GitHub         │ None       │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M2: TIER 2  │ 1. Load PSNet5 + subsample to 500K pts      │ M1         │
│ BASELINE    │ 2. Implement PCA feature extraction          │ M1         │
│             │ 3. Train RF + XGBoost classifiers            │ M2.1-2     │
│             │ 4. Evaluate: mIoU, per-class IoU, confusion  │ M2.3       │
│             │ 5. Run feature importance analysis           │ M2.3       │
│             │ 6. Implement CRF post-processing (optional)  │ M2.4       │
│             │ 7. Document baseline results                 │ M2.4       │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M3: WSL2    │ 1. Install WSL2 + Ubuntu 22.04              │ None       │
│ SETUP       │ 2. Install CUDA 11.7 toolkit in WSL2        │ M3.1       │
│             │ 3. Create conda env: Python 3.10             │ M3.2       │
│             │ 4. Install PyTorch 1.13.1+cu117              │ M3.3       │
│             │ 5. Clone ResPointNet2 repo                   │ M3.4       │
│             │ 6. Compile CUDA operators (bash init.sh)     │ M3.5       │
│             │ 7. Verify GPU access (torch.cuda.is_avail)   │ M3.6       │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M4: TIER 3  │ 1. Prepare PSNet5 data in repo format       │ M1, M3     │
│ TRAINING    │ 2. Configure: batch_size=4, lr=0.0007        │ M4.1       │
│             │ 3. Replace CE loss with Boundary-CB           │ M4.2       │
│             │ 4. Train ResPointNet++ (~6–12 hours)         │ M4.3       │
│             │ 5. Evaluate on held-out test scene            │ M4.4       │
│             │ 6. Compare to Tier 2 baseline (M2 results)   │ M4.5, M2.7│
│             │ 7. Save best model checkpoint (.pth)          │ M4.5       │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M5: PROD    │ 1. Build E57 → XYZ reader (libE57/PDAL)     │ M4.7       │
│ INTEGRATION │ 2. Implement inference pipeline in Python    │ M5.1       │
│             │ 3. Add CRF post-processing                   │ M5.2       │
│             │ 4. Implement geometry extraction              │ M5.3       │
│             │ 5. Connect to Revit API (BimGenerator proj)  │ M5.4       │
│             │ 6. End-to-end test: E57 → Revit model        │ M5.5       │
├─────────────┼──────────────────────────────────────────────┼────────────┤
│ M6: REFINE  │ 1. Retrain on Industrial3D (when released)  │ Ind3D pub  │
│ (FUTURE)    │ 2. Fine-tune with WSSS-ST on own scans       │ M5.6       │
│             │ 3. Evaluate KPConv as alternative backbone    │ M6.1       │
│             │ 4. Implement active learning (CLOI-NET idea)  │ M6.2       │
│             │ 5. Investigate RBLSIA synthetic data gen      │ M6.3       │
└─────────────┴──────────────────────────────────────────────┴────────────┘
```

---

## Key Research References

| Phase | Source | Key Finding Used in This Workflow |
|-------|--------|-----------------------------------|
| Phase 3 | BIM Paper (Abreu 2023) | Production pipeline concept (training vs. inference), format strategy (ASCII for training, E57 for production) |
| Phase 3 | ML Algorithms Review | 3-tier roadmap, per-point classification decision, PCA feature definitions |
| Phase 4 | HVAC Dataset Search | PSNet5 confirmed available, Industrial3D pending, RBLSIA synthetic method |
| Phase 5 | Industrial3D Benchmarks | 9 DL methods ranked; Boundary-CB is most impactful; RandLA-Net for speed |
| Phase 6 | ResPointNet++ Paper | 94% OA / 87% mIoU on PSNet5; residual modules handle tubular geometry |
| Phase 6 | Boundary-CB Paper | 55.74% mIoU on Industrial3D; solves 215:1 class imbalance; drop-in loss |
| Phase 6 | CLOI-NET Paper | Post-processing validation; active learning concept for new facilities |
| Phase 6 | WSSS-ST Paper | 1% labels → ~85% of fully-supervised accuracy; fallback for data scarcity |
| Phase 6 | Industrial3D Benchmarks | KPConv > ResPointNet++ by 1.2% on 12-class; PTv3 demoted for industrial |
| Phase 6 | Classical ML Baseline | RF + PCA expected ~55–65% mIoU baseline; feature importance analysis design |

---

> [!NOTE]
> **Phase 7 Complete.** The HVAC model training workflow has been designed as a comprehensive, conceptual blueprint covering:
>
> **Tier 1 (Rule-Based — Enhancement Only):**
> - Hybrid density reduction (voxel + min-distance)
> - Surface normal quality checks
> - Cylinder fitting RANSAC for pipe pre-detection
>
> **Tier 2 (Classical ML — No GPU, Immediate):**
> - 7-step training workflow: data → features → split → train → evaluate → CRF → baseline
> - Expected ~55–68% mIoU on PSNet5 (quantitative justification for Tier 3)
> - Production integration via `model.pkl` inference
>
> **Tier 3 (Deep Learning — Production Target):**
> - 6-step training workflow: data → preprocess → model selection → training → evaluation → deployment
> - Primary: ResPointNet++ + Boundary-CB on PSNet5 (87% mIoU target)
> - Alternative: KPConv (if Industrial3D benchmarks confirm advantage)
> - Fallback: WSSS-ST for data-scarce scenarios (1% labels)
> - Hardware: RTX 4090 16GB, 32GB RAM, WSL2 Ubuntu, CUDA 11.7, batch_size=4
>
> **Production Integration:**
> - E57 → libE57/PDAL → XYZ → model inference → labels → geometry → Revit BIM
> - Model versioning roadmap: v1.0 (PSNet5) → v2.0 (Industrial3D) → v2.1+ (custom fine-tuning)
>
> **Implementation Roadmap:**
> - 6 milestones: M1 (Data) → M2 (Tier 2 Baseline) → M3 (WSL2 Setup) → M4 (Tier 3 Training) → M5 (Production) → M6 (Refinement)
>
> This document will be referenced by **Phase 8 (Final Consolidated Output)** for the master summary and recommendations.
