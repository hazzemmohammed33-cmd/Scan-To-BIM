# Phase 1: Foundational Dataset Survey & Landscape

> **Goal:** Establish the landscape of labeled point cloud datasets, summarize each one, and assess relevance to the PCO project.

---

## Prompt 1.1 — Dataset Overview Table

The following table catalogs **all** prominent labeled point cloud datasets from the user's research, plus additional important ones discovered during investigation. Each is assessed for relevance to the **PCO project** (Point Cloud → BIM pipeline for indoor/HVAC environments).

### Relevance Criteria for PCO Project
- **High**: Indoor environment, structural element labels (walls, floors, ceilings, doors, windows), BIM-related, compatible sensor type (TLS/MLS)
- **Medium**: Indoor environment but limited labels, or outdoor but with transferable methodology/architecture
- **Low**: Outdoor-only, or object-level classification without scene-level structural elements

---

### Master Dataset Table

| # | Name | Environment | Classes | Extent | Points (M) | Sensor | Source URL | Relevance to PCO |
|---|------|-------------|---------|--------|-------------|--------|------------|-------------------|
| 1 | **SemanticKITTI** (Behley et al., 2019) | Outdoor (Urban driving) | 28 (19 eval) | 22 sequences, ~39.2 km | ~4,549 scans, ~4,000M+ | LiDAR (Velodyne HDL-64E) | [semantic-kitti.org](http://www.semantic-kitti.org/) | **Low** — Outdoor automotive dataset. No indoor/building elements. Relevant only for learning segmentation architectures (many methods benchmark here). |
| 2 | **S3DIS** (Armeni et al., 2016) | **Indoor** | 13 | 6,020 m² (6 areas, 271 rooms) | 215 | Camera (Matterport) | [buildingparser.stanford.edu](http://buildingparser.stanford.edu/dataset.html) | **High** ⭐ — Indoor spaces with structural labels (ceiling, floor, wall, beam, column, window, door) + furniture. Directly applicable to Scan-to-BIM. User has already applied for access. |
| 3 | **ScanNet** (Dai et al., 2017) | **Indoor** | 20 | 78,595 m² (1,513 scenes) | 242 | RGB-D (Structure.io + iPad) | [scan-net.org](http://www.scan-net.org/) | **High** ⭐ — Large-scale indoor with 20 semantic classes. Good for training/validating indoor segmentation models. Commodity sensor limits point density vs. TLS. |
| 4 | **ModelNet** (Wu et al., 2015) | Synthetic (Objects) | 10/40 | N/A (isolated 3D objects) | N/A (12,311 CAD models) | Synthetic (CAD) | [modelnet.cs.princeton.edu](https://modelnet.cs.princeton.edu/) | **Low** — Object classification only—no scene context. Not useful for scene-level Scan-to-BIM. Could serve as a pre-training source for shape recognition. |
| 5 | **ShapeNet** (Chang et al., 2015) | Synthetic (Objects) | 55 (Core) / 16 (Part) | N/A (~51,300 models) | N/A (surface-sampled) | Synthetic (CAD) | [shapenet.org](https://shapenet.org/) | **Low** — Object/part-level segmentation. No real-world scanning artifacts. Marginally useful for pre-training shape priors for MEP component recognition. |
| 6 | **Semantic3D** (Hackel et al., 2017) | Outdoor (Urban/Rural) | 8 | Varies (urban + rural scenes) | 4,000+ | TLS (Static) | [semantic3d.net](http://www.semantic3d.net/) | **Low** — Outdoor TLS with limited classes. TLS sensor type is relevant to PCO, but classes (terrain, vegetation, buildings, cars) don't help with indoor BIM. |
| 7 | **Paris-Lille-3D** (Roynard et al., 2018) | Outdoor (Urban streets) | 50 (10 coarse) | ~2 km, ~55,000 m² | 143 | MLS (Velodyne HDL-32E) | [npm3d.fr/paris-lille-3d](https://npm3d.fr/paris-lille-3d) | **Low** — Urban outdoor MLS. Good for testing MLS processing methods, but classes (facades, poles, cars) don't overlap with indoor BIM elements. |
| 8 | **3DSES Gold** (Mérigeaux et al., 2023) | **Indoor** | 18 | 101 m² (10 scans) | 65 | TLS | [zenodo.org/records/7948116](https://zenodo.org/records/7948116) | **High** ⭐ — Indoor TLS with fine-grained labels + paired 3D CAD model. Gold-standard manual annotations. Best match for PCO's Scan-to-BIM use case. Includes intensity. |
| 9 | **3DSES Silver** (Mérigeaux et al., 2023) | **Indoor** | 12 | 304 m² (30 scans) | 216 | TLS | [zenodo.org/records/7948116](https://zenodo.org/records/7948116) | **High** ⭐ — Same as Gold but with simplified labels over larger area. Good for training with more data. |
| 10 | **3DSES Bronze** (Mérigeaux et al., 2023) | **Indoor** | 12 | 427 m² (42 scans) | 413 | TLS | [zenodo.org/records/7948116](https://zenodo.org/records/7948116) | **High** ⭐ — Largest tier with pseudo-labels from CAD alignment (>95% accuracy). Best for volume training. Includes raw scans. |
| 11 | **InLUT3D** | **Indoor** | 18 | 321 scans | High | TLS (Leica BLK360) | [zenodo.org/records/12804009](https://zenodo.org/records/12804009) | **High** ⭐ — Indoor TLS semantic and instance segmentation. 18 classes including HVAC-adjacent elements (radiator, lighting). |
| 12 | **BioDiv-3DTrees** (Griese et al., 2025) | Outdoor (Forest) | 19 (tree species) | 4,952 trees | Varies | TLS + ULS | [doi.org/10.25625/8PB1IF](https://doi.org/10.25625/8PB1IF) | **Low** — Forestry-specific (tree species classification). No relevance to indoor/BIM applications. |
| 12 | **UNS Geo** (Govedarica et al., 2025) | Outdoor (Urban aerial) | 8 | ~0.6 km² urban area | 5.4 | ALS (Aerial) | [github.com/mirogovedarica/UNS-Geo](https://github.com/mirogovedarica/UNS-Geo) | **Low** — Aerial urban classification (ground, roads, roofs, vegetation). No indoor or building-interior content. |
| 13 | **Matterport3D** (Chang et al., 2017) | **Indoor** | 40 (object categories) | 219,399 m² (90 buildings, 2,056 rooms) | — | Camera (Matterport Pro 3D) | [matterport.com/partners/facebook](https://niessner.github.io/Matterport/) | **Medium** — Large-scale indoor with room-level and instance segmentation. RGB-D from camera (not TLS). Good for room classification and layout, but not structural element extraction at BIM-grade precision. |
| 14 | **Redwood-3D Scans** (Choi et al., 2015) | **Indoor** + Objects | — (no semantic labels) | Various indoor scenes | — | RGB-D (Kinect/PrimeSense) | [redwood-data.org](http://redwood-data.org/) | **Low** — Reconstruction benchmark, NOT semantically labeled. Useful only for registration/SLAM algorithm testing. No segmentation ground truth. |
| 15 | **TUM RGB-D** (Sturm et al., 2012) | **Indoor** | — (no semantic labels) | 47 sequences, various rooms | — | RGB-D (Microsoft Kinect) | [cvg.cit.tum.de/rgbd](https://cvg.cit.tum.de/data/datasets/rgbd-dataset) | **Low** — SLAM/odometry benchmark. No point-level semantic labels. Only useful for testing camera tracking, not segmentation. |
| 16 | **ETH3D** (Schöps et al., 2017) | **Indoor** + Outdoor | — (no semantic labels) | 25+ scenes | — | TLS (ground truth) + DSLR + Multi-cam rig | [eth3d.net](https://www.eth3d.net/) | **Low** — Multi-view stereo benchmark. Has TLS ground-truth geometry but NO semantic labels. Useful for reconstruction quality evaluation only. |
| 17 | **ICL-NUIM** (Handa et al., 2014) | **Indoor** (Synthetic) | — (no semantic labels) | 2 synthetic rooms | — | Synthetic (POVRay renders) | [ic.ac.uk/~ahanda/VaFRIC](https://www.doc.ic.ac.uk/~ahanda/VaFRIC/iclnuim.html) | **Low** — Synthetic SLAM benchmark. No semantic labels. Ground-truth geometry in OBJ format, but no structural element classification. |
| 18 | **ScanNet++** (Yeshwanth et al., 2023) | **Indoor** | 1,000+ (open-vocabulary) | 15,000 m² (460+ scenes) | 20+ | TLS (Faro Focus) + DSLR + iPhone LiDAR | [kaldir.vc.in.tum.de/scannetpp](https://kaldir.vc.in.tum.de/scannetpp/) | **High** ⭐ — High-fidelity indoor TLS with 1000+ semantic classes and multi-sensor data. Sub-millimeter geometry. Most comprehensive indoor dataset available. Best data quality for BIM applications. |
| 19 | **ScanNet200** (Rozenberszki et al., 2022) | **Indoor** | 200 | 78,595 m² (same ScanNet scenes) | 242 | Camera (Structure.io + iPad) | [scan-net.org](http://www.scan-net.org/) | **High** — Extends ScanNet to 200 classes with head/common/tail frequency grouping. Same RGB-D source data, but richer label vocabulary useful for fine-grained indoor object recognition. |
| 20 | **LiDAR-Net** (Guo et al., 2024) | **Indoor** | 24 | 30,000 m² | 3,600 | MLS | [lidar-net.njumeta.com](http://lidar-net.njumeta.com) | **High** ⭐ — Large MLS indoor dataset with realistic noise (reflections, ghost points). 24 classes including walls, floors, ceilings, windows, pillars, furniture. Excellent for training robust indoor segmentation models. |
| 21 | **Indoor Modelling** (Khoshelham et al., 2017) | **Indoor** | — (geometric eval) | 2,824 m² (5 point clouds) | 127 | Multiple (5 sensors) | [isprs.org/indoor-modelling](http://www2.isprs.org/commissions/comm4/wg5/benchmark-on-indoor-modelling.html) | **High** ⭐ — ISPRS benchmark specifically for indoor modelling from point clouds. Has reference 3D models for evaluation. Multi-sensor data. Directly applicable to Scan-to-BIM pipeline validation. |
| 22 | **Craslab** (Abreu et al., 2023) | **Indoor** | — (no semantic labels) | 417 m² (4 rooms) | 584 | TLS (Leica BLK 360 G2) | Via MDPI publication | **Medium** — Indoor TLS with BIM reference model but **NO semantic point labels**. Useful for Scan-vs-BIM comparison only. High point density from professional TLS equipment. |
| 23 | **Oakland** (Munoz et al., 2009) | Outdoor (Urban) | 5 (remapped) / 44 (original) | CMU campus area | ~1.6 | MLS (SICK LMS push-broom) | [cs.cmu.edu/~vmr/datasets](http://www.cs.cmu.edu/~vmr/datasets/) | **Low** — Early urban MLS benchmark. Outdated by modern standards. Classes (ground, vegetation, facade, pole, wire) not relevant to indoor BIM. |
| 24 | **Paris-rue-Madame** (Serna et al., 2014) | Outdoor (Urban street) | 17 | ~160 m street section | ~20 | MLS (LARA2-3D prototype) | [cmm.ensmp.fr/~serna](https://people.cmm.minesparis.psl.eu/users/serna/) | **Low** — Small urban street dataset. Classes (facades, cars, lampposts, pedestrians) for urban scene parsing, not indoor BIM. |
| 25 | **IQmulus** (Vallet et al., 2015) | Outdoor (Urban) | Hierarchical tree | ~10 km streets, ~1 km² | 300 | MLS (Stereopolis II) | [ign.fr/iqmulus](https://ign.fr/) | **Low** — Large urban MLS dataset. Hierarchical class annotations for streets, buildings (exterior), vehicles. Not indoor. |
| 26 | **Toronto-3D** (Tan et al., 2020) | Outdoor (Urban) | 8 + unclassified | ~1 km roadway | 78.3 | MLS (32-line LiDAR) | [github.com/WeikaiTan/Toronto-3D](https://github.com/WeikaiTan/Toronto-3D) | **Low** — Modern outdoor urban MLS. High density (~1000 pts/m² on roads). Classes (road, building, pole, car, fence) are urban, not indoor BIM. |

---

### Summary Statistics

| Category | Count | Examples |
|----------|-------|---------|
| **High Relevance** (Indoor + Labels + BIM-applicable) | 9 | S3DIS, ScanNet, 3DSES (×3), ScanNet++, ScanNet200, LiDAR-Net, Indoor Modelling |
| **Medium Relevance** (Indoor but limited labels) | 2 | Matterport3D, Craslab |
| **Low Relevance** (Outdoor / No labels / Object-only) | 15 | SemanticKITTI, ModelNet, ShapeNet, Semantic3D, etc. |

> [!TIP]
> **Top 5 datasets for PCO project (ranked by relevance):**
> 1. **3DSES** (Gold/Silver/Bronze) — Indoor TLS + BIM model + semantic labels. Best match.
> 2. **ScanNet++** — High-fidelity TLS + 1000+ classes. Best data quality.
> 3. **S3DIS** — Classic indoor benchmark with 13 structural classes. Already applied for.
> 4. **LiDAR-Net** — Massive indoor MLS with realistic noise and 24 classes.
> 5. **Indoor Modelling (ISPRS)** — Multi-sensor with reference 3D models for Scan-to-BIM evaluation.

---

## Prompt 1.2 — Evaluation of User's "Most Important Websites"

The user identified 7 sources as most important. Below is a detailed evaluation of each.

---

### 1. Matterport3D

| Aspect | Details |
|--------|---------|
| **What it provides** | 90 building-scale indoor scenes with RGB-D panoramic views, textured 3D meshes, camera poses, and instance-level semantic annotations (40 categories). Covers homes, offices, churches, hotels. |
| **Data formats** | RGB images, depth maps, textured meshes (OBJ), semantic annotations; point clouds can be extracted from meshes. Matterport's proprietary tools for conversion. |
| **Licensing / Access** | Academic-only license. Requires signing a Terms of Use agreement. Individual access application — typically approved for research. |
| **Better alternative?** | **Yes — ScanNet++ is superior.** ScanNet++ provides higher-fidelity TLS geometry (sub-millimeter) with 1000+ semantic classes and multi-sensor data. Matterport3D uses consumer-grade cameras, producing lower geometric accuracy unsuitable for BIM-grade precision. However, Matterport3D remains useful for studying room layouts and large-scale indoor spatial understanding. |

**Verdict for PCO:** ⚠️ Medium relevance. Good for room-level understanding, but camera-based capture lacks the geometric precision needed for structural element extraction in Scan-to-BIM.

---

### 2. ScanNet

| Aspect | Details |
|--------|---------|
| **What it provides** | 1,513 indoor scenes with 2.5M RGB-D frames, 3D reconstructed meshes, and dense semantic/instance annotations (20 standard classes, extendable to 200 via ScanNet200). |
| **Data formats** | RGB-D video (frames as PNG), reconstructed meshes (PLY), semantic labels per vertex, 2D annotations, camera poses. Aggregated point clouds in PLY. |
| **Licensing / Access** | Academic license, requires Terms of Use agreement submission. Well-documented access process. |
| **Better alternative?** | **Partially — ScanNet++ supersedes it for quality.** ScanNet++ uses professional TLS + DSLR instead of commodity RGB-D sensors. However, ScanNet's scale (1,513 scenes vs. 460) and the ScanNet200 extension make it valuable for training with large vocabularies. **Keep both.** |

**Verdict for PCO:** ✅ High relevance. The 20-class version provides core structural elements. ScanNet200's 200 classes are useful for fine-grained furniture/object recognition in indoor scenes. Best value when combined with ScanNet++.

---

### 3. Redwood-3D Scans

| Aspect | Details |
|--------|---------|
| **What it provides** | RGB-D sequences + reconstructed 3D models for benchmarking SLAM and 3D reconstruction algorithms. Includes object scans and indoor scene scans. |
| **Data formats** | RGB (JPG), Depth (16-bit PNG, mm-scale), reconstructed models (PLY), camera trajectories. Native Open3D support. |
| **Licensing / Access** | Public domain. Freely available at redwood-data.org. |
| **Better alternative?** | **Yes — for the PCO project, this is NOT the right dataset.** Redwood has NO semantic labels. It's a reconstruction/registration benchmark. For SLAM testing, TUM RGB-D or ICL-NUIM are equivalent. For labeled indoor data, S3DIS or ScanNet are far better. |

**Verdict for PCO:** ❌ Low relevance. No semantic labels means it cannot be used for training segmentation models. Only useful if testing raw point cloud registration/alignment algorithms.

---

### 4. TUM RGB-D Dataset

| Aspect | Details |
|--------|---------|
| **What it provides** | 47 sequences of synchronized RGB and depth images from indoor environments (offices, desks, industrial hall), with ground-truth camera trajectories from a motion capture system. |
| **Data formats** | RGB (640×480 PNG), Depth (640×480 16-bit PNG, scaled by 5000), Camera poses (TXT), timestamps. Can generate point clouds using provided intrinsics. |
| **Licensing / Access** | Freely available. No registration required. Hosted at TUM (cvg.cit.tum.de). |
| **Better alternative?** | **Yes — for the PCO project, this is NOT the right dataset.** TUM RGB-D is a visual odometry/SLAM benchmark with NO semantic labels. It benchmarks camera tracking accuracy, not scene understanding. For indoor segmentation, S3DIS/ScanNet are correct choices. |

**Verdict for PCO:** ❌ Low relevance. No semantic labels. Only useful for testing camera-based SLAM components, which is tangential to the Scan-to-BIM workflow.

---

### 5. ETH3D Dataset

| Aspect | Details |
|--------|---------|
| **What it provides** | Multi-view stereo benchmark with diverse indoor and outdoor scenes. TLS ground-truth geometry, DSLR imagery, and multi-camera rig video. |
| **Data formats** | Images (DSLR + multi-cam rig), laser scans (PLY), camera calibrations, disparity maps (PFM), occlusion masks. |
| **Licensing / Access** | Freely available at eth3d.net. No registration needed for downloads. |
| **Better alternative?** | **Yes — for the PCO project, this is NOT the right dataset.** ETH3D evaluates reconstruction quality, not semantic understanding. It has TLS ground-truth geometry (great quality) but NO semantic labels. For BIM-grade indoor geometry + labels, 3DSES and ScanNet++ are the right choices. |

**Verdict for PCO:** ❌ Low relevance. Excellent geometric quality but no semantic annotations. Could potentially be used for reconstruction quality evaluation if re-labeled, but that effort is not justified when better alternatives exist.

---

### 6. ICL-NUIM

| Aspect | Details |
|--------|---------|
| **What it provides** | Synthetic indoor RGB-D benchmark (living room and office scenes) with perfect ground-truth camera trajectories and 3D surface models. |
| **Data formats** | RGB (PNG), Depth (PNG, POVRay native), camera poses (TXT), ground-truth mesh (OBJ). Augmented versions add noise models. |
| **Licensing / Access** | Freely available from Imperial College London. Public access. |
| **Better alternative?** | **Yes — for the PCO project, this is NOT the right dataset.** ICL-NUIM is synthetic and has only 2 scenes with NO semantic labels. It tests SLAM correctness against perfect ground truth. For indoor scene understanding, real-world datasets (S3DIS, ScanNet) are needed. |

**Verdict for PCO:** ❌ Low relevance. Synthetic, no semantic labels, only 2 scenes. Not useful for training models or validating Scan-to-BIM pipelines.

---

### 7. S3DIS (Stanford Large-Scale 3D Indoor Spaces)

| Aspect | Details |
|--------|---------|
| **What it provides** | 6,020 m² across 6 areas in 3 buildings, 271 rooms. 13 semantic classes including critical BIM elements: ceiling, floor, wall, beam, column, window, door, plus furniture (table, chair, sofa, bookcase, board) and clutter. |
| **Data formats** | XYZ + RGB + semantic label per point. Provided as TXT/ASCII files organized by area, room, and object. Also available in HDF5 for deep learning frameworks. |
| **Licensing / Access** | Requires access request via Stanford BuildingParser website. Academic license. **User has already applied for data access.** |
| **Better alternative?** | **S3DIS is excellent and should be kept.** While ScanNet++ has higher geometric fidelity and more classes, S3DIS's structural element labels (beam, column, wall) are directly aligned with BIM categories. It is the most established benchmark for indoor structural segmentation. **No full replacement exists** — use S3DIS alongside ScanNet++ and 3DSES. |

**Verdict for PCO:** ✅ **High relevance — PRIMARY dataset.** The 13 classes map directly to BIM element categories. Widely used, well-understood benchmark. User should prioritize getting access. The structural labels (beam, column) are particularly valuable and rarely found in other datasets.

---

## Summary: Evaluation Results for User's "Most Important Websites"

| # | Source | Semantic Labels? | PCO Relevance | Recommendation |
|---|--------|-----------------|---------------|----------------|
| 1 | Matterport3D | ✅ 40 classes | ⚠️ Medium | Keep as supplementary — useful for room-level understanding |
| 2 | ScanNet | ✅ 20/200 classes | ✅ High | **Use actively** — large scale, rich labels |
| 3 | Redwood-3D Scans | ❌ No labels | ❌ Low | **Deprioritize** — no segmentation use |
| 4 | TUM RGB-D | ❌ No labels | ❌ Low | **Deprioritize** — SLAM benchmark only |
| 5 | ETH3D | ❌ No labels | ❌ Low | **Deprioritize** — reconstruction benchmark only |
| 6 | ICL-NUIM | ❌ No labels | ❌ Low | **Deprioritize** — synthetic, no labels |
| 7 | S3DIS | ✅ 13 classes | ✅ **High** | **PRIORITY** — best structural labels for BIM |

> [!IMPORTANT]
> **Key Finding:** Of the 7 "most important websites" the user identified, only **3 have semantic labels** (Matterport3D, ScanNet, S3DIS). The other 4 (Redwood, TUM RGB-D, ETH3D, ICL-NUIM) are reconstruction/SLAM benchmarks without semantic annotations and are **not useful** for training segmentation models in the PCO pipeline.
>
> **Recommended dataset priorities for the PCO project:**
> 1. **S3DIS** — Already applied for. Structural BIM labels.
> 2. **3DSES** (from Zenodo) — Download immediately. Indoor TLS + BIM model.
> 3. **ScanNet / ScanNet200** — Apply for access. Rich label vocabulary.
> 4. **ScanNet++** — Apply for access. Highest quality indoor TLS.
> 5. **LiDAR-Net** — Apply for access. Largest indoor MLS dataset.
> 6. **InLUT3D** — Download. Helpful for the HVAC/MEP-adjacent items (radiator, lighting).

---

## Unlabelled / Raw / Heritage Datasets
These datasets do not have semantic labels and are thus not suitable for training supervised segmentation models directly. However, they can be useful for self-supervised learning, raw geometric processing testing, or heritage preservation workflows.

| Name | Env | Extent | Format | Sensor | Source URL | Use Case |
|------|-----|--------|--------|--------|------------|----------|
| **OpenHeritage3D** | Heritage | Massive | LAZ, E57 | Various | [openheritage3d.org](https://openheritage3d.org/data) | High-density raw point clouds for heritage sites |
| **Quato Poserv** | Indoor | Residential | LAZ, JSON | TLS (BLK360) | [quato.xyz](https://quato.xyz/) | Architectural survey benchmark |
| **CCT LSU** | Heritage | Various | LAZ | Various | [xyz.cct.lsu.edu](https://xyz.cct.lsu.edu/) | Heritage and arboretum |
| **libE57 Data** | Various | Various | E57 | Various | [libe57.org](http://www.libe57.org/data.html) | E57 format parsing benchmark |

---

> [!NOTE]
> **Phase 1 Complete.** This artifact will be referenced by Phase 2 (Indoor-Only Dataset Focus) to filter and refine the table above. No datasets or research items have been discarded — all 26 entries from the user's list are accounted for.
