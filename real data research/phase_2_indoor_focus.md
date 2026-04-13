# Phase 2: Indoor-Only Dataset Focus & Formatted Table

> **Goal:** Filter to indoor datasets only, format them properly, and assess which are most useful for testing the PCO algorithm.
> 
> **References:** This phase builds directly on [Phase 1: Foundational Dataset Survey](./phase_1_dataset_survey.md). All 26 datasets from Phase 1 were reviewed; only indoor-environment datasets are included below.

---

## Prompt 2.1 — Indoor Dataset Table (Formatted)

The following table contains **only indoor environment datasets**, formatted from the user's original Point 6 data and enriched with findings from Phase 1. Outdoor-only datasets (SemanticKITTI, Semantic3D, Paris-Lille-3D, BioDiv-3DTrees, UNS Geo, Oakland, Paris-rue-Madame, IQmulus, Toronto-3D) and synthetic object datasets (ModelNet, ShapeNet) have been excluded.

### Indoor Point Cloud Datasets — Formatted Reference Table

| # | Name | Env | Classes | Extent | Points (M) | Intensity | 3D Model | Sensor | Format | Semantic Labels? | Access |
|---|------|-----|---------|--------|-------------|-----------|----------|--------|--------|------------------|--------|
| 1 | **S3DIS** (Armeni et al., 2016) | Indoor | 13 | 6,020 m² | 215 | ❌ | ❌ | Camera (Matterport) | TXT/ASCII (XYZ+RGB+Label), HDF5 | ✅ Yes | Application required (Stanford) — **User already applied** |
| 2 | **ScanNet** (Dai et al., 2017) | Indoor | 20 | 78,595 m² | 242 | ❌ | ❌ | RGB-D (Structure.io) | PLY (meshes), PNG (frames), semantic per-vertex | ✅ Yes | Terms of Use agreement |
| 3 | **ScanNet200** (Rozenberszki et al., 2022) | Indoor | 200 | 78,595 m² | 242 | ❌ | ❌ | RGB-D (Structure.io) | Same as ScanNet + extended label mappings | ✅ Yes | Same as ScanNet |
| 4 | **ScanNet++** (Yeshwanth et al., 2023) | Indoor | 1,000+ | 15,000 m² | 20+ | ❌ | ❌ | TLS (Faro Focus) + DSLR + iPhone LiDAR | PLY, multi-modal | ✅ Yes | Application + token required (TUM) |
| 5 | **LiDAR-Net** (Guo et al., 2024) | Indoor | 24 | 30,000 m² | 3,600 | ❌ | ❌ | MLS | 8-column files (XYZ+RGB+Semantic+Instance) | ✅ Yes | Public download (njumeta.com) |
| 6 | **Matterport3D** (Chang et al., 2017) | Indoor | 40 | 219,399 m² | — | ❌ | ❌ | Camera (Matterport Pro 3D) | OBJ (meshes), RGB+Depth, annotations | ✅ Yes | Academic license, Terms of Use |
| 7 | **3DSES Gold** (Mérigeaux et al., 2023) | Indoor | 18 | 101 m² | 65 | ✅ | ✅ | TLS | NPY (NumPy arrays, 9 columns) | ✅ Yes | CC BY 4.0 — **Free download** (Zenodo) |
| 8 | **3DSES Silver** (Mérigeaux et al., 2023) | Indoor | 12 | 304 m² | 216 | ✅ | ✅ | TLS | NPY (NumPy arrays, 9 columns) | ✅ Yes | CC BY 4.0 — **Free download** (Zenodo) |
| 9 | **3DSES Bronze** (Mérigeaux et al., 2023) | Indoor | 12 | 427 m² | 413 | ✅ | ✅ | TLS | NPY (NumPy arrays) | ✅ (pseudo-labels, >95% accuracy) | CC BY 4.0 — **Free download** (Zenodo) |
| 10 | **Indoor Modelling / ISPRS** (Khoshelham et al., 2017) | Indoor | — (geometric eval) | 2,824 m² | 127 | ✅ | ✅ (reference 3D models) | 5 sensors (multi-sensor) | Various | ❌ No semantic point labels | Public (ISPRS website) |
| 11 | **Craslab / INESC TEC** (Abreu et al., 2023) | Indoor | 33 | 417 m² | 584 | ✅ | ✅ (IFC BIM model) | TLS (Leica BLK 360 G2) | ASCII TXT (X,Y,Z,R,G,B,Intensity,Label) | ✅ Yes | CC BY 4.0 — **Free download** (Zenodo 7948116) |
| 12 | **InLUT3D** (Kowalczyk et al., 2023) | Indoor | 18 | 321 scans | High | ❌ | ❌ | TLS (Leica BLK 360) | PTS/ASCII (X,Y,Z,R,G,B,Category,Instance) | ✅ Yes | Open download (Zenodo 12804009) |

> [!NOTE]
> **Clarification on Craslab vs. Phase 1:** In Phase 1, Craslab was initially assessed as having "no semantic labels" based on early literature. However, the **annotated version** (`craslabannotated.zip` on Zenodo 7948116) DOES contain 33 semantic classes including ceiling, floor, wall, door, window, and furniture. The PCO project's Pipeline Reference Guide already identifies this as the **primary dataset**. Phase 2 corrects this assessment.

---

### Key Observations from the Indoor Table

1. **Sensor distribution:** 4 datasets use TLS (3DSES x3, Craslab), 2 use camera/RGB-D (ScanNet, S3DIS), 1 uses MLS (LiDAR-Net), 1 uses multi-sensor (ISPRS). TLS datasets are most relevant to real-world Scan-to-BIM workflows.

2. **Datasets with paired BIM/CAD models:** 3DSES (all tiers) and Craslab both include reference 3D models — critical for Scan-vs-BIM evaluation.

3. **Scale vs. quality trade-off:**
   - **Largest:** LiDAR-Net (30,000 m², 3.6B points) — best for training deep learning models
   - **Highest quality:** ScanNet++ (sub-millimeter TLS) — best for geometric precision testing
   - **Best BIM match:** 3DSES + Craslab — include BIM reference models

4. **Immediate availability:** 3DSES and Craslab are freely downloadable under CC BY 4.0. No application process needed.

---

## Prompt 2.2 — Test Dataset Recommendation

### Assessment Criteria

For selecting the best test dataset for the PCO algorithm, we evaluate against four factors:

| Criterion | Weight | Why it matters |
|-----------|--------|----------------|
| **Data format compatibility** | Critical | Must be readable by the current C#/Python pipeline without major refactoring |
| **Availability & licensing** | Critical | Must be downloadable now, not gated behind lengthy approval |
| **BIM / Scan-to-BIM relevance** | High | Must contain structural elements (walls, floors, ceilings, doors, windows) with labels |
| **Paired BIM model** | High | Enables Scan-vs-BIM comparison and geometric accuracy evaluation |

---

### Recommendation Matrix

| Dataset | Format Compat. | Available Now? | BIM Labels? | Paired BIM? | **Verdict** |
|---------|---------------|----------------|-------------|-------------|-------------|
| **Craslab (Zenodo 7948116)** | ✅ ASCII TXT — directly compatible with current `extract_segments.py` | ✅ Yes, CC BY 4.0 | ✅ 33 classes inc. wall, floor, ceiling | ✅ IFC model included | ⭐ **PRIMARY — Use Now** |
| **3DSES Gold** | ⚠️ NPY format — requires Python `numpy.load()`, not native to C# pipeline | ✅ Yes, CC BY 4.0 | ✅ 18 classes | ✅ CAD model included | ⭐ **SECONDARY — High value but needs format bridge** |
| **InLUT3D** | ✅ PTS/ASCII — compatible with minor adjustment | ✅ Yes, Open | ✅ 18 classes | ❌ No BIM model | ⭐ **SECONDARY — High value for HVAC items (radiator, lighting)** |
| **3DSES Silver/Bronze** | ⚠️ NPY format | ✅ Yes, CC BY 4.0 | ✅ 12 classes | ✅ CAD model included | 🔶 **Training data** — use for model training, not pipeline testing |
| **S3DIS** | ✅ TXT/ASCII — compatible | ⏳ Pending approval | ✅ 13 classes | ❌ No BIM model | 🔶 **Use when approved** — excellent structural labels |
| **ScanNet / ScanNet200** | ⚠️ PLY meshes — needs conversion | ⏳ Needs application | ✅ 20/200 classes | ❌ No BIM model | 🔶 **Future use** — large scale, rich labels |
| **ScanNet++** | ⚠️ Multi-modal, complex | ⏳ Needs application + token | ✅ 1000+ classes | ❌ No BIM model | 🔶 **Future use** — highest quality |
| **LiDAR-Net** | ⚠️ Custom format | ✅ Public | ✅ 24 classes | ❌ No BIM model | 🔶 **Future training** — massive scale |
| **Indoor Modelling (ISPRS)** | Varies | ✅ Public | ❌ Geometric only | ✅ Reference 3D models | 🔶 **Evaluation only** — no semantic labels |

---

### Final Recommendations

#### Tier 1: Use Immediately (Download Today)

> [!IMPORTANT]
> **Primary Test Dataset: Craslab / INESC TEC (Zenodo 7948116)**
> 
> This is the **best dataset for the PCO project right now.** The Pipeline Reference Guide already identifies it as the primary choice, and with good reason:
> 
> | Property | Value |
> |----------|-------|
> | **Points** | 584,701,977 (~585 million) |
> | **Scans** | 21 individual scans, registered with 3mm average error |
> | **Labels** | 33 classes: ceiling (1), floor (2), wall (3), door (4), window (5), + furniture |
> | **Format** | ASCII TXT: `X Y Z R G B Intensity Label` |
> | **Pipeline compatibility** | ✅ Directly readable by current `StreamReader` in C# and `read_segments()` in Python |
> | **BIM Model** | ✅ IFC as-built model included |
> | **License** | CC BY 4.0 (free for research) |
> | **Download** | [zenodo.org/records/7948116](https://zenodo.org/records/7948116) — `craslabannotated.zip` (4.3 GB) |
> 
> **Why this first?** It's the only indoor TLS dataset that satisfies ALL four criteria simultaneously: format compatibility, immediate availability, rich BIM labels, and a paired IFC model.

#### Tier 2: Download & Prepare (Needs Minor Format Bridge)

**Secondary Test Dataset: 3DSES (Gold tier first, then Silver/Bronze)**

| Property | Value |
|----------|-------|
| **Points** | Gold: 65M, Silver: 216M, Bronze: 413M |
| **Labels** | Gold: 18 classes, Silver/Bronze: 12 classes |
| **Format** | NPY (NumPy arrays, 9 columns) |
| **Pipeline compatibility** | ⚠️ Requires a Python conversion step: `np.load()` then export to TXT/ASCII or adapt pipeline to read NPY |
| **BIM Model** | ✅ Full 3D CAD model included |
| **License** | CC BY 4.0 |
| **Download** | [doi.org/10.5281/zenodo.13323342](https://doi.org/10.5281/zenodo.13323342) |

**Why second?** Excellent for Scan-to-BIM (includes CAD model), but the NPY format requires a conversion step. Write a simple Python script:
```python
import numpy as np
data = np.load("S001.npy")  # shape: (N, 9) for Gold/Silver
# Columns: X, Y, Z, R, G, B, Intensity, Real_Label, Pseudo_Label
np.savetxt("S001.txt", data, fmt="%.6f %.6f %.6f %d %d %d %.4f %d %d")
```

#### Tier 3: Apply for Access (Use Within 2-4 Weeks)

1. **S3DIS** — User has already applied. When approved, use as a second validation benchmark. Its 13 structural classes (beam, column, wall, floor, ceiling) are the closest to BIM element categories.

2. **ScanNet / ScanNet200** — Apply for access. Use for training segmentation models at scale. The 200-class version is particularly useful for fine-grained recognition.

3. **LiDAR-Net** — Download from njumeta.com. Use for training robust models that handle real MLS noise (reflections, ghost points). Largest indoor dataset available (3.6B points).

#### Tier 4: Future / Advanced Use

4. **ScanNet++** — Apply for access. Use when the pipeline advances to TLS-grade precision requirements. Best geometric quality dataset.

---

### Format Compatibility Summary

The current PCO pipeline reads point clouds as **space-delimited text files** (ASCII) with columns like `X Y Z R G B [Intensity] [Label]`. Here's how each dataset maps:

| Dataset | Native Format | Compatible? | Conversion Needed |
|---------|--------------|-------------|-------------------|
| Craslab | ASCII TXT (X Y Z R G B I L) | ✅ Direct | None |
| InLUT3D | PTS/ASCII (X Y Z R G B C I) | ✅ Direct | None (just ignore Instance column) |
| 3DSES | NPY (NumPy) | ⚠️ Indirect | `np.load()` then `np.savetxt()` (trivial Python script) |
| S3DIS | ASCII TXT (X Y Z R G B L) | ✅ Direct | None (once downloaded) |
| ScanNet | PLY (mesh vertices) | ⚠️ Indirect | Open3D or trimesh to extract vertex + label arrays |
| LiDAR-Net | Custom 8-column files | ⚠️ Indirect | Simple column reordering script |
| ScanNet++ | Multi-modal (PLY + images) | ⚠️ Complex | Significant processing needed |

> [!TIP]
> **Immediate Action Items:**
> 1. ✅ Download Craslab from Zenodo 7948116 (if not already done — the Pipeline Reference Guide suggests this is in progress)
> 2. ✅ Download 3DSES from Zenodo 13323342 — write NPY-to-TXT converter
> 3. ✅ Download InLUT3D from Zenodo 12804009 — useful for HVAC item categories
> 4. ⏳ Follow up on S3DIS access application
> 4. ⏳ Apply for ScanNet/ScanNet200 access
> 5. ⏳ Download LiDAR-Net from njumeta.com for future training

---

> [!NOTE]
> **Phase 2 Complete.** This artifact will be referenced by Phase 3 (BIM Research Paper Deep-Dive), which will analyze the research paper behind the Craslab dataset and answer specific workflow questions about E57-to-ASCII conversion and preprocessing methods.

---

## Addendum: Sensor Distributions & Training Implications

### 1. Sensor Distributions: TLS, MLS, and RGB-D

*   **TLS (Terrestrial Laser Scanning):** Tripod-mounted. It captures the highest precision (millimeter accuracy) and density.
    *   **Why it's most relevant to BIM:** BIM requires extreme accuracy to ensure digital models match the physical world exactly (e.g., for pre-fabricating pipes). Most professional "Scan-to-BIM" projects use TLS for this reason.
*   **MLS (Mobile Laser Scanning):** Handheld or backpack. Much faster to capture entire buildings, but introduces more "wavy" noise and SLAM drift.
*   **RGB-D / Camera:** Consumer-grade (like iPad LiDAR). Good for general room layouts but lacks the precision and range for structural or MEP (HVAC) details.

### 2. LiDAR-Net (MLS) vs. TLS for Model Training

Using MLS data for training provides a **"Robustness Bonus."**
*   **The Effect:** MLS scans are noisier. If you train your model on noisy MLS data, it learns to look past artifacts and "ghost" points.
*   **The Result:** When you eventually run that model on clean TLS data, it will likely perform even better because the geometry is much sharper. Thus, LiDAR-Net is excellent for training, even if our final target is TLS data.
