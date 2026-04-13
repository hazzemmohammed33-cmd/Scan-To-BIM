# Pipeline Reference & Research Guide

This document serves as the central knowledge repository for the **PointCloudPipeline** project. It is designed to facilitate research on training, testing, and scaling point cloud semantic segmentation and classification models.

---

## 🚀 Starter Selection
If you are starting from scratch or benchmarking the current pipeline, we recommend beginning with these high-quality, pre-labelled indoor datasets.

| Dataset | Best For | Format | Why it's a "Starter" | Link |
| :--- | :--- | :--- | :--- | :--- |
| **ScanNet** | Indoor Scene Understanding | `.ply` | Massive (1500+ rooms), rich semantic & instance labels. | [View ScanNet](https://github.com/ScanNet/ScanNet) |
| **S3DIS** | Large-scale Indoor Spaces | `.txt` | Standardized benchmarks, room-level categorization (6 areas). | [View S3DIS](https://sdss.redivis.com/datasets/9q3m-9w5pa1a2h/files) |
| **ModelNet** | 3D Shape Classification | `.off`, `.ply` | Clean CAD-based models for testing geometric classification. | [View ModelNet](https://modelnet.cs.princeton.edu/) |

---

## 📊 Categorized Dataset Dashboard
The following datasets have been classified by availability of ground-truth labels and semantic content, focused on indoor, industrial, and BIM-related research.

### 🏷️ Labelled (Supervised Learning Benchmarks)
Best for training and evaluating segmentation models where ground truth is required.

| Dataset Name | Format | Primary Focus | Semantic Content Breakdown | Access Link |
| :--- | :--- | :--- | :--- | :--- |
| **FEUP CRAS** | `.txt`, `.ply` | Indoor BIM | The dataset (Zenodo 7948116) includes annotations for **33 indoor classes**: structural (ceiling, floor, wall, vents, stairs), workstation (desk, chair, cabinet, computer, printer), and lab-specific items (robot, water tank). | [Link](https://zenodo.org/records/7948116) |
| **3DSES** | `.ply` | BIM Digital Twin | The dataset (Zenodo 13323342) includes semantic labels for **indoor BIM elements**, specifically targeting structural components and utilities like light and safety components, aligned with a full 3D CAD model. | [Link](https://zenodo.org/records/13323342) |
| **Industrial3D** | `.ply`, `.xyz` | Industrial MEP | The dataset includes semantic annotations for **12 structural and Mechanical, Electrical, and Plumbing (MEP) elements**: Duct, Elbow, Flange, I-beam, Pipe, Pump, Reducer, Rectangular beam, Strainer, Tank, Tee, and Valve. | [Link](https://github.com/pointcloudyc/Industrial3D) |
| **LiDAR-Net** | `.ply`, `.txt` | Indoor Spaces | The dataset includes semantic annotations for **24 indoor classes** across Learning, Working, and Living environments, including structural features (floor, wall, ceiling, pillar, door, window) and furniture (chair, table, stair). | [Link](https://lidar-net.njumeta.com/index.php/download/) |
| **InLUT3D** | `.pts` | Indoor Scan | The dataset (Zenodo 8131487) includes semantic labels for **18 distinct categories**: ceiling, floor, wall, stairs, column, chair, sofa, table, storage, door, window, plant, device, radiator, lighting. | [Link](https://zenodo.org/records/8131487) |
| **S3DIS** | `.txt` | Indoor (TLS) | The dataset includes semantic instance annotations for **12 structural and furniture elements**: structural (ceiling, floor, wall, beam, column, window, and door) and items (table, chair, sofa, bookcase, and board). | [Link](https://sdss.redivis.com/datasets/9q3m-9w5pa1a2h/files) |
| **ScanNet (v2)** | `.ply` | Indoor (RGB-D) | The dataset includes semantic and instance labels for **20+ indoor classes**: structural (wall, floor, door, window) and common furniture (chair, table, sofa, desk, bookshelf, curtain, toilet, sink). | [Link](https://github.com/ScanNet/ScanNet) |
| **Matterport3D** | `.xyz`, `.e57`, `.obj` | Indoor / Real | The dataset includes semantic labels for **40 categories** of indoor elements: structural (ceiling, floor, wall, window, door) and various household items (bed, cabinet, appliance, lighting, sink). | [Link](https://niessner.github.io/Matterport/) |
| **ModelNet** | `.off`, `.ply` | Object (CAD) | The dataset includes category-level labels for **10 or 40 object classes** such as bathtub, bed, chair, desk, dresser, monitor, night stand, sofa, table, and toilet. | [Link](https://modelnet.cs.princeton.edu/) |
| **ShapeNet** | `.obj`, `.ply` | Object (CAD) | The dataset includes **part-level semantic annotations** for 16 categories (e.g., airplane parts, chair parts) and high-level labels for 55 common object categories. | [Link](https://shapenet.org/) |
| **Paris-Lille-3D** | `.ply` | Urban St. | The dataset includes annotations for **9 coarse and 50 fine classes**: urban infrastructure (road, building, pole, barrier) and moving objects (car, pedestrian). | [Link](https://npm3d.fr/paris-lille-3d) |

### 🛠️ Unlabelled / Raw (Real-World & Sensor Data)
Ideal for testing generalizability, self-supervised learning, or custom labelling tasks.

| Dataset Name | Format | Type | Characteristics | Access Link |
| :--- | :--- | :--- | :--- | :--- |
| **OpenHeritage3D** | `.laz`, `.e57` | Heritage | A massive repository of cultural heritage scans focused on historical monuments, primarily provided as high-density raw point clouds. Includes **Florence As It Was**. | [Link](https://openheritage3d.org/data) |
| **Quato Poserv** | `.laz`, `.json` | Architectural | A high-resolution BLK360 architectural survey of a residential structure (Surf House), including as-built point clouds and metadata. | [Link](https://quato.xyz/poserv.html?pid=DM028P8NF8LQ) |
| **CCT LSU** | `.laz` | Heritage | A collection of point cloud surveys focused on cultural heritage and arboretum sites, including surveys of historical burial grounds and heritage trees. | [Link](https://xyz.cct.lsu.edu/) |
| **libE57 Data** | `.e57` | Standard Data | The official test dataset for the ASTM E2807 standard for 3D imaging data exchange, used for benchmarking E57 format interoperability. | [Link](http://www.libe57.org/data.html) |
| **ETH3D** | `.ply` | Reconstruction | High-quality 3D reconstructions with labels primarily for **dynamic vs. static point classification**. | [Link](https://www.eth3d.net/datasets) |
| **TUM RGB-D** | `.png`, `.ply` | Sensor Trajectory | Real-world indoor trajectories; provides depth and RGB data for SLAM, with semantic labels for specific object-subsets. | [Link](https://cvg.cit.tum.de/data/datasets/rgbd-dataset) |

---

## 🔬 Core Metrics for Review
When researching these datasets, look for the following metrics in publication results to judge model quality:

*   **IoU (Intersection over Union)**: measures the overlap between predicted segmentation and ground truth.
*   **mIoU (Mean IoU)**: The average IoU across all classes (e.g., wall, floor, ceiling).
*   **OA (Overall Accuracy)**: Total percentage of correctly classified points.
*   **mAcc (Mean Accuracy)**: Average accuracy per class (prevents bias toward large surfaces like floors).

---

## 🔗 External Research Links
> [!TIP]
> Use these sources to find the latest state-of-the-art (SOTA) rankings for the datasets listed above.

- [iMerit Blog: Top 27 Point Cloud Datasets](https://imerit.net/resources/blog/top-27-3d-point-cloud-datasets-in-computer-vision/) (Source)
- [Papers with Code: Point Cloud Tasks](https://paperswithcode.com/task/3d-point-cloud-classification)
- [Stanford S3DIS Project Page](http://buildingparser.stanford.edu/dataset.html)

---

## 🗺️ Project Navigation
*   **Initial Setup**: [Dev3_Week1_Walkthrough.md](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/Dev3_Week1_Walkthrough.md)
*   **Feasibility Analysis**: [feasibility_analysis.md](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/feasibility_analysis.md)
*   **MCP Setup**: [MCP_SETUP.md](file:///e:/ITI%205%20Month%20Program/ITI/Graduation%20Project/Project/Project-SecondStage/PointCloudPipeline/MCP_SETUP.md)
