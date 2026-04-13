# Labeled Point Cloud Datasets — Research Execution Plan

This plan breaks the user's research into **8 ordered phases**, each containing specific prompts to execute. Every detail from the original dump is preserved. Nothing has been discarded.

---

## Phase 1: Foundational Dataset Survey & Landscape

**Goal:** Establish the landscape of labeled point cloud datasets, summarize each one, and assess relevance to the PCO project.

### Prompt 1.1 — Dataset Overview Table
Compile a reference table of **all** prominent labeled point cloud datasets mentioned (and any important ones missing). For each, capture:

| Field | Description |
|-------|-------------|
| Name | Dataset name |
| Environment | Indoor / Outdoor |
| Classes | Number of semantic classes |
| Extent | Spatial coverage |
| Points (M) | Millions of points |
| Sensor | LiDAR / TLS / MLS / Camera / RGB-D |
| Source URL | Link |
| Relevance to PCO | High / Medium / Low + rationale |

Datasets to include (from user's list):
- SemanticKITTI
- S3DIS (Stanford Large-Scale 3D Indoor Spaces) — *user has already applied for data access*
- ScanNet
- ModelNet & ShapeNet
- Semantic3D
- Paris-Lille-3D
- 3DSES (3D Segmentation of ESGT) — Gold / Silver / Bronze tiers
- BioDiv-3DTrees
- UNS Geo
- Matterport3D
- Redwood-3D Scans
- TUM RGB-D Dataset
- ETH3D Dataset
- ICL-NUIM
- ScanNet++
- ScanNet200
- LiDAR-Net
- Indoor Modelling (Khoshelham et al., 2017)
- Craslab (Abreu et al., 2023)
- Oakland (Munoz et al., 2009)
- Paris-rue-Madame (Serna et al., 2014)
- IQmulus (Vallet et al., 2015)
- Toronto-3D (Tan et al., 2020)

### Prompt 1.2 — Evaluate User's "Most Important Websites"
Evaluate each of these sources the user identified as most important. For each, state:
- What it provides
- Data format(s)
- Licensing / access requirements
- Whether a better alternative exists

Sources to evaluate:
1. Matterport3D
2. ScanNet
3. Redwood-3D Scans
4. TUM RGB-D Dataset
5. ETH3D Dataset
6. ICL-NUIM
7. S3DIS *(user already applied for data)*

---

## Phase 2: Indoor-Only Dataset Focus & Formatted Table

**Goal:** Filter to indoor datasets only (as requested), format them properly, and assess which are most useful for testing the PCO algorithm.

### Prompt 2.1 — Indoor Dataset Table (Formatted)
Take the raw table from user's Point 6 and format it properly. **Only include indoor environment datasets.** Use this data exactly:

| Name | Environment | Classes | Extent | Points (M) | Intensity | 3D Model | Source |
|------|-------------|---------|--------|-------------|-----------|----------|--------|
| Matterport3D (Chang et al., 2017) | Indoor | 20 | 219,399 m² | — | — | — | Camera |
| ScanNet (Dai et al., 2017) | Indoor | 20 | 78,595 m² | 242 | — | — | Camera |
| S3DIS (Armeni et al., 2016) | Indoor | 13 | 6,020 m² | 215 | — | — | Camera |
| ScanNet++ (Yeshwanth et al., 2023) | Indoor | — | 15,000 m² | 20 | — | — | TLS |
| ScanNet200 (Rozenberszki et al., 2022) | Indoor | 200 | 78,595 m² | 242 | — | — | Camera |
| LiDAR-Net (Guo et al., 2024) | Indoor | 24 | 30,000 m² | 3,600 | — | — | MLS |
| 3DSES Gold | Indoor | 18 | 101 m² | 65 | — | ✓ | TLS |
| 3DSES Silver | Indoor | 12 | 304 m² | 216 | — | ✓ | TLS |
| 3DSES Bronze | Indoor | 12 | 427 m² | 413 | — | ✓ | TLS |
| Indoor Modelling (Khoshelham et al., 2017) | Indoor | — | 2,824 m² | 127 | ✓ | 5 sensor | — |
| Craslab (Abreu et al., 2023) | Indoor | — | 417 m² | 584 | — | — | TLS |

### Prompt 2.2 — Recommend Test Dataset
From the indoor datasets, recommend which one(s) to use for testing the PCO algorithm. Consider:
- The 3DSES dataset from Zenodo (Point 4: https://zenodo.org/records/7948116) — user is already considering this
- Data format compatibility with current workflow
- Availability and licensing
- Relevance to BIM / Scan-to-BIM use case

---

## Phase 3: BIM Research Paper Deep-Dive & Workflow Implications

**Goal:** Analyze the specific BIM-related research paper and answer the user's direct questions about workflow improvements.

### Prompt 3.1 — Analyze the Labeled Indoor Point Cloud for BIM Paper
Read and analyze: https://www.researchgate.net/publication/371266069_Labelled_Indoor_Point_Cloud_Dataset_for_BIM_Related_Applications  
Also cross-reference with MDPI link: https://www.mdpi.com/2306-5729/8/6/101

Extract and report:
- Full summary of the paper's methodology
- Dataset characteristics (format, size, labels, sensor used)
- How it relates to the PCO project

### Prompt 3.2 — E57 to ASCII Format Conversion (User Question 2.1)
The user noticed this quote from the paper:

> *"Point cloud labelling is a highly time-consuming and thorough process which involves segmenting the point cloud around the features of interest and labelling all the points within each segmented set... Due to the added labels, the point cloud was exported in the ASCII format (instead of the original E57 format delivered by Leica's Cyclone Register 360), which unfortunately increases its size considerably."*

**Answer these questions:**
- Since the industry standard is `.e57`, do we need to modify the workflow to fit ASCII format?
- Is converting E57 to ASCII possible/practical?
- What are the trade-offs (file size, metadata loss, etc.)?
- Recommend which format(s) the pipeline should support and how

### Prompt 3.3 — Density Reduction & Geometry Extraction (User Question 2.2)
The user highlighted the paper's discussion of two key preprocessing steps. Analyze these **in full detail** and assess whether they can improve the PCO workflow:

**Density Reduction methods:**
- **Voxelization:** Divides point cloud into voxels, keeps one point per voxel (centroid or center-proximity). Faster but can lose detail if voxel size is too large.
- **Minimum distance between points:** Removes points below a given distance threshold. Preserves shape better but more computationally intensive.

**Geometry Extraction methods (for Scan-vs-BIM):**
- **Direct method:** Detects and identifies clutter (people, vegetation, furniture). Approaches include:
  - Offline model library + online searching/matching + ICP refinement (Sharif et al.)
  - Deep learning with PointNet for class label prediction (Chen et al.)
  - Local surface feature-based 3D object recognition (Guo et al.)
- **Indirect method:** Detects structural elements (walls, ceiling, floor) via plane extraction (typically RANSAC), removes everything else as clutter.
  - Limitation: RANSAC performance degrades with too much clutter
  - Mitigation: Constrain to Manhattan-world-type plane directions
  - Note: Curved surfaces (heritage buildings) need different geometric feature extraction

**Assess:** Which of these methods are already in our pipeline? Which should be added/improved?

---

## Phase 4: HVAC-Specific Point Cloud Dataset Search

**Goal:** This is the user's highest-priority gap. Find labeled point cloud datasets that contain HVAC systems.

> [!IMPORTANT]
> The user explicitly states: We need **point clouds in which HVAC elements are captured** — NOT sensor data / IoT datasets like RICO. The search must focus on 3D point cloud scans of indoor environments containing ducts, pipes, AHUs, etc.

> [!NOTE]
> **Pre-Phase 4 finding (confirmed):** ResPointNet2's **PSNet5 dataset** has been verified as downloadable (OneDrive + BaiduYun mirrors, ~0.5GB compressed → ~2.3GB unzipped). It contains 80M points across 4 industrial scenes with 5 HVAC-relevant classes: **pipe, pump, tank, I-beam, rectangular beam**. This is the first confirmed, accessible HVAC-adjacent dataset. However, **no pretrained model weights are available** — the repo's pretrained model link is a placeholder (`[TOADD]`), so training from scratch is required.

### Prompt 4.1 — Evaluate Known HVAC Point Cloud Sources
Evaluate these two GitHub repos the user found:

1. **Industrial3D:** https://github.com/pointcloudyc/Industrial3D
   - Note: Dataset has NOT been released yet, but will be. Track status.
   - What does it contain? How relevant is it?

2. **ResPointNet2:** https://github.com/PointCloudYC/ResPointNet2?tab=readme-ov-file
   - ✅ Dataset confirmed available (PSNet5 — OneDrive & BaiduYun)
   - ❌ Pretrained model NOT available (placeholder link only)
   - 5 classes: pipe, pump, tank, I-beam, rectangular beam
   - 80M points, 4 industrial scenes, ~4000 m²
   - Tested on RTX 3090/4090 (24GB); user's 16GB 4090 needs batch size reduction
   - **Linux only** — requires WSL2 on Windows for CUDA operator compilation
   - Requires Python 3.10, PyTorch 1.13.1, CUDA 11.7

Format findings into a separate **HVAC Point Cloud Datasets** table.

### Prompt 4.2 — Exhaustive HVAC Point Cloud Search
Search for additional HVAC-relevant labeled point cloud datasets across:
- Academic repositories (Zenodo, IEEE DataPort, etc.)
- GitHub
- Kaggle *(user tried, had no luck — verify this)*
- Google Dataset Search
- Research paper supplementary materials

For each result, note: Name, Source, Format, Labels, HVAC Elements present, Access status.

### Prompt 4.3 — Kaggle Verification (Point 14)
The user says: *"A source suggested kaggle.com but I haven't had any luck finding HVAC point clouds in it."*
- Verify whether any relevant HVAC point cloud datasets exist on Kaggle
- If none exist, confirm and document this finding

---

## Phase 5: Benchmark Methods Explanation

**Goal:** Explain the AI/ML benchmark methods listed in the Industrial3D repository, **plus** evaluate the classical ML methods the user has researched independently.

### Prompt 5.1 — Benchmark Methods Breakdown (Deep Learning)
Explain each of these methods used in the Industrial3D repo. For each, provide: what it does, how it works (brief), strengths/weaknesses, and relevance to HVAC point cloud segmentation.

**Fully-Supervised (6 methods):**
1. **KPConv** — Kernel Point Convolution
2. **PosPool** — Position Pooling
3. **RandLA-Net** — Random sampling + Local Aggregation
4. **ResPointNet++** — Residual PointNet++
5. **PTv3** — Point Transformer V3
6. **Boundary-CB** — Boundary-aware Class Balanced

**Weakly-Supervised (1 method):**
7. **SQN** — Semantic Query Network (tested at 0.1% and 0.01% labels)

**Unsupervised (1 method):**
8. **GrowSP** — Growing Superpoints

**Foundation Models (1 method):**
9. **Point-SAM** — Point Segment Anything Model (Oracle + One-vs-Rest modes)

### Prompt 5.2 — Classical ML Methods Assessment (User-Researched)
Evaluate the classical ML algorithms the user identified as candidates for the PCO pipeline. These form the **intermediate tier** between rule-based (RANSAC) and deep learning:

1. **PCA (Principal Component Analysis)** — for geometric feature extraction per point neighborhood:
   - Eigenvalue ratios → Linearity (pipes), Planarity (walls), Sphericity (clutter)
   - Serves as **input features** for classifiers, not a classifier itself
   - Already partially related to Stage 3 normal estimation

2. **Random Forest** — majority-voting ensemble of decision trees:
   - Input: hand-crafted per-point features (PCA eigenvalues, normals, height, RGB, curvature)
   - No GPU required, fast to train via `scikit-learn`
   - Good intermediate approach before deep learning is ready

3. **K-Means Clustering** — unsupervised grouping:
   - ⚠️ Does NOT assign semantic labels (wall, pipe, etc.) — only cluster IDs
   - Useful for **pre-segmentation** (creating "superpoints") or over-segmentation
   - Should NOT replace supervised classification for BIM
   - Best use: reduce computation by clustering points into groups, then classify groups

**Recommended classical ML pipeline:**
```
Region Growing (Stage 4) → PCA features per segment → Random Forest classifier
```
This provides a working segmentation system while the deep learning pipeline (Phase 6-7) is being developed.

---

## Phase 6: HVAC Recognition & Segmentation Research

**Goal:** Deep-dive into the research on recognizing and segmenting HVAC elements from point clouds. Answer the user's question: *"Do we need model training to recognize and segment HVAC elements from the rest of the building?"*

> [!IMPORTANT]
> **Context from prior findings:** Phase 3 confirmed that HVAC elements (non-planar, non-axis-aligned) require deep learning — RANSAC and Manhattan-world assumptions are insufficient. The ML algorithms review established a **3-tier approach**:
> 1. **NOW** — RANSAC + Region Growing (already implemented, structural elements only)
> 2. **NEXT** — PCA features + Random Forest (classical ML, no GPU, rapid prototyping)
> 3. **LATER** — ResPointNet++ / PTv3 (deep learning, highest accuracy, GPU required)
>
> Phase 6 should evaluate all three tiers for HVAC segmentation, not just deep learning.

### Prompt 6.1 — Answer: Do We Need Model Training for HVAC Segmentation?
Analyze and provide a definitive answer. Consider:
- Rule-based vs. classical ML (PCA + Random Forest) vs. deep learning approaches
- Complexity of HVAC elements (ducts, pipes, valves, AHUs — varied shapes)
- Current state of the art
- Whether the classical ML tier (PCA eigenvalue features → RF) can handle cylindrical HVAC geometry as a stepping stone

### Prompt 6.2 — Analyze HVAC Segmentation Research Papers
Read and summarize these papers:

1. **Paper 11.1:** https://www.sciencedirect.com/science/article/abs/pii/S0926580521003253
   - This IS the ResPointNet++ paper — we now know: 94% OA, 87% mIoU on PSNet5 (pipes, pumps, tanks, beams)
   - No pretrained weights available — must train from scratch
   - What methods does it use?
   - Results and relevance to our project

2. **Paper 11.2:** https://arxiv.org/abs/2601.19128
   - What methods does it use?
   - Results and relevance to our project

### Prompt 6.3 — CLOI-NET Deep Analysis (Point 13 — PRIORITY)
> [!IMPORTANT]
> The user specifically highlighted this paper for careful reading: *"it seems to contain important info on the methods and algorithms used to recognize HVAC systems."*

**Paper:** https://www.researchgate.net/publication/342567686_CLOI-NET_Class_segmentation_of_industrial_facilities'_point_cloud_datasets

Provide a **comprehensive** analysis including:
- Full summary and methodology
- Network architecture details
- What classes it segments (specifically HVAC-related ones)
- Training data used
- Results and performance metrics
- How it can be applied to the PCO project
- Key algorithms and methods it employs

### Prompt 6.4 — Analyze the Scan-to-BIM MEP Recognition Paper (Point 12 — Research Reference)
**Paper:** https://www.sciencedirect.com/science/article/abs/pii/S0926580523000171

- Explain the abstract in detail
- Summarize methodology
- Extract applicable insights for our HVAC recognition workflow

### Prompt 6.5 — ResPointNet++ and Industrial3D Deep Dive
Research the ResPointNet++ architecture and its associated datasets (PSNet5 and Industrial3D).

**Analyze and report (incorporating confirmed findings):**
- **ResPointNet++ Architecture:** How does it use residual bottleneck modules and local aggregation to handle tubular industrial geometry (pipes)?
- **PSNet5 vs. Industrial3D:** Compare the scales (80M vs. 612M points) and class vocabularies.
- **HVAC/MEP Relevance:** How do the "Water Treatment Facility" scans in Industrial3D translate to building HVAC systems?
- **Pre-trained Models:** ❌ Confirmed unavailable for PSNet5 (placeholder link). Assess feasibility of training from scratch on user's hardware (RTX 4090 16GB VRAM, 16GB RAM, Windows via WSL2). Document batch size adjustments needed.
- **Benchmark Results:** How does ResPointNet++ compare to KPConv and Point Transformer (from Phase 5) on industrial benchmarks?

### Prompt 6.6 — Classical ML Baseline for HVAC (NEW)
Design a concrete experiment using the classical ML pipeline as a baseline:
1. Load PSNet5 or Craslab labeled data
2. Compute per-point features: PCA eigenvalue ratios (linearity, planarity, sphericity), normals, height, RGB
3. Train Random Forest classifier (`scikit-learn`, `n_estimators=200`)
4. Evaluate on held-out test set (mIoU, per-class IoU)
5. Compare results to ResPointNet++'s reported 87% mIoU

**Purpose:** Establish a performance baseline that requires no GPU, fast iteration, and validates our feature engineering before investing in deep learning training.


---

## Phase 7: Complete HVAC Model Training Workflow

**Goal:** The user's "crazy" request — design a complete, end-to-end workflow for training a model to recognize HVAC systems from point cloud data.

> [!WARNING]
> The user acknowledges this is ambitious: *"I'm gonna suggest something crazy... yes I'm insane, do it."*

> [!IMPORTANT]
> **Key production pipeline concept (confirmed in ML review):** The pipeline has two distinct phases:
> - **PHASE A — TRAINING:** Uses labeled ASCII datasets (Craslab, S3DIS, PSNet5) to train the model. Done once (or retrained periodically).
> - **PHASE B — PRODUCTION:** Raw E57/LAZ scans from job sites are read directly (via `libE57`/PDAL → XYZ array in memory), fed through the trained model, and per-point labels are **predicted automatically** — no manual labeling needed.
>
> The E57 format is used in production; ASCII format is only needed for research/training data. Both must be supported.

### Prompt 7.1 — End-to-End HVAC Recognition Training Workflow
Design a complete workflow covering **all three tiers** of the algorithm roadmap:

#### Tier 1: Rule-Based (already implemented)
- RANSAC + Region Growing + bounding box heuristics
- Works for walls, floors, ceilings
- **Enhancement:** Improve Manhattan-world filtering with surface normal checks (Phase 3 recommendation)
- **Enhancement:** Add cylinder fitting via RANSAC variant for basic pipe detection

#### Tier 2: Classical ML (PCA + Random Forest — new)
1. **Feature Engineering**
   - PCA eigenvalue ratios per point neighborhood (linearity, planarity, sphericity)
   - Surface normals (from existing Stage 3)
   - Height above floor, distance to walls
   - RGB color values, intensity
   - Curvature estimation
2. **Training:** `scikit-learn RandomForestClassifier(n_estimators=200)` on labeled data
3. **Datasets:** Craslab (33 classes), PSNet5 (5 industrial classes)
4. **Advantages:** No GPU needed, fast iteration, interpretable feature importance

#### Tier 3: Deep Learning (ResPointNet++ / PTv3)
1. **Data Collection & Preparation**
   - Training data: PSNet5 (confirmed available, 80M points, 5 HVAC classes), Craslab (585M points, 33 BIM classes), S3DIS (215M points, 13 classes)
   - Data format: ASCII for labeled research data; E57/LAZ for production inference
   - Labeling strategy (manual vs. semi-automated)
   - Data augmentation techniques for point clouds

2. **Preprocessing Pipeline**
   - Density reduction: voxelization as primary (Stage 1), min-distance as optional refinement for door/window edge preservation
   - Noise removal
   - Normalization and coordinate transformations
   - Feature engineering (normals, colors, intensity, PCA features from Tier 2)

3. **Model Architecture Selection**
   - Compare candidates from Phase 5 benchmarks
   - Primary candidate: **ResPointNet++** (94% OA, 87% mIoU on industrial data, directly targets pipes/pumps/tanks)
   - Alternative: **PTv3** (state-of-the-art general purpose)
   - Justify based on industrial point cloud characteristics

4. **Training Strategy**
   - Loss functions for imbalanced classes (HVAC elements are minority)
   - Training/validation/test split strategy
   - Hyperparameter starting points
   - **Hardware requirements (confirmed):**
     - GPU: RTX 4090 16GB VRAM — sufficient but reduce batch_size (4 instead of 8) and/or input points per sample
     - System RAM: 16GB — tight for preprocessing 80M+ point datasets, may need chunking
     - OS: **Must use WSL2** (Ubuntu) — CUDA operators won't compile natively on Windows
     - Software: Python 3.10, PyTorch 1.13.1, CUDA 11.7
     - Training time estimate: several hours on single GPU

5. **Evaluation Metrics**
   - mIoU, per-class IoU, precision, recall, F1
   - Compare against Tier 2 RF baseline (from Phase 6.6)
   - Visualization of predictions

6. **Integration with PCO Pipeline (Production)**
   - How the trained model feeds into the existing Scan-to-BIM workflow
   - Production flow: E57 → `libE57`/PDAL read → XYZ array in memory → voxel downsample → model inference → per-point labels → geometry extraction → Revit element creation
   - **No manual labeling in production** — the model predicts labels automatically
   - Model file (.pth) is the artifact that bridges training and production

Use research from:
- https://www.sciencedirect.com/science/article/abs/pii/S0926580523000171
- https://arxiv.org/abs/2601.19128
- CLOI-NET findings from Phase 6
- Phase 6.6 classical ML baseline results
- Additional sources found during research

---

## Phase 8: Final Consolidated Output

**Goal:** Produce the final deliverables.

### Prompt 8.1 — Master Dataset Table
Consolidate **all** datasets from all phases into one master reference table, including:
- General labeled point cloud datasets (indoor + outdoor)
- Indoor-only filtered table
- HVAC-specific point cloud datasets (separate table)

### Prompt 8.2 — Research Summary & Recommendations
Produce a final summary document covering:
- Key findings from all research papers
- Recommended datasets for immediate testing
- Recommended next steps for HVAC model training
- Gaps identified and future research directions

---

## Execution Order

```mermaid
graph TD
    P1[Phase 1: Dataset Survey] --> P2[Phase 2: Indoor Focus]
    P2 --> P3[Phase 3: BIM Paper Analysis]
    P3 --> P4[Phase 4: HVAC Dataset Search]
    P4 --> P5[Phase 5: Benchmark + Classical ML Methods]
    P5 --> P6[Phase 6: HVAC Segmentation Research\n+ Classical ML Baseline]
    P6 --> P7[Phase 7: Tiered Training Workflow\nRANSAC → PCA+RF → Deep Learning]
    P7 --> P8[Phase 8: Final Output]

    style P5 fill:#f9f,stroke:#333
    style P6 fill:#f9f,stroke:#333
    style P7 fill:#f9f,stroke:#333
```

> [!NOTE]
> **Pink-highlighted phases** have been updated to incorporate findings from the ResPointNet++ and ML algorithms review.

## Execution Rules (USER APPROVED)

> [!IMPORTANT]
> **These rules are confirmed by the user and MUST be followed during execution:**
> 1. **Separate artifacts per phase.** Each phase produces its own output file (e.g., `phase_1_dataset_survey.md`, `phase_2_indoor_focus.md`, etc.)
> 2. **Always reference previous artifacts.** Before executing any phase, read the output artifacts of all prior phases to build on accumulated knowledge. Do NOT work in isolation.
> 3. **Phase 7 is conceptual.** Design it as a high-level workflow that can be expanded later. Reference the existing PCO project (`d:\ITI\PCO project\`) and any data/findings from earlier phases.
> 4. **Track Industrial3D.** Include it in the HVAC point cloud datasets table even though the dataset is unreleased. Mark its status accordingly.
> 5. **Phase order is approved as-is.** No changes needed.

## Status

> [!NOTE]
> **✅ ALL 8 PHASES COMPLETE.** Every dataset, link, method, and question from your original dump is accounted for in the phases above. The outdoor datasets from Point 6 were intentionally excluded from the indoor table (Phase 2) per your request, but they remain in the master table (Phase 8.1).

### Phase Completion Status

| Phase | Title | Status | Output Artifact |
|-------|-------|--------|-----------------|
| Phase 1 | Foundational Dataset Survey | ✅ Complete | [phase_1_dataset_survey.md](./phase_1_dataset_survey.md) |
| Phase 2 | Indoor-Only Dataset Focus | ✅ Complete | [phase_2_indoor_focus.md](./phase_2_indoor_focus.md) |
| Phase 3 | BIM Paper Analysis | ✅ Complete | [phase_3_bim_paper_analysis.md](./phase_3_bim_paper_analysis.md) |
| Phase 4 | HVAC Dataset Search | ✅ Complete | [phase_4_hvac_dataset_search.md](./phase_4_hvac_dataset_search.md) |
| Phase 5 | Benchmark Methods | ✅ Complete | [phase_5_benchmark_methods.md](./phase_5_benchmark_methods.md) |
| Phase 6 | HVAC Segmentation Research | ✅ Complete | [phase_6_hvac_segmentation_research.md](./phase_6_hvac_segmentation_research.md) |
| Phase 7 | Training Workflow | ✅ Complete | [phase_7_training_workflow.md](./phase_7_training_workflow.md) |
| Phase 8 | Final Consolidated Output | ✅ Complete | [phase_8_final_output.md](./phase_8_final_output.md) |

> **Next milestone:** Download PSNet5 → Tier 2 Classical ML Baseline (PCA + Random Forest) → Quantify the gap to Tier 3 (87% mIoU target).

> [!IMPORTANT]
> **Updates applied (Phase 3+ review integration):**
> - **Phase 4:** PSNet5 dataset confirmed available (OneDrive + BaiduYun). Pretrained ResPointNet++ weights confirmed NOT available (placeholder link). Hardware requirements documented.
> - **Phase 5:** Added Prompt 5.2 for classical ML methods (PCA, Random Forest, K-Means) — the user's independent research, assessed and corrected.
> - **Phase 6:** Added context note for 3-tier approach. Added Prompt 6.6 for classical ML baseline experiment. Updated Prompt 6.5 with confirmed findings (no pretrained weights, WSL2 requirement, batch size adjustments).
> - **Phase 7:** Restructured around 3-tier algorithm roadmap (RANSAC → PCA+RF → Deep Learning). Added production pipeline concept (training vs. inference phases). Documented confirmed hardware constraints. Added min-distance filtering for door/window edge preservation.
> - **Execution diagram:** Updated to reflect new prompt additions and tiered approach.
