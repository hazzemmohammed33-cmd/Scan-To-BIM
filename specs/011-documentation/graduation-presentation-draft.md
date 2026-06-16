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

# SECTION 1 أ¢â‚¬â€‌ INTRODUCTION

---

### SLIDE 1 أ¢â‚¬â€‌ Title Slide

**Title:** Scan-To-BIM Studio

**Subtitle:** AI-Assisted Scan-to-BIM for Native Revit:
A Hybrid Framework for Raw Indoor Point Cloud Interpretation

**Visual suggestion:** Dramatic split-screen أ¢â‚¬â€‌ raw coloured point cloud on the left, clean Revit 3D model on the right. Animated particle-to-geometry transition if possible.

---

---

# SECTION 2 أ¢â‚¬â€‌ PROBLEM STATEMENT

---

### SLIDE 2 أ¢â‚¬â€‌ The Gap: What Is Scan-to-BIM and Why Does It Matter?

- **Point clouds** are the raw output of LiDAR scanners أ¢â‚¬â€‌ millions of 3D points, no semantic meaning
- **BIM (Building Information Modelling)** is the structured digital twin used by architects, contractors, and facility managers throughout a building's lifecycle
- Scan-to-BIM = converting raw point cloud أ¢â€ â€™ intelligent, actionable BIM model
- This is needed for:
  - Existing buildings that predate BIM (renovation, heritage, O&M)
  - Construction verification against design intent
  - Facility management and digital handover

> *"For applying BIM in the O&M management, the availability of the as-built BIM is considered a key prerequisite."*
> — (You, Chen and Xue, 2026)

---

### SLIDE 3 أ¢â‚¬â€‌ The As-Built vs. As-Designed Problem

- Ideal lifecycle: design BIM أ¢â€ â€™ construction أ¢â€ â€™ as-built BIM handover
- Reality: constant change, construction delays, and incomplete records break this chain
- For existing buildings (especially pre-BIM era): **no as-designed BIM exists at all**

> *"Generally, due to construction errors or design changes that are not updated in a timely manner, there are certain differences between the as-built BIM and the as-designed BIMأ¢â‚¬آ¦ For existing buildings, especially those built before BIM were widely usedأ¢â‚¬آ¦ their operation and maintenance are more urgent because the years since their completion are far in the past. However, they may not have as-designed BIM or even CAD drawings."*
> — (You, Chen and Xue, 2026)

> *"Scan-to-BIM is the main method for obtaining as-built BIM, which can provide digital assets for the construction and maintenance of buildings. During the construction phase, scan-to-BIM can be used for progress monitoring and quality inspectionأ¢â‚¬آ¦ During the maintenance phase, scan-to-BIM can provide detailed building information to support facility management (FM) and maintenance."*
> — (You, Chen and Xue, 2026)

---

### SLIDE 4 أ¢â‚¬â€‌ The Human Cost: Why Manual Scan-to-BIM Fails at Scale

- Today's industry standard is still **manual** أ¢â‚¬â€‌ scan in field, reconstruct in software, model by hand
- Tools involved: CloudCompare, Realworks (processing), Autodesk ReCap, Leica CloudWorx, SketchUp (modelling)
- This is slow, expensive, and error-prone

> *"Manually implementing indoor Scan-to-BIM is still a general method in the industry. It usually requires some commercial software (e.g., CloudCompare, Realwork) to perform point cloud processing, such as denoising and segmentation. Then, based on modeling products (e.g., Autodesk ReCap, Leica CloudWorx, and SketchUp), the BIM is created from processed point clouds. The whole manual process may cost around 20 h/mط¢آ², as well as it requires the participation of professionally trained personnel, which is labor-intensive and prone to error."*
> — (You, Chen and Xue, 2026)

**Visual:** Timeline bar showing 20 h/mط¢آ² with a human icon at each step

---

### SLIDE 5 أ¢â‚¬â€‌ The Economic and Lifecycle Cost

- 60% of a building's total lifecycle cost occurs during **operation and maintenance**
- Scan-to-BIM is the entry point for digital FM أ¢â‚¬â€‌ but delays in producing as-built BIM delay maintenance and increase risk

> *"There are often many deviations between the as-designed BIM and the as-built BIM, which poses challenges to the operation and maintenance of buildings. Technical barriers stem from manual operations in traditional scan-to-BIM, which are prone to errors and labor-intensive. Findings show that 60% of a building's lifecycle costs focus on the operation phase, but manually creation of as-built BIM can delay maintenance."*
> — (You, Chen and Xue, 2026)

**Visual:** Pie chart: 60% O&M, 40% design + construction. Arrow showing Scan-to-BIM as the unlock.

---

### SLIDE 6 أ¢â‚¬â€‌ Scan-to-BIM: Current Pain Points (Summary)

| Pain Point | Impact |
|---|---|
| 20 h/mط¢آ² manual labour | Prohibitive cost for large buildings |
| Trained specialists required | Bottleneck; not scalable |
| Error-prone by nature | BIM quality depends on operator skill |
| No as-built BIM for existing stock | Blocks FM, renovation, compliance |
| Tools require expertise + licenses | High barrier to adoption |

**The need:** Automated, intelligent pipeline that takes raw scans and produces usable Revit models أ¢â‚¬â€‌ without requiring a specialist for every room.

---

---

# SECTION 3 أ¢â‚¬â€‌ COMPETITORS

---

### SLIDE 7 أ¢â‚¬â€‌ Existing Solutions in the Market

*(Reference the competitor image here)*

**Commercial tools:**
- **Autodesk ReCap** أ¢â‚¬â€‌ point cloud to Revit, limited automation, still requires manual modelling
- **Leica CloudWorx** أ¢â‚¬â€‌ Revit/AutoCAD plugin for point cloud overlay, manual extraction
- **FARO Scene** أ¢â‚¬â€‌ registration and noise processing, no semantic output
- **Trimble RealWorks** أ¢â‚¬â€‌ classification pipeline, limited BIM export
- **NavVis** أ¢â‚¬â€‌ indoor mapping with some automated floor plan extraction
- **Matterport** أ¢â‚¬â€‌ visual 3D capture with basic floorplan output, no native Revit
- **Aurivus** أ¢â‚¬â€‌ automated room scan interpretation and BIM generation; cloud-based, proprietary pipeline, no native Revit element-level creation exposed to user control

**Research / emerging:**
- **BIMStruct3D** (Chamseddine et al., 2026) أ¢â‚¬â€‌ hybrid deep learning pipeline, not yet a native Revit product
- **Scene2Bim, PointCab** أ¢â‚¬â€‌ niche tools, limited model coverage

**Gap across all competitors:**
- None offer **native Revit element creation** driven by both geometric rules and deep learning fusion
- None integrate an **LLM review layer** that allows natural-language constraints on processing
- None run fully **locally** inside the Revit add-in environment with **WebView2 SaaS-ready UI**

---

### SLIDE 7B أ¢â‚¬â€‌ Why Scan-To-BIM Studio? Our Specific Differentiators

| Feature | ReCap / CloudWorx | Aurivus | BIMStruct3D (Chamseddine et al., 2026) | **Our System** |
|---|---|---|---|---|
| Automation level | Manual modelling after processing | Automated, cloud | Automated pipeline | Automated + LLM review pass |
| Semantic classification | None / manual | Proprietary (black box) | Deep learning | Geometric rules + RandLA fusion |
| LLM integration | None | None | None | Action planning + Q&A + constraint injection |
| Native Revit elements | Plugin overlay only | Export only | Not Revit-native | Native creation via ExternalEvent transaction |
| Runs locally / offline | No (cloud subscription) | No (cloud) | Research prototype | Fully local أ¢â‚¬â€‌ Ollama, no API keys, no internet |
| User controls the process | Limited | Minimal | Research only | Full review layer, constraint injection, Draw gate |
| SaaS-ready UI | No | Proprietary web app | No | WebView2 + browser-native React أ¢â‚¬â€‌ same UI works in Revit and standalone |

**Our unique position:** The only system that combines deterministic geometric rules, deep learning classification, LLM-assisted review with natural language control, and native Revit element creation أ¢â‚¬â€‌ all running locally with no cloud dependency.

---

---

# SECTION 4 أ¢â‚¬â€‌ MARKET USES

---

### SLIDE 8 أ¢â‚¬â€‌ Who Needs This and Why

**Construction Phase**
- Progress monitoring against design intent
- As-built quality inspection
- Structural element verification (walls, floors, ceilings, columns, beams)

**Renovation / Heritage**
- No original BIM or drawings أ¢â€ â€™ scan is the only source of truth
- Fast room-level reconstruction for permit documentation

**Facility Management (FM) & O&M**
- Accurate room dimensions أ¢â€ â€™ space management
- Element inventory أ¢â€ â€™ maintenance scheduling
- Fire egress and compliance auditing

**Real Estate & Valuation**
- Fast, verifiable area calculations from scan data

**Quantity Surveying**
- Automated takeoffs from classified elements

---

### SLIDE 9 أ¢â‚¬â€‌ Market Size Context

- Global BIM market projected to exceed **$15B by 2029**
- LiDAR hardware cost dropping sharply (iPhone/iPad LiDAR, Matterport, mid-range scanners < $10k)
- Increasing construction regulation mandating BIM deliverables (UK BIM Mandate, EU BIM adoption)
- Largest unmet demand: **existing building stock** أ¢â‚¬â€‌ billions of mط¢آ² with no digital twin

**Our positioning:** A pipeline that turns a raw .e57 or .xyz scan file into a reviewed, draw-ready Revit model in one workflow أ¢â‚¬â€‌ running on a local machine without cloud dependency.

---

---

# SECTION 5 أ¢â‚¬â€‌ GENERAL SCAN-TO-BIM PROCESS

---

### SLIDE 10 أ¢â‚¬â€‌ The Standard Scan-to-BIM Workflow (Industry View)

```
Raw LiDAR Scan
     أ¢â€ â€œ
  1. Data Cleaning & Noise Removal
     أ¢â€ â€œ
  2. Downsampling / Density Normalisation
     أ¢â€ â€œ
  3. Semantic Segmentation
     أ¢â€ â€œ
  4. BIM Model Conversion & Parametric Modelling
```

> *"Data cleaning and downsampling form a critical step. Data cleaning aims to remove noise, erroneous points and redundant data to ensure the accuracy and efficiency of subsequent processing. Down-sampling regularises the density of point cloud data and reduces the amount of data while maintaining the geometric structure. Then, semantic segmentation is conducted to identify various architectural elements and structures from 3D point clouds, thereby enriching the model with semantic information, and adding to the geometric data. The final stage involves converting the processed 3D point clouds into a BIM model through parametric modelling."*
> — (You, Chen and Xue, 2026)

---

### SLIDE 11 أ¢â‚¬â€‌ The Semantic Segmentation Challenge

- Semantic segmentation = labelling every point (or surface patch) with its building element class
- Classes: **Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter**
- Two major schools of approach:
  - **Rule-based (geometric):** fast, deterministic, no training data needed, brittle on complex geometry
  - **Deep learning:** generalises better, needs labelled training data, can be a black box
- State of the art is moving toward **hybrid fusion** of both

> *"In real-world scenarios, building point clouds are often incomplete due to factors such as the limitations of scanning technology, human error and environmental conditions like lighting, occlusion, and material reflectivity."*
> — (Chamseddine et al., 2026)

This is exactly why neither approach alone is sufficient.

---

### SLIDE 11B أ¢â‚¬â€‌ Where Does the Input Come From? Point Cloud Capture

**LiDAR (Light Detection and Ranging)** أ¢â‚¬â€‌ the scanner emits thousands of laser pulses per second and measures the return time for each. From time-of-flight data it builds a precise 3D map of every surface it can see. The result is a point cloud: millions of points, each with an X/Y/Z position and optionally colour or intensity.

**Hardware range:**

| Class | Examples | Accuracy | Output |
|---|---|---|---|
| Professional terrestrial | Leica BLK360, FARO Focus, Trimble X7 | < 2mm at 10m | `.e57` |
| Mid-range handheld | NavVis M6, FARO Freestyle | ~5mm | `.e57` |
| Consumer LiDAR | iPhone 14 Pro+, iPad Pro + Polycam/Matterport | ~10أ¢â‚¬â€œ30mm | `.e57` / `.xyz` |

**The democratisation curve:** Professional scanners cost $10,000أ¢â‚¬â€œ$80,000. iPhone/iPad LiDAR enables the same workflow for ~$1,000 of hardware أ¢â‚¬â€‌ the barrier is falling fast.

**Our supported formats:**
- `.e57` أ¢â‚¬â€‌ binary industry standard, carries intensity + RGB, produced by professional scanners. File sizes: hundreds of MB to multiple GB. We generate a fast XYZ preview while the full pipeline runs.
- `.xyz` / `.txt` أ¢â‚¬â€‌ plain ASCII text, one point per line, smaller, sometimes manually exported

**Visual:** A real LiDAR scanner next to a raw point cloud render of a room, with a file icon labelled `.e57` and one labelled `.xyz`.

---

---

# SECTION 6 أ¢â‚¬â€‌ OUR APPROACH

---

### SLIDE 12 أ¢â‚¬â€‌ Our Architecture at a Glance

```
.xyz / .e57 File
      أ¢â€ â€œ
  أ¢â€‌إ’أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع¯
  أ¢â€‌â€ڑ         C# Pipeline (.NET 10)           أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  1. Read + Validate                     أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  2. Density Reduction                   أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  3. Scan Quality Preflight              أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  4. Normal Estimation                   أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  5. DBSCAN Noise Removal (optional)     أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  6. Region-Growing Segmentation         أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  7. PCA Feature Extraction              أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  8. Geometry Classification (Tier-B)    أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  9. RandLA-Net Deep Learning أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€ â€™أ¢â€‌â€ڑأ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€ â€™ Python Worker (:8765)
  أ¢â€‌â€ڑ  10. Fusion Policy                      أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ  11. BIM Export أ¢â€ â€™ ai_revit_review.json  أ¢â€‌â€ڑ
  أ¢â€‌â€‌أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع©
      أ¢â€ â€œ
  أ¢â€‌إ’أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع¯
  أ¢â€‌â€ڑ   AI Sidecar (Python / Ollama)          أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ   gemma4:12b أ¢â€ â€™ qwen3:8b fallback        أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ   Action Plan أ¢â€ â€™ Revit Handoff JSON      أ¢â€‌â€ڑ
  أ¢â€‌â€‌أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع©
      أ¢â€ â€œ
  أ¢â€‌إ’أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع¯
  أ¢â€‌â€ڑ   Revit Add-In (WPF + WebView2)         أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ   React Studio UI أ¢â€ â€™ User Review         أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ   ExternalEvent أ¢â€ â€™ Revit Transaction     أ¢â€‌â€ڑ
  أ¢â€‌â€ڑ   Native Revit Wall / Floor / Ceilingأ¢â‚¬آ¦  أ¢â€‌â€ڑ
  أ¢â€‌â€‌أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌â‚¬أ¢â€‌ع©
```

**Key design principle:** Deterministic geometry is never replaced blindly. Each stage narrows uncertainty before the next.

---

### SLIDE 12B أ¢â‚¬â€‌ Technology Stack

| Layer | Technology | Purpose |
|---|---|---|
| **Pipeline** | C# / .NET 10 | All geometry processing stages أ¢â‚¬â€‌ KD-tree, region growing, PCA, fusion |
| **API** | ASP.NET Core (.NET 10) | Async job queue, artifact serving, REST endpoints |
| **ML Worker** | Python 3 / PyTorch | RandLA-Net inference, exposes `/predict_randla` on `:8765` |
| **AI Sidecar** | Python 3 / FastAPI | Ollama bridge, action planning, chat, constraint injection |
| **LLM Hosting** | Ollama | Local model inference أ¢â‚¬â€‌ no cloud, no API keys, no internet |
| **Primary LLM** | Gemma 4 12B-it-QAT | Action planning, element review, constraint extraction |
| **Fallback LLM** | Qwen3 8B | Auto-selected when VRAM < 10GB or gemma4 times out |
| **Deep Learning** | RandLA-Net (PyTorch) | Point cloud semantic segmentation, pre-trained on S3DIS-13 |
| **Studio UI** | React 19 / TypeScript / Vite | Browser-based review interface, Three.js point cloud viewer |
| **3D Viewer** | Three.js | Real-time WebGL point cloud rendering |
| **Revit Add-In** | C# / .NET 4.8 / WPF | Revit API integration, ExternalEvent transaction |
| **Browser Host** | WebView2 | Embeds React UI inside the Revit WPF window |

**Why C# for the pipeline?**
Revit's own API is .NET أ¢â‚¬â€‌ tight integration, no interop layer. Strongly typed and fast for tight loops over millions of points.

**Why Python for ML and AI?**
RandLA-Net and PyTorch are Python-native. Ollama's client libraries are Python-first. FastAPI gives a clean HTTP interface for C# to call without native interop.

---

### SLIDE 13 أ¢â‚¬â€‌ Stage 1: Reading the Point Cloud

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

**Output:** In-memory `PointCloud` object أ¢â€ â€™ passed to all downstream stages

---

### SLIDE 14 أ¢â‚¬â€‌ Stage 2: Density Reduction (Downsampling)

**Why:** Raw scans can contain 1Mأ¢â‚¬â€œ50M+ points. Processing at full density is unnecessary and computationally expensive. The goal is to preserve geometric structure while reducing point count.

**Algorithm: Voxel Grid Downsampling**
- Divides 3D space into a uniform cubic grid
- Keeps one representative point per voxel (centroid or closest to centroid)
- Produces a **spatially uniform** density
- Default voxel size: **0.02m (2 cm)**

**Additional density control:**
- Minimum distance filter: **0.025m** between retained points
- Optional Statistical Outlier Removal (SOR): K=20 neighbours, 2.0ط¯ئ’ multiplier

**Outputs:**
- `*_filtered.xyz` أ¢â‚¬â€‌ SOR-cleaned cloud
- `*_reduced.xyz` أ¢â‚¬â€‌ voxel-downsampled cloud used in all ML steps

**Visual:** Before/After point cloud render showing density reduction. Side-by-side point count.

---

### SLIDE 15 أ¢â‚¬â€‌ Stage 3: Scan Quality Preflight

**Purpose:** Gate the pipeline أ¢â‚¬â€‌ reject low-quality scans before expensive classification stages run.

**Metrics evaluated (via Python: `ml/scan_quality_preflight.py`):**
- **Point density per mط¢آ³** أ¢â‚¬â€‌ is the scan dense enough for region-growing to work?
- **Document coverage (doc_p10)** أ¢â‚¬â€‌ are there large unscanned voids?
- **Z-band detection** أ¢â‚¬â€‌ can the floor/ceiling plane be confidently estimated?

**Outputs:**
- `*_preflight.json` أ¢â‚¬â€‌ pass/fail + per-metric scores + Z-band bounds
- Z-bands (floor Z range, ceiling Z range) are carried through the entire pipeline to anchor classification

**Key insight:** The floor/ceiling Z-bands derived here become the spatial reference frame for all subsequent geometric rules. A wall that doesn't reach the floor Z-band is treated differently from one that does.

---

### SLIDE 16 أ¢â‚¬â€‌ Stage 4: Normal Estimation (KD-Tree + PCA per Point)

**Why normals matter:** Every geometric rule depends on surface orientation. A flat horizontal surface is a floor or ceiling. A flat vertical surface is a wall. Without normals, we can't distinguish them.

**Algorithm: KD-Tree K-NN + Local PCA**

*(KD-tree: a spatial index that lets us find the nearest N points to any given point in milliseconds instead of scanning the whole cloud)*

```
For each point P:
  1. Find K=14 nearest neighbours using a KD-tree
  2. Form the local neighbourhood covariance matrix (3ط£â€”3)
  3. Compute eigendecomposition أ¢â€ â€™ 3 eigenvectors
  4. The eigenvector with the SMALLEST eigenvalue = estimated surface normal
  5. Normal flipped toward scanner origin for consistency
```

**Why K=14?** Empirically balances: small enough to be local (not averaging across features), large enough to suppress single-point noise.

**Output:** Per-point normal vector (nx, ny, nz), used by region-growing and geometric classification

---

### SLIDE 17 أ¢â‚¬â€‌ Stage 5: DBSCAN Noise Removal (Optional)

**DBSCAN = Density-Based Spatial Clustering of Applications with Noise**

**Algorithm:**
```
Parameters: ط®آµ = 0.12m, minPts = 4

For each point P:
  If |N_ط®آµ(P)| أ¢â€°آ¥ minPts أ¢â€ â€™ P is a core point
  Points reachable from a core point أ¢â€ â€™ same cluster
  Points not reachable from any core point أ¢â€ â€™ NOISE
```

**Effect:** Removes floating artefacts, isolated scanner noise, and vegetation intrusions that would otherwise seed spurious region-growing segments.

**Threshold rationale:**
- ط®آµ=0.12m matches roughly 6ط£â€” the voxel size أ¢â€ â€™ captures sparse-but-connected surfaces
- minPts=4 is conservative أ¢â‚¬â€‌ keeps sparse-but-real wall patches

---

### SLIDE 18 أ¢â‚¬â€‌ Stage 6: Region-Growing Segmentation

**This is the core geometric decomposition step.** The result is a set of surface patches (segments), not final BIM elements. One wall may produce multiple segments; a floor is usually one large segment.

**Algorithm: Normal-Coherence Region Growing**

```
Parameters: K=18 neighbours, angle threshold=2.0ط¢آ°,
            min cluster size=30 pts, curvature threshold=0.03

1. Sort all points by curvature (ascending) أ¢â€ â€™ start from smoothest points
2. Seed queue with the flattest point
3. For each seed S in queue:
   a. Find K=18 nearest neighbours
   b. For each neighbour N:
      - If angle(normal_S, normal_N) أ¢â€°آ¤ 2.0ط¢آ° أ¢â€ â€™ same segment
      - If N is a core point (curvature أ¢â€°آ¤ 0.03) أ¢â€ â€™ add N to seed queue
4. Segments below 30 points أ¢â€ â€™ discarded as noise
5. Optionally: colour boundary detection to split regions at colour discontinuities
```

**Why 2.0ط¢آ° angle threshold?**
- Tight enough to separate wall from floor at a sharp corner
- Loose enough to handle slightly curved real-world surfaces
- Produces planar patches suitable for Revit's parametric wall/floor primitives

**Output:** `SegmentCluster[]` أ¢â‚¬â€‌ each segment has: point indices, bounding box, centroid, dominant normal, point count. Also produces `ReducedPointSegmentAssignments` أ¢â‚¬â€‌ which segment each point belongs to.

**Visual:** Coloured point cloud where each colour = one segment

---

### SLIDE 19 أ¢â‚¬â€‌ Stage 7: PCA Feature Extraction per Segment

**Purpose:** Describe each segment with a compact set of numbers that capture its geometric character أ¢â‚¬â€‌ without requiring a neural network.

**Features computed per segment:**

| Feature | Description |
|---|---|
| `SizeX, SizeY, SizeZ` | Bounding box extents |
| `AreaM2` | Estimated surface area |
| `Planarity` | How flat the segment is (PCA eigenvalue ratio: ط®آ»أ¢â€ڑئ’/ط®آ»أ¢â€ڑظ¾) |
| `Linearity` | How elongated (ط®آ»أ¢â€ڑظ¾أ¢ث†â€™ط®آ»أ¢â€ڑâ€ڑ)/ط®آ»أ¢â€ڑظ¾ |
| `Sphericity` | How blob-like ط®آ»أ¢â€ڑئ’/ط®آ»أ¢â€ڑظ¾ |
| `Verticality` | 1 أ¢ث†â€™ |normalZ| أ¢â€ â€™ how vertical the surface is |
| `NormalX, NormalY, NormalZ` | Dominant surface normal |
| `MinZ, MaxZ` | Height range (relative to scan origin) |
| `PointCount` | Raw point density indicator |
| `MeanRGB` | Average colour (if available) |

**How it works أ¢â‚¬â€‌ plain explanation:**

Take all the points in one segment (say 500 points forming a wall patch). Ask: *in which directions do these points spread out in 3D space?*

1. **Covariance matrix** أ¢â‚¬â€‌ a 3ط£â€”3 table that captures how much the points vary in X, Y, and Z, and whether those variations move together. Think of it as a mathematical summary of the segment's "shape cloud."

2. **Eigendecomposition** أ¢â‚¬â€‌ finds the three main axes of that shape cloud (eigenvectors) and how much spread exists along each axis (eigenvalues ط®آ»أ¢â€ڑظ¾ أ¢â€°آ¥ ط®آ»أ¢â€ڑâ€ڑ أ¢â€°آ¥ ط®آ»أ¢â€ڑئ’). Concretely:
   - A **flat wall** has a lot of spread in two directions (X and Y along the wall face) and almost none perpendicular to it أ¢â€ â€™ ط®آ»أ¢â€ڑظ¾ أ¢â€°ث† ط®آ»أ¢â€ڑâ€ڑ >> ط®آ»أ¢â€ڑئ’
   - A **column or beam** has a lot of spread along its height but little in width/depth أ¢â€ â€™ ط®آ»أ¢â€ڑظ¾ >> ط®آ»أ¢â€ڑâ€ڑ أ¢â€°ث† ط®آ»أ¢â€ڑئ’
   - A **blob of clutter** has roughly equal spread in all directions أ¢â€ â€™ ط®آ»أ¢â€ڑظ¾ أ¢â€°ث† ط®آ»أ¢â€ڑâ€ڑ أ¢â€°ث† ط®آ»أ¢â€ڑئ’

3. **Ratios of eigenvalues = shape descriptors:**
   - `Planarity` = (ط®آ»أ¢â€ڑâ€ڑ أ¢ث†â€™ ط®آ»أ¢â€ڑئ’) / ط®آ»أ¢â€ڑظ¾ أ¢â‚¬â€‌ how flat/planar the surface is
   - `Linearity` = (ط®آ»أ¢â€ڑظ¾ أ¢ث†â€™ ط®آ»أ¢â€ڑâ€ڑ) / ط®آ»أ¢â€ڑظ¾ أ¢â‚¬â€‌ how elongated/linear it is
   - `Sphericity` = ط®آ»أ¢â€ڑئ’ / ط®آ»أ¢â€ڑظ¾ أ¢â‚¬â€‌ how blob-like it is
   - `Verticality` = 1 أ¢ث†â€™ |normalZ| أ¢â‚¬â€‌ derived from the eigenvector corresponding to ط®آ»أ¢â€ڑئ’, which is the surface normal

These numbers let us write rules like *"if planarity > 0.5 and the normal is nearly horizontal and area > 4mط¢آ² أ¢â€ â€™ it is a floor"* أ¢â‚¬â€‌ without any neural network. They also let us sanity-check RandLA: if RandLA says a segment is a wall but its planarity is 0.1 (very rough/unplanar), that flags a geometry plausibility mismatch and the fusion policy treats the prediction with less trust.

---

### SLIDE 20 أ¢â‚¬â€‌ Stage 8A: Geometry-Based Classification (Tier-B Rule Classifier)

**The deterministic backbone.** No neural network. Every rule is explainable and auditable.

**Classification targets:** Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter, ReviewRequired

**Key rules (from `geometric_rules.yaml`):**

**Wall rules:**
- Min height: **1.5m** (partial: 0.6m)
- Max |normalZ|: **0.20** (must be close to vertical)
- Min planarity: **0.50**

**Floor / Ceiling rules:**
- Min area: **4.0 mط¢آ²**
- Min |normalZ|: **0.85** (must be close to horizontal)
- Z-band tolerance: **0.25m** from preflight-detected floor/ceiling band

**Door panel rules:**
- Height range: **1.40m أ¢â‚¬â€œ standard door height**
- Width range: **0.60m أ¢â‚¬â€œ 1.40m**
- Max thickness: **0.35m**
- Max gap from floor: **0.20m** (must touch the floor zone)

**Window rules:**
- Width: **0.5m أ¢â‚¬â€œ 3.0m**
- Height: **0.4m أ¢â‚¬â€œ 2.0m**
- Min sill height above floor: **0.40m**
- Colour contrast min: **35.0** units (windows are typically brighter)
- Min planarity: **0.50**, max linearity: **0.50**

**Beam rules:**
- Max ceiling distance: **0.75m**
- Min length: **1.2m**, max cross-section: **0.65m**

**Column rules:**
- Min height: **1.6m**
- Span ratio أ¢â€°آ¥ **0.65** (height >> width, so it's tall and thin)

**Confidence scoring:**
- Final acceptance threshold: **أ¢â€°آ¥ 0.75**
- Low-confidence sent to review: **< 0.55**

**Visual:** Decision tree diagram showing the rule cascade

---

### SLIDE 21 أ¢â‚¬â€‌ Stage 8B: RandLA-Net Deep Learning Semantic Segmentation

**RandLA-Net** is a point cloud semantic segmentation network designed for large outdoor and indoor scenes (Hu et al., 2020).

**Why RandLA-Net?**
- Handles **very large point clouds** efficiently via random point sampling
- Uses **Local Feature Aggregation (LFA)** to capture multi-scale context
- Pre-trained on **S3DIS (Stanford 3D Indoor Scenes)** أ¢â‚¬â€‌ 13 indoor class labels
- Does not require voxelisation أ¢â€ â€™ preserves raw point geometry

**Label space used: S3DIS-13**
```
ceiling, floor, wall, beam, column, window, door,
table, chair, sofa, bookcase, board, clutter
```

**Our pipeline integration:**

```
Step 1: Export reduced scene bundle
        أ¢â€ â€™ scene.xyz (up to 120,000 points per pass)
        أ¢â€ â€™ scene.metadata.json (point count, coordinate info)
        أ¢â€ â€™ scene.rgb.csv (colour if available)

Step 2: HTTP POST to local Python worker (:8765 / /predict_randla)
        Timeout: 180 seconds

Step 3: Python worker runs RandLA inference
        أ¢â€ â€™ Returns: per-point label + confidence score

Step 4: C# validates and maps predictions back
```

**Chunking:** If the cloud exceeds 120,000 points, the pipeline sends multiple passes and merges predictions (multiblock strategy, up to 64 blocks).

**Visual:** RandLA architecture diagram showing random sampling + LFA blocks

---

### SLIDE 22 أ¢â‚¬â€‌ Stage 8B: RandLA Vote Aggregation (Point أ¢â€ â€™ Segment)

**RandLA classifies points. Our pipeline works with segments.** These must be reconciled.

**Algorithm: Segment Vote Aggregation**

```
For each segment S:
  1. Collect all reduced points that belong to S
  2. For each point أ¢â€ â€™ look up RandLA's predicted label + confidence
  3. Vote histogram: count predictions per label
  4. Winning label = label with the most votes
  5. Winning vote ratio = winning_count / total_mapped_points
  6. Coverage ratio = mapped_point_count / segment_point_count
  7. Mean confidence = average confidence score across all mapped points
```

**Acceptance thresholds:**
| Metric | Required |
|---|---|
| Coverage ratio | أ¢â€°آ¥ **0.50** (50% of segment's points must have a RandLA prediction) |
| Winning vote ratio | أ¢â€°آ¥ **0.65** (65% of mapped points must agree on one label) |
| Mean confidence | أ¢â€°آ¥ **0.60** (average per-point prediction certainty score across mapped points) |

**What is "mean confidence"?** RandLA outputs a probability score per point for its winning label أ¢â‚¬â€‌ a value from 0 to 1 indicating how certain the model is. A score of 0.9 means the model strongly believes its prediction; a score of 0.5 means it is almost guessing between two classes. The mean confidence is simply the average of these per-point scores across all the points in the segment. We require this average to be at least 0.60 to accept the model's verdict for the segment.

**Why these thresholds?** A segment with 40% coverage could be partially occluded أ¢â‚¬â€‌ the missing points can't vote, so the prediction is unreliable. A winning label with only 50% of votes means the segment is ambiguous between two classes.

**Output per segment:**
- `Status`: `accepted`, `below_threshold`, `unmappable`, `unavailable`
- `WinningLabel`, `WinningVoteRatio`, `CoverageRatio`, `MeanConfidence`
- `TopCompetingClasses` أ¢â‚¬â€‌ runner-up labels for debugging

---

### SLIDE 23 أ¢â‚¬â€‌ Stage 9: Fusion Policy (The Core Decision Engine)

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
1. Is model confident? (coverage أ¢â€°آ¥ 0.50, vote أ¢â€°آ¥ 0.65, confidence أ¢â€°آ¥ 0.60)
   AND is label a model-priority class (door/beam/column/wall/window/floor)?
   أ¢â€ â€™ Use model label (even if geometry disagrees)

2. Is model accepted AND label أ¢â€°آ  clutter AND geometry plausibility = true?
   أ¢â€ â€™ Use model label

3. Is geometry = door BUT model doesn't support door?
   أ¢â€ â€™ Downgrade to ReviewRequired
   (geometry-only door detection has high false positive rate)

4. Is geometry = beam or column BUT model doesn't support it?
   أ¢â€ â€™ Downgrade to ReviewRequired
   (structural elements need model confirmation)

5. Is geometry = window AND no nearby RandLA window evidence?
   أ¢â€ â€™ Downgrade to Clutter (isolated window fragment = false positive)

6. Is geometry = window AND nearby RandLA window anchor exists?
   أ¢â€ â€™ Keep as Window (spatial neighbourhood confirmation)

7. None of the above أ¢â€ â€™ fall back to Tier-B geometry label
```

**Soft model priority:** Even a below-threshold model vote (vote ratio أ¢â€°آ¥ 0.30) can override geometry for model-priority labels, providing the coverage and confidence minimums are met.

**Output:** `SegmentClassification` أ¢â‚¬â€‌ final label + confidence + `FusionOutcome` string + full evidence trail for every segment

---

### SLIDE 24 أ¢â‚¬â€‌ Fusion: Evidence Audit Trail

Every segment classification carries a human-readable evidence summary explaining exactly why it got its label. Three example patterns:

**Pattern A أ¢â‚¬â€‌ Model agrees with geometry and both pass thresholds:**
> *"RandLA accepted as Wall: 72% of segment points covered, 81% voted Wall, average certainty 0.74. Geometry also said Wall. Both agree أ¢â‚¬â€‌ label confirmed."*

**Pattern B أ¢â‚¬â€‌ Geometry said Door, model said otherwise:**
> *"Door rejected: geometry shape matched a door opening, but RandLA did not predict Door for this segment. Door detection without model support is unreliable أ¢â‚¬â€‌ sent to human review."*

**Pattern C أ¢â‚¬â€‌ Incomplete window detected by spatial context:**
> *"Window confirmed by neighbourhood: this segment did not directly receive a Window vote from RandLA, but a nearby segment 0.18m away did أ¢â‚¬â€‌ and the two patches share 87% vertical height overlap, consistent with a window frame and its glazing being scanned as separate patches. Confirmed as Window."*

All of this is written to `*_segment_classifications.csv` أ¢â‚¬â€‌ every element's decision is traceable after the fact.

---

### SLIDE 24B أ¢â‚¬â€‌ What Happens to "ReviewRequired" Elements?

`ReviewRequired` is not a failure state. It is the system honestly saying: *"I don't have enough evidence to make this decision confidently أ¢â‚¬â€‌ a human should look at this."*

**How ReviewRequired elements enter the queue:**
- Geometry rule confidence < **0.55** (too weak for deterministic acceptance)
- Geometry said Door but RandLA did not confirm أ¢â€ â€™ downgraded to ReviewRequired
- Geometry said Beam or Column but model did not support أ¢â€ â€™ downgraded
- LLM review pass explicitly routes candidate to `review` with a stated reason

**What the LLM does with ReviewRequired elements (Feature 016):**
The LLM receives all sub-threshold candidates and resolves what it can confidently decide. A typical room produces 20أ¢â‚¬â€œ30 sub-threshold elements. After the LLM pass, only 3أ¢â‚¬â€œ7 genuinely ambiguous ones surface to the human review queue أ¢â‚¬â€‌ the rest are auto-approved or auto-ignored with a reason string logged in the action plan.

**The user's choices per ReviewRequired element in the Studio UI:**
- أ¢إ“â€¦ **Approve** أ¢â‚¬â€‌ "yes, this is what it looks like, draw it"
- أ¢â€Œإ’ **Reject** أ¢â‚¬â€‌ "this is noise or clutter, discard it"
- أ¢إ“عˆأ¯آ¸عˆ **Override category** أ¢â‚¬â€‌ "the system said Wall but it's actually a Column"

**The gate:** Only after all ReviewRequired items are resolved (approved, rejected, or overridden) does the **Draw** button become active. The LLM reduces the queue; the human closes it. Nothing is drawn into Revit without the user's explicit final approval.

**Visual:** Screenshot of the BIM Review table with a ReviewRequired row highlighted, showing the approve/reject/override options.

---

### SLIDE 25 أ¢â‚¬â€‌ Stage 10: BIM Export

**Pipeline writes four artifact types:**

| Artifact | Content |
|---|---|
| `*_segment_classifications.csv` | Full per-segment classification table |
| `*_semantic_labels.xyz` | Coloured point cloud (colour = class) |
| `*_bim_handoff.json` | Geometry coordinates + classification for each candidate |
| `*_ai_revit_review.json` | **Compact handoff** for AI sidecar أ¢â‚¬â€‌ controlled schema, no raw coordinates exposed to LLM |

**The compact handoff principle:**
- The raw pipeline JSON is too implementation-heavy for an LLM to reason about safely
- `ai_revit_review.json` contains only: candidate ID, category, confidence, classification source, approximate dimension, point count, geometry-inferred flag, executable geometry flag
- Coordinates, profiles, and Revit parameters are **never in the LLM input** أ¢â‚¬â€‌ they are looked up deterministically by the sidecar after the LLM decides

**Why not IFC?** IFC (Industry Foundation Classes) is the open standard for BIM interchange and the obvious choice for a portable export format. We implemented it and retired it. The reasons were practical: element relationships (e.g., wall-to-floor connection, door-in-wall) were difficult to maintain correctly at export time; the exporter produced unnecessary structural scaffolding elements that cluttered the output; and the resulting file required significant manual cleanup in IFC viewers before it was usable. Revit native element creation via the add-in consistently produced clean, immediately usable results without any of these artefacts.

**Visual:** File tree showing all output artifacts

---

### SLIDE 26 أ¢â‚¬â€‌ Stage 11: AI Sidecar أ¢â‚¬â€‌ From Compact Handoff to LLM Input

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
أ¢â€ â€™ retrieves: start point, end point, height, offset, thickness
أ¢â€ â€™ validates: coordinate transform allowed, schema valid
أ¢â€ â€™ writes: ai_revit_action_plan.json with full Revit parameters
```

**Why this matters:** The LLM cannot hallucinate geometry. Even if it returns a confident but wrong decision, the worst outcome is a review flag أ¢â‚¬â€‌ not a coordinate error drawn into Revit.

---

### SLIDE 26B أ¢â‚¬â€‌ What is Ollama? Local LLM Inference Without the Cloud

Most LLM applications (ChatGPT, Copilot, Claude) run on remote servers. Your data leaves your machine. You need an internet connection. You pay per API call.

**Ollama solves this:**
- Downloads open-weight model files (Gemma 4, Qwen3) and serves them locally via a standard HTTP API on `http://127.0.0.1:11434`
- Our sidecar calls this port exactly as if it were calling OpenAI أ¢â‚¬â€‌ but nothing leaves the machine
- No account, no API key, no subscription, no data governance risk

**Why this matters for AEC / construction:**
- Scan data contains confidential project information (building layouts, client sites, structural detail)
- Firms subject to data governance policies cannot send floor plan data to cloud AI services
- Local inference eliminates all data sovereignty risk أ¢â‚¬â€‌ the model runs on the user's own GPU/CPU

**What Ollama does in our pipeline:**

```
Sidecar sends candidate list أ¢â€ â€™ Ollama (local, port 11434)
                                       أ¢â€ â€œ
                             Gemma4:12b-it-QAT loaded in GPU/CPU RAM
                                       أ¢â€ â€œ
                             Model generates action plan JSON
                                       أ¢â€ â€œ
                             Response returned to sidecar
                             (data never leaves the machine)
```

**Hardware:** ~10GB VRAM for gemma4:12b-QAT, ~9GB for qwen3:8b. Both run on a modern gaming GPU or a high-RAM CPU. VRAM is detected automatically أ¢â‚¬â€‌ fallback is selected transparently.

---

### SLIDE 27 أ¢â‚¬â€‌ Stage 12: The LLM Models (3-Model Strategy)

**Model 1: gemma4:12b-it-qat** (Primary Planning Model)
- Used for: Revit action planning, element classification review
- **Quantisation أ¢â‚¬â€‌ plain explanation:** A neural network normally stores each number in its weights using 32 bits of precision. Quantisation compresses these to 8 or 4 bits, shrinking the model's memory footprint by 4أ¢â‚¬â€œ8ط£â€”. The risk is losing reasoning accuracy in the compression. *QAT (Quantisation-Aware Training)* avoids this by training the model while already simulating lower precision أ¢â‚¬â€‌ so the model "learns" to be robust to compression rather than being compressed after the fact. The result is a model that fits comfortably on a consumer GPU (or even a high-RAM CPU) while retaining nearly the same quality as the full-precision version.
- Context: receives batch of 8 candidates at a time
- Timeout: **45 seconds** per planning pass
- Output token budget: **8,192 tokens** (sufficient for 40 candidates with headroom)

**Model 2: qwen3:8b** (Planning Fallback)
- Activated when: gemma4 is unavailable, times out, or returns invalid JSON
- Full planning pass retry with 15-second additional window
- Auto-selected by VRAM detection أ¢â‚¬â€‌ lower VRAM threshold triggers earlier fallback

**Model 3: RandLA-Net** (Point-level Semantic Understanding)
- Role: produces the per-point label evidence that the fusion policy relies on
- Not an LLM أ¢â‚¬â€‌ a convolutional graph neural network
- Pre-trained on Stanford S3DIS dataset (13 indoor classes)
- Runs locally on CPU or GPU via the Python worker

**VRAM-aware selection logic:**
```python
MODEL_PRIORITY = [
    ("gemma4:12b-it-qat", 10_000 MiB threshold),
    ("qwen3:8b",          9_000 MiB threshold),
]
```
If available VRAM < threshold أ¢â€ â€™ skip to next model.

**Fallback chain for unavailable Ollama:**
أ¢â€ â€™ All candidates route to `review` for human decision (zero AI, zero crash)

---

### SLIDE 28 أ¢â‚¬â€‌ Stage 13: LLM Functions أ¢â‚¬â€‌ What the Model Actually Does

**Function 1: Element Review & Auto-Approval**

- Receives: candidate category, confidence, classification source (randla/tier_b/fusion), approximate dimension, point count, geometry-inferred flag
- Decides: `create_wall` / `create_floor` / `create_ceiling` / `merge_wall_fragments` / `ignore` / `review`
- **Why `merge_wall_fragments`?** Region-growing splits at sharp corners, occlusion gaps, and paint/material changes أ¢â‚¬â€‌ so one physical wall often produces two or three separate segments. The LLM identifies groups of wall candidates that are collinear and contiguous (same plane, abutting bounding boxes) and emits a single `merge_wall_fragments` action instead of multiple `create_wall` actions. The sidecar then produces one Revit wall spanning the combined footprint, avoiding duplicate overlapping walls in the model.
- Auto-approves when confidence أ¢â€°آ¥ **0.80** (non-inferred geometry)
- Higher bar for inferred geometry: confidence أ¢â€°آ¥ **0.90**
- Every auto-approved action is tagged with the LLM's reason string and confidence in the action plan JSON أ¢â‚¬â€‌ **fully auditable**

**Minimum plausible dimension sanity checks (hardcoded in prompt):**
- Wall < **0.5m** long أ¢â€ â€™ flagged for `review` or `ignore`
- Floor/ceiling < **0.5mط¢آ²** أ¢â€ â€™ flagged
- Elements below minimum thresholds with no spatial scalar data أ¢â€ â€™ explicitly noted in prompt

**Function 2: Natural Language Chat (Scan-to-BIM Q&A)**

Users can type in the UI: *"What's the difference between a wall candidate and a confirmed wall?"* or *"Why was segment 42 downgraded?"*

The LLM responds with scan-to-BIM-specific knowledge. Out-of-scope questions (cooking, politics) are actively rejected with a redirect to pipeline work.

**Function 3: Processing Constraint Injection**

User types: *"Process this room but ignore structural elements"*

The sidecar detects exclusion keywords أ¢â€ â€™ sets `excluded_categories: [Column, Beam]` أ¢â€ â€™ pipeline and action plan respect this constraint throughout.

Supported constraint keywords: `ignore/disregard/exclude` + category names (walls, floors, ceilings, doors, windows, columns, beams, hvac)

---

### SLIDE 29 أ¢â‚¬â€‌ Stage 14: Sidecar Validation & Safety Gates

**Before any action plan is written:**

1. **Schema validation:** LLM output parsed as `AiDecisionPlan` (Pydantic model) أ¢â‚¬â€‌ invalid JSON أ¢â€ â€™ retry or fallback
2. **Source ID validation:** Every `source_id` in the LLM response must exist in the input candidates أ¢â‚¬â€‌ unknown IDs discarded, affected candidate routed to `review`
3. **Completeness check:** Every input candidate must have a corresponding decision أ¢â‚¬â€‌ missing ones auto-routed to `review`
4. **Truncation detection:** If LLM response JSON is incomplete (mid-stream truncation) أ¢â€ â€™ all unresolved candidates أ¢â€ â€™ `review`
5. **Timeout enforcement:** 60-second hard limit for the full review pass أ¢â‚¬â€‌ breach أ¢â€ â€™ partial results flushed, remainder أ¢â€ â€™ `review`

**Deterministic bypass (strong candidates):**
- Segments classified as `strong_wall_candidate`, `strong_floor_candidate`, `strong_ceiling_candidate` by geometry bypass the LLM entirely أ¢â€ â€™ auto-approved to `create_*` without review
- This path is 100% deterministic and unaffected by LLM availability

**Topology normalisation (`execution/room_shell_topology.py`):**
- Validates that the action plan has at least one floor and one ceiling candidate
- Normalises coordinate frames for Revit

---

### SLIDE 30 أ¢â‚¬â€‌ Stage 15: Revit Add-In Architecture

**Why a Revit add-in and not just an API?**

Revit is a document-based CAD application with a strict rule: **only one thread can modify the Revit model at a time, and it must be the main Revit thread.** This is similar to how a database requires you to be inside a transaction before writing data أ¢â‚¬â€‌ Revit calls this a *Transaction*, and it must open and close on the main application thread.

A web browser (our React UI running inside WebView2) runs in a completely separate process. If the browser tried to call Revit's API directly أ¢â‚¬â€‌ for example, "create a wall here" أ¢â‚¬â€‌ Revit would immediately throw an exception because the call comes from the wrong thread and outside a transaction.

The solution Revit provides is the **ExternalEvent**: a queue mechanism where your code says *"when Revit is idle and ready, run this function on the main thread."* The add-in owns this queue. When the user clicks Draw in the browser, the message goes to the WPF host (not straight to Revit), the WPF host queues the draw request, raises the ExternalEvent, and Revit executes the actual element creation safely on its own schedule.

This is not a technicality أ¢â‚¬â€‌ it is the fundamental safety boundary that prevents the browser UI from ever crashing Revit or corrupting an open document.

**Component stack:**

```
Revit 2024 Ribbon أ¢â€ â€™ opens WPF window (one reusable modeless instance)
        أ¢â€ â€œ
  WPF Host Shell (net48)
  أ¢â€‌إ“أ¢â€‌â‚¬أ¢â€‌â‚¬ WebView2 (embeds React Studio UI)
  أ¢â€‌إ“أ¢â€‌â‚¬أ¢â€‌â‚¬ Draw request queue (prevents duplicate concurrent draws)
  أ¢â€‌إ“أ¢â€‌â‚¬أ¢â€‌â‚¬ ExternalEvent (Revit's async trigger mechanism)
  أ¢â€‌â€‌أ¢â€‌â‚¬أ¢â€‌â‚¬ Service supervision (PointCloudPipeline.Api, Ollama sidecar)
        أ¢â€ â€œ
  WebView2 message: "draw_action_plan" (one allowed message type)
        أ¢â€ â€œ
  WPF validates provenance أ¢â€ â€™ queues request أ¢â€ â€™ raises ExternalEvent
        أ¢â€ â€œ
  IExternalEventHandler.Execute() runs on Revit main thread:
  أ¢â€‌إ“أ¢â€‌â‚¬أ¢â€‌â‚¬ Re-validates: active document, action plan bytes unchanged,
  أ¢â€‌â€ڑ   required approvals resolved, coordinate transform allowed,
  أ¢â€‌â€ڑ   schema version valid, execution identity not duplicate/stale
  أ¢â€‌â€‌أ¢â€‌â‚¬أ¢â€‌â‚¬ Revit Transaction:
      create Wall, Floor, Ceiling, Door/Window, Column/Beam
```

**What only goes through WPF (not API):** The single `draw_action_plan` message أ¢â‚¬â€‌ the final "draw to Revit" trigger

**Everything else** (upload, process, poll status, AI chat, artifact review) goes through `PointCloudPipeline.Api` (:5055) أ¢â‚¬â€‌ keeping the browser UI decoupled from Revit execution

**Execution result feedback (`revit_execution_result.json`):**
After the Revit ExternalEvent handler runs, it writes a `revit_execution_result.json` artifact back to the job output directory. This file records: which elements were created successfully (by Revit element ID), which failed (with the Revit exception message), and whether the transaction committed. The React UI polls for this artifact after the Draw button is pressed and surfaces a per-element status report أ¢â‚¬â€‌ so the user can see exactly what was drawn and why anything failed, without switching to the Revit model immediately.

---

### SLIDE 30B أ¢â‚¬â€‌ The Last Mile: From Geometry Segment to Revit Element

The LLM says `create_wall` for segment 042. But Revit doesn't know what that means أ¢â‚¬â€‌ it needs precise numeric parameters. This translation is the last mile.

**What Revit needs to create a Wall:**

| Revit Parameter | Source |
|---|---|
| Start point (X, Y) | Segment bounding box footprint أ¢â‚¬â€‌ longest axis endpoints |
| End point (X, Y) | Same |
| Base constraint (floor level) | Z-band from preflight report |
| Height | MaxZ أ¢ث†â€™ MinZ of segment |
| Wall type | Default structural wall family |

**What Revit needs to create a Floor / Ceiling:**

| Revit Parameter | Source |
|---|---|
| Boundary polygon | Segment XY footprint convex hull |
| Level | Z-band from preflight |
| Offset | Mean Z of segment |

**How this is prepared:**

1. `bim_handoff.json` contains pre-computed Revit-ready geometry for every candidate (start/end/height/offset/thickness) أ¢â‚¬â€‌ computed by the C# pipeline **before** the LLM ever runs
2. After the LLM says `create_wall` for segment 042, the sidecar looks up segment 042's pre-computed geometry in `bim_handoff.json`
3. This geometry is attached to the action plan and passed to the Revit add-in
4. The add-in opens a Revit Transaction and calls the Revit API with these exact parameters

**The LLM never computes or modifies geometry.** It only decides *whether* to draw. The *how* is always deterministic, pre-computed, and validated.

---

### SLIDE 31 أ¢â‚¬â€‌ Stage 16: The React Studio UI (SaaS Potential)

**Built with:** React 19, TypeScript, Vite, Three.js, Tailwind

**User workflow in the UI:**
1. **Import** أ¢â‚¬â€‌ drag/drop .xyz or .e57 file
2. **Preview** أ¢â‚¬â€‌ Three.js point cloud viewer (immediate for .xyz; async E57أ¢â€ â€™XYZ conversion for .e57)
3. **Process** أ¢â‚¬â€‌ triggers full pipeline via API, polls job status
4. **Review** أ¢â‚¬â€‌ Raw / Segmented / Classified view tabs; BIM table with per-element decisions
5. **AI Chat** أ¢â‚¬â€‌ natural language Q&A and constraint injection
6. **Approve** أ¢â‚¬â€‌ confirm the reviewed action plan
7. **Draw** أ¢â‚¬â€‌ single button sends `draw_action_plan` message to Revit via WebView2

**SaaS-ready design:**
- The full UI runs in a browser أ¢â‚¬â€‌ WebView2 is just a host
- The same UI works standalone in a web browser pointed at the API
- CORS configuration (`localhost:5173أ¢â‚¬â€œ5199`) allows local dev access
- API authentication: X-Api-Key header أ¢â€ â€™ can be extended to multi-tenant token auth
- The Revit add-in is just one possible "draw backend" أ¢â‚¬â€‌ the pipeline and UI are fully decoupled from it

**Visual:** Screenshot of the Studio UI with labelled panels

---

### SLIDE 31B أ¢â‚¬â€‌ The Three Progressive View Modes

The Studio UI presents the same scan in three increasingly interpreted layers. Switching between them is one of the most intuitive demonstrations of what the pipeline actually does.

**View 1: Raw**
- The original uploaded point cloud, coloured by scanner intensity or RGB
- What the scan looks like before any processing
- Shows the scale, density, and physical structure of the capture

**View 2: Segmented**
- Every point is coloured by which geometric segment it belongs to أ¢â‚¬â€‌ each colour = one surface patch produced by region-growing
- You can see: how region-growing decomposed the room into planar patches; where wall meets floor at segment boundaries; where occlusion or a wall corner broke a single surface into multiple fragments
- No AI involved أ¢â‚¬â€‌ this is purely geometric

**View 3: Classified (Semantic)**
- Every point is coloured by its final classification label: Wall = one colour, Floor = another, Ceiling = another, Door/Window = distinct colours, ReviewRequired = highlighted warning colour
- This is the pipeline's semantic interpretation of the room

**Why this progression matters:**
- Raw أ¢â€ â€™ Segmented demonstrates that geometry decomposition happens *before* any machine learning
- Segmented أ¢â€ â€™ Classified demonstrates that semantic labels are *layered on top of* geometric patches أ¢â‚¬â€‌ not replacing them
- A committee member watching this transition immediately understands: this is not a black box. Every decision traces back to a geometric patch, which traces back to the original scan.

**Visual:** Animated tab switch between the three views of the same room scan, or a side-by-side comparison screenshot.

---

### SLIDE 32 أ¢â‚¬â€‌ End-to-End Summary (One-Slide Recap)

```
.xyz / .e57 أ¢â€ â€™ Read أ¢â€ â€™ Downsample (voxel 2cm) أ¢â€ â€™ Preflight (Z-bands)
           أ¢â€ â€™ Normals (K=14 KNN-PCA) أ¢â€ â€™ DBSCAN noise (ط®آµ=0.12m)
           أ¢â€ â€™ Region-Growing (K=18, 2ط¢آ°, min 30pts)
           أ¢â€ â€™ PCA descriptors per segment
           أ¢â€ â€™ Geometry rules (wallأ¢â€°آ¥1.5m, floorأ¢â€°آ¥4mط¢آ², confidenceأ¢â€°آ¥0.75)
           أ¢â€ â€™ RandLA-Net (S3DIS-13, 120k pts/pass, 3 votes)
               coverageأ¢â€°آ¥50%, voteأ¢â€°آ¥65%, confidenceأ¢â€°آ¥60%
           أ¢â€ â€™ Fusion Policy (geometry + model priority rules)
           أ¢â€ â€™ BIM handoff JSON (compact, no coordinates in LLM)
           أ¢â€ â€™ Sidecar: gemma4:12b أ¢â€ â€™ qwen3:8b fallback
               auto-approveأ¢â€°آ¥0.80, 60s timeout, 8192 output tokens
           أ¢â€ â€™ Revit ExternalEvent أ¢â€ â€™ validated transaction
           أ¢â€ â€™ Native Revit walls / floors / ceilings / openings
```

**Processing time (typical room, ~10kأ¢â‚¬â€œ50k pts):**
- Preprocessing + segmentation: seconds
- RandLA inference: 30أ¢â‚¬â€œ180 seconds (GPU/CPU dependent)
- LLM planning: 20أ¢â‚¬â€œ60 seconds
- Revit draw: ~2 seconds

---

---

# SECTION 7 أ¢â‚¬â€‌ DEMO

---

### SLIDE 33 أ¢â‚¬â€‌ Demo

**Suggested demo flow:**
1. Open Scan-To-BIM Studio in Revit
2. Import a real room .e57 scan أ¢â€ â€™ show E57أ¢â€ â€™XYZ preview conversion
3. Click Process أ¢â€ â€™ watch pipeline progress in UI
4. Switch to Classified view أ¢â€ â€™ point cloud coloured by semantic class
5. Type in chat: *"ignore structural elements for this room"*
6. Review the BIM table أ¢â‚¬â€‌ confirm auto-approved elements, manually resolve one ReviewRequired item
7. Click Draw أ¢â€ â€™ Revit creates native walls, floor, ceiling
8. Show the Revit model and compare to point cloud overlay

**Backup:** Pre-recorded video of full flow (use if live demo fails)

---

---

# SECTION 8 أ¢â‚¬â€‌ ROOM FOR EXPANSION

---

### SLIDE 34 أ¢â‚¬â€‌ Current Limitations

**Scan quality dependency:**
> *"In real-world scenarios, building point clouds are often incomplete due to factors such as the limitations of scanning technology, human error and environmental conditions like lighting, occlusion, and material reflectivity."*

- Partially scanned rooms (missing walls, heavy occlusion) reduce geometric segmentation quality
- RandLA predictions are unreliable on very sparse or noisy scans

**Single-room scope:**
- Current pipeline processes one room at a time
- Multi-room batch processing, registration across rooms, and building-level coordination are not yet implemented

**RandLA training data:**
- Pre-trained on S3DIS أ¢â‚¬â€‌ a US academic indoor dataset
- May not generalise to all architectural styles (Middle Eastern construction, industrial spaces, heritage buildings)

**LLM reasoning limits:**
- The LLM cannot see coordinates أ¢â‚¬â€‌ it reasons only from scalar signals
- Truly ambiguous geometry requires human review regardless

**Scope boundary أ¢â‚¬â€‌ what this system does not cover:**
- MEP (Mechanical, Electrical, Plumbing) systems are out of scope
- Duct work, piping, electrical conduits, and service installations are not classified or exported
- The pipeline focuses exclusively on the structural envelope: walls, floors, ceilings, doors, windows, columns, beams

---

### SLIDE 35 أ¢â‚¬â€‌ Future Research Directions

**1. Joint dataset training for better generalisation:**

> *"Training on a joint dataset prevents the model from over-fitting to the data and sensor used in one dataset. To further improve generalisation, additional data augmentation techniques were used, such as removing color information to simulate scans from grayscale 3D sensors."*
> — (Chamseddine et al., 2026)

Our RandLA worker currently uses a single S3DIS checkpoint. Training on a joint dataset (S3DIS + ScanNet + ArKitScenes + domain-specific Middle Eastern building data) would significantly improve cross-scanner and cross-architecture generalisation.

**2. Multi-room registration pipeline**
- Register adjacent room scans via ICP or feature matching
- Build a full-floor BIM in one pipeline run

**3. LLM-driven geometry reasoning with spatial context (Feature 016)**
- Current LLM sees only scalar signals أ¢â‚¬â€‌ dimension, confidence, source
- Future: provide spatial topology signals (which walls are adjacent, is there a room boundary) for richer reasoning
- Extend output token budget incrementally as candidate count grows

**4. Cloud deployment of the pipeline API**
- Current design is fully local
- API authentication is already key-based أ¢â‚¬â€‌ ready for multi-tenant cloud hosting
- Revit add-in becomes a thin draw client; processing happens on a cloud backend

**5. Mobile capture integration**
- iPad/iPhone LiDAR produces .e57 via apps like Polycam, Matterport, or FARO Scene
- Pipeline already supports .e57 natively أ¢â‚¬â€‌ low barrier to mobile scan workflow

---

### SLIDE 36 أ¢â‚¬â€‌ Research Context & Positioning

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

### SLIDE 37 أ¢â‚¬â€‌ Conclusion: What We Built and What We Proved

**What we built:**

A complete, production-ready Scan-to-BIM system that takes a raw indoor point cloud file and produces native Revit building elements أ¢â‚¬â€‌ with no manual modelling, no cloud dependency, and no specialist required beyond operating the software.

**The three technical contributions:**

1. **A cascaded hybrid classification pipeline** أ¢â‚¬â€‌ deterministic geometric rules (explainable, no training data, auditable) fused with RandLA-Net deep learning (trained on S3DIS-13) via a per-segment vote aggregation and fusion policy that neither source can unilaterally override.

2. **A safety-first LLM integration pattern** أ¢â‚¬â€‌ the LLM sees only abstract scalar signals, never coordinates. Geometry is hydrated deterministically after the LLM decides. The model can be wrong; the worst outcome is a review flag, never a corrupt Revit model.

3. **A SaaS-extensible Revit add-in** أ¢â‚¬â€‌ a React/WebView2 UI that works both inside Revit and as a standalone web application, with clean separation between processing (ASP.NET API), AI reasoning (Python sidecar), and Revit execution (ExternalEvent-gated transaction).

**What the system achieves today:**
- Processes a single room scan from raw file to reviewed, draw-ready Revit model in under 5 minutes
- Reduces the human review queue from 20أ¢â‚¬â€œ30 elements to typically 3أ¢â‚¬â€œ7 genuinely ambiguous items per room
- Runs fully locally أ¢â‚¬â€‌ no cloud account, no data leaves the machine, no per-job API cost

**The core insight:**

Neither geometric rules nor deep learning alone is sufficient for real-world indoor scans. The value is in the fusion أ¢â‚¬â€‌ using geometry to validate the model, using the model to correct geometry, and using a bounded LLM to handle the residual ambiguity that neither can resolve alone.

---

---

# APPENDIX أ¢â‚¬â€‌ KEY THRESHOLDS REFERENCE CARD

*(For Q&A or backup slide)*

| Parameter | Value | Role |
|---|---|---|
| Voxel size (downsampling) | 0.02m | Density normalisation |
| Min point distance | 0.025m | Post-downsample spacing |
| SOR K-neighbours | 20 | Statistical outlier removal |
| SOR std dev multiplier | 2.0ط¯ئ’ | Outlier rejection threshold |
| DBSCAN ط®آµ | 0.12m | Noise cluster radius |
| DBSCAN min points | 4 | Minimum cluster density |
| Normal estimation K | 14 | KNN neighbourhood for surface normals |
| Region-growing K | 18 | Segment seed neighbours |
| Region-growing angle | 2.0ط¢آ° | Normal coherence threshold |
| Min segment size | 30 pts | Noise segment rejection |
| Curvature threshold | 0.03 | Region-growing smoothness gate |
| RandLA max pts/pass | 120,000 | Memory-safe chunk size |
| RandLA coverage min | 0.50 | % of segment points mapped |
| RandLA vote ratio min | 0.65 | % of mapped points agreeing |
| RandLA mean confidence min | 0.60 | Average softmax score |
| Geometry confidence accept | أ¢â€°آ¥ 0.75 | Tier-B final acceptance |
| Geometry low-confidence | < 0.55 | Sent to ReviewRequired |
| Wall min height | 1.5m | Geometric rule |
| Floor/ceiling min area | 4.0 mط¢آ² | Geometric rule |
| Door min height | 1.40m | Geometric rule |
| Window min sill | 0.40m | Geometric rule |
| LLM auto-approve | أ¢â€°آ¥ 0.80 confidence | gemma4 planning |
| LLM inferred auto-approve | أ¢â€°آ¥ 0.90 confidence | Higher bar for inferred geometry |
| LLM output token budget | 8,192 | Supports 40 candidates + headroom |
| LLM planning timeout | 60s | Full review pass hard limit |
| Primary model timeout | 45s | gemma4 per-pass timeout |
| Soft model priority vote ratio | أ¢â€°آ¥ 0.30 | Fusion: model overrides geometry |

---

## References

Chamseddine, M., Kaufmann, F., Schellen, M., Glock, C., Stricker, D. and Rambach, J. (2026) 'BIMStruct3D: A fully automated hybrid learning Scan-to-BIM pipeline with integrated topology refinement', *Computing in Construction. European Conference on Computing in Construction (EC3-2026)*. Available at: https://arxiv.org/abs/2604.24311 (Accessed: 15 June 2026).

Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117. Available at: https://openaccess.thecvf.com/content_CVPR_2020/html/Hu_RandLA-Net_Efficient_Semantic_Segmentation_of_Large-Scale_Point_Clouds_CVPR_2020_paper.html (Accessed: 15 June 2026).

You, K., Chen, K. and Xue, F. (2026) 'Automated scan-to-BIM for construction digital transformation: Conceptual framework, processing methods and best-practice guidelines', *Automation in Construction*, 182, p. 106755. Available at: https://doi.org/10.1016/j.autcon.2025.106755 (Accessed: 15 June 2026).
