# PointCloudPipeline Stage 1 - Traceability Inventory

This is the Stage 1 evidence working file.

## Scope

- research phases 1-9
- current implemented pipeline
- architecture components
- algorithms/methods/techniques
- libraries/dependencies
- datasets/benchmarks
- custom implementations
- legacy/archived and planned components

## Status Labels

- Implemented and Active
- Implemented but Legacy/Archived
- Researched Only
- Planned / Conceptual
- Unverified

## Pipeline Inventory (Current Code-State)

| Order | Stage | Code | Status |
|---|---|---|---|
| 1 | Read point cloud | `PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs` | Implemented and Active |
| 2 | Density reduction | `DensityReductionStage.cs`, `VoxelGridDensityReducer.cs`, `HybridDensityReducer.cs` | Implemented and Active |
| 2a | SOR (optional) | `StatisticalOutlierRemovalFilter.cs` | Implemented and Active |
| 3 | Normal estimation | `NormalEstimationStage.cs`, `NormalEstimator.cs` | Implemented and Active |
| 3b | DBSCAN noise removal (optional) | `DbscanNoiseRemovalStage.cs`, `DbscanNoiseFilter.cs` | Implemented and Active |
| 4 | Region growing segmentation | `RegionGrowingStage.cs`, `RegionGrowingSegmenter.cs` | Implemented and Active |
| 4b | Post-assign (optional) | `SegmentationPostAssigner.cs` | Implemented and Active |
| 5 | PCA feature extraction | `PcaFeatureExtractionStage.cs`, `PcaFeatureExtractor.cs` | Implemented and Active |
| 6 | Segment classification (optional placeholder) | `SegmentClassificationStage.cs`, `PlaceholderSegmentClassifier.cs` | Implemented and Active |

## Architecture Components

- `PointCloudEngine`: core pipeline logic (active)
- `PipelineRunner`: CLI composition root (active)
- `PointCloudPipeline.Api`: API job wrapper around same stage list (active)
- `ml/`: training/prototyping workspace (active, not fully integrated into C# inference)
- `Legacy/` and `PointCloudEngine/Legacy/`: archived code paths

## Algorithm / Method / Technique Inventory (Condensed)

- Voxel grid filtering - Implemented and Active
- Minimum-distance filtering - Implemented and Active
- Hybrid density reduction - Implemented and Active
- SOR (robust median+MAD variant) - Implemented and Active
- DBSCAN noise filtering - Implemented and Active
- KD-tree nearest neighbor search - Implemented and Active
- Normal estimation via local PCA/SVD - Implemented and Active
- Region growing segmentation - Implemented and Active
- Orphan post-assignment - Implemented and Active
- Segment-level PCA descriptors - Implemented and Active
- Placeholder segment classifier - Implemented and Active
- RANSAC plane fitting (legacy) - Implemented but Legacy/Archived
- Legacy bbox heuristic classification - Implemented but Legacy/Archived
- RF/XGBoost (Tier 2) - Researched/Prototype
- Deep learning backbones (ResPointNet++, KPConv, RandLA-Net, PTv3) - Researched Only
- Boundary-CB / WSSS-ST / RBLSIA / Agentic RAG+KG - Planned / Conceptual

## Library / Dependency Inventory (Detected)

- MathNet.Numerics 5.0.0 (`PointCloudEngine.csproj`)
- .NET / ASP.NET Core stack (`net10.0`)
- numpy, pandas, scikit-learn, scipy, joblib (`ml/requirements.txt`)
- xgboost optional (commented in `ml/requirements.txt`)

## Dataset / Benchmark Inventory (Key)

- Craslab - selected in research, licensing needs direct reconfirmation
- 3DSES - selected/considered, license needs reconfirmation
- InLUT3D - considered, license needs reconfirmation
- S3DIS - applied/request-based
- ScanNet/ScanNet200 - ToU-based access
- ScanNet++ - application/token workflow
- LiDAR-Net - availability noted, license unverified
- PSNet5 - selected as key HVAC training candidate in research phases
- Industrial3D - high relevance, pending full release
- UGD/CLOI/Purdue/Pipework - evaluated with mixed availability

## Custom Implementations (Major)

- `VoxelGridFilter`
- `MinimumDistanceFilter`
- `StatisticalOutlierRemovalFilter`
- `DbscanNoiseFilter`
- `KdTree`
- `NormalEstimator`
- `RegionGrowingSegmenter`
- `SegmentationPostAssigner`
- `PcaFeatureExtractor`
- `XyzFileHandler`
- `ml/s3dis_converter.py`
- `ml/crf_smooth.py`

## Evidence Gaps (Unresolved)

1. Craslab direct license confirmation
2. 3DSES license inconsistency across notes
3. InLUT3D exact license confirmation
4. ScanNet++ exact terms capture
5. LiDAR-Net license terms
6. UGD license terms
7. PSNet5 dataset terms vs repo license
8. Industrial3D final release terms
9. CLOI legal sharing terms
10. Purdue dataset release terms
11. Some benchmark figures are estimates in phase docs
12. Doc/code mismatch in some phase narratives
13. Agentic phase not integrated in runtime
14. Revit/MCP production adapter not yet implemented

## Stage 1 Counts (Latest Snapshot)

- algorithms/methods captured: 35
- libraries captured: 11
- datasets/benchmarks captured: 24
- unresolved items: 18

# PointCloudPipeline Stage 1 - Traceability Inventory (Working File)

Purpose: evidence-first inventory for Stage 1 dossier assembly.
Scope: research phases, implemented pipeline stages, architecture components, algorithms/methods, libraries, datasets/benchmarks, custom implementations, planned and archived components.

## Status Vocabulary (Controlled)

- Implemented and Active
- Implemented but Legacy/Archived
- Researched Only
- Planned / Conceptual
- Unverified

---

## 1) Pipeline Inventory (Actual Code-State)

### Active execution path (CLI and API worker share this stage list)

| Order | Stage | Input | Output | Code Location | Status |
|---|---|---|---|---|---|
| 1 | Read point cloud | `PipelineConfig.InputFilePath` | `PipelineContext.InputCloud` | `PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs`, `PointCloudEngine/IO/XyzFileHandler.cs` | Implemented and Active |
| 2 | Density reduction | `InputCloud` | `ReducedCloud` | `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs`, `PointCloudEngine/Filters/VoxelGridDensityReducer.cs`, `HybridDensityReducer.cs` | Implemented and Active |
| 2a | Optional SOR post-filter | Reduced cloud after stage 2 | Cleaner reduced cloud | `PointCloudEngine/Filters/StatisticalOutlierRemovalFilter.cs` (enabled via `--sor`) | Implemented and Active |
| 3 | Normal estimation | `ReducedCloud` (+ KD-tree) | `PointsWithNormals` | `PointCloudEngine/Pipeline/Stages/NormalEstimationStage.cs`, `PointCloudEngine/Normals/NormalEstimator.cs` | Implemented and Active |
| 3b | Optional DBSCAN noise removal | `ReducedCloud`, `PointsWithNormals` | Filtered reduced cloud + normals | `PointCloudEngine/Pipeline/Stages/DbscanNoiseRemovalStage.cs`, `PointCloudEngine/Filters/DbscanNoiseFilter.cs` | Implemented and Active |
| 4 | Region growing segmentation | `PointsWithNormals` | `Segments` (`SegmentCluster`) | `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`, `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs` | Implemented and Active |
| 4b | Optional post-assign orphan points | Region-growing result + KD-tree | Refined segments | `PointCloudEngine/Segmentation/SegmentationPostAssigner.cs` | Implemented and Active |
| 5 | PCA feature extraction | `Segments` | `SegmentFeatures` (+ optional CSV artifact) | `PointCloudEngine/Pipeline/Stages/PcaFeatureExtractionStage.cs`, `PointCloudEngine/Features/PcaFeatureExtractor.cs` | Implemented and Active |
| 6 | Optional segment classification placeholder | `SegmentFeatures` | `SegmentClassifications` | `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`, `PointCloudEngine/Classification/PlaceholderSegmentClassifier.cs` | Implemented and Active |

### Pipeline outputs/artifacts

- `*_filtered.xyz`, `*_normals.xyz`, `*_segmented.xyz`, optional `*_segment_features.csv` (artifact writes are configurable)
- Console logs + structured JSON summary from `PipelineRunner`
- API job artifacts tracked in-memory (`PointCloudPipeline.Api/Jobs/JobModels.cs`)

### Execution surfaces

- CLI orchestration: `PipelineRunner/Program.cs`
- API orchestration (same stage list): `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`
- Shared engine core: `PointCloudEngine/*`

### Active vs planned vs archived

- Implemented and Active: stages 1-6 above (with 2a/3b/4b optional)
- Planned / Conceptual: trained classifier integration in C# inference path (contract exists, model wiring not complete)
- Implemented but Legacy/Archived: legacy Stage-5 RANSAC and legacy Python bbox classifier

---

## 2) Research Phase Inventory

| Phase | Purpose | Key Findings / Outputs | Implementation Impact | Status |
|---|---|---|---|---|
| Phase 1 (`phase_1_dataset_survey.md`) | Broad labeled point-cloud dataset landscape | 26-dataset survey with relevance ranking | Informed indoor/HVAC shortlist; mostly literature mapping | Researched Only |
| Phase 2 (`phase_2_indoor_focus.md`) | Indoor-only filtering and test-dataset recommendation | Craslab elevated; format compatibility matrix; correction on Craslab labels | Reinforced ASCII-compatible testing strategy | Researched Only |
| Phase 3 (`phase_3_bim_paper_analysis.md`) | Craslab paper deep-dive + method analysis | E57 vs ASCII strategy, density method comparison, PCA+RF framing, roadmap | Influences architecture and ML direction; some statements now partially stale vs code | Researched Only |
| Phase 4 (`phase_4_hvac_dataset_search.md`) | HVAC/MEP dataset search | Industrial3D, PSNet5, CLOI, UGD, Pipework, Purdue findings; availability tiers | Drives dataset acquisition priorities; no direct code implementation | Researched Only |
| Phase 5 (`phase_5_benchmark_methods.md`) | Benchmark method explanation | 9 DL paradigms + classical ML comparative framing | Method selection guidance for later training work | Researched Only |
| Phase 6 (`phase_6_hvac_segmentation_research.md`) | HVAC segmentation necessity and model strategy | Training necessity conclusion; ResPointNet++, Boundary-CB, WSSS-ST analysis | Shapes future model pipeline; not fully implemented in active C# runtime | Researched Only |
| Phase 7 (`phase_7_training_workflow.md`) | End-to-end conceptual training workflow | Milestone-based training/deployment blueprint | Serves as plan; not yet fully executed | Planned / Conceptual |
| Phase 8 (`phase_8_final_output.md`) | Consolidated dataset/method summary | Large integrated summary and recommendations | Reference artifact; contains some assumptions that require runtime verification | Researched Only |
| Phase 9 (`phase_9_agentic_rag_knowledge_graph.md`) | Agentic RAG/KG pivot concept | Proposed non-DL reasoning pipeline using KG + LLM prompts | No code path integrated into active runner/API | Planned / Conceptual |
| Architecture doc (`PROJECT_ARCHITECTURE_CURRENT_STATE.md`) | Current-state implemented architecture map | Stage-by-stage implementation inventory aligned with current engine | Primary source for implemented-state truthing | Implemented and Active |

---

## 3) Algorithm / Method / Technique Inventory

| Name | Category | Where Found | Lifecycle Status | Phase Mentions | Pipeline Role | Immediate Research Source | Foundational Ref / Official Link | License / Access | Notes / Gaps |
|---|---|---|---|---|---|---|---|---|---|
| Voxel Grid downsampling | Geometric preprocessing | `PointCloudEngine/Filters/VoxelGridFilter.cs` | Implemented and Active | 3, 7, architecture | Stage 2 density reduction | `phase_3_bim_paper_analysis.md` | PCL-style voxel concept (general) | N/A algorithm | Implemented custom C# |
| Minimum-distance filtering | Geometric preprocessing | `PointCloudEngine/Filters/MinimumDistanceFilter.cs` | Implemented and Active | 3, 7 | Stage 2 hybrid mode pass | `phase_3_bim_paper_analysis.md` | Poisson-disk style concept (general) | N/A algorithm | Implemented as spatial hash approximation |
| Hybrid density reduction (voxel + min-distance) | Composite preprocessing | `HybridDensityReducer.cs` | Implemented and Active | structural edits, 7 | Stage 2 optional mode | `structural element detection pipeline edits.md` | Internal design | N/A | Confirmed active via `PipelineConfig` flags |
| Statistical Outlier Removal (median+MAD variant) | Noise filtering | `StatisticalOutlierRemovalFilter.cs` | Implemented and Active | architecture, benchmark tuning | Optional after Stage 2 | `PROJECT_ARCHITECTURE_CURRENT_STATE.md` | PCL SOR family (adapted robust stat variant) | N/A | Custom robust variant differs from standard mean+std |
| DBSCAN noise filtering | Clustering/noise | `DbscanNoiseFilter.cs` | Implemented and Active | 5, architecture | Optional Stage 3b | `phase_5_benchmark_methods.md` | DBSCAN (Ester et al., 1996) | N/A | Custom grid-neighbor DBSCAN implementation |
| KD-tree nearest neighbors | Spatial indexing | `Normals/KdTree.cs` | Implemented and Active | architecture | Used by normals/segmentation | architecture doc | Standard kd-tree method | N/A | Custom implementation |
| Normal estimation via local PCA/SVD | Surface analysis | `Normals/NormalEstimator.cs` | Implemented and Active | 3, architecture | Stage 3 | `phase_3_bim_paper_analysis.md` | PCA-based normal estimation convention | N/A | Uses MathNet SVD |
| Region Growing segmentation | Segmentation | `Segmentation/RegionGrowingSegmenter.cs` | Implemented and Active | 3, architecture | Stage 4 core clustering | `phase_3_bim_paper_analysis.md` | PCL-like region growing family | N/A | Curvature-sorted seed logic |
| Post-assign orphan reassignment | Segmentation refinement | `Segmentation/SegmentationPostAssigner.cs` | Implemented and Active | architecture | Optional Stage 4b refinement | architecture doc | Internal heuristic | N/A | Practical completeness pass |
| PCA segment feature extraction | Feature engineering | `Features/PcaFeatureExtractor.cs` | Implemented and Active | 3, 5, architecture | Stage 5 descriptors for ML | `phase_5_benchmark_methods.md` | PCA (Jolliffe) | N/A | Produces linearity/planarity/etc |
| Segment-level placeholder classification | Inference placeholder | `PlaceholderSegmentClassifier.cs` | Implemented and Active | architecture | Stage 6 optional no-op classification | architecture doc | Internal placeholder | N/A | All labels `Unknown` |
| Legacy RANSAC plane fitting | Model fitting | `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` | Implemented but Legacy/Archived | 3, archival plan | Former Stage 5 | `archival_plan.md` | RANSAC (Fischler & Bolles 1981) | N/A | Archived; not active path |
| Legacy plane orientation labeling | Heuristic classification | `Legacy/Models/DetectedPlane.cs` | Implemented but Legacy/Archived | archival docs | Former wall/floor mapping | `archival_plan.md` | Internal heuristic | N/A | Archived |
| Legacy bbox-based segment classification | Heuristic classification | `Legacy/extract_segments.py` | Implemented but Legacy/Archived | 2, archival docs | Historical Stage 4 output classifier | `Legacy/README.md` | Internal heuristic | N/A | Archived due to weak semantics |
| Random Forest classifier | Classical ML | `ml/train_segment_classifier.py`, `ml/train_pointwise_rf.py` | Implemented and Active (ML workspace prototype) | 3, 5, 6, 7 | Planned Tier 2 model baseline | `phase_5_benchmark_methods.md` | scikit-learn RF docs | BSD-3-Clause (library) | Prototype scripts; production model not yet wired in C# |
| XGBoost | Classical ML boosting | Mentioned in docs, optional in requirements | Planned / Conceptual | 3, 5, 7 | Candidate Tier 2 alternative | `phase_5_benchmark_methods.md` | [XGBoost repo](https://github.com/dmlc/xgboost) | Apache-2.0 | Not active in scripts by default |
| CRF-like smoothing | Post-processing | `ml/crf_smooth.py` (majority kNN smoothing) | Implemented and Active (prototype) | 5, 6, 7 | Label smoothing after classifier | `phase_5_benchmark_methods.md` | CRF concept papers | Varies by library; custom script here | This script is CRF-like, not full probabilistic dense CRF |
| Per-point neighborhood PCA features | Feature engineering | `ml/train_pointwise_rf.py` | Implemented and Active (prototype) | 3, 5, 6 | Tier 2 pointwise feature path | `phase_3_bim_paper_analysis.md` | PCA local descriptors | N/A | Uses sklearn PCA per kNN patch |
| S3DIS conversion workflow | Data engineering | `ml/s3dis_converter.py` | Implemented and Active | ML README | Dataset ingestion/prep | `ml/README.md` | S3DIS dataset source | Dataset terms apply | Custom converter with metadata/index |
| S3DIS instance visualization export | Data tooling | `ml/s3dis_visualize_labels.py` | Implemented and Active | ML README | Visual QA / MCP testing | `ml/README.md` | Internal script | N/A | Generates colored XYZ + JSON |
| PointNet | Deep learning segmentation | Research docs only | Researched Only | 3, 5 | Candidate DL baseline family | `phase_5_benchmark_methods.md` | Qi et al. 2017 | Paper/code-specific | Not implemented locally |
| PointNet++ | Deep learning segmentation | Research docs only | Researched Only | 3, 5, 6 | Candidate DL family | `phase_5_benchmark_methods.md` | Qi et al. 2017 | Paper/code-specific | Not implemented locally |
| ResPointNet++ | Deep learning segmentation | Research docs + external repo refs | Researched Only | 3, 4, 5, 6, 7 | Proposed Tier 3 primary model | `phase_6_hvac_segmentation_research.md` | [ResPointNet2 repo](https://github.com/PointCloudYC/ResPointNet2) | Repo MIT (code) | Requires external training infra |
| KPConv | Deep learning segmentation | Research docs only | Researched Only | 5, 6, 7 | Alternative Tier 3 backbone | `phase_5_benchmark_methods.md` | Thomas et al., ICCV 2019 | Paper/code-specific | Not implemented locally |
| RandLA-Net | Deep learning segmentation | Research docs only | Researched Only | 5, 6, 7 | Speed-oriented Tier 3 alternative | `phase_5_benchmark_methods.md` | Hu et al., CVPR 2020 | Paper/code-specific | Not implemented locally |
| Point Transformer v3 | Deep learning segmentation | Research docs only | Researched Only | 5, 6, 7 | Advanced Tier 3 alternative | `phase_5_benchmark_methods.md` | Wu et al., CVPR 2024 | Paper/code-specific | Not implemented locally |
| Boundary-CB / Density-CB | Loss strategy | Research docs only | Researched Only | 5, 6, 7 | Tail-class/imbalance mitigation | `phase_6_hvac_segmentation_research.md` | arXiv:2601.19128 | Under-review paper | Not implemented locally |
| SQN | Weakly-supervised segmentation | Research docs only | Researched Only | 5 | Sparse-label alternative | `phase_5_benchmark_methods.md` | ECCV 2022 | Paper/code-specific | Not implemented locally |
| GrowSP | Unsupervised segmentation | Research docs only | Researched Only | 5 | Label-free alternative | `phase_5_benchmark_methods.md` | CVPR 2023 | Paper/code-specific | Not implemented locally |
| Point-SAM | Foundation-model segmentation | Research docs only | Researched Only | 5 | Prompt-based segmentation path | `phase_5_benchmark_methods.md` | Point-SAM publications | Paper/code-specific | Not implemented locally |
| WSSS-ST | Weakly-supervised self-training | Research docs only | Researched Only | 6, 7 | 1%-label adaptation strategy | `phase_6_hvac_segmentation_research.md` | Automation in Construction 2023 | Paper/code-specific | Not implemented locally |
| RBLSIA synthetic generation | Synthetic-data methodology | Research docs only | Planned / Conceptual | 4, 8 | Future synthetic MEP data generation | `phase_4_hvac_dataset_search.md` | RBLSIA papers | Method-level | No local implementation found |
| Agentic RAG + KG classification | AI reasoning pipeline | Phase 9 doc | Planned / Conceptual | 9 | Proposed pivot from DL | `phase_9_agentic_rag_knowledge_graph.md` | LLM+KG method landscape | API/commercial constraints vary | No active code integration |

---

## 4) Library / Dependency Inventory

| Name | Version (detected) | Where Used | Purpose | Code Location | Official Docs | Official Repo | License | Free/Restricted Notes | Custom Alternative Present? |
|---|---|---|---|---|---|---|---|---|---|
| MathNet.Numerics | 5.0.0 | C# engine | Linear algebra/SVD for PCA and normals | `PointCloudEngine.csproj`, `NormalEstimator.cs`, `PcaFeatureExtractor.cs` | [mathnet.github.io](https://mathnet.github.io/) | [mathnet/mathnet-numerics](https://github.com/mathnet/mathnet-numerics) | MIT | Free OSS | No (used directly) |
| .NET SDK / Base Class Library | net10.0 target | All C# projects | Runtime, collections, I/O, ASP.NET host | all `.csproj` target `net10.0` | [.NET docs](https://learn.microsoft.com/dotnet/) | [dotnet/runtime](https://github.com/dotnet/runtime) | MIT | Free OSS | N/A |
| ASP.NET Core | implicit via Web SDK | API project | HTTP endpoints, auth, hosting, rate limiting | `PointCloudPipeline.Api.csproj`, `Program.cs` | [ASP.NET Core docs](https://learn.microsoft.com/aspnet/core/) | [dotnet/aspnetcore](https://github.com/dotnet/aspnetcore) | MIT | Free OSS | N/A |
| NumPy | `>=1.24` | ML scripts | Arrays/numerical operations, loading/saving | `ml/requirements.txt`, multiple scripts | [NumPy docs](https://numpy.org/doc/stable/) | [numpy/numpy](https://github.com/numpy/numpy) | BSD-style | Free OSS | Partial custom possible, not practical |
| pandas | `>=2.0` | ML scripts | CSV/dataframe joins | `ml/requirements.txt`, `train_segment_classifier.py` | [pandas docs](https://pandas.pydata.org/docs/) | [pandas-dev/pandas](https://github.com/pandas-dev/pandas) | BSD-3-Clause | Free OSS | Could replace with csv module (less ergonomic) |
| scikit-learn | `>=1.3` | ML scripts | RF, KNN, train/test split, metrics | `ml/requirements.txt`, training/smoothing scripts | [scikit-learn docs](https://scikit-learn.org/stable/) | [scikit-learn/scikit-learn](https://github.com/scikit-learn/scikit-learn) | BSD-3-Clause | Free OSS | Not currently replaced |
| SciPy | `>=1.10` | ML requirements | Scientific stack support | `ml/requirements.txt` | [SciPy docs](https://scipy.org/) | [scipy/scipy](https://github.com/scipy/scipy) | BSD-style | Free OSS | No |
| joblib | `>=1.3` | ML scripts | Model persistence | `ml/requirements.txt`, `train_segment_classifier.py` | [joblib docs](https://joblib.readthedocs.io/) | [joblib/joblib](https://github.com/joblib/joblib) | BSD-3-Clause | Free OSS | Could use pickle manually |
| XGBoost (optional) | commented `>=2.0` | Planned ML | Gradient boosting classifier option | `ml/requirements.txt` comment | [XGBoost docs](https://xgboost.readthedocs.io/) | [dmlc/xgboost](https://github.com/dmlc/xgboost) | Apache-2.0 | Free OSS | RF baseline exists |
| RhinoCommon (legacy) | not pinned here | Archived Rhino plugin | Geometry/BIM plugin APIs | `Legacy/BimGenerator/BimGenerator.csproj` | [Rhino developer docs](https://developer.rhino3d.com/) | Vendor SDK | Proprietary vendor SDK terms | Requires Rhino ecosystem | Replaced direction: JSON->Revit/MCP plan |
| Revit API / MCP adapters | not in active repo | Mentioned in research plans | Future BIM element creation path | research docs only | [Autodesk Revit API docs](https://www.revitapidocs.com/) | Vendor API | Proprietary | Not currently implemented in active code | N/A |

---

## 5) Dataset / Benchmark Inventory

Note: this table tracks referenced datasets/benchmarks; not all are locally downloaded.

| Dataset / Benchmark | Related Phases | Project Use State | Official Source | Access Status | License / Terms (verified where possible) | Free vs Restricted | Relevance / Impact | Status Tag |
|---|---|---|---|---|---|---|---|---|
| Craslab (Zenodo 7948116) | 1,2,3,8 | Primary structural test candidate | [Zenodo record](https://zenodo.org/records/7948116) | Public download | Reported CC BY 4.0 in phase docs; direct Zenodo page fetch blocked in this environment | Likely free academic reuse | Direct ASCII compatibility, 33 labels, IFC pairing | Unverified |
| 3DSES Gold/Silver/Bronze | 1,2,8 | Secondary/extended indoor training/testing candidate | [Zenodo 13323342](https://zenodo.org/records/13323342) | Public download | Conflicting references (CC BY 4.0 vs CC BY-SA in web result); requires manual confirmation | Likely free with attribution/share-alike constraints | High BIM alignment, NPY format bridge needed | Unverified |
| InLUT3D (Zenodo 12804009) | 1,2,8 | HVAC-adjacent indoor supplement | [Zenodo 12804009](https://zenodo.org/records/12804009) | Public download | Web results suggest CC BY-NC-4.0; manual record confirmation needed | Non-commercial if CC BY-NC confirmed | Adds radiator/lighting/device classes | Unverified |
| S3DIS | 1,2,8 | Applied/awaiting access | [Dataset page/form](https://ai.stanford.edu/~cszhang/Projects/S3DIS/) | Request/form-based | Non-redistribution + non-commercial academic constraints (from access form summary) | Restricted | Strong structural labels | Unverified |
| ScanNet | 1,2,8 | Considered / future | [ScanNet site](https://www.scan-net.org/) | ToU agreement required | ScanNet ToU for data; code MIT ([site license section](https://www.scan-net.org/)) | Restricted data use | Large-scale indoor benchmark | Researched Only |
| ScanNet200 | 1,2 | Considered / future | [ScanNet ecosystem](https://www.scan-net.org/) | Same as ScanNet | Same ToU context | Restricted data use | Rich label taxonomy | Researched Only |
| ScanNet++ | 1,2,8 | Considered / future high-fidelity benchmark | [Project/docs](https://scannetpp.mlsg.cit.tum.de/scannetpp/documentation) | Application/token (per phase docs) | License terms not confirmed in gathered fetches | Unknown | High-fidelity TLS indoor benchmark | Unverified |
| LiDAR-Net | 1,2,8 | Considered for robust training | [LiDAR-Net site](http://lidar-net.njumeta.com/) | Appears downloadable | License not found in collected results | Unknown | Large indoor MLS with noise realism | Unverified |
| Matterport3D | 1,2 | Supplemental considered | [Matterport legal](https://matterport.com/legal/matterport-end-user-license-agreement-academic-use-model-data) | Application/terms | Academic/non-commercial terms | Restricted | Large indoor corpus, lower geometric fidelity for BIM | Researched Only |
| Indoor Modelling (ISPRS benchmark) | 1,2 | Geometric evaluation reference | [ISPRS benchmark page](http://www2.isprs.org/commissions/comm4/wg5/benchmark-on-indoor-modelling.html) | Public | Terms not fully captured | Likely free benchmark access | Geometric eval with reference models | Unverified |
| PSNet5 | 4,6,7,8 | Proposed primary HVAC DL training source | [ResPointNet2 repo](https://github.com/PointCloudYC/ResPointNet2) | Download links in repo | Repo license MIT (code); dataset-specific terms unclear | Unknown dataset terms | Key available industrial HVAC-adjacent labels | Unverified |
| Industrial3D | 4,5,6,8 | Monitoring pending release | [Industrial3D repo](https://github.com/PointCloudYC/Industrial3D) | Under review / not fully released | Repo marked GPL-3.0; dataset release pending | Not fully accessible yet | Most aligned HVAC/MEP benchmark | Researched Only |
| CLOI | 4,6,8 | Request-only target | [Figshare DOI mention](https://doi.org/10.6084/m9.figshare.7355141) | Request-only/private files per docs | Terms uncertain | Restricted | Strong industrial fitting classes | Unverified |
| UGD (Underground Garage Dataset) | 4,8 | Download-now recommendation in docs | Zenodo link referenced in phase docs | Claimed available | Specific license not verified from direct source | Unknown | Bridges structural + MEP | Unverified |
| Pipework dataset | 4,8 | Object-level augmentation candidate | [EIF Lab source](https://dhmun.net/) | Download indicated in docs | Terms not verified | Unknown | Fitting-level labels, not full scenes | Unverified |
| Purdue Open-Ceiling MEP dataset | 4,8 | Contact authors | Purdue publication/e-pubs references | Not public | Terms unavailable | Restricted | Real building open-ceiling MEP relevance | Unverified |
| BIMNet (IFC-based) | 4 | Mentioned/low relevance | buildingSMART-related mention in docs | Unclear | Unclear | Unknown | Structural IFC focus more than HVAC | Unverified |
| SemanticKITTI | 1 | Low relevance benchmark only | [semantic-kitti.org](http://www.semantic-kitti.org/) | Public | License not captured here | Unknown | Outdoor driving-only | Researched Only |
| Semantic3D | 1 | Low relevance benchmark only | [semantic3d.net](http://www.semantic3d.net/) | Public | License not captured here | Unknown | Outdoor-only | Researched Only |
| Paris-Lille-3D | 1 | Low relevance benchmark only | [dataset site](https://npm3d.fr/paris-lille-3d) | Public | License not captured | Unknown | Outdoor-only | Researched Only |
| Toronto-3D | 1 | Low relevance benchmark only | [GitHub](https://github.com/WeikaiTan/Toronto-3D) | Public | License not confirmed in this run | Unknown | Outdoor-only | Unverified |
| ModelNet | 1 | Low relevance (object pretraining) | [ModelNet site](https://modelnet.cs.princeton.edu/) | Public | Terms not verified | Unknown | Object-level only | Researched Only |
| ShapeNet | 1 | Low relevance (object/part) | [ShapeNet](https://shapenet.org/) | Registration/licensed use | Terms not verified in this run | Restricted/conditional | Not scene-level indoor BIM | Unverified |
| Redwood/TUM RGB-D/ETH3D/ICL-NUIM | 1 | Reviewed and deprioritized | official benchmark pages | Public | Terms vary; not deeply verified here | Mostly free academic | Registration/reconstruction-focused, no semantic labels | Researched Only |

---

## 6) Custom Implementation Inventory (Project-owned algorithmic code)

| Custom Component | What It Is | Location | Library Alternative(s) | Why Custom (evidence/inference) | Evidence Strength | Status |
|---|---|---|---|---|---|---|
| `VoxelGridFilter` | Voxel centroid downsampling | `PointCloudEngine/Filters/VoxelGridFilter.cs` | PCL/Open3D voxel filters | Keep geometric preprocessing natively in C# engine | Explicit comments + implementation | Implemented and Active |
| `MinimumDistanceFilter` | Spatial-hash distance thinning | `PointCloudEngine/Filters/MinimumDistanceFilter.cs` | Poisson disk implementations (Open3D/PCL) | Lightweight second pass integrated with pipeline config | Inferred from design comments + usage | Implemented and Active |
| `StatisticalOutlierRemovalFilter` | Robust SOR using median+MAD | `PointCloudEngine/Filters/StatisticalOutlierRemovalFilter.cs` | PCL SOR / Open3D statistical outlier removal | Adapted thresholding for mixed-density indoor scans | Explicit code comments | Implemented and Active |
| `DbscanNoiseFilter` | DBSCAN via grid-neighbor search | `PointCloudEngine/Filters/DbscanNoiseFilter.cs` | sklearn/Open3D/PCL DBSCAN | Keep full C# runtime path without Python dependency | Inferred from architecture separation | Implemented and Active |
| `KdTree` | In-house nearest-neighbor index | `PointCloudEngine/Normals/KdTree.cs` | SciPy KDTree, FLANN, nanoflann wrappers | Deterministic in-process structure for C# stages | Explicit class documentation | Implemented and Active |
| `NormalEstimator` | PCA/SVD normal + curvature estimation | `PointCloudEngine/Normals/NormalEstimator.cs` | PCL normal estimation modules | Unified with custom KD-tree and pipeline context | Explicit stage coupling | Implemented and Active |
| `RegionGrowingSegmenter` | Curvature-seeded region growing | `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs` | PCL region growing segmentation | In-engine segmentation control + metrics | Explicit implementation | Implemented and Active |
| `SegmentationPostAssigner` | Orphan point reassignment | `PointCloudEngine/Segmentation/SegmentationPostAssigner.cs` | Custom post-labeling heuristics externally | Improve segment completeness before feature export | Inferred from stage docs/logging | Implemented and Active |
| `PcaFeatureExtractor` | Segment-level geometric feature extraction | `PointCloudEngine/Features/PcaFeatureExtractor.cs` | Could be done in Python only | Keeps feature export integrated in C# runtime | Explicit architecture docs | Implemented and Active |
| `XyzFileHandler` | XYZ parser/writer with artifact formats | `PointCloudEngine/IO/XyzFileHandler.cs` | PCL/Open3D I/O readers | Narrow format control + deterministic artifacts | Explicit stage usage | Implemented and Active |
| `s3dis_converter.py` | Dataset converter to pipeline-ready structure | `ml/s3dis_converter.py` | Existing conversion scripts in external repos | Needed data contract for this specific pipeline | Inferred + README description | Implemented and Active |
| `crf_smooth.py` | kNN majority smoothing post-step | `ml/crf_smooth.py` | pydensecrf / graph-CRF libs | Simple practical smoothing baseline | Explicit script description | Implemented and Active |
| Legacy `RansacPlaneFitter` | Archived Stage-5 plane fitter | `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` | Modern ML-based labeling path | Historical prototype superseded by PCA+RF plan | Explicit legacy README + obsolete attribute | Implemented but Legacy/Archived |
| Legacy `extract_segments.py` | Archived bbox classifier + Revit payload | `Legacy/extract_segments.py` | ML-based segment/point classification | Historical fast prototype, poor semantic robustness | Explicit legacy README rationale | Implemented but Legacy/Archived |

---

## 7) Traceability Matrix (Core)

| Project Component | Code Location | Pipeline Stage | Research Phase | Algorithm / Method | Immediate Research Source | Foundational Reference | Why Chosen | Implementation Type | Official Repo / Docs | License / Cost Status | Verification Status |
|---|---|---|---|---|---|---|---|---|---|---|---|
| CLI orchestration | `PipelineRunner/Program.cs` | Global orchestration | Architecture | Staged deterministic execution | `PROJECT_ARCHITECTURE_CURRENT_STATE.md` | Internal architecture | Reproducible batch flow | Custom | .NET docs | MIT ecosystem | Verified in code |
| Density reduction | `DensityReductionStage.cs` + filters | 2 | 3, structural edits | Voxel / Hybrid | `phase_3_bim_paper_analysis.md` | Voxel filtering canon | Runtime reduction + controllable fidelity | Custom | Internal code docs | N/A | Verified in code |
| SOR option | `StatisticalOutlierRemovalFilter.cs` | 2a | architecture, benchmark tuning | Robust SOR | `PROJECT_ARCHITECTURE_CURRENT_STATE.md` | SOR family | Handle noisy scans after downsampling | Custom | Internal code docs | N/A | Verified in code |
| Normal estimation | `NormalEstimator.cs` | 3 | 3 | Local PCA/SVD normals | `phase_3_bim_paper_analysis.md` | PCA normal estimation literature | Required for smoothness segmentation | Custom + MathNet | MathNet docs | MIT dependency | Verified in code |
| DBSCAN option | `DbscanNoiseRemovalStage.cs` | 3b | 5 | DBSCAN | `phase_5_benchmark_methods.md` | DBSCAN paper | Remove sparse noise before segmentation | Custom | Internal code docs | N/A | Verified in code |
| Region growing | `RegionGrowingSegmenter.cs` | 4 | 3 | Region growing by normal similarity | `phase_3_bim_paper_analysis.md` | Region-growing segmentation family | Coherent geometric clusters | Custom | Internal code docs | N/A | Verified in code |
| Post-assign | `SegmentationPostAssigner.cs` | 4b | architecture | Neighbor-consistency reassignment | Architecture doc | Internal heuristic | Reduce orphan points/gaps | Custom | Internal code docs | N/A | Verified in code |
| PCA features | `PcaFeatureExtractionStage.cs`, `PcaFeatureExtractor.cs` | 5 | 3,5 | PCA eigen-feature descriptors | `phase_5_benchmark_methods.md` | PCA (Jolliffe) | Tier-2 ML handoff | Custom + MathNet | MathNet docs | MIT dependency | Verified in code |
| Segment classifier seam | `ISegmentClassifier.cs`, `SegmentClassificationStage.cs` | 6 optional | 3,7 | Inference interface contract | `phase_7_training_workflow.md` | N/A | Prepare for future model plug-in | Custom | Internal code docs | N/A | Verified in code |
| Placeholder classifier | `PlaceholderSegmentClassifier.cs` | 6 optional | architecture | Constant unknown label | Architecture doc | N/A | Keep stage seam without model | Custom | Internal code docs | N/A | Verified in code |
| API job runner | `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs` | Global orchestration | Architecture | Same staged pipeline as CLI | Architecture doc | Internal architecture | Service wrapper around engine | Custom | ASP.NET docs | MIT ecosystem | Verified in code |
| API auth | `ApiKeyAuthenticationHandler.cs` | API boundary | Architecture | API key auth | API code | ASP.NET auth model | Lightweight prototype security | Custom | ASP.NET docs | MIT ecosystem | Verified in code |
| Segment feature export | `SegmentFeatureCsvWriter.cs` + `SEGMENT_FEATURES_CSV.md` | Stage 5 output | 5,7 | Tabular feature contract | `phase_5_benchmark_methods.md` | Classical ML pipeline patterns | Stable handoff to ML workspace | Custom | Internal docs | N/A | Verified in code/docs |
| Tier-2 RF prototype | `ml/train_pointwise_rf.py` | ML (outside C# runtime) | 3,5,6,7 | RF on neighborhood PCA | `phase_6_hvac_segmentation_research.md` | sklearn RF | Fast no-GPU baseline | Library + custom scripts | scikit-learn docs | BSD-3-Clause | Verified in code |
| CRF-like smoothing prototype | `ml/crf_smooth.py` | ML post-process | 5,6 | kNN majority smoothing | `phase_5_benchmark_methods.md` | CRF family concept | Spatial consistency cleanup | Custom script | sklearn neighbors docs | BSD-3-Clause deps | Verified in code |
| Dataset ingestion (S3DIS) | `ml/s3dis_converter.py` | Data prep | 1,2,8 | Conversion/indexing pipeline | `phase_2_indoor_focus.md` | S3DIS source format docs | Bridge dataset to active engine format | Custom script | S3DIS source pages | restricted data terms | Verified in code, terms partial |
| Legacy RANSAC | `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` | Archived former 5 | 3, archival docs | RANSAC plane fitting | `archival_plan.md` | Fischler & Bolles 1981 | Historical structural labeling path | Custom legacy | Legacy README | N/A | Verified in code (archived) |
| Legacy bbox classifier | `Legacy/extract_segments.py` | Archived external path | 2, archival docs | bbox heuristic classification | Legacy README | Internal heuristic | Historical quick prototype | Custom legacy | Legacy README | N/A | Verified in code (archived) |
| Planned DL training path | research docs only | Future Tier 3 | 5,6,7 | ResPointNet++ / KPConv / Boundary-CB | `phase_6_hvac_segmentation_research.md` | cited papers + repos | Needed for fine HVAC classes | Planned | ResPointNet2 / Industrial3D repos | mixed (MIT/GPL, data terms vary) | Unverified implementation |
| Planned Agentic KG path | phase 9 doc | Conceptual alternative | 9 | RAG + KG + LLM prompting | `phase_9_agentic_rag_knowledge_graph.md` | LLM/KG landscape | Explainability + lower infra burden | Planned | LLM provider docs | API/usage dependent | Unverified implementation |

---

## 8) Evidence Gaps / Unresolved Items

1. Craslab Zenodo license not directly verified due to 403 fetch in this environment; currently sourced from phase docs only.
2. 3DSES license conflict: phase docs say CC BY 4.0, web result suggests CC BY-SA 4.0.
3. InLUT3D exact license requires direct source confirmation (web result suggests CC BY-NC-4.0).
4. ScanNet++ exact license/ToU not confirmed in this run.
5. LiDAR-Net licensing terms not found in collected sources.
6. UGD license terms not confirmed from primary source.
7. PSNet5 dataset terms distinct from repository code license are unclear.
8. Industrial3D repository license captured (GPL-3.0) but full dataset release terms pending acceptance.
9. CLOI availability and legal usage terms remain request-based and not machine-verified here.
10. Purdue Open-Ceiling MEP dataset publication exists but dataset release terms unavailable.
11. Matterport3D terms are restrictive and versioned; exact clause set should be captured in final dossier citation pack.
12. S3DIS access agreement details require direct capture of canonical form text for legal precision.
13. Phase 3 statement "pipeline stops at Stage 4" conflicts with current active code (Stages 5-6 optional exist).
14. Some phase docs still treat `extract_segments.py` as active compatibility path while it is archived.
15. Phase-level benchmark numbers include estimates and should be separated from measured local experiment results.
16. `phase_9` agentic pivot is not reflected in active architecture/runtime design docs.
17. Revit/MCP production integration appears in plans only; no implemented production adapter in active codebase.
18. Several algorithm references in phase docs lack DOI-level citation details in current repo markdown.

---

## Source Pack (External URLs used in Stage 1 verification)

- ScanNet official site and ToU statement: [scan-net.org](https://www.scan-net.org/)
- MathNet.Numerics repo/license: [mathnet/mathnet-numerics](https://github.com/mathnet/mathnet-numerics)
- scikit-learn repo/license: [scikit-learn/scikit-learn](https://github.com/scikit-learn/scikit-learn)
- NumPy license/docs: [numpy.org](https://numpy.org/doc/stable/license.html)
- pandas repo/license: [pandas-dev/pandas](https://github.com/pandas-dev/pandas)
- SciPy license: [scipy/scipy LICENSE](https://github.com/scipy/scipy/blob/main/LICENSE.txt)
- XGBoost repo/license: [dmlc/xgboost](https://github.com/dmlc/xgboost)
- joblib repo/license: [joblib/joblib](https://github.com/joblib/joblib)
- ASP.NET Core license: [dotnet/aspnetcore LICENSE](https://github.com/dotnet/aspnetcore/blob/main/LICENSE.txt)
- Matterport legal terms pages: [Matterport legal](https://matterport.com/legal/matterport-end-user-license-agreement-academic-use-model-data)
- ResPointNet2 repo: [PointCloudYC/ResPointNet2](https://github.com/PointCloudYC/ResPointNet2)
- Industrial3D repo: [PointCloudYC/Industrial3D](https://github.com/PointCloudYC/Industrial3D)
- Trans2Net repo: [JingShuju/Trans2Net](https://github.com/JingShuju/Trans2Net)
- 3DSES record: [Zenodo 13323342](https://zenodo.org/records/13323342)
- Craslab record: [Zenodo 7948116](https://zenodo.org/records/7948116)
- InLUT3D record: [Zenodo 12804009](https://zenodo.org/records/12804009)

---

## Stage 1 Counting Snapshot

- Algorithms / methods captured: **35**
- Libraries / dependencies captured: **11**
- Datasets / benchmarks captured: **24**
- Unresolved evidence items: **18**

