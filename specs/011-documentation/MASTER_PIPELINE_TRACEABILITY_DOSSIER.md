# Master Pipeline Traceability Dossier

This is the polished Stage 2 master dossier derived from Stage 1 evidence.

## 1. Executive Summary

`PointCloudPipeline` currently runs a staged geometric pipeline in C# (CLI and API), while advanced semantic HVAC modeling remains in research/planning plus Python prototypes.[1](#ref-1)[2](#ref-2)

## 2. How To Read This Document

### Status categories

- Implemented and Active
- Implemented but Legacy/Archived
- Researched Only
- Planned / Conceptual
- Unverified

### Component categories

- Custom implementation
- External dependency
- Free/Open-source
- Restricted/terms-based
- Commercial/vendor ecosystem

## 3. Current Implemented Pipeline

| Order | Stage | Input | Output | Status |
|---|---|---|---|---|
| 1 | Read | file path | `InputCloud` | Implemented and Active |
| 2 | Density reduction | `InputCloud` | `ReducedCloud` | Implemented and Active |
| 2a | SOR (optional) | reduced cloud | filtered reduced cloud | Implemented and Active |
| 3 | Normals | `ReducedCloud` | `PointsWithNormals` | Implemented and Active |
| 3b | DBSCAN (optional) | reduced+normals | filtered set | Implemented and Active |
| 4 | Region growing | normals | `Segments` | Implemented and Active |
| 4b | Post-assign (optional) | segments+orphans | refined segments | Implemented and Active |
| 5 | PCA features | segments | `SegmentFeatures` | Implemented and Active |
| 6 | Segment classification (optional placeholder) | features | `SegmentClassifications` | Implemented and Active |

## 4. Architecture and Pipeline Relationship

- `PointCloudEngine`: core algorithmic modules
- `PipelineRunner`: CLI composition root
- `PointCloudPipeline.Api`: queued API wrapper for same stage graph
- `ml/`: separate training/prototyping boundary
- `Legacy/` + `PointCloudEngine/Legacy/`: archived code paths

## 5. Phase-by-Phase Research Contribution

- Phase 1-2: dataset discovery and indoor filtering
- Phase 3: BIM paper and tiered method roadmap
- Phase 4: HVAC dataset hunt and scarcity mapping
- Phase 5: benchmark method synthesis
- Phase 6: HVAC segmentation model necessity analysis
- Phase 7: conceptual training workflow
- Phase 8: consolidated recommendation report
- Phase 9: agentic RAG/KG conceptual pivot

## 6. Algorithm / Method / Technique Encyclopedia (Condensed)

### Implemented and Active

- voxel grid, minimum-distance, hybrid reduction
- robust SOR, DBSCAN noise filter
- KD-tree, normal estimation (PCA/SVD)
- region growing + post-assign refinement
- segment PCA features
- optional placeholder classifier seam

### Implemented but Legacy/Archived

- RANSAC plane fitting
- plane orientation heuristic labeling
- legacy Python bbox segment classifier

### Researched / Planned

- RF/XGBoost production integration
- CRF full probabilistic post-processing
- DL backbones (ResPointNet++, KPConv, RandLA-Net, PTv3)
- Boundary-CB, WSSS-ST, RBLSIA synthetic workflow
- Agentic RAG + Knowledge Graph path

## 7. Library and Dependency Audit

- MathNet.Numerics 5.0.0 (MIT)
- .NET/ASP.NET Core stack (MIT ecosystem)
- numpy/pandas/scikit-learn/scipy/joblib (free OSS)
- xgboost optional (Apache-2.0)
- RhinoCommon in archived legacy plugin path

## 8. Custom Implementation Rationale

Major custom components were built to keep preprocessing deterministic and native in C# while preserving a separate Python experimentation lane for model training:

- custom filters (`VoxelGridFilter`, `MinimumDistanceFilter`, `StatisticalOutlierRemovalFilter`, `DbscanNoiseFilter`)
- custom spatial/indexing and geometry analysis (`KdTree`, `NormalEstimator`, `RegionGrowingSegmenter`, `SegmentationPostAssigner`)
- custom feature and IO contracts (`PcaFeatureExtractor`, `XyzFileHandler`, segment CSV schema)
- custom data-prep tools in `ml/` (`s3dis_converter.py`, visualization and smoothing scripts)

## 9. Dataset and Benchmark Audit

### High-priority decision datasets

- Craslab
- 3DSES
- InLUT3D
- S3DIS
- ScanNet / ScanNet200 / ScanNet++
- PSNet5
- Industrial3D
- UGD

### Current evidence caveat

Several dataset licenses/terms remain unverified or require direct manual reconfirmation from canonical pages.

## 10. Master Traceability Matrix (Compact)

| Component | Code | Phase Link | Method | Implementation Type | Status |
|---|---|---|---|---|---|
| Runner orchestration | `PipelineRunner/Program.cs` | architecture | staged executor | custom | Implemented and Active |
| Density pipeline | `DensityReductionStage.cs` + filters | phase 3/structural edits | voxel/hybrid/SOR | custom | Implemented and Active |
| Normals | `NormalEstimationStage.cs` | phase 3 | PCA/SVD normals | custom + MathNet | Implemented and Active |
| Segmentation | `RegionGrowingStage.cs` | phase 3 | region growing | custom | Implemented and Active |
| Features | `PcaFeatureExtractionStage.cs` | phase 3/5 | PCA descriptors | custom + MathNet | Implemented and Active |
| API wrapper | `PointCloudPipeline.Api/*` | architecture | queued job processing | custom + ASP.NET | Implemented and Active |
| Legacy RANSAC | `PointCloudEngine/Legacy/*` | archival docs | RANSAC | custom legacy | Implemented but Legacy/Archived |
| Tier-2 prototypes | `ml/train_pointwise_rf.py` | phase 5/6/7 | RF + PCA | custom + sklearn | Implemented (prototype) |
| Tier-3 DL strategy | phase docs | phase 5/6/7 | DL backbones | planned | Planned / Conceptual |

## 11. Key Decision Log

1. Keep deterministic C# geometry pipeline active.
2. Archive RANSAC/heuristic legacy classification path.
3. Keep PCA feature export as core handoff to ML.
4. Keep trained semantic models in `ml/` prototype boundary until production integration is validated.
5. Prioritize indoor and HVAC-relevant datasets, with explicit access/license tracking.

## 12. Gaps and Unverified Items

Remaining unresolved items: 18 (same outstanding list as Stage 1 inventory snapshot), mainly licensing/access verification and doc-code alignment cleanup.

## 13. References

<a id="ref-1"></a>[1] `PointCloudPipeline/real data research/PIPELINE_TRACEABILITY_INVENTORY.md`

<a id="ref-2"></a>[2] `PointCloudPipeline/real data research/PROJECT_ARCHITECTURE_CURRENT_STATE.md`

<a id="ref-3"></a>[3] `PointCloudPipeline/PipelineRunner/Program.cs`

<a id="ref-4"></a>[4] `PointCloudPipeline/PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`

<a id="ref-5"></a>[5] `PointCloudPipeline/ml/README.md`

<a id="ref-6"></a>[6] `PointCloudPipeline/Legacy/README.md`

<a id="ref-7"></a>[7] `PointCloudPipeline/PointCloudEngine/Legacy/README.md`

<a id="ref-8"></a>[8] `PointCloudPipeline/real data research/phase_1_dataset_survey.md`

<a id="ref-9"></a>[9] `PointCloudPipeline/real data research/phase_2_indoor_focus.md`

<a id="ref-10"></a>[10] `PointCloudPipeline/real data research/phase_3_bim_paper_analysis.md`

<a id="ref-11"></a>[11] `PointCloudPipeline/real data research/phase_4_hvac_dataset_search.md`

<a id="ref-12"></a>[12] `PointCloudPipeline/real data research/phase_5_benchmark_methods.md`

<a id="ref-13"></a>[13] `PointCloudPipeline/real data research/phase_6_hvac_segmentation_research.md`

<a id="ref-14"></a>[14] `PointCloudPipeline/real data research/phase_7_training_workflow.md`

<a id="ref-15"></a>[15] `PointCloudPipeline/real data research/phase_8_final_output.md`

<a id="ref-16"></a>[16] `PointCloudPipeline/real data research/phase_9_agentic_rag_knowledge_graph.md`

# Master Pipeline Traceability Dossier

## 1. Executive Summary

This document is the Stage 2 master dossier for `PointCloudPipeline`, built from the Stage 1 evidence inventory and re-checked against repository code, research phase documents, architecture records, and external source pages.[1](#ref-1)[2](#ref-2) It is designed as a technical encyclopedia plus implementation audit, with explicit boundaries between what is implemented, what is archived, what is planned, and what is still unverified.[1](#ref-1)[3](#ref-3)

Current state in one sentence: the active C# pipeline is a deterministic staged geometry-processing pipeline (read -> density reduction -> normal estimation -> optional DBSCAN -> region growing -> PCA segment features -> optional placeholder classification), while most advanced HVAC semantic segmentation remains in research/planning documents and `ml/` prototypes.[2](#ref-2)[4](#ref-4)[5](#ref-5)

The repository includes:

- Active engine/runtime path in `PointCloudEngine`, `PipelineRunner`, and `PointCloudPipeline.Api`.[2](#ref-2)[6](#ref-6)
- ML prototyping scripts in `ml/` (Random Forest prototypes, S3DIS conversion, smoothing), not yet production-integrated into C# inference.[5](#ref-5)[7](#ref-7)
- Archived legacy paths (RANSAC Stage 5, legacy Python heuristic classifier, Rhino plugin artifacts) intentionally moved to legacy namespaces/folders.[8](#ref-8)[9](#ref-9)
- Nine phased research documents, architecture living docs, and benchmark notes that justify decisions and identify open gaps.[10](#ref-10)[11](#ref-11)

---

## 2. How To Read This Document

### 2.1 Status Labels

- `Implemented and Active`: present in current code and executed in active runtime paths.[2](#ref-2)[6](#ref-6)
- `Implemented but Legacy/Archived`: present in repository but explicitly archived and not in active flow.[8](#ref-8)[9](#ref-9)
- `Researched Only`: analyzed in phase documents but not implemented in active code.[10](#ref-10)
- `Planned / Conceptual`: intended future architecture/workflow, documented but not yet delivered.[12](#ref-12)[13](#ref-13)
- `Unverified`: evidence is incomplete, conflicting, or source access was blocked during collection.[1](#ref-1)

### 2.2 Component Type Labels

- `Custom implementation`: logic written in this repository.[4](#ref-4)
- `External dependency`: third-party package/framework used directly (C# or Python).[14](#ref-14)[15](#ref-15)
- `Free/Open-source`: permissive/public license, usually no direct payment required.[16](#ref-16)[17](#ref-17)
- `Restricted`: dataset/tool use governed by terms, applications, non-commercial clauses, or access approval.[18](#ref-18)[19](#ref-19)
- `Commercial`: licensed vendor ecosystem or potentially paid usage context.[20](#ref-20)

### 2.3 Citation Policy

Inline citations use numbered links like `[1](#ref-1)`. The final References section gives numbered anchors with source type and URL/path so claims can be audited quickly.

---

## 3. Current Implemented Pipeline

### 3.1 Actual Stage Order and Data Flow

The active execution order is defined in both CLI (`PipelineRunner/Program.cs`) and API job processor (`PipelineJobProcessor`), and both use the same stage list.[6](#ref-6)[21](#ref-21)

| Order | Stage | Purpose | Primary Input | Primary Output | Main Modules | Status |
|---|---|---|---|---|---|---|
| 1 | Read point cloud | Load source XYZ data | Input path in config | `InputCloud` | `ReadPointCloudStage`, `XyzFileHandler` | Implemented and Active |
| 2 | Density reduction | Reduce point density | `InputCloud` | `ReducedCloud` | `DensityReductionStage`, `VoxelGridDensityReducer` / `HybridDensityReducer` | Implemented and Active |
| 2a | SOR (optional) | Remove statistical outliers | Reduced cloud | Cleaner reduced cloud | `StatisticalOutlierRemovalFilter` | Implemented and Active |
| 3 | Normal estimation | Compute normals + curvature | `ReducedCloud` | `PointsWithNormals` | `NormalEstimationStage`, `NormalEstimator`, `KdTree` | Implemented and Active |
| 3b | DBSCAN (optional) | Remove DBSCAN noise points | `ReducedCloud`, `PointsWithNormals` | Filtered cloud/normals | `DbscanNoiseRemovalStage`, `DbscanNoiseFilter` | Implemented and Active |
| 4 | Region growing | Build smooth geometric segments | `PointsWithNormals` | `Segments` | `RegionGrowingStage`, `RegionGrowingSegmenter` | Implemented and Active |
| 4b | Post-assign (optional) | Reattach orphan points | Region growing result | Refined segments | `SegmentationPostAssigner` | Implemented and Active |
| 5 | PCA feature extraction | Compute segment descriptors | `Segments` | `SegmentFeatures` | `PcaFeatureExtractionStage`, `PcaFeatureExtractor` | Implemented and Active |
| 6 | Segment classification (optional) | Inference seam (placeholder) | `SegmentFeatures` | `SegmentClassifications` | `SegmentClassificationStage`, `PlaceholderSegmentClassifier` | Implemented and Active |

### 3.2 Inputs, Outputs, and Artifacts

- Primary runtime input format is ASCII XYZ-style point cloud text parsing through `XyzFileHandler`.[22](#ref-22)
- Optional output artifacts include filtered cloud, normals, segmented cloud, and segment feature CSV.[2](#ref-2)[23](#ref-23)
- Runner prints a structured JSON summary of point counts and stage metrics.[6](#ref-6)
- API exposes queued job processing and artifact listing endpoints over authenticated requests.[21](#ref-21)[24](#ref-24)

### 3.3 What the Pipeline Produces Today

Today, the implemented deliverable is geometric segmentation plus engineered feature output, not final HVAC semantic production inference.[2](#ref-2)[6](#ref-6) Segment classification exists only as a placeholder returning unknown labels unless a real classifier is wired later.[25](#ref-25)

---

## 4. Architecture and Pipeline Relationship

### 4.1 Responsibility Boundaries

- `PointCloudEngine`: domain logic (stages, models, filters, normals, segmentation, features, I/O contracts).[2](#ref-2)
- `PipelineRunner`: CLI composition root and execution reporting.[6](#ref-6)
- `PointCloudPipeline.Api`: service wrapper around same engine stages with in-memory job queue/repository.[21](#ref-21)[24](#ref-24)
- `ml/`: separate training/prototyping workspace, explicitly treated as architectural boundary from active C# runtime.[5](#ref-5)

### 4.2 Active vs Legacy Structure

- Legacy RANSAC and plane model are under `PointCloudEngine/Legacy` and explicitly marked obsolete/not active.[9](#ref-9)[26](#ref-26)
- Legacy Python bbox segment classifier is under `Legacy/extract_segments.py` and archived as superseded path.[8](#ref-8)[27](#ref-27)
- Solution file reflects active projects and keeps archived plugin path out of active runtime graph.[28](#ref-28)

### 4.3 Architecture Decision Pattern

The architecture favors deterministic staged preprocessing and feature export now, while preserving extension points (`ISegmentClassifier`) for future model-backed inference.[2](#ref-2)[29](#ref-29)

---

## 5. Phase-by-Phase Research Contribution

| Phase | Research Focus | Main Conclusion | Concrete Output | Influence Type | Current Impact |
|---|---|---|---|---|---|
| 1 | Broad point-cloud dataset landscape | Indoor/BIM relevance map, early dataset ranking | Dataset survey table | Research baseline | Informs dataset evaluation framing |
| 2 | Indoor dataset filtering and compatibility | Craslab and indoor shortlist emphasized; format compatibility table | Indoor-focused recommendations | Decision support | Supports current testing/data strategy |
| 3 | BIM paper + workflow reasoning | E57/ASCII strategy, method comparisons, tiered roadmap | Paper analysis + roadmap synthesis | Design rationale | Partly aligned, partly stale vs current code stage reality |
| 4 | HVAC/MEP dataset hunt | Severe public MEP data scarcity; PSNet5/UGD/Industrial3D priorities | HVAC dataset inventory | Dataset strategy | Future training prioritization |
| 5 | Benchmark methods | DL/classical taxonomy and ranking logic | Method encyclopedia | Algorithm selection support | Guides planned Tier 2/Tier 3 |
| 6 | HVAC segmentation necessity | Model training deemed mandatory for production-quality HVAC segmentation | Deep research synthesis | Strategic direction | Not yet fully implemented |
| 7 | End-to-end training workflow | Milestone-based conceptual implementation path | Workflow blueprint | Planning artifact | Planned only |
| 8 | Consolidated findings | Aggregated recommendations and summary tables | Final phase summary | Consolidation | Secondary reference |
| 9 | Agentic RAG pivot concept | Proposes explainable KG+LLM alternative | Concept note | Exploratory | Not integrated in active code |

Phase documents are primary decision narrative artifacts, while implementation truth is held by code and current architecture doc; both must be read together to avoid historical drift.[2](#ref-2)[10](#ref-10)[11](#ref-11)

---

## 6. Algorithm / Method / Technique Encyclopedia

### 6.1 Implemented and Active (Core Runtime)

| Method | What It Is | Why Used in Research/Practice | Why Used Here | Where Implemented | Lifecycle |
|---|---|---|---|---|---|
| Voxel Grid | Spatial binning + centroid replacement | Standard fast downsampling for large clouds | Reduce runtime/memory before normals/segmentation | `VoxelGridFilter.cs` | Implemented and Active |
| Minimum Distance filtering | Enforce point spacing via neighborhood checks | Preserves local shape better than pure voxel in some edge cases | Optional refinement in hybrid mode | `MinimumDistanceFilter.cs` | Implemented and Active |
| Hybrid density reduction | Voxel then min-distance | Combines speed + boundary preservation rationale | Configurable practical compromise | `HybridDensityReducer.cs` | Implemented and Active |
| SOR (robust variant) | Outlier rejection using neighborhood stats | Common preprocessing for noisy scans | Optional cleanup after density reduction | `StatisticalOutlierRemovalFilter.cs` | Implemented and Active |
| DBSCAN noise removal | Density-based clustering/noise marking | Robust unsupervised noise filtering | Optional post-normal cleanup | `DbscanNoiseFilter.cs` | Implemented and Active |
| Normal estimation (PCA/SVD) | Local covariance eigen-analysis for surface orientation | Required precursor for smoothness-based segmentation | Stage 3 normals/curvature generation | `NormalEstimator.cs` | Implemented and Active |
| KD-tree NN search | Spatial index for nearest-neighbor retrieval | Core primitive for normals/segmentation | Shared index for stage efficiency | `KdTree.cs` | Implemented and Active |
| Region Growing | Expands clusters by normal similarity and thresholds | Widely used geometric segmentation baseline | Stage 4 segment generation | `RegionGrowingSegmenter.cs` | Implemented and Active |
| Orphan post-assign | Reassign unclustered points by neighbor consistency | Practical completeness refinement | Reduce segmentation holes | `SegmentationPostAssigner.cs` | Implemented and Active |
| Segment-level PCA features | Eigenvalue-derived descriptors (linearity, planarity, etc.) | Standard geometric features for classical ML | Stage 5 feature handoff | `PcaFeatureExtractor.cs` | Implemented and Active |
| Segment classification seam | Interface for inference layer | Keeps architecture extensible | Future model integration point | `ISegmentClassifier.cs` | Implemented and Active |
| Placeholder classifier | No-op classifier returning unknown | Allows stage execution without model dependency | Keeps pipeline shape stable during development | `PlaceholderSegmentClassifier.cs` | Implemented and Active |

### 6.2 Implemented but Legacy/Archived

| Method | Description | Evidence | Lifecycle |
|---|---|---|---|
| RANSAC plane fitting | Legacy Stage-5 plane fitting on clusters | Legacy engine docs and obsolete class markers | Implemented but Legacy/Archived |
| Plane orientation labeling | Wall/floor heuristic from plane normals | `DetectedPlane` legacy model/classify logic | Implemented but Legacy/Archived |
| Bounding-box segment heuristics | Legacy Python wall/floor branch logic | `Legacy/extract_segments.py`, legacy README | Implemented but Legacy/Archived |

### 6.3 Researched / Planned Techniques (Not Active Runtime)

- Random Forest / XGBoost Tier-2 classifiers (prototype scripts exist, full production integration pending).[7](#ref-7)[30](#ref-30)
- CRF-style smoothing (currently kNN majority approximation in script, not full probabilistic dense CRF in active engine).[31](#ref-31)
- Deep learning families (PointNet++, ResPointNet++, KPConv, RandLA-Net, PTv3) documented and benchmarked in research artifacts, not yet integrated into active C# runtime.[10](#ref-10)[12](#ref-12)
- Boundary-CB, WSSS-ST, RBLSIA, and agentic KG pipeline remain research/planning concepts in this repository context.[12](#ref-12)[13](#ref-13)

### 6.4 Foundational References and Why They Matter Here

- PCA-based local geometry descriptors are foundational for both normal estimation and segment feature engineering; this project uses both forms (local pointwise for normals, segmentwise aggregate for feature export).[4](#ref-4)[29](#ref-29)
- Region growing + normal smoothness remains an interpretable and deterministic segmentation baseline before semantic ML.[2](#ref-2)[11](#ref-11)
- Research phases argue that geometric heuristics alone are insufficient for full HVAC semantic recognition, motivating planned ML/DL progression.[10](#ref-10)[12](#ref-12)

---

## 7. Library and Dependency Audit

| Dependency | Purpose | Where Used | Why Chosen | Official Docs/Repo | License | Cost/Restriction | Custom Alternative |
|---|---|---|---|---|---|---|---|
| MathNet.Numerics 5.0.0 | Linear algebra/SVD | C# engine normals + PCA | Reliable numerical backend in .NET | [Math.NET docs](https://mathnet.github.io/) / [repo](https://github.com/mathnet/mathnet-numerics) | MIT | Free OSS | Could custom-code SVD (not practical) |
| .NET 10 runtime/BCL | Core execution platform | All C# projects | Native ecosystem for pipeline/API | [.NET docs](https://learn.microsoft.com/dotnet/) | MIT | Free OSS | N/A |
| ASP.NET Core | API hosting/auth/rate limiting | `PointCloudPipeline.Api` | Thin service wrapper around engine | [ASP.NET docs](https://learn.microsoft.com/aspnet/core/) | MIT | Free OSS | Could write custom server (not preferred) |
| NumPy | Arrays/numerics | `ml/` scripts | Standard scientific stack | [NumPy docs](https://numpy.org/doc/stable/) | BSD-style | Free OSS | Low-value to replace |
| pandas | CSV/table operations | segment-level training script | Practical tabular merge/processing | [pandas docs](https://pandas.pydata.org/docs/) | BSD-3-Clause | Free OSS | `csv`/manual parsing possible |
| scikit-learn | RF, PCA, KNN, metrics | ML scripts | Fast baseline tooling | [scikit-learn docs](https://scikit-learn.org/stable/) | BSD-3-Clause | Free OSS | Could custom-implement models (not practical) |
| SciPy | Scientific dependency layer | ML requirements | Ecosystem compatibility | [SciPy docs](https://scipy.org/) | BSD-style | Free OSS | N/A |
| joblib | Model serialization | ML scripts | Convenient model persistence | [joblib docs](https://joblib.readthedocs.io/) | BSD-3-Clause | Free OSS | Could use pickle |
| XGBoost (optional) | Gradient boosting classifier | Planned ML path | Candidate RF alternative | [XGBoost docs](https://xgboost.readthedocs.io/) | Apache-2.0 | Free OSS | RF baseline exists |
| RhinoCommon (legacy plugin path) | Rhino integration APIs | Archived plugin | Historical experiment | [Rhino dev docs](https://developer.rhino3d.com/) | Vendor SDK terms | Vendor ecosystem | Archived direction |

---

## 8. Custom Implementation Rationale

| Custom Build | Code Location | External Alternatives | Why Custom in This Repo | Reason Type |
|---|---|---|---|---|
| Voxel grid filter | `Filters/VoxelGridFilter.cs` | PCL/Open3D voxel filter | Keep downsampling fully in C# runtime engine | Inferred + comments |
| Min-distance filter | `Filters/MinimumDistanceFilter.cs` | Poisson disk libs | Optional hybrid pass integrated with config/stage flow | Inferred |
| Robust SOR filter | `Filters/StatisticalOutlierRemovalFilter.cs` | PCL/Open3D SOR | Tailored robust thresholding behavior (median+MAD) | Explicit in comments |
| DBSCAN filter | `Filters/DbscanNoiseFilter.cs` | sklearn/Open3D DBSCAN | Native C# optional stage without Python dependency | Inferred |
| KD-tree | `Normals/KdTree.cs` | external NN libs | Deterministic in-repo spatial primitive | Explicit class notes |
| Normal estimator | `Normals/NormalEstimator.cs` | PCL/Open3D normal estimator | Tight coupling with custom KD-tree and stage context | Inferred |
| Region growing + post-assign | `Segmentation/*` | PCL segmentation | Practical control over thresholds/orphan handling | Inferred + architecture text |
| Segment PCA feature extractor | `Features/PcaFeatureExtractor.cs` | Python-only features pipeline | Keep feature generation in active C# run artifacts | Explicit architecture direction |
| S3DIS converter/visualizer | `ml/s3dis_converter.py`, `s3dis_visualize_labels.py` | external converters | Enforce local data contract and testing workflow | Explicit ML README |

Interpretation: custom implementations cluster around preserving a self-contained C# preprocessing pipeline while keeping model training experimentation in Python workspace boundary.[2](#ref-2)[5](#ref-5)

---

## 9. Dataset and Benchmark Audit

### 9.1 High-Relevance Datasets in Project Decision Path

| Dataset | Role in Project | Selection State | Access/Terms | License Status | Project Impact |
|---|---|---|---|---|---|
| Craslab (Zenodo 7948116) | Primary near-term structural test dataset in research plan | Selected in docs | Public record (direct fetch blocked in this environment) | Reported CC BY 4.0 in phase docs; needs direct reconfirmation | Strong format/BIM alignment in docs |
| 3DSES (Gold/Silver/Bronze) | Secondary indoor BIM-aligned dataset | Selected/considered | Public Zenodo record | Conflicting reported license variants; manual confirmation required | Valuable but needs NPY bridge |
| InLUT3D | HVAC-adjacent supplement | Considered | Public Zenodo record | Reported likely CC BY-NC; verify from record | Adds radiator/lighting-type classes |
| S3DIS | Core indoor benchmark | Applied/awaiting access | Form/agreement process | Restrictive terms (non-redistribution/non-commercial) reported | Strong structural class benchmark |
| ScanNet / ScanNet200 | Large indoor benchmark | Considered future | ToU agreement required | Dataset under ScanNet ToU; code MIT | Scale and taxonomy value |
| PSNet5 | Key available industrial-HVAC training candidate | Selected in research plans | Download links via ResPointNet2 repo | Dataset terms unclear; repo code MIT | Important bridge toward HVAC models |
| Industrial3D | Most aligned HVAC benchmark | Monitoring pending release | Under review / release pending | Repo license GPL-3.0; final dataset terms pending | High strategic importance |
| UGD | Building+MEP bridge dataset | Recommended download in docs | Reported Zenodo access | License still unverified | Useful domain bridge |

### 9.2 Lower-Relevance / Context Datasets

Outdoor and object-centric datasets (SemanticKITTI, Semantic3D, Paris-Lille-3D, ModelNet, ShapeNet, etc.) remain primarily methodological context and are not current primary choices for indoor HVAC Scan-to-BIM objectives.[10](#ref-10)[11](#ref-11)

---

## 10. Master Traceability Matrix

| Pipeline Component | Code | Research Phase Link | Algorithm | Immediate Source | Foundational Source | Impl Type | Repo/Docs | License/Cost | Status | Notes |
|---|---|---|---|---|---|---|---|---|---|---|
| Stage orchestration | `PipelineRunner/Program.cs` | Architecture doc | Deterministic staged executor | Architecture current-state doc | software pipeline design practice | Custom | .NET docs | MIT/free | Implemented and Active | CLI and API share stage graph |
| Density stage | `DensityReductionStage.cs` | Phase 3 + structural edits | Voxel/hybrid reduction | Phase 3 method discussion | voxel filtering literature | Custom | Internal code | N/A | Implemented and Active | Hybrid configurable |
| SOR option | `StatisticalOutlierRemovalFilter.cs` | Benchmark/tuning docs | Robust SOR | Architecture + benchmark docs | SOR family | Custom | Internal code | N/A | Implemented and Active | Uses median+MAD variant |
| Normal stage | `NormalEstimationStage.cs` | Phase 3 | PCA/SVD normals | Phase 3, architecture | PCA covariance methods | Custom + MathNet | MathNet docs | MIT/free | Implemented and Active | Produces curvature too |
| DBSCAN option | `DbscanNoiseRemovalStage.cs` | Phase 5 | DBSCAN | Phase 5 benchmark methods | DBSCAN paper family | Custom | Internal code | N/A | Implemented and Active | Optional |
| Segmentation stage | `RegionGrowingStage.cs` | Phase 3 | Region growing | Phase 3 and architecture | smoothness segmentation methods | Custom | Internal code | N/A | Implemented and Active | Core segmentation |
| Post-assign refinement | `SegmentationPostAssigner.cs` | Architecture notes | Neighbor-consistency reassignment | Architecture doc | heuristic refinement | Custom | Internal code | N/A | Implemented and Active | Optional |
| Feature stage | `PcaFeatureExtractionStage.cs` | Phase 3/5 | Segment PCA descriptors | Phase 5 + architecture | PCA descriptors | Custom + MathNet | MathNet/docs | MIT/free | Implemented and Active | Outputs CSV optionally |
| Classifier seam | `ISegmentClassifier.cs` | Phase 7 | Interface abstraction | Architecture + phase workflow | software design pattern | Custom | Internal code | N/A | Implemented and Active | Model hookup pending |
| Placeholder classification | `PlaceholderSegmentClassifier.cs` | Architecture | Constant unknown output | code + architecture | N/A | Custom | Internal code | N/A | Implemented and Active | Explicit placeholder |
| API job processing | `PipelineJobProcessor.cs` | Architecture | Background queue processor | API docs/code | ASP.NET hosted services | Custom + framework | ASP.NET docs | MIT/free | Implemented and Active | In-memory queue/repo |
| Segment CSV schema | `SEGMENT_FEATURES_CSV.md` | Phase 5/7 intent | Tabular feature contract | ML docs/scripts | classical ML data contracts | Custom | Internal docs | N/A | Implemented and Active | Bridge to ML workspace |
| Pointwise RF prototype | `ml/train_pointwise_rf.py` | Phase 3/5/6 | RF + neighborhood PCA | phase docs + script | RF/feature engineering | External lib + custom script | sklearn docs | BSD/free | Implemented and Active (prototype) | Not C# integrated |
| CRF-like smoothing | `ml/crf_smooth.py` | Phase 5/6 | kNN majority smoothing | phase docs + script | CRF-inspired smoothing | External lib + custom script | sklearn docs | BSD/free | Implemented and Active (prototype) | Approximation, not full CRF |
| Legacy RANSAC module | `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` | Archival plan + phase narrative | RANSAC plane fitting | legacy docs | RANSAC foundational method | Custom legacy | Legacy README | N/A | Implemented but Legacy/Archived | Explicitly obsolete |
| Legacy bbox classifier | `Legacy/extract_segments.py` | Archival docs | bbox rules | legacy docs/script | heuristic geometry rules | Custom legacy | Legacy README | N/A | Implemented but Legacy/Archived | Historical path |
| Planned DL stack | phase docs only | Phase 5-7 | ResPointNet++/KPConv/etc | phase docs | cited papers | Planned | external repos | mixed | Planned / Conceptual | Not active runtime |
| Planned Agentic KG path | phase 9 | Phase 9 | RAG+KG+LLM reasoning | phase 9 doc | KG/RAG literature | Planned | LLM/KG sources | API/commercial dependent | Planned / Conceptual | no code integration |

---

## 11. Key Decision Log

### 11.1 Why geometric staged pipeline first

Decision: keep deterministic geometry stages as active core and postpone full semantic model integration.  
Evidence: active stage graph in runner/API and architecture file, plus explicit ML boundary in `ml/` README.[2](#ref-2)[5](#ref-5)[6](#ref-6)

### 11.2 Why RANSAC path was archived

Decision: archive legacy RANSAC/heuristic classification path.  
Evidence: legacy READMEs, obsolete attributes, archival plan rationale, and active code path exclusion.[8](#ref-8)[9](#ref-9)[26](#ref-26)

### 11.3 Why PCA feature export is active

Decision: activate PCA segment feature extraction in C# runtime.  
Evidence: Stage 5 implementation and CSV contract, aligned with Tier-2 ML handoff strategy in phase docs.[4](#ref-4)[23](#ref-23)[30](#ref-30)

### 11.4 Why Random Forest/XGBoost remain prototype-level

Decision: keep training/inference experiments in Python workspace before production C# integration.  
Evidence: `ml/README.md`, script inventory, and no non-placeholder classifier wiring in C# stage execution.[5](#ref-5)[7](#ref-7)[25](#ref-25)

### 11.5 Why certain datasets were prioritized

Decision: prioritize indoor datasets with structural/BIM relevance and available labels (especially Craslab, then 3DSES, S3DIS/ScanNet paths, plus HVAC-specific PSNet5/UGD when available).  
Evidence: phase 1/2/4/8 dataset analyses and recommendation tables.[10](#ref-10)[11](#ref-11)[31](#ref-31)

### 11.6 Why some methods were postponed

Decision: postpone deep learning backbones and imbalance-specific losses to future milestones.  
Evidence: phase 5-7 classify these as next/later tiers, with environment/setup/data constraints documented.[12](#ref-12)[30](#ref-30)[32](#ref-32)

---

## 12. Gaps and Unverified Items

Remaining unresolved items (explicitly not asserted as verified facts):

1. Craslab Zenodo license not directly confirmed in this environment (403 on direct fetch).
2. 3DSES license appears inconsistently reported (CC BY 4.0 vs CC BY-SA claim).
3. InLUT3D license requires direct source confirmation.
4. ScanNet++ exact ToU/license not captured from canonical page during this run.
5. LiDAR-Net license not captured from primary source.
6. UGD exact license and release terms still not source-verified here.
7. PSNet5 dataset legal terms are unclear beyond associated repository license.
8. Industrial3D final dataset release terms pending acceptance/release.
9. CLOI data-sharing terms remain request-based and not fully documented in this repo.
10. Purdue open-ceiling dataset sharing terms are not publicly clear.
11. Phase docs include estimated benchmark values that are not local measured experiments.
12. Phase 3 statement "pipeline stops at stage 4" conflicts with current implemented stage graph.
13. Legacy references in some docs still imply older tools/scripts as active.
14. Agentic phase-9 path is conceptual and not represented in active architecture implementation.
15. Revit/MCP production adapter path is planned but not implemented in active runtime.
16. Several paper citations in phase docs are narrative-level and should be upgraded to full DOI/bibliographic entries in final publication package.
17. Dataset access/status can drift over time; periodic re-validation is required.
18. Any commercial-use interpretation for non-commercial dataset terms requires legal review beyond technical documentation scope.

---

## 13. References

<a id="ref-1"></a>[1] Stage 1 inventory baseline: `PointCloudPipeline/real data research/PIPELINE_TRACEABILITY_INVENTORY.md`

<a id="ref-2"></a>[2] Current architecture: `PointCloudPipeline/real data research/PROJECT_ARCHITECTURE_CURRENT_STATE.md`

<a id="ref-3"></a>[3] Structural edits living doc: `PointCloudPipeline/real data research/structural element detection pipeline edits.md`

<a id="ref-4"></a>[4] Engine stage + feature implementation files under `PointCloudPipeline/PointCloudEngine/`

<a id="ref-5"></a>[5] ML boundary and tooling: `PointCloudPipeline/ml/README.md`

<a id="ref-6"></a>[6] Runner composition root: `PointCloudPipeline/PipelineRunner/Program.cs`

<a id="ref-7"></a>[7] ML scripts: `PointCloudPipeline/ml/train_segment_classifier.py`, `train_pointwise_rf.py`, `crf_smooth.py`, `craslab_ascii_loader.py`

<a id="ref-8"></a>[8] Legacy repository rationale: `PointCloudPipeline/Legacy/README.md`

<a id="ref-9"></a>[9] Legacy engine rationale: `PointCloudPipeline/PointCloudEngine/Legacy/README.md`

<a id="ref-10"></a>[10] Phases 1-6 research docs in `PointCloudPipeline/real data research/phase_*.md`

<a id="ref-11"></a>[11] Phases 7-8 synthesis docs in `PointCloudPipeline/real data research/phase_7_training_workflow.md`, `phase_8_final_output.md`

<a id="ref-12"></a>[12] HVAC deep research phase: `PointCloudPipeline/real data research/phase_6_hvac_segmentation_research.md`

<a id="ref-13"></a>[13] Agentic pivot concept: `PointCloudPipeline/real data research/phase_9_agentic_rag_knowledge_graph.md`

<a id="ref-14"></a>[14] C# project dependencies: `PointCloudPipeline/PointCloudEngine/PointCloudEngine.csproj`, `PointCloudPipeline/PointCloudPipeline.Api/PointCloudPipeline.Api.csproj`

<a id="ref-15"></a>[15] Python dependencies: `PointCloudPipeline/ml/requirements.txt`

<a id="ref-16"></a>[16] Math.NET Numerics repo/license: [github.com/mathnet/mathnet-numerics](https://github.com/mathnet/mathnet-numerics)

<a id="ref-17"></a>[17] scikit-learn license/docs: [github.com/scikit-learn/scikit-learn](https://github.com/scikit-learn/scikit-learn)

<a id="ref-18"></a>[18] S3DIS access form/terms context (search-captured): [Google Form listing](https://docs.google.com/forms/d/e/1FAIpQLScDimvNMCGhy_rmBA2gHfDu3naktRm6A8BPwAWWDv-Uhm6Shw/viewform)

<a id="ref-19"></a>[19] ScanNet official site + ToU reference: [scan-net.org](https://www.scan-net.org/)

<a id="ref-20"></a>[20] Matterport legal terms pages: [matterport.com/legal](https://matterport.com/legal/matterport-end-user-license-agreement-academic-use-model-data)

<a id="ref-21"></a>[21] API processor and endpoints: `PointCloudPipeline/PointCloudPipeline.Api/Program.cs`, `Jobs/PipelineJobProcessor.cs`, `Jobs/CreateJobRequest.cs`, `Jobs/JobModels.cs`

<a id="ref-22"></a>[22] XYZ IO parser/writer: `PointCloudPipeline/PointCloudEngine/IO/XyzFileHandler.cs`

<a id="ref-23"></a>[23] Feature CSV contract: `PointCloudPipeline/ml/SEGMENT_FEATURES_CSV.md`

<a id="ref-24"></a>[24] API auth/config: `PointCloudPipeline/PointCloudPipeline.Api/Auth/ApiKeyAuthenticationHandler.cs`, `appsettings.json`

<a id="ref-25"></a>[25] Placeholder inference seam: `PointCloudPipeline/PointCloudEngine/Classification/ISegmentClassifier.cs`, `PlaceholderSegmentClassifier.cs`, `SegmentClassificationStage.cs`

<a id="ref-26"></a>[26] Legacy RANSAC artifacts: `PointCloudPipeline/PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs`, `Legacy/Models/DetectedPlane.cs`

<a id="ref-27"></a>[27] Legacy bbox script: `PointCloudPipeline/Legacy/extract_segments.py`

<a id="ref-28"></a>[28] Active solution structure: `PointCloudPipeline/PointCloudPipeline.slnx`

<a id="ref-29"></a>[29] Feature + normal extraction implementation: `PointCloudPipeline/PointCloudEngine/Features/PcaFeatureExtractor.cs`, `Normals/NormalEstimator.cs`

<a id="ref-30"></a>[30] Tier roadmap and benchmark framing: `PointCloudPipeline/real data research/phase_5_benchmark_methods.md`, `phase_7_training_workflow.md`

<a id="ref-31"></a>[31] Dataset recommendation synthesis: `PointCloudPipeline/real data research/phase_2_indoor_focus.md`, `phase_4_hvac_dataset_search.md`, `phase_8_final_output.md`

<a id="ref-32"></a>[32] Industrial3D/ResPointNet2 repos: [Industrial3D](https://github.com/PointCloudYC/Industrial3D), [ResPointNet2](https://github.com/PointCloudYC/ResPointNet2)

<a id="ref-33"></a>[33] NumPy license/docs: [numpy.org/license](https://numpy.org/doc/stable/license.html)

<a id="ref-34"></a>[34] pandas repository/license: [github.com/pandas-dev/pandas](https://github.com/pandas-dev/pandas)

<a id="ref-35"></a>[35] SciPy license text: [github.com/scipy/scipy/blob/main/LICENSE.txt](https://github.com/scipy/scipy/blob/main/LICENSE.txt)

<a id="ref-36"></a>[36] XGBoost license/repo: [github.com/dmlc/xgboost](https://github.com/dmlc/xgboost)

<a id="ref-37"></a>[37] joblib repository/license: [github.com/joblib/joblib](https://github.com/joblib/joblib)

<a id="ref-38"></a>[38] ASP.NET Core repository/license: [github.com/dotnet/aspnetcore](https://github.com/dotnet/aspnetcore)

<a id="ref-39"></a>[39] 3DSES record page (direct source; access may vary): [zenodo.org/records/13323342](https://zenodo.org/records/13323342)

<a id="ref-40"></a>[40] Craslab record page (direct source; access may vary): [zenodo.org/records/7948116](https://zenodo.org/records/7948116)

<a id="ref-41"></a>[41] InLUT3D record page (direct source; access may vary): [zenodo.org/records/12804009](https://zenodo.org/records/12804009)

<a id="ref-42"></a>[42] Trans2Net repository: [github.com/JingShuju/Trans2Net](https://github.com/JingShuju/Trans2Net)

