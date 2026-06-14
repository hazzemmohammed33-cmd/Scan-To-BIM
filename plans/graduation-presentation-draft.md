# Graduation Presentation Draft
# Scan-To-BIM Studio
### *AI-Assisted Scan-to-BIM for Native Revit: A Hybrid Framework for Raw Indoor Point Cloud Interpretation*

---

## PRESENTATION STRUCTURE & SLIDE GUIDE

> This document is a full slide-by-slide content outline. Each `###` heading = one slide.
> Bullets = speaker talking points or visual content. Quotes are placed at their strongest context point.
> Thresholds and algorithm parameters are taken directly from the codebase.

---

---

# SECTION 1 — INTRODUCTION

---

### SLIDE 1 — Title Slide

**Title:** Scan-To-BIM Studio

**Subtitle:** AI-Assisted Scan-to-BIM for Native Revit:
A Hybrid Framework for Raw Indoor Point Cloud Interpretation

**Team:** `TODO: team member names`
**Supervisor:** `TODO: supervisor name`
**Department / Program:** `TODO: department, institution, year`

**Visual suggestion:** Dramatic split-screen — raw coloured point cloud on the left, clean Revit 3D model on the right. Animated particle-to-geometry transition if possible.

---

---

# SECTION 2 — PROBLEM STATEMENT

---

### SLIDE 2 — The Gap: What Is Scan-to-BIM and Why Does It Matter?

- **Point clouds** are the raw output of LiDAR scanners — millions of 3D points, no semantic meaning
- **BIM (Building Information Modelling)** is the structured digital twin used by architects, contractors, and facility managers throughout a building's lifecycle
- Scan-to-BIM = converting raw point cloud → intelligent, actionable BIM model
- This is needed for:
  - Existing buildings that predate BIM (renovation, heritage, O&M)
  - Construction verification against design intent
  - Facility management and digital handover

> *"For applying BIM in the O&M management, the availability of the as-built BIM is considered a key prerequisite."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [12] Schönfelder et al. (2023)

---

### SLIDE 3 — The As-Built vs. As-Designed Problem

- Ideal lifecycle: design BIM → construction → as-built BIM handover
- Reality: constant change, construction delays, and incomplete records break this chain
- For existing buildings (especially pre-BIM era): **no as-designed BIM exists at all**

> *"Generally, due to construction errors or design changes that are not updated in a timely manner, there are certain differences between the as-built BIM and the as-designed BIM… For existing buildings, especially those built before BIM were widely used… their operation and maintenance are more urgent because the years since their completion are far in the past. However, they may not have as-designed BIM or even CAD drawings."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [26] Jung et al. (2014), [27] Usmani et al. (2020)

> *"Scan-to-BIM is the main method for obtaining as-built BIM, which can provide digital assets for the construction and maintenance of buildings. During the construction phase, scan-to-BIM can be used for progress monitoring and quality inspection… During the maintenance phase, scan-to-BIM can provide detailed building information to support facility management (FM) and maintenance."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [13] Xu et al. (2017), [14] Wang et al. (2019), [15] Ursini et al. (2022), [16] Skrzypczak et al. (2022), [17] Sing et al. (2022), [18] Xie et al. (2023)

---

### SLIDE 4 — The Human Cost: Why Manual Scan-to-BIM Fails at Scale

- Today's industry standard is still **manual** — scan in field, reconstruct in software, model by hand
- Tools involved: CloudCompare, Realworks (processing), Autodesk ReCap, Leica CloudWorx, SketchUp (modelling)
- This is slow, expensive, and error-prone

> *"Manually implementing indoor Scan-to-BIM is still a general method in the industry. It usually requires some commercial software (e.g., CloudCompare, Realwork) to perform point cloud processing, such as denoising and segmentation. Then, based on modeling products (e.g., Autodesk ReCap, Leica CloudWorx, and SketchUp), the BIM is created from processed point clouds. The whole manual process may cost around 20 h/m², as well as it requires the participation of professionally trained personnel, which is labor-intensive and prone to error."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [26] Jung et al. (2014), [27] Usmani et al. (2020), [28] Dobrucali et al. (2024)

**Visual:** Timeline bar showing 20 h/m² with a human icon at each step

---

### SLIDE 5 — The Economic and Lifecycle Cost

- 60% of a building's total lifecycle cost occurs during **operation and maintenance**
- Scan-to-BIM is the entry point for digital FM — but delays in producing as-built BIM delay maintenance and increase risk

> *"There are often many deviations between the as-designed BIM and the as-built BIM, which poses challenges to the operation and maintenance of buildings. Technical barriers stem from manual operations in traditional scan-to-BIM, which are prone to errors and labor-intensive. Findings show that 60% of a building's lifecycle costs focus on the operation phase, but manually creation of as-built BIM can delay maintenance."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [10] Akcamete et al. (2010)

**Visual:** Pie chart: 60% O&M, 40% design + construction. Arrow showing Scan-to-BIM as the unlock.

---

### SLIDE 6 — Scan-to-BIM: Current Pain Points (Summary)

| Pain Point | Impact |
|---|---|
| 20 h/m² manual labour | Prohibitive cost for large buildings |
| Trained specialists required | Bottleneck; not scalable |
| Error-prone by nature | BIM quality depends on operator skill |
| No as-built BIM for existing stock | Blocks FM, renovation, compliance |
| Tools require expertise + licenses | High barrier to adoption |

**The need:** Automated, intelligent pipeline that takes raw scans and produces usable Revit models — without requiring a specialist for every room.

---

### SLIDE 6B — Project Objectives & Scope

**Objectives (what we set out to build):**

1. **Automate raw-scan → Revit** — take an unlabelled `.xyz`/`.e57` point cloud and produce native Revit building elements with no manual modelling.
2. **Hybrid classification** — fuse deterministic geometric rules with deep-learning semantic segmentation so that neither source is trusted blindly.
3. **Bounded LLM assistance** — use a local LLM to clear the sub-threshold review backlog and accept natural-language constraints, *without ever giving the model authority over geometry*.
4. **Human-in-the-loop safety** — every ambiguous element is reviewable; nothing is drawn into Revit without explicit user approval.
5. **Local-first / offline** — run the entire pipeline (including AI) on the user's own machine, with no cloud account or data egress.

**In scope:**
- Single-room indoor scans → structural envelope: **walls, floors, ceilings, doors, windows, columns, beams**
- Native Revit element creation via the add-in
- Review UI, AI chat, and constraint injection

**Out of scope (explicitly):**
- **MEP** (mechanical, electrical, plumbing) — ducts, piping, conduits, fixtures
- Multi-room registration / building-level coordination
- Furniture and movable-object modelling (treated as *clutter*)
- Outdoor / façade reconstruction

---

---

# SECTION 3 — COMPETITORS

---

### SLIDE 7 — Existing Solutions in the Market

*(Reference the competitor image here)*

**Commercial tools:**
- **Autodesk ReCap** — point cloud to Revit, limited automation, still requires manual modelling
- **Leica CloudWorx** — Revit/AutoCAD plugin for point cloud overlay, manual extraction
- **FARO Scene** — registration and noise processing, no semantic output
- **Trimble RealWorks** — classification pipeline, limited BIM export
- **NavVis** — indoor mapping with some automated floor plan extraction
- **Matterport** — visual 3D capture with basic floorplan output, no native Revit
- **Aurivus** — automated room scan interpretation and BIM generation; cloud-based, proprietary pipeline, no native Revit element-level creation exposed to user control

**Research / emerging:**
- **BIMStruct3D (2026)** — hybrid deep learning pipeline, not yet a native Revit product
- **Scene2Bim, PointCab** — niche tools, limited model coverage

**Gap across all competitors:**
- None offer **native Revit element creation** driven by both geometric rules and deep learning fusion
- None integrate an **LLM review layer** that allows natural-language constraints on processing
- None run fully **locally** inside the Revit add-in environment with **WebView2 SaaS-ready UI**

---

### SLIDE 7B — Why Scan-To-BIM Studio? Our Specific Differentiators

| Feature | ReCap / CloudWorx | Aurivus | BIMStruct3D (2026) | **Our System** |
|---|---|---|---|---|
| Automation level | Manual modelling after processing | Automated, cloud | Automated pipeline | Automated + LLM review pass |
| Semantic classification | None / manual | Proprietary (black box) | Deep learning | Geometric rules + RandLA fusion |
| LLM integration | None | None | None | Action planning + Q&A + constraint injection |
| Native Revit elements | Plugin overlay only | Export only | Not Revit-native | Native creation via ExternalEvent transaction |
| Runs locally / offline | No (cloud subscription) | No (cloud) | Research prototype | Fully local — Ollama, no API keys, no internet |
| User controls the process | Limited | Minimal | Research only | Full review layer, constraint injection, Draw gate |
| SaaS-ready UI | No | Proprietary web app | No | WebView2 + browser-native React — same UI works in Revit and standalone |

**Our unique position:** The only system that combines deterministic geometric rules, deep learning classification, LLM-assisted review with natural language control, and native Revit element creation — all running locally with no cloud dependency.

---

---

# SECTION 4 — MARKET USES

---

### SLIDE 8 — Who Needs This and Why

**Construction Phase**
- Progress monitoring against design intent
- As-built quality inspection
- Structural element verification (walls, floors, ceilings, columns, beams)

**Renovation / Heritage**
- No original BIM or drawings → scan is the only source of truth
- Fast room-level reconstruction for permit documentation

**Facility Management (FM) & O&M**
- Accurate room dimensions → space management
- Element inventory → maintenance scheduling
- Fire egress and compliance auditing

**Real Estate & Valuation**
- Fast, verifiable area calculations from scan data

**Quantity Surveying**
- Automated takeoffs from classified elements

---

### SLIDE 9 — Market Size Context

- Global BIM market projected to exceed **$15B by 2029**
- LiDAR hardware cost dropping sharply (iPhone/iPad LiDAR, Matterport, mid-range scanners < $10k)
- Increasing construction regulation mandating BIM deliverables (UK BIM Mandate, EU BIM adoption)
- Largest unmet demand: **existing building stock** — billions of m² with no digital twin

**Our positioning:** A pipeline that turns a raw .e57 or .xyz scan file into a reviewed, draw-ready Revit model in one workflow — running on a local machine without cloud dependency.

---

---

# SECTION 5 — GENERAL SCAN-TO-BIM PROCESS

---

### SLIDE 10 — The Standard Scan-to-BIM Workflow (Industry View)

```
Raw LiDAR Scan
     ↓
  1. Data Cleaning & Noise Removal
     ↓
  2. Downsampling / Density Normalisation
     ↓
  3. Semantic Segmentation
     ↓
  4. BIM Model Conversion & Parametric Modelling
```

> *"Data cleaning and downsampling form a critical step. Data cleaning aims to remove noise, erroneous points and redundant data to ensure the accuracy and efficiency of subsequent processing. Down-sampling regularises the density of point cloud data and reduces the amount of data while maintaining the geometric structure. Then, semantic segmentation is conducted to identify various architectural elements and structures from 3D point clouds, thereby enriching the model with semantic information, and adding to the geometric data. The final stage involves converting the processed 3D point clouds into a BIM model through parametric modelling."*
> — K. You et al., *Automation in Construction* 182 (2026) 106755, citing [30–32] Qiu et al. (2022), [33] Rocha et al. (2020), [34] Acosta et al. (2022), [35] Zhao et al. (2023), [37] Morbidoni et al. (2020)

---

### SLIDE 11 — The Semantic Segmentation Challenge

- Semantic segmentation = labelling every point (or surface patch) with its building element class
- Classes: **Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter**
- Two major schools of approach:
  - **Rule-based (geometric):** fast, deterministic, no training data needed, brittle on complex geometry
  - **Deep learning:** generalises better, needs labelled training data, can be a black box
- State of the art is moving toward **hybrid fusion** of both

> *"In real-world scenarios, building point clouds are often incomplete due to factors such as the limitations of scanning technology, human error and environmental conditions like lighting, occlusion, and material reflectivity."*
> — BIMStruct3D (2026), *A Fully Automated Hybrid Learning Scan-to-BIM Pipeline with Integrated [joint training]*

This is exactly why neither approach alone is sufficient.

---

### SLIDE 11B — Where Does the Input Come From? Point Cloud Capture

**LiDAR (Light Detection and Ranging)** — the scanner emits thousands of laser pulses per second and measures the return time for each. From time-of-flight data it builds a precise 3D map of every surface it can see. The result is a point cloud: millions of points, each with an X/Y/Z position and optionally colour or intensity.

**Hardware range:**

| Class | Examples | Accuracy | Output |
|---|---|---|---|
| Professional terrestrial | Leica BLK360, FARO Focus, Trimble X7 | < 2mm at 10m | `.e57` |
| Mid-range handheld | NavVis M6, FARO Freestyle | ~5mm | `.e57` |
| Consumer LiDAR | iPhone 14 Pro+, iPad Pro + Polycam/Matterport | ~10–30mm | `.e57` / `.xyz` |

**The democratisation curve:** Professional scanners cost $10,000–$80,000. iPhone/iPad LiDAR enables the same workflow for ~$1,000 of hardware — the barrier is falling fast.

**Our supported formats:**
- `.e57` — binary industry standard, carries intensity + RGB, produced by professional scanners. File sizes: hundreds of MB to multiple GB. We generate a fast XYZ preview while the full pipeline runs.
- `.xyz` / `.txt` — plain ASCII text, one point per line, smaller, sometimes manually exported

**Visual:** A real LiDAR scanner next to a raw point cloud render of a room, with a file icon labelled `.e57` and one labelled `.xyz`.

---

---

# SECTION 6 — OUR APPROACH

---

### SLIDE 12 — Our Architecture at a Glance

```
.xyz / .e57 File
      ↓
  ┌─────────────────────────────────────────┐
  │         C# Pipeline (.NET 10)           │
  │  1. Read + Validate                     │
  │  2. Density Reduction                   │
  │  3. Scan Quality Preflight              │
  │  4. Normal Estimation                   │
  │  5. DBSCAN Noise Removal (optional)     │
  │  6. Region-Growing Segmentation         │
  │  7. PCA Feature Extraction              │
  │  8. Geometry Classification (Tier-B)    │
  │  9. RandLA-Net Deep Learning ──────────→│──→ RandLA Worker (:8000)
  │  10. Fusion Policy                      │
  │  11. BIM Export → ai_revit_review.json  │
  └─────────────────────────────────────────┘
      ↓
  ┌─────────────────────────────────────────┐
  │   AI Sidecar (Python / Ollama)  (:8765) │
  │   gemma4:12b → qwen3:8b fallback        │
  │   Action Plan → Revit Handoff JSON      │
  └─────────────────────────────────────────┘
      ↓
  ┌─────────────────────────────────────────┐
  │   Revit Add-In (WPF + WebView2)         │
  │   React Studio UI → User Review         │
  │   ExternalEvent → Revit Transaction     │
  │   Native Revit Wall / Floor / Ceiling…  │
  └─────────────────────────────────────────┘
```

**Local service port map:**

| Service | Port | Role |
|---|---|---|
| Pipeline API (ASP.NET Core) | `:5055` | Upload, job queue, artifacts, review |
| RandLA worker (Python) | `:8000` | `POST /predict_randla` (default endpoint) |
| AI sidecar (Python / FastAPI) | `:8765` | `/ai/chat`, `/ai/plan-from-handoff` (Ollama bridge) |
| Ollama (LLM host) | `:11434` | Serves gemma4 / qwen3 locally |

**Key design principle:** Deterministic geometry is never replaced blindly. Each stage narrows uncertainty before the next.

---

### SLIDE 12B — Technology Stack

| Layer | Technology | Purpose |
|---|---|---|
| **Pipeline** | C# / .NET 10 | All geometry processing stages — KD-tree, region growing, PCA, fusion |
| **API** | ASP.NET Core (.NET 10) | Async job queue, artifact serving, REST endpoints |
| **ML Worker** | Python 3 / PyTorch | RandLA-Net inference, exposes `/predict_randla` on `:8000` |
| **AI Sidecar** | Python 3 / FastAPI | Ollama bridge (`:8765`) — action planning, chat, constraint injection |
| **LLM Hosting** | Ollama | Local model inference — no cloud, no API keys, no internet |
| **Primary LLM** | Gemma 4 12B-it-QAT | Action planning, element review, constraint extraction |
| **Fallback LLM** | Qwen3 8B | Auto-selected when VRAM < 10GB or gemma4 times out |
| **Deep Learning** | RandLA-Net (PyTorch) | Point cloud semantic segmentation, pre-trained on S3DIS-13 |
| **Studio UI** | React 19 / TypeScript / Vite | Browser-based review interface, Three.js point cloud viewer |
| **3D Viewer** | Three.js | Real-time WebGL point cloud rendering |
| **Revit Add-In** | C# / .NET 4.8 / WPF | Revit API integration, ExternalEvent transaction |
| **Browser Host** | WebView2 | Embeds React UI inside the Revit WPF window |

**Why C# for the pipeline?**
Revit's own API is .NET — tight integration, no interop layer. Strongly typed and fast for tight loops over millions of points.

**Why Python for ML and AI?**
RandLA-Net and PyTorch are Python-native. Ollama's client libraries are Python-first. FastAPI gives a clean HTTP interface for C# to call without native interop.

---

### SLIDE 12C — API & Job Lifecycle (How the Pieces Talk)

**The API (`PointCloudPipeline.Api`, `:5055`) is the bridge between the UI and the pipeline.** It is decoupled from Revit — everything except the final draw goes through it.

```
React UI (browser / WebView2)
   │  POST /v1/jobs/upload   (multipart: file + options + user directives + PreviewOnly)
   ▼
PointCloudPipeline.Api  (:5055)
   │  enqueue → InMemoryJobQueue
   ▼
PipelineJobProcessor (hosted background service)
   │  runs PipelineExecutor stages → RandLA worker (:8000) → AI sidecar (:8765)
   │  writes artifacts to  .tmp/<Area>/<Room>/IntegratedMode/
   ▼
React UI polls:
   GET /v1/jobs/{id}                      → status + progress %
   GET /v1/jobs/{id}/artifacts            → artifact list
   GET /v1/jobs/{id}/artifacts/{kind}/content   → download a specific artifact
   GET /v1/jobs/{id}/review-queue         → items needing human decision
   POST /v1/jobs/{id}/review/confirm      → save approve / reject / override
```

**Configuration & instruction handling:** Upload options (classification mode, segmentation params, RandLA thresholds) and the user's natural-language directives (`excludedElements`, `isFullScene`) ride along in the multipart form and become the `PipelineConfig` for that job.

**Preview path:** `PreviewOnly=true` saves the file and queues a fast E57→XYZ preview conversion **without** creating a full pipeline job — so importing a slow `.e57` never locks the output directory before the user clicks Process.

**Two things that do NOT go through the API:**
- **AI chat** → posted directly to the sidecar (`:8765 /ai/chat`), with an API proxy (`/api/chat/message/stream`) as fallback for packaged mode
- **Draw to Revit** → posted via WebView2 to the WPF host → ExternalEvent (see Stage 15)

---

### SLIDE 13 — Stage 1: Reading the Point Cloud

**Supported formats:** `.xyz` / `.txt` (ASCII), `.e57` (binary LiDAR)

**Input columns parsed:**
- 3-column: X Y Z
- 4-column: X Y Z Intensity
- 6-column: X Y Z R G B
- 7-column: X Y Z R G B Intensity
- Header lines starting with `#` are skipped

**E57 specifics:**
- Binary format produced by professional scanners (Leica, FARO, Trimble)
- Read via `Uncodium.E57` library
- Color channels extracted (8-bit or 16-bit normalised to byte)
- If no RGB, intensity mapped to grayscale RGB for viewer

**Output:** In-memory `PointCloud` object → passed to all downstream stages

---

### SLIDE 14 — Stage 2: Density Reduction (Downsampling)

**Why:** Raw scans can contain 1M–50M+ points. Processing at full density is unnecessary and computationally expensive. The goal is to preserve geometric structure while reducing point count.

**Algorithm: Voxel Grid Downsampling**
- Divides 3D space into a uniform cubic grid
- Keeps one representative point per voxel (centroid or closest to centroid)
- Produces a **spatially uniform** density
- Default voxel size: **0.02m (2 cm)**

**Additional density control:**
- Minimum distance filter: **0.025m** between retained points
- Optional Statistical Outlier Removal (SOR): K=20 neighbours, 2.0σ multiplier

**Outputs:**
- `*_filtered.xyz` — SOR-cleaned cloud
- `*_reduced.xyz` — voxel-downsampled cloud used in all ML steps

**Visual:** Before/After point cloud render showing density reduction. Side-by-side point count.

---

### SLIDE 15 — Stage 3: Scan Quality Preflight

**Purpose:** Gate the pipeline — reject low-quality scans before expensive classification stages run.

**Metrics evaluated (via Python: `ml/scan_quality_preflight.py`):**
- **Point density per m³** — is the scan dense enough for region-growing to work?
- **Document coverage (doc_p10)** — are there large unscanned voids?
- **Z-band detection** — can the floor/ceiling plane be confidently estimated?

**Outputs:**
- `*_preflight.json` — pass/fail + per-metric scores + Z-band bounds
- Z-bands (floor Z range, ceiling Z range) are carried through the entire pipeline to anchor classification

**Key insight:** The floor/ceiling Z-bands derived here become the spatial reference frame for all subsequent geometric rules. A wall that doesn't reach the floor Z-band is treated differently from one that does.

---

### SLIDE 16 — Stage 4: Normal Estimation (KD-Tree + PCA per Point)

**Why normals matter:** Every geometric rule depends on surface orientation. A flat horizontal surface is a floor or ceiling. A flat vertical surface is a wall. Without normals, we can't distinguish them.

**Algorithm: KD-Tree K-NN + Local PCA**

*(KD-tree: a spatial index that lets us find the nearest N points to any given point in milliseconds instead of scanning the whole cloud)*

```
For each point P:
  1. Find K=14 nearest neighbours using a KD-tree
  2. Form the local neighbourhood covariance matrix (3×3)
  3. Compute eigendecomposition → 3 eigenvectors
  4. The eigenvector with the SMALLEST eigenvalue = estimated surface normal
  5. Normal flipped toward scanner origin for consistency
```

**Why K=14?** Empirically balances: small enough to be local (not averaging across features), large enough to suppress single-point noise.

**Output:** Per-point normal vector (nx, ny, nz), used by region-growing and geometric classification

---

### SLIDE 17 — Stage 5: DBSCAN Noise Removal (Optional)

**DBSCAN = Density-Based Spatial Clustering of Applications with Noise**

**Algorithm:**
```
Parameters: ε = 0.12m, minPts = 4

For each point P:
  If |N_ε(P)| ≥ minPts → P is a core point
  Points reachable from a core point → same cluster
  Points not reachable from any core point → NOISE
```

**Effect:** Removes floating artefacts, isolated scanner noise, and vegetation intrusions that would otherwise seed spurious region-growing segments.

**Threshold rationale:**
- ε=0.12m matches roughly 6× the voxel size → captures sparse-but-connected surfaces
- minPts=4 is conservative — keeps sparse-but-real wall patches

**Opt-in:** Both DBSCAN and Statistical Outlier Removal (SOR) are **disabled by default** and enabled per-run (CLI/API flags). The voxel downsampling already removes most redundancy, so these extra denoising passes are applied only when a scan is visibly noisy.

---

### SLIDE 18 — Stage 6: Region-Growing Segmentation

**This is the core geometric decomposition step.** The result is a set of surface patches (segments), not final BIM elements. One wall may produce multiple segments; a floor is usually one large segment.

**Algorithm: Normal-Coherence Region Growing**

```
Parameters: K=18 neighbours, angle threshold=2.0°,
            min cluster size=30 pts, curvature threshold=0.03

1. Sort all points by curvature (ascending) → start from smoothest points
2. Seed queue with the flattest point
3. For each seed S in queue:
   a. Find K=18 nearest neighbours
   b. For each neighbour N:
      - If angle(normal_S, normal_N) ≤ 2.0° → same segment
      - If N is a core point (curvature ≤ 0.03) → add N to seed queue
4. Segments below 30 points → discarded as noise
5. Boundary splitting (all on by default) refines the result:
   - colour boundary (Δ ≥ 25) → splits at paint/material discontinuities
   - orientation boundary → separates horizontal from vertical patches
   - plane-offset boundary (≥ 0.03m) → splits coplanar-but-stepped surfaces
```

**Why 2.0° angle threshold?**
- Tight enough to separate wall from floor at a sharp corner
- Loose enough to handle slightly curved real-world surfaces
- Produces planar patches suitable for Revit's parametric wall/floor primitives

**Output:** `SegmentCluster[]` — each segment has: point indices, bounding box, centroid, dominant normal, point count. Also produces `ReducedPointSegmentAssignments` — which segment each point belongs to.

**Visual:** Coloured point cloud where each colour = one segment

---

### SLIDE 19 — Stage 7: PCA Feature Extraction per Segment

**Purpose:** Describe each segment with a compact set of numbers that capture its geometric character — without requiring a neural network.

**Features computed per segment:**

| Feature | Description |
|---|---|
| `SizeX, SizeY, SizeZ` | Bounding box extents |
| `AreaM2` | Estimated surface area |
| `Planarity` | How flat the segment is (PCA eigenvalue ratio: λ₃/λ₁) |
| `Linearity` | How elongated (λ₁−λ₂)/λ₁ |
| `Sphericity` | How blob-like λ₃/λ₁ |
| `Verticality` | 1 − |normalZ| → how vertical the surface is |
| `NormalX, NormalY, NormalZ` | Dominant surface normal |
| `MinZ, MaxZ` | Height range (relative to scan origin) |
| `PointCount` | Raw point density indicator |
| `MeanRGB` | Average colour (if available) |

**How it works — plain explanation:**

Take all the points in one segment (say 500 points forming a wall patch). Ask: *in which directions do these points spread out in 3D space?*

1. **Covariance matrix** — a 3×3 table that captures how much the points vary in X, Y, and Z, and whether those variations move together. Think of it as a mathematical summary of the segment's "shape cloud."

2. **Eigendecomposition** — finds the three main axes of that shape cloud (eigenvectors) and how much spread exists along each axis (eigenvalues λ₁ ≥ λ₂ ≥ λ₃). Concretely:
   - A **flat wall** has a lot of spread in two directions (X and Y along the wall face) and almost none perpendicular to it → λ₁ ≈ λ₂ >> λ₃
   - A **column or beam** has a lot of spread along its height but little in width/depth → λ₁ >> λ₂ ≈ λ₃
   - A **blob of clutter** has roughly equal spread in all directions → λ₁ ≈ λ₂ ≈ λ₃

3. **Ratios of eigenvalues = shape descriptors:**
   - `Planarity` = (λ₂ − λ₃) / λ₁ — how flat/planar the surface is
   - `Linearity` = (λ₁ − λ₂) / λ₁ — how elongated/linear it is
   - `Sphericity` = λ₃ / λ₁ — how blob-like it is
   - `Verticality` = 1 − |normalZ| — derived from the eigenvector corresponding to λ₃, which is the surface normal

These numbers let us write rules like *"if planarity > 0.5 and the normal is nearly horizontal and area > 4m² → it is a floor"* — without any neural network. They also let us sanity-check RandLA: if RandLA says a segment is a wall but its planarity is 0.1 (very rough/unplanar), that flags a geometry plausibility mismatch and the fusion policy treats the prediction with less trust.

---

### SLIDE 20 — Stage 8A: Geometry-Based Classification (Tier-B Rule Classifier)

**The deterministic backbone.** No neural network. Every rule is explainable and auditable.

**Classification targets:** Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter, ReviewRequired

**Key rules (from `geometric_rules.yaml`):**

**Wall rules:**
- Min height: **1.5m** (partial: 0.6m)
- Max |normalZ|: **0.20** (must be close to vertical)
- Min planarity: **0.50**

**Floor / Ceiling rules:**
- Min area: **4.0 m²**
- Min |normalZ|: **0.85** (must be close to horizontal)
- Z-band tolerance: **0.25m** from preflight-detected floor/ceiling band

**Door panel rules:**
- Height range: **1.40m – standard door height**
- Width range: **0.60m – 1.40m**
- Max thickness: **0.35m**
- Max gap from floor: **0.20m** (must touch the floor zone)

**Window rules:**
- Width: **0.5m – 3.0m**
- Height: **0.4m – 2.0m**
- Min sill height above floor: **0.40m**
- Colour contrast min: **35.0** units (windows are typically brighter)
- Min planarity: **0.50**, max linearity: **0.50**

**Beam rules:**
- Max ceiling distance: **0.75m**
- Min length: **1.2m**, max cross-section: **0.65m**

**Column rules:**
- Min height: **1.6m**
- Span ratio ≥ **0.65** (height >> width, so it's tall and thin)

**Confidence scoring:**
- Final acceptance threshold: **≥ 0.75**
- Low-confidence sent to review: **< 0.55**

**Visual:** Decision tree diagram showing the rule cascade

---

### SLIDE 21 — Stage 8B: RandLA-Net Deep Learning Semantic Segmentation

**RandLA-Net** is a point cloud semantic segmentation network designed for large outdoor and indoor scenes.

**Why RandLA-Net?**
- Handles **very large point clouds** efficiently via random point sampling
- Uses **Local Feature Aggregation (LFA)** to capture multi-scale context
- Pre-trained on **S3DIS (Stanford 3D Indoor Scenes)** — 13 indoor class labels
- Does not require voxelisation → preserves raw point geometry

**Label space used: S3DIS-13**
```
ceiling, floor, wall, beam, column, window, door,
table, chair, sofa, bookcase, board, clutter
```

**Our pipeline integration:**

```
Step 1: Export reduced scene bundle
        → scene.xyz (up to 120,000 points per pass)
        → scene.metadata.json (point count, coordinate info)
        → scene.rgb.csv (colour if available)

Step 2: HTTP POST to local Python worker (:8000 / /predict_randla)
        Timeout: 180 seconds

Step 3: Python worker runs RandLA inference
        → Returns: per-point label + confidence score

Step 4: C# validates and maps predictions back
```

**Chunking:** If the cloud exceeds 120,000 points, the pipeline sends multiple passes and merges predictions (multiblock strategy, up to 64 blocks).

**Visual:** RandLA architecture diagram showing random sampling + LFA blocks

---

### SLIDE 22 — Stage 8B: RandLA Vote Aggregation (Point → Segment)

**RandLA classifies points. Our pipeline works with segments.** These must be reconciled.

**Algorithm: Segment Vote Aggregation**

```
For each segment S:
  1. Collect all reduced points that belong to S
  2. For each point → look up RandLA's predicted label + confidence
  3. Vote histogram: count predictions per label
  4. Winning label = label with the most votes
  5. Winning vote ratio = winning_count / total_mapped_points
  6. Coverage ratio = mapped_point_count / segment_point_count
  7. Mean confidence = average confidence score across all mapped points
```

**Acceptance thresholds:**
| Metric | Required |
|---|---|
| Coverage ratio | ≥ **0.50** (50% of segment's points must have a RandLA prediction) |
| Winning vote ratio | ≥ **0.65** (65% of mapped points must agree on one label) |
| Mean confidence | ≥ **0.60** (average per-point prediction certainty score across mapped points) |

**What is "mean confidence"?** RandLA outputs a probability score per point for its winning label — a value from 0 to 1 indicating how certain the model is. A score of 0.9 means the model strongly believes its prediction; a score of 0.5 means it is almost guessing between two classes. The mean confidence is simply the average of these per-point scores across all the points in the segment. We require this average to be at least 0.60 to accept the model's verdict for the segment.

**Why these thresholds?** A segment with 40% coverage could be partially occluded — the missing points can't vote, so the prediction is unreliable. A winning label with only 50% of votes means the segment is ambiguous between two classes.

**Output per segment:**
- `Status`: `accepted`, `below_threshold`, `unmappable`, `unavailable`
- `WinningLabel`, `WinningVoteRatio`, `CoverageRatio`, `MeanConfidence`
- `TopCompetingClasses` — runner-up labels for debugging

---

### SLIDE 23 — Stage 9: Fusion Policy (The Core Decision Engine)

**This is where geometry and learning combine.** Neither source blindly wins.

**Fusion inputs per segment:**
- Geometry label (from Tier-B rule classifier)
- Model label (from RandLA vote aggregation)
- Model confidence
- Vote ratio
- Coverage ratio
- Geometry plausibility check against RandLA label

**Priority label rules (model takes precedence when it's confident enough):**

The model has authority over: **Door, Beam, Column, Wall, Window, Floor**

Rationale: These are elements where geometry is often ambiguous (e.g., a wall fragment looks like a floor at its base) but the model has learned global context.

**Fusion decision tree:**

```
1. Is model confident? (coverage ≥ 0.50, vote ≥ 0.65, confidence ≥ 0.60)
   AND is label a model-priority class (door/beam/column/wall/window/floor)?
   → Use model label (even if geometry disagrees)

2. Is model accepted AND label ≠ clutter AND geometry plausibility = true?
   → Use model label

3. Is geometry = door BUT model doesn't support door?
   → Downgrade to ReviewRequired
   (geometry-only door detection has high false positive rate)

4. Is geometry = beam or column BUT model doesn't support it?
   → Downgrade to ReviewRequired
   (structural elements need model confirmation)

5. Is geometry = window AND no nearby RandLA window evidence?
   → Downgrade to Clutter (isolated window fragment = false positive)

6. Is geometry = window AND nearby RandLA window anchor exists?
   → Keep as Window (spatial neighbourhood confirmation)

7. None of the above → fall back to Tier-B geometry label
```

**Soft model priority:** Even a below-threshold model vote (vote ratio ≥ 0.30) can override geometry for model-priority labels, providing the coverage and confidence minimums are met.

**Output:** `SegmentClassification` — final label + confidence + `FusionOutcome` string + full evidence trail for every segment

---

### SLIDE 24 — Fusion: Evidence Audit Trail

Every segment classification carries a human-readable evidence summary explaining exactly why it got its label. Three example patterns:

**Pattern A — Model agrees with geometry and both pass thresholds:**
> *"RandLA accepted as Wall: 72% of segment points covered, 81% voted Wall, average certainty 0.74. Geometry also said Wall. Both agree — label confirmed."*

**Pattern B — Geometry said Door, model said otherwise:**
> *"Door rejected: geometry shape matched a door opening, but RandLA did not predict Door for this segment. Door detection without model support is unreliable — sent to human review."*

**Pattern C — Incomplete window detected by spatial context:**
> *"Window confirmed by neighbourhood: this segment did not directly receive a Window vote from RandLA, but a nearby segment 0.18m away did — and the two patches share 87% vertical height overlap, consistent with a window frame and its glazing being scanned as separate patches. Confirmed as Window."*

All of this is written to `*_segment_classifications.csv` — every element's decision is traceable after the fact.

---

### SLIDE 24B — What Happens to "ReviewRequired" Elements?

`ReviewRequired` is not a failure state. It is the system honestly saying: *"I don't have enough evidence to make this decision confidently — a human should look at this."*

**How ReviewRequired elements enter the queue:**
- Geometry rule confidence < **0.55** (too weak for deterministic acceptance)
- Geometry said Door but RandLA did not confirm → downgraded to ReviewRequired
- Geometry said Beam or Column but model did not support → downgraded
- LLM review pass explicitly routes candidate to `review` with a stated reason

**What the LLM does with ReviewRequired elements (Feature 016):**
The LLM receives all sub-threshold candidates and resolves what it can confidently decide. A typical room produces ~20–30 sub-threshold elements. The review pass is *designed* to leave only the genuinely ambiguous ones in the human queue (target: ≤ 7 per room, SC-001) — the rest are auto-approved or auto-ignored with a reason string logged in the action plan. *(Target, not yet benchmarked — see Evaluation slide.)*

**The user's choices per ReviewRequired element in the Studio UI:**
- ✅ **Approve** — "yes, this is what it looks like, draw it"
- ❌ **Reject** — "this is noise or clutter, discard it"
- ✏️ **Override category** — "the system said Wall but it's actually a Column"

**The gate:** Only after all ReviewRequired items are resolved (approved, rejected, or overridden) does the **Draw** button become active. The LLM reduces the queue; the human closes it. Nothing is drawn into Revit without the user's explicit final approval.

**Visual:** Screenshot of the BIM Review table with a ReviewRequired row highlighted, showing the approve/reject/override options.

---

### SLIDE 25 — Stage 10: BIM Export

**Pipeline writes four artifact types:**

| Artifact | Content |
|---|---|
| `*_segment_classifications.csv` | Full per-segment classification table |
| `*_semantic_labels.xyz` | Coloured point cloud (colour = class) |
| `*_bim_handoff.json` | Geometry coordinates + classification for each candidate |
| `*_ai_revit_review.json` | **Compact handoff** for AI sidecar — controlled schema, no raw coordinates exposed to LLM |

**The compact handoff principle:**
- The raw pipeline JSON is too implementation-heavy for an LLM to reason about safely
- Each candidate in `ai_revit_review.json` carries two parts: (1) scalar decision signals — candidate ID, category, confidence, classification source, approximate dimension, point count, geometry-inferred flag, executable-geometry flag; and (2) a `geometry_for_revit` block with the actual coordinates
- The sidecar builds a **stripped "model view"** from part (1) only — the LLM sees the scalars and a boolean `has_executable_geometry`, **never the coordinates**
- After the LLM decides, the sidecar reads `geometry_for_revit` from the same artifact to build the action plan — so coordinates are present in the file but never exposed to the model

**Why not IFC?** IFC (Industry Foundation Classes) is the open standard for BIM interchange and the obvious choice for a portable export format. We implemented it and retired it. The reasons were practical: element relationships (e.g., wall-to-floor connection, door-in-wall) were difficult to maintain correctly at export time; the exporter produced unnecessary structural scaffolding elements that cluttered the output; and the resulting file required significant manual cleanup in IFC viewers before it was usable. Revit native element creation via the add-in consistently produced clean, immediately usable results without any of these artefacts.

**Visual:** File tree showing all output artifacts

---

### SLIDE 26 — Stage 11: AI Sidecar — From Compact Handoff to LLM Input

**The sidecar (`ml/ollama_revit_sidecar.py`) is the safety boundary between the pipeline and the LLM.**

**Contract design philosophy:**
- The LLM sees candidates as abstract decision units: *"A wall candidate, 3.2m long, confidence 0.78, source: randla"*
- The LLM decides: `create_wall`, `ignore`, `review`, or `merge_wall_fragments`
- It **never** receives or emits coordinate values
- Revit geometry parameters are **hydrated** from the deterministic pipeline artifact after the LLM decides

**Rehydration step:**
```
LLM output: { "action": "create_wall", "source_ids": ["seg_042"] }

Sidecar looks up "seg_042" in ai_revit_review.json:
→ retrieves: start point, end point, height, offset, thickness
→ validates: coordinate transform allowed, schema valid
→ writes: ai_revit_action_plan.json with full Revit parameters
```

**Why this matters:** The LLM cannot hallucinate geometry. Even if it returns a confident but wrong decision, the worst outcome is a review flag — not a coordinate error drawn into Revit.

---

### SLIDE 26B — What is Ollama? Local LLM Inference Without the Cloud

Most LLM applications (ChatGPT, Copilot, Claude) run on remote servers. Your data leaves your machine. You need an internet connection. You pay per API call.

**Ollama solves this:**
- Downloads open-weight model files (Gemma 4, Qwen3) and serves them locally via a standard HTTP API on `http://127.0.0.1:11434`
- Our sidecar calls this port exactly as if it were calling OpenAI — but nothing leaves the machine
- No account, no API key, no subscription, no data governance risk

**Why this matters for AEC / construction:**
- Scan data contains confidential project information (building layouts, client sites, structural detail)
- Firms subject to data governance policies cannot send floor plan data to cloud AI services
- Local inference eliminates all data sovereignty risk — the model runs on the user's own GPU/CPU

**What Ollama does in our pipeline:**

```
Sidecar sends candidate list → Ollama (local, port 11434)
                                       ↓
                             Gemma4:12b-it-QAT loaded in GPU/CPU RAM
                                       ↓
                             Model generates action plan JSON
                                       ↓
                             Response returned to sidecar
                             (data never leaves the machine)
```

**Hardware:** ~10GB VRAM for gemma4:12b-QAT, ~9GB for qwen3:8b. Both run on a modern gaming GPU or a high-RAM CPU. VRAM is detected automatically — fallback is selected transparently.

---

### SLIDE 27 — Stage 12: The LLM Models (3-Model Strategy)

**Model 1: gemma4:12b-it-qat** (Primary Planning Model)
- Used for: Revit action planning, element classification review
- **Quantisation — plain explanation:** A neural network normally stores each number in its weights using 32 bits of precision. Quantisation compresses these to 8 or 4 bits, shrinking the model's memory footprint by 4–8×. The risk is losing reasoning accuracy in the compression. *QAT (Quantisation-Aware Training)* avoids this by training the model while already simulating lower precision — so the model "learns" to be robust to compression rather than being compressed after the fact. The result is a model that fits comfortably on a consumer GPU (or even a high-RAM CPU) while retaining nearly the same quality as the full-precision version.
- Context: receives batch of 8 candidates at a time
- Timeout: **45 seconds** per planning pass
- Output token budget: **8,192 tokens** (sufficient for 40 candidates with headroom)

**Model 2: qwen3:8b** (Planning Fallback)
- Activated when: gemma4 is unavailable, times out, or returns invalid JSON
- Full planning pass retry with 15-second additional window
- Auto-selected by VRAM detection — lower VRAM threshold triggers earlier fallback

**Model 3: RandLA-Net** (Point-level Semantic Understanding)
- Role: produces the per-point label evidence that the fusion policy relies on
- Not an LLM — a point-based deep network: random point sampling + Local Feature Aggregation (shared MLPs), no voxelisation
- Pre-trained on Stanford S3DIS dataset (13 indoor classes)
- Runs locally on CPU or GPU via the Python worker (`:8000`)

**VRAM-aware selection logic:**
```python
MODEL_PRIORITY = [
    ("gemma4:12b-it-qat", 10_000 MiB threshold),
    ("qwen3:8b",          9_000 MiB threshold),
]
```
If available VRAM < threshold → skip to next model.

**Fallback chain for unavailable Ollama:**
→ All candidates route to `review` for human decision (zero AI, zero crash)

---

### SLIDE 28 — Stage 13: LLM Functions — What the Model Actually Does

**Function 1: Element Review & Auto-Approval**

- Receives: candidate category, confidence, classification source (randla/tier_b/fusion), approximate dimension, point count, geometry-inferred flag
- Decides: `create_wall` / `create_floor` / `create_ceiling` / `merge_wall_fragments` / `ignore` / `review`
- **Why `merge_wall_fragments`?** Region-growing splits at sharp corners, occlusion gaps, and paint/material changes — so one physical wall often produces two or three separate segments. The LLM identifies groups of wall candidates that are collinear and contiguous (same plane, abutting bounding boxes) and emits a single `merge_wall_fragments` action instead of multiple `create_wall` actions. The sidecar then produces one Revit wall spanning the combined footprint, avoiding duplicate overlapping walls in the model.
- Auto-approves when confidence ≥ **0.80** (non-inferred geometry)
- Higher bar for inferred geometry: confidence ≥ **0.90**
- Every auto-approved action is tagged with the LLM's reason string and confidence in the action plan JSON — **fully auditable**

**Minimum plausible dimension sanity checks (hardcoded in prompt):**
- Wall < **0.5m** long → flagged for `review` or `ignore`
- Floor/ceiling < **0.5m²** → flagged
- Elements below minimum thresholds with no spatial scalar data → explicitly noted in prompt

**Function 2: Natural Language Chat (Scan-to-BIM Q&A)**

Users can type in the UI: *"What's the difference between a wall candidate and a confirmed wall?"* or *"Why was segment 42 downgraded?"*

The LLM responds with scan-to-BIM-specific knowledge. Out-of-scope questions (cooking, politics) are actively rejected with a redirect to pipeline work.

**Function 3: Processing Constraint Injection**

User types: *"Process this room but ignore structural elements"*

The sidecar detects exclusion keywords → sets `excluded_categories: [Column, Beam]` → pipeline and action plan respect this constraint throughout.

Supported constraint keywords: `ignore/disregard/exclude` + category names (walls, floors, ceilings, doors, windows, columns, beams)

---

### SLIDE 29 — Stage 14: Sidecar Validation & Safety Gates

**Before any action plan is written:**

1. **Schema validation:** LLM output parsed as `AiDecisionPlan` (Pydantic model) — invalid JSON → retry or fallback
2. **Source ID validation:** Every `source_id` in the LLM response must exist in the input candidates — unknown IDs discarded, affected candidate routed to `review`
3. **Completeness check:** Every input candidate must have a corresponding decision — missing ones auto-routed to `review`
4. **Truncation detection:** If LLM response JSON is incomplete (mid-stream truncation) → all unresolved candidates → `review`
5. **Timeout enforcement:** 60-second hard limit for the full review pass — breach → partial results flushed, remainder → `review`

**Deterministic bypass (strong candidates):**
- Segments classified as `strong_wall_candidate`, `strong_floor_candidate`, `strong_ceiling_candidate` by geometry bypass the LLM entirely → auto-approved to `create_*` without review
- This path is 100% deterministic and unaffected by LLM availability

**Topology normalisation (`execution/room_shell_topology.py`):**
- Validates that the action plan has at least one floor and one ceiling candidate
- Normalises coordinate frames for Revit

---

### SLIDE 30 — Stage 15: Revit Add-In Architecture

**Why a Revit add-in and not just an API?**

Revit is a document-based CAD application with a strict rule: **only one thread can modify the Revit model at a time, and it must be the main Revit thread.** This is similar to how a database requires you to be inside a transaction before writing data — Revit calls this a *Transaction*, and it must open and close on the main application thread.

A web browser (our React UI running inside WebView2) runs in a completely separate process. If the browser tried to call Revit's API directly — for example, "create a wall here" — Revit would immediately throw an exception because the call comes from the wrong thread and outside a transaction.

The solution Revit provides is the **ExternalEvent**: a queue mechanism where your code says *"when Revit is idle and ready, run this function on the main thread."* The add-in owns this queue. When the user clicks Draw in the browser, the message goes to the WPF host (not straight to Revit), the WPF host queues the draw request, raises the ExternalEvent, and Revit executes the actual element creation safely on its own schedule.

This is not a technicality — it is the fundamental safety boundary that prevents the browser UI from ever crashing Revit or corrupting an open document.

**Component stack:**

```
Revit 2024 Ribbon → opens WPF window (one reusable modeless instance)
        ↓
  WPF Host Shell (net48)
  ├── WebView2 (embeds React Studio UI)
  ├── Draw request queue (prevents duplicate concurrent draws)
  ├── ExternalEvent (Revit's async trigger mechanism)
  └── Service supervision (PointCloudPipeline.Api, Ollama sidecar)
        ↓
  WebView2 message: "draw_action_plan" (one allowed message type)
        ↓
  WPF validates provenance → queues request → raises ExternalEvent
        ↓
  IExternalEventHandler.Execute() runs on Revit main thread:
  ├── Re-validates: active document, action plan bytes unchanged,
  │   required approvals resolved, coordinate transform allowed,
  │   schema version valid, execution identity not duplicate/stale
  └── Revit Transaction:
      create Wall, Floor, Ceiling, Door/Window, Column/Beam
```

**What only goes through WPF (not API):** The single `draw_action_plan` message — the final "draw to Revit" trigger

**Everything else** (upload, process, poll status, AI chat, artifact review) goes through `PointCloudPipeline.Api` (:5055) — keeping the browser UI decoupled from Revit execution

**Execution result feedback (`revit_execution_result.json`):**
After the Revit ExternalEvent handler runs, it writes a `revit_execution_result.json` artifact back to the job output directory. This file records: which elements were created successfully (by Revit element ID), which failed (with the Revit exception message), and whether the transaction committed. The React UI polls for this artifact after the Draw button is pressed and surfaces a per-element status report — so the user can see exactly what was drawn and why anything failed, without switching to the Revit model immediately.

---

### SLIDE 30B — The Last Mile: From Geometry Segment to Revit Element

The LLM says `create_wall` for segment 042. But Revit doesn't know what that means — it needs precise numeric parameters. This translation is the last mile.

**What Revit needs to create a Wall:**

| Revit Parameter | Source |
|---|---|
| Start point (X, Y) | Segment bounding box footprint — longest axis endpoints |
| End point (X, Y) | Same |
| Base constraint (floor level) | Z-band from preflight report |
| Height | MaxZ − MinZ of segment |
| Wall type | Default structural wall family |

**What Revit needs to create a Floor / Ceiling:**

| Revit Parameter | Source |
|---|---|
| Boundary polygon | Segment XY footprint convex hull |
| Level | Z-band from preflight |
| Offset | Mean Z of segment |

**How this is prepared:**

1. The C# pipeline pre-computes Revit-ready geometry for every candidate (start/end/height/offset/thickness) **before** the LLM ever runs, and writes it as the `geometry_for_revit` block inside the compact `ai_revit_review.json` handoff
2. After the LLM says `create_wall` for segment 042, the sidecar reads segment 042's `geometry_for_revit` from that handoff (the LLM never saw it)
3. This geometry is attached to the action plan and passed to the Revit add-in
4. The add-in opens a Revit Transaction and calls the Revit API with these exact parameters

**The LLM never computes or modifies geometry.** It only decides *whether* to draw. The *how* is always deterministic, pre-computed, and validated.

---

### SLIDE 31 — Stage 16: The React Studio UI (SaaS Potential)

**Built with:** React 19, TypeScript, Vite, Three.js, Tailwind

**User workflow in the UI:**
1. **Import** — drag/drop .xyz or .e57 file
2. **Preview** — Three.js point cloud viewer (immediate for .xyz; async E57→XYZ conversion for .e57)
3. **Process** — triggers full pipeline via API, polls job status
4. **Review** — Raw / Segmented / Classified view tabs; BIM table with per-element decisions
5. **AI Chat** — natural language Q&A and constraint injection
6. **Approve** — confirm the reviewed action plan
7. **Draw** — single button sends `draw_action_plan` message to Revit via WebView2

**SaaS-ready design:**
- The full UI runs in a browser — WebView2 is just a host
- The same UI works standalone in a web browser pointed at the API
- CORS configuration (`localhost:5173–5199`) allows local dev access
- API authentication: X-Api-Key header → can be extended to multi-tenant token auth
- The Revit add-in is just one possible "draw backend" — the pipeline and UI are fully decoupled from it

**Visual:** Screenshot of the Studio UI with labelled panels

---

### SLIDE 31B — The Three Progressive View Modes

The Studio UI presents the same scan in three increasingly interpreted layers. Switching between them is one of the most intuitive demonstrations of what the pipeline actually does.

**View 1: Raw**
- The original uploaded point cloud, coloured by scanner intensity or RGB
- What the scan looks like before any processing
- Shows the scale, density, and physical structure of the capture

**View 2: Segmented**
- Every point is coloured by which geometric segment it belongs to — each colour = one surface patch produced by region-growing
- You can see: how region-growing decomposed the room into planar patches; where wall meets floor at segment boundaries; where occlusion or a wall corner broke a single surface into multiple fragments
- No AI involved — this is purely geometric

**View 3: Classified (Semantic)**
- Every point is coloured by its final classification label: Wall = one colour, Floor = another, Ceiling = another, Door/Window = distinct colours, ReviewRequired = highlighted warning colour
- This is the pipeline's semantic interpretation of the room

**Why this progression matters:**
- Raw → Segmented demonstrates that geometry decomposition happens *before* any machine learning
- Segmented → Classified demonstrates that semantic labels are *layered on top of* geometric patches — not replacing them
- A committee member watching this transition immediately understands: this is not a black box. Every decision traces back to a geometric patch, which traces back to the original scan.

**Visual:** Animated tab switch between the three views of the same room scan, or a side-by-side comparison screenshot.

---

### SLIDE 32 — End-to-End Summary (One-Slide Recap)

```
.xyz / .e57 → Read → Downsample (voxel 2cm) → Preflight (Z-bands)
           → Normals (K=14 KNN-PCA) → DBSCAN noise (ε=0.12m)
           → Region-Growing (K=18, 2°, min 30pts)
           → PCA descriptors per segment
           → Geometry rules (wall≥1.5m, floor≥4m², confidence≥0.75)
           → RandLA-Net (S3DIS-13, 120k pts/pass, 3 votes)
               coverage≥50%, vote≥65%, confidence≥60%
           → Fusion Policy (geometry + model priority rules)
           → BIM handoff JSON (compact, no coordinates in LLM)
           → Sidecar: gemma4:12b → qwen3:8b fallback
               auto-approve≥0.80, 60s timeout, 8192 output tokens
           → Revit ExternalEvent → validated transaction
           → Native Revit walls / floors / ceilings / openings
```

**Processing time (typical room, ~10k–50k pts) — rough estimates, not yet benchmarked (`TODO: measure`):**
- Preprocessing + segmentation: seconds
- RandLA inference: 30–180 seconds (GPU/CPU dependent)
- LLM planning: 20–60 seconds
- Revit draw: ~2 seconds

---

---

# SECTION 7 — DEMO

---

### SLIDE 33 — Demo

**Suggested demo flow:**
1. Open Scan-To-BIM Studio in Revit
2. Import a real room .e57 scan → show E57→XYZ preview conversion
3. Click Process → watch pipeline progress in UI
4. Switch to Classified view → point cloud coloured by semantic class
5. Type in chat: *"ignore structural elements for this room"*
6. Review the BIM table — confirm auto-approved elements, manually resolve one ReviewRequired item
7. Click Draw → Revit creates native walls, floor, ceiling
8. Show the Revit model and compare to point cloud overlay

**Backup:** Pre-recorded video of full flow (use if live demo fails)

---

---

# SECTION 7B — EVALUATION & VALIDATION

---

### SLIDE 33B — How We Validate the System

Validation happens at three levels — correctness, accuracy, and behaviour.

**1. Correctness — automated test suite (runs on every change)**
- **C# (xUnit):** region-growing segmentation, rule-based classifier, RandLA vote aggregation, RandLA geometry-plausibility, fusion policy, BIM export, Revit review service, E57 reader/preview, pipeline config
- **Python (pytest):** ground-truth evaluator, Ollama sidecar planning, room-shell topology, Revit action-plan review and execution preview
- Purpose: guarantees each stage behaves to spec and protects against regressions

**2. Accuracy — ground-truth evaluation (`ml/evaluate_ground_truth.py`)**
- Compares pipeline **segment classifications** against researcher-labelled point clouds via a label map
- Outputs per-class **precision, recall, F1**, a **confusion matrix**, and coverage — plus a filtered list of mismatches for inspection
- This is the harness; measured scores depend on the labelled evaluation set → `TODO: report measured precision/recall/F1 per class on the chosen test rooms`

**3. Behaviour — Feature 016 success criteria (design targets)**

| ID | Criterion | Target |
|---|---|---|
| SC-001 | Human review queue per typical room | ≤ 7 items |
| SC-002 | LLM plan complete & schema-valid up to 40 candidates | 0 truncation failures |
| SC-003 | Every input candidate gets a decision | 0% silent omission |
| SC-004 | Sub-minimum dimensions routed to review/ignore | ≥ 90% |
| SC-005 | Strong-candidate deterministic bypass unaffected | 100% |

> These are the **acceptance targets** the system is engineered against. `TODO: fill in observed values once measured on the evaluation rooms.`

---

### SLIDE 33C — Expected Outputs (What a Run Produces)

For a single processed room, the pipeline produces a complete, inspectable trail:

| Output | What it proves |
|---|---|
| `*_reduced.xyz`, `*_filtered.xyz` | Preprocessing succeeded; density normalised |
| `*_segmented.xyz` | Geometry decomposed into surface patches |
| `*_segment_classifications.csv` | Per-segment label + confidence + evidence summary (audit trail) |
| `*_semantic_labels.xyz` | Point cloud coloured by final class (visual check) |
| `*_ai_revit_review.json` | Compact handoff (scalars + `geometry_for_revit`) |
| `*_ai_revit_action_plan.json` | LLM decisions + reasons + confidence (auditable) |
| `revit_execution_result.json` | Per-element draw success/failure by Revit ID |
| Native Revit elements | Walls, floors, ceilings, doors, windows, columns, beams in the model |

**The end-state deliverable:** a Revit model whose elements can be overlaid on the original point cloud for visual verification.

---

---

# SECTION 8 — ROOM FOR EXPANSION

---

### SLIDE 34 — Current Limitations

**Scan quality dependency:**
> *"In real-world scenarios, building point clouds are often incomplete due to factors such as the limitations of scanning technology, human error and environmental conditions like lighting, occlusion, and material reflectivity."*

- Partially scanned rooms (missing walls, heavy occlusion) reduce geometric segmentation quality
- RandLA predictions are unreliable on very sparse or noisy scans

**Single-room scope:**
- Current pipeline processes one room at a time
- Multi-room batch processing, registration across rooms, and building-level coordination are not yet implemented

**RandLA training data:**
- Pre-trained on S3DIS — a US academic indoor dataset
- May not generalise to all architectural styles (Middle Eastern construction, industrial spaces, heritage buildings)

**LLM reasoning limits:**
- The LLM cannot see coordinates — it reasons only from scalar signals
- Truly ambiguous geometry requires human review regardless

**Scope boundary — what this system does not cover:**
- MEP (Mechanical, Electrical, Plumbing) systems are out of scope
- Duct work, piping, electrical conduits, and service installations are not classified or exported
- The pipeline focuses exclusively on the structural envelope: walls, floors, ceilings, doors, windows, columns, beams

---

### SLIDE 35 — Future Research Directions

**1. Joint dataset training for better generalisation:**

> *"Training on a joint dataset prevents the model from over-fitting to the data and sensor used in one dataset. To further improve generalisation, additional data augmentation techniques were used, such as removing color information to simulate scans from grayscale 3D sensors."*
> — BIMStruct3D (2026), *A Fully Automated Hybrid Learning Scan-to-BIM Pipeline with Integrated [joint training]*

Our RandLA worker currently uses a single S3DIS checkpoint. Training on a joint dataset (S3DIS + ScanNet + ArKitScenes + domain-specific Middle Eastern building data) would significantly improve cross-scanner and cross-architecture generalisation.

**2. Multi-room registration pipeline**
- Register adjacent room scans via ICP or feature matching
- Build a full-floor BIM in one pipeline run

**3. LLM-driven geometry reasoning with spatial context (Feature 016)**
- Current LLM sees only scalar signals — dimension, confidence, source
- Future: provide spatial topology signals (which walls are adjacent, is there a room boundary) for richer reasoning
- Extend output token budget incrementally as candidate count grows

**4. Cloud deployment of the pipeline API**
- Current design is fully local
- API authentication is already key-based — ready for multi-tenant cloud hosting
- Revit add-in becomes a thin draw client; processing happens on a cloud backend

**5. Mobile capture integration**
- iPad/iPhone LiDAR produces .e57 via apps like Polycam, Matterport, or FARO Scene
- Pipeline already supports .e57 natively — low barrier to mobile scan workflow

---

### SLIDE 36 — Research Context & Positioning

**Where we stand relative to the 2026 literature:**

| Capability | Industry Average | Our System |
|---|---|---|
| Automation | Semi-automatic (manual modelling) | Fully automated + LLM review |
| Geometric rules | Basic planarity | Multi-feature cascaded rules |
| Deep learning | Either/or | Fused with geometry |
| LLM integration | None | Action planning + Q&A + constraints |
| Revit integration | Plugin-level (overlay) | Native element creation |
| Local-first / offline | Cloud-dependent | Fully local, Ollama |
| SaaS potential | Limited | WebView2 / browser-native |

**Our hybrid framework contributes:**
- A reproducible fusion policy that combines geometric evidence with learned evidence per-segment
- A safety-first LLM integration pattern that never grants coordinate authority to a generative model
- A SaaS-extensible architecture that runs as a native Revit add-in and as a standalone web application

---

### SLIDE 37 — Conclusion: What We Built and What We Proved

**What we built:**

A complete, production-ready Scan-to-BIM system that takes a raw indoor point cloud file and produces native Revit building elements — with no manual modelling, no cloud dependency, and no specialist required beyond operating the software.

**The three technical contributions:**

1. **A cascaded hybrid classification pipeline** — deterministic geometric rules (explainable, no training data, auditable) fused with RandLA-Net deep learning (trained on S3DIS-13) via a per-segment vote aggregation and fusion policy that neither source can unilaterally override.

2. **A safety-first LLM integration pattern** — the LLM sees only abstract scalar signals, never coordinates. Geometry is hydrated deterministically after the LLM decides. The model can be wrong; the worst outcome is a review flag, never a corrupt Revit model.

3. **A SaaS-extensible Revit add-in** — a React/WebView2 UI that works both inside Revit and as a standalone web application, with clean separation between processing (ASP.NET API), AI reasoning (Python sidecar), and Revit execution (ExternalEvent-gated transaction).

**What the system is built to deliver (design targets — see Evaluation slide):**
- A single room scan goes from raw file to reviewed, draw-ready Revit model in one workflow (target throughput: a few minutes per room — `TODO: confirm with measured timings`)
- The LLM review pass is designed to shrink the human review queue from ~20–30 sub-threshold elements to ≤7 genuinely ambiguous items (target SC-001 from the Feature 016 spec — `TODO: confirm with measured queue sizes`)
- Runs fully locally — no cloud account, no data leaves the machine, no per-job API cost *(architectural fact, not a measurement)*

**The core insight:**

Neither geometric rules nor deep learning alone is sufficient for real-world indoor scans. The value is in the fusion — using geometry to validate the model, using the model to correct geometry, and using a bounded LLM to handle the residual ambiguity that neither can resolve alone.

---

### SLIDE 38 — Project Timeline & Phases

`TODO: this slide needs project-management detail that isn't in the codebase — fill in from your own records.`

Suggested structure (replace with your actual dates/durations):

| Phase | Focus | Duration |
|---|---|---|
| 1. Research & literature review | Scan-to-BIM survey, dataset selection (S3DIS), tooling | `TODO` |
| 2. Geometric pipeline | Reading, downsampling, normals, region growing, PCA, Tier-B rules | `TODO` |
| 3. Learned classification | RandLA-Net integration, vote aggregation, fusion policy | `TODO` |
| 4. LLM & Revit integration | Sidecar, action planning, WebView2/ExternalEvent, review UI | `TODO` |
| 5. Testing & validation | Unit/integration tests, ground-truth evaluation | `TODO` |
| 6. Documentation & presentation | Architecture doc, this deck, demo recording | `TODO` |

---

---

# APPENDIX — KEY THRESHOLDS REFERENCE CARD

*(For Q&A or backup slide)*

| Parameter | Value | Role |
|---|---|---|
| Voxel size (downsampling) | 0.02m | Density normalisation |
| Min point distance | 0.025m | Post-downsample spacing |
| SOR K-neighbours | 20 | Statistical outlier removal |
| SOR std dev multiplier | 2.0σ | Outlier rejection threshold |
| DBSCAN ε | 0.12m | Noise cluster radius |
| DBSCAN min points | 4 | Minimum cluster density |
| Normal estimation K | 14 | KNN neighbourhood for surface normals |
| Region-growing K | 18 | Segment seed neighbours |
| Region-growing angle | 2.0° | Normal coherence threshold |
| Min segment size | 30 pts | Noise segment rejection |
| Curvature threshold | 0.03 | Region-growing smoothness gate |
| Colour boundary threshold | 25.0 | Region-growing split at colour change (on by default) |
| Plane-offset boundary | 0.03m | Region-growing split for stepped coplanar surfaces |
| DBSCAN / SOR | off by default | Opt-in denoising passes |
| RandLA max pts/pass | 120,000 | Memory-safe chunk size |
| RandLA coverage min | 0.50 | % of segment points mapped |
| RandLA vote ratio min | 0.65 | % of mapped points agreeing |
| RandLA mean confidence min | 0.60 | Average per-point confidence |
| Geometry confidence accept | ≥ 0.75 | Tier-B final acceptance |
| Geometry low-confidence | < 0.55 | Sent to ReviewRequired |
| Wall min height | 1.5m | Geometric rule |
| Floor/ceiling min area | 4.0 m² | Geometric rule |
| Door min height | 1.40m | Geometric rule |
| Window min sill | 0.40m | Geometric rule |
| LLM auto-approve | ≥ 0.80 confidence | gemma4 planning |
| LLM inferred auto-approve | ≥ 0.90 confidence | Higher bar for inferred geometry |
| LLM output token budget | 8,192 | Supports 40 candidates + headroom |
| LLM planning timeout | 60s | Full review pass hard limit |
| Primary model timeout | 45s | gemma4 per-pass timeout |
| LLM planning batch size | 8 candidates | Per Ollama planning call |
| Soft model priority vote ratio | ≥ 0.30 | Fusion: model overrides geometry |

---

## REFERENCES (to cite where quotes appear)

- Schönfelder et al. (2023). *Automating the retrospective generation of as-is BIM models using machine learning.* Autom. Constr. 152.
- Akcamete, Akinci & Garrett (2010). *Potential Utilization of Building Information Models for Planning Maintenance Activities.* ICCCBE.
- Wang, Guo & Kim (2019). *An application oriented scan-to-BIM framework.* Remote Sens. 11(3).
- Qiu et al. (2022). *An adaptive down-sampling method of laser scan data for scan-to-BIM.* Autom. Constr. 135.
- Zhao et al. (2023). *Divide and conquer: 3D point cloud instance segmentation.* ICCV.
- Morbidoni et al. (2020). *Learning from synthetic point cloud data for historical buildings semantic segmentation.* ACM JOCCH.
- BIMStruct3D (2026). *A Fully Automated Hybrid Learning Scan-to-BIM Pipeline with Integrated [...]* — joint dataset training quote.
- Xu et al. (2017), Ursini et al. (2022), Skrzypczak et al. (2022), Xie et al. (2023) — Scan-to-BIM application context.
