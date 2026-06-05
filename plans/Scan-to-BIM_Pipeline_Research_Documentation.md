# Scan-to-BIM Pipeline Research Documentation

## Research Preparation Summary

This report was prepared as an evidence-led documentation pass over the active repository, current Spec Kit plan, canonical architecture notes, runtime contracts, implementation code, tests, and locally supplied research/reference documents. The working method was:

1. Establish active authority from repository instructions, the current Spec Kit plan, active runtime code, and the canonical master architecture.
2. Separate active implementation evidence from historical design notes, older drafts, and aspirational documentation.
3. Trace each pipeline claim to concrete code, configuration, contract, test, or documented runtime behavior.
4. Mark missing or conflicting evidence explicitly instead of smoothing it over.
5. Reserve visual and IFC-specific sections where the required screenshots or dedicated IFC documentation have not yet been provided.

The reference scheme uses numbered citations. Each citation points to a specific file or local document, and, where available, identifies relevant classes, functions, configuration keys, or line ranges. The citation hierarchy used throughout the report is:

- Active source code and configuration: highest authority.
- Current Spec Kit plan, specification, and contracts: design intent for current work.
- Canonical architecture documentation under `plans/`: project-level explanation and handoff intent.
- Tests and artifact schemas: validation and behavioral confirmation.
- Local research/review documents: background framing only.
- Historical handoff notes and legacy documents: historical context only.

Evidence confidence is reported as **implemented**, **contracted**, **documented**, **tested**, **historical**, or **gap**.

## Abstract

This document presents a research-style technical description of the current Scan-to-BIM pipeline implemented in the PointCloudPipeline repository. The system converts room-scale point cloud inputs into reduced, segmented, classified, and exportable BIM-oriented artifacts through a deterministic C# pipeline augmented by a local RandLA-style learned semantic segmentation runtime. The current architecture is not a purely neural Scan-to-BIM system and not a traditional manual BIM authoring workflow. Instead, it is a hybrid pipeline in which deterministic geometry stages provide reproducible segmentation and feature extraction, while scene-level learned semantic evidence can influence final element labels through explicit fusion policies.

The active runtime supports geometry-only, model-only, and integrated classification modes. Geometry mode applies deterministic Tier-B element detection rules. Model mode emits RandLA-only semantic artifacts without Tier-B fallback. Integrated mode exports a reduced scene bundle, calls a local RandLA worker once per scene, aggregates point-level predictions back to deterministic segments, and applies class-specific fusion rules. The current Spec Kit policy gives model evidence priority for doors, beams, walls, and windows regardless of confidence, acceptance status, or geometry plausibility, while preserving floor behavior and requiring audit metadata for model-priority decisions [1][2][3][4][5].

This report documents the pipeline architecture, runtime modes, geometric classifier rules, RandLA integration, geometry/model fusion, stage contracts, implementation details, evaluation criteria, visual documentation plan, limitations, and proposed Architecture Decision Records. It also identifies evidence gaps, including incomplete visual documentation, limited validation breadth, partial HVAC/export maturity, and an explicit placeholder for the final IFC export documentation section.

## 1. Introduction

Scan-to-BIM systems aim to transform measured point cloud data into structured building information models. In practice, this transformation is difficult because point clouds are large, noisy, unevenly sampled, partially occluded, and usually lack direct object semantics. Contemporary Scan-to-BIM workflows often combine cleaning, downsampling, segmentation, recognition, classification, parametric modeling, and export steps rather than relying on a single monolithic algorithm [19][20].

The PointCloudPipeline project follows this hybrid pattern. Its active runtime uses deterministic preprocessing, normal estimation, DBSCAN-style clustering, region growing, PCA feature extraction, rule-based classification, optional scene-level RandLA semantic inference, fusion, and a v1 IFC handoff path [1][7][12][23]. The pipeline is designed around three practical constraints:

- Point cloud processing should remain reproducible and inspectable.
- Learned semantic evidence should be integrated through deterministic contracts.
- Artifacts should expose enough metadata for debugging, comparison, and downstream handoff.

The project has evolved across multiple design iterations. Older handoff notes described BIM-Net++ and different Tier-A/Tier-B relationships as a historical direction [21]. The current canonical architecture and active Spec Kit plan supersede that direction by describing a scene-level RandLA-style worker around the deterministic C# pipeline [10][12][16].

This report therefore treats the current implementation as the source of truth. It uses historical documents only when they explain design lineage or earlier assumptions that are no longer active.

## 2. Background and Related Work

### 2.1 Scan-to-BIM Workflow Context

The local research corpus frames Scan-to-BIM as a staged transformation from captured point clouds into BIM-compatible structured outputs. Common stages include data collection, cleaning, downsampling, segmentation, semantic classification, and model conversion [19]. Indoor Scan-to-BIM reviews also distinguish non-semantic segmentation, element recognition, semantic segmentation, and parametric modeling as related but separate tasks [20].

This distinction is important for the current pipeline. The implementation does not claim to produce a complete production BIM model from raw scans. It produces intermediate and handoff artifacts: cleaned point clouds, segmented point clouds, segment feature tables, semantic label artifacts, classification CSVs, door/window completion artifacts, BIM handoff files, and IFC output where enabled [12][23].

### 2.2 Deterministic Geometry in Scan-to-BIM

Traditional geometry-led approaches rely on geometric primitives, normals, planarity, verticality, size thresholds, adjacency, and topology. The active geometric classifier follows this pattern by using PCA descriptors, bounding dimensions, normal orientation, Z-band relationships, and contextual proximity to classify floors, ceilings, walls or finish surfaces, doors, windows, beams, columns, HVAC candidates, review-required segments, and clutter [8][9].

The local research corpus supports the general use of geometric features, neighborhood topology, filtering, and downsampling in Scan-to-BIM workflows [19][20]. However, the exact thresholds in this repository are project-specific engineering choices rather than literature-derived universal constants. This report therefore cites configuration and active rule documentation for thresholds, and cites research documents only for the broader methodological rationale.

### 2.3 Learned Semantic Segmentation

RandLA-Net-style semantic segmentation assigns semantic labels to points in a scene. In the local RandLA implementation explainer, RandLA is explicitly described as a point-labeling model rather than a BIM exporter or geometric segmenter [16]. The current repository follows that boundary: the Python sidecar supplies point-wise predictions, while C# validates the response, aggregates predictions onto deterministic segments, and performs final fusion [4][5][6][16].

This separation is central to the architecture. Learned inference does not replace deterministic geometry stages. It contributes semantic evidence through a contracted interface and is audited through coverage, vote ratio, mean confidence, label mapping, fallback reasons, and semantic artifacts [4][5][11].

### 2.4 Hybrid Fusion

Hybrid geometry/model fusion is the active design center. Earlier contracts in feature 007 and feature 008 emphasized accepted learned evidence gated by coverage, vote ratio, confidence, and geometry plausibility [11]. Feature 010 changes the current policy for priority classes: doors, beams, walls, and windows can override geometry regardless of acceptance or plausibility, with provenance fields documenting the override [10].

This creates a deliberate asymmetry. The pipeline preserves deterministic geometry as the structural backbone, but it now grants learned semantic evidence final authority for selected classes where geometric rules were underperforming or over-rejecting plausible model detections [10].

## 3. Documentation Evidence and Traceability Method

This report uses an evidence-first method. Claims about runtime behavior are grounded in active code and configuration. Claims about design intent are grounded in current specs and contracts. Claims about research context are grounded in the local review documents. Historical notes are labeled as historical.

| Claim type | Preferred source | Fallback source | Citation format | Confidence |
|---|---|---|---|---|
| Active stage order | `PipelineRunner/Program.cs` | Master architecture | `[1]`, `[12]` | implemented |
| Runtime defaults and CLI flags | `PipelineConfig.cs`, `config/pipeline_runtime.yaml` | Runtime defaults contracts | `[2]`, `[3]`, `[11]` | implemented |
| Classification behavior | `SegmentClassificationStage.cs` | Spec 010 contract | `[4]`, `[10]` | implemented/contracted |
| RandLA request/response behavior | `RandLaSceneClassifier.cs`, `RandLaScenePrediction.cs`, aggregator and mapper code | RandLA explainer and feature 008 contract | `[5]`, `[11]`, `[16]` | implemented |
| Scene interop artifacts | `SceneInteropArtifactWriter.cs` | RandLA explainer | `[6]`, `[16]` | implemented |
| Geometry classifier thresholds | `config/geometric_rules.yaml`, rule documentation | Active classifier implementation | `[8]`, `[9]` | implemented/documented |
| IFC export behavior | BIM export code and config | Master architecture | `[23]`, `[12]` | implemented with placeholder narrative |
| UI/API behavior | API job code and UI view models/components | Artifact schema docs | `[14]`, `[23]` | implemented |
| Validation claims | Tests and validation docs | Feature contracts | `[15]`, `[17]`, `[11]` | tested/documented |
| Related-work framing | Local converted review documents | Older report/draft documents | `[19]`, `[20]`, `[21]` | background |

### 3.1 Evidence Inventory

The active evidence set includes:

- C# runtime orchestration, configuration, stages, classifiers, IO, API, and export code.
- YAML configuration files for runtime, geometric rules, Tier-B thresholds, scan quality, and BIM export.
- Current Spec Kit plan `specs/010-tune-geo-model-results`.
- Prior contracts from `specs/007-randla-geometric-fusion` and `specs/008-integrate-randla-runtime`.
- Canonical architecture and classifier documentation under `plans/`.
- Unit and integration-style tests covering config parsing, fusion behavior, semantic artifact writing, BIM export, and ground-truth evaluator behavior.
- Local converted 2026 Scan-to-BIM review documents.
- Historical handoff notes retained for lineage only.

### 3.2 Source Authority and Discrepancies

The repository instructions identify the current Spec Kit plan as `specs/010-tune-geo-model-results/plan.md`. The documentation inventory still references feature 008 as the active plan in one location [22]. This report follows the repository instruction and feature 010 evidence as active authority, and treats the feature 008 reference as a stale inventory entry.

Older architecture and handoff notes describe a BIM-Net++ Tier-A path and per-segment learned inference [21]. The active architecture explicitly states that the current learned-model path is a scene-level RandLA-style worker around the deterministic C# pipeline [12]. This report treats BIM-Net++ references as historical unless they appear in active code paths or configuration as disabled legacy settings.

### 3.3 Unavailable or Insufficient Evidence

No listed local source required for this pass was inaccessible. However, several evidence categories remain insufficient for final publication: actual UI screenshots, rendered point-cloud comparison figures, dedicated IFC export documentation, broad benchmark metrics over representative room scans, and page-accurate bibliographic metadata from the original research PDFs. Those gaps are tracked again in Appendix C.

## 4. System Architecture Overview

[FIGURE PLACEHOLDER: Scan-to-BIM System Architecture Diagram]

The active system is a hybrid Scan-to-BIM processing pipeline with four major architectural regions:

1. **Input and preprocessing**: reads `.xyz`, `.txt`, or resolved E57-derived point data, performs density reduction, optional statistical outlier removal, optional radius outlier filtering, and writes cleaning artifacts [7].
2. **Geometric analysis**: estimates normals, performs DBSCAN/region-growing segmentation, extracts PCA features, and writes segment feature artifacts [1][7].
3. **Semantic classification**: applies deterministic geometry rules, optionally calls the RandLA scene worker, aggregates point-level learned predictions to segments, and emits final classification and semantic label artifacts [4][5][6][8].
4. **BIM-oriented handoff**: builds BIM export candidates from accepted classifications, writes a v1 IFC STEP artifact where enabled, and registers output artifacts through API/job infrastructure [14][23].

The orchestration layer is implemented by `PipelineRunner/Program.cs`, which constructs the runtime stage list and executes it in sequence. The active stage list includes read, density reduction, optional scan quality preflight, normal estimation, DBSCAN, region growing, PCA feature extraction, segment classification, and BIM export [1].

Configuration is centralized through `PipelineConfig.cs` and YAML config files. The `ClassificationMode` enum supports `Integration`, `Geometry`, and `Model`, and `ShouldAttemptRandLa` disables RandLA calls for geometry-only runs [2][3]. CLI parsing supports aliases such as `integration`, `fusion`, `geometry`, `geo`, `tier-b`, `model`, `randla`, and `learned` [2].

The canonical architecture describes the current learned model seam as a scene-level RandLA-style worker, not the older BIM-Net per-segment loop [12]. The scene interop writer exports a reduced scene bundle containing `scene.xyz`, `scene.rgb.csv`, and metadata; the RandLA worker returns point-indexed semantic predictions; and C# performs validation, aggregation, and final policy decisions [5][6][16].

## 5. Runtime Modes and Pipeline Workflows

[FIGURE PLACEHOLDER: Runtime Mode Decision Tree]

### 5.1 Raw Point Cloud Workflow

The raw workflow begins with point cloud ingestion. `XyzFileHandler` supports plain XYZ records with optional RGB or intensity fields, skips comments, and preserves basic metadata during read/write operations [7]. The read stage loads the configured input path, resolves supported source formats, records warnings, and emits an ingest report [7].

After ingestion, density reduction applies either voxel-grid or hybrid reduction depending on configuration. The active density stage can pass through the cloud if reduction is disabled, otherwise it downsamples and can apply statistical and radius outlier filters before writing the filtered cloud and cleaning report [7]. This aligns with Scan-to-BIM literature that treats filtering and downsampling as necessary preparation for large, noisy point cloud data [19].

Expected raw-mode evidence:

- Input point cloud path and format.
- Ingest report.
- Filtered point cloud artifact.
- Cleaning report.
- Runtime summary showing point counts, reduction settings, and warnings.

[FIGURE PLACEHOLDER: Multiple Rooms — Raw Point Cloud vs Incorporated Scan]

### 5.2 Geometry-Only Workflow

Geometry-only mode uses deterministic geometric processing and skips learned inference. In configuration terms, this is `ClassificationMode.Geometry`; `ShouldAttemptRandLa` returns false for this mode [2]. In the segment classification stage, geometry mode writes Tier-B classification artifacts directly and returns before RandLA export or sidecar calls [4].

The geometry workflow proceeds through normals, segmentation, PCA feature extraction, and rule-based classification. The rule documentation describes global classification order and element-specific predicates for floor, ceiling, wall/finish surface, door, window, beam, column, HVAC candidate, review-required, and clutter labels [9].

Geometry-only outputs are valuable as:

- A deterministic baseline.
- A fallback when model evidence is unavailable.
- A comparison surface for model and integrated runs.
- A debugging view for thresholds and segmentation behavior.

[FIGURE PLACEHOLDER: Geometry-Only Classification Output]

### 5.3 RandLA / Model-Only Workflow

Model-only mode runs the scene-level RandLA path and emits RandLA-only semantic artifacts. It does not allow Tier-B fallback to become final authority. If learned evidence is unavailable, the stage treats that as a hard model-mode failure rather than silently substituting geometry classifications [4].

The model workflow exports a scene bundle, calls the configured RandLA endpoint, validates the response, aggregates point predictions by segment, and builds model-only classifications. The model-only classification builder uses accepted RandLA votes where available; otherwise it emits review-required classifications with learned evidence status and fallback metadata [4][5][6].

Current runtime defaults identify the local sidecar endpoint as `http://127.0.0.1:8000/predict_randla`, use the `s3dis13` label space, set a default timeout of 180 seconds, and define minimum learned evidence thresholds for coverage, winning vote ratio, and mean confidence [2][3][5].

[FIGURE PLACEHOLDER: RandLA/Model-Only Classification Output]

### 5.4 Integrated Geometry + RandLA Workflow

Integrated mode is the default hybrid workflow. It first computes deterministic geometry classifications, then attempts scene-level RandLA prediction, aggregates learned votes onto segments, and fuses the two evidence streams [4][12].

Feature 010 changes the prior fusion authority model. For doors, beams, walls, and windows, model evidence now takes priority over geometry regardless of model confidence, acceptance status, or geometry plausibility. The policy requires audit metadata that records the model evidence, override reason, and relationship to geometry [10]. The implementation encodes these priority labels and builds model-priority classifications with fallback reason text such as acceptance-gate override or plausibility bypass [4].

Floors are handled differently. Feature 010 explicitly preserves floor behavior and emphasizes that previously correct floor elements should not be regressed by the new model-priority policy [10]. Tests exercise the preservation of floor labels and geometry fallback when learned evidence is unavailable [15].

Integrated output artifacts include classification CSVs, semantic label point clouds, model semantic labels where applicable, and completion artifacts for door/window handling [4][12].

[FIGURE PLACEHOLDER: Integrated Geometry + RandLA Output]

### 5.5 IFC Export Documentation Placeholder

This section is reserved for IFC export documentation. It will be completed after the IFC export documentation is provided.

Evidence note: the active repository already contains a v1 IFC handoff path. `BimExportStage` builds export candidates when classifications and segment features are available, `BimExportCandidateBuilder` maps supported labels to IFC entity types, and `IfcStepWriter` writes IFC4 STEP output [23]. However, this report keeps the requested workflow narrative as a placeholder until dedicated IFC export documentation and visual evidence are supplied.

[FIGURE PLACEHOLDER: IFC Export Output]

## 6. Geometric Classifier and Element Detection Rules

[FIGURE PLACEHOLDER: Geometric Rule Hierarchy Diagram]

The geometric classifier is the deterministic Tier-B element recognition layer. It uses segment descriptors such as PCA shape features, bounding dimensions, normal orientation, verticality, elevation bands, color features where available, and adjacency/context hints [8][9]. The rule documentation identifies the active vocabulary as finish surfaces, floors, ceilings, doors, windows, HVAC candidates, review-required segments, and clutter, while code/config also support structural labels such as beams and columns [8][9].

The table below summarizes the documented rule families. Thresholds are implementation/configuration evidence, not universal research constants.

| Element type | Detection rule | Geometric rationale | Parameters/thresholds | Code/config location | Research support | Limitations |
|---|---|---|---|---|---|---|
| Floor | Large, horizontal, low-elevation planar segment | Floors are broad horizontal surfaces near the lower Z band | Minimum area around 4.0 m2 in Tier-B thresholds; normal verticality and elevation band checks | `config/tier_b_thresholds.yaml`; `config/geometric_rules.yaml`; `RuleBasedSegmentClassifier` | Geometric primitive extraction and surface classification are common Scan-to-BIM steps [19][20] | Sloped floors, partial scans, occlusion, and segmentation splits can reduce confidence |
| Ceiling | Large, horizontal, high-elevation planar segment | Ceilings mirror floor logic at upper Z band | Minimum area around 4.0 m2; ceiling normal and Z-band thresholds | `config/tier_b_thresholds.yaml`; `config/geometric_rules.yaml`; rule docs | Supported by wall/floor/ceiling semantic segmentation framing [19] | Suspended ceilings, beams, fixtures, and occlusion can fragment geometry |
| Wall / Finish surface | Tall, vertical, planar segment with wall-like extent | Walls are vertical planar surfaces with height and extent | Wall minimum height around 1.5 m; planarity/normal/dimension thresholds | `config/geometric_rules.yaml`; rule docs | Geometric feature extraction and rule matching are standard in classical Scan-to-BIM [19] | Thin finish surfaces, clutter, partial walls, and learned wall overrides can conflict |
| Door | Vertical opening-like segment or completion candidate near floor/wall context | Doors are vertical rectangular openings with low sill/floor gap | Door floor gap documented around <= 0.20 m; size and wall-context checks | `config/geometric_rules.yaml`; classifier docs; feature 010 contract | Indoor element recognition often depends on context and topology [20] | Closed/occluded doors, glass, missing returns, and segmentation leakage remain difficult |
| Window | Wall-associated opening-like or continuation candidate above floor | Windows are wall-bounded openings with sill height and rectangular extent | Window sill documented > 0.40 m and <= 1.25 m; wall context and continuation checks | `config/geometric_rules.yaml`; classifier docs; feature 010 contract | Object recognition beyond major planes is harder in indoor Scan-to-BIM [20] | Blinds and occlusion are explicitly known failure cases requiring completion policy |
| Beam | Horizontal overhead structural element with elongated geometry | Beams are long overhead rectangular or linear volumes | Structural context and beam thresholds in `config/geometric_rules.yaml` | `config/geometric_rules.yaml`; feature 010 policy | Geometry/topology can identify structural primitives when scan coverage is sufficient [19] | Confusion with ceiling strips, ducts, or soffits; feature 010 grants model priority |
| Column | Vertical structural element with compact cross-section | Columns are vertical, structural, non-wall supports | Structural context and column thresholds in `config/geometric_rules.yaml` | `config/geometric_rules.yaml`; classifier code/docs | Primitive extraction supports column-like geometry in classical pipelines [19] | Partial columns and wall-adjacent columns can be hard to separate |
| HVAC candidate | Elongated overhead/ceiling-adjacent service element | Ducts/pipes often run near ceilings and walls with constrained cross-section | Documented examples include min points around 96, length >= 1.2 m, cross-section <= 0.6 m, ceiling distance <= 0.75 m, wall clearance <= 0.35 m | `config/geometric_rules.yaml`; classifier docs | Mechanical/service recognition is recognized as harder than major architectural planes [18][20] | Current HVAC path is candidate-level and not final production MEP modeling |
| ReviewRequired | Segment fails confident element rules but remains potentially meaningful | Preserves uncertain cases for audit rather than discarding | Review threshold around 0.55 and final confidence around 0.75 in config | `config/geometric_rules.yaml`; classification artifacts | Human-review and QA loops are common in practical Scan-to-BIM workflows [17][19] | Review volume can grow if segmentation or thresholds are poor |
| Clutter | Segment is unsupported, too small, or not BIM-relevant | Filters non-building or low-value geometry | Label mapping and rule fallback behavior | Classifier code/config | Cleaning and clutter handling are common point-cloud preprocessing concerns [19] | Clutter may hide real small elements; current output is classification-level, not removal proof |

### 6.1 Rule Ordering

The classifier documentation describes a global rule order. Floors and ceilings are identified before wall/finish surfaces and opening-related labels. Door and window logic is context-sensitive, and HVAC/structural candidates depend on dimensions and location relative to surrounding geometry [9].

Ordering matters because rule-based classifiers are not independent probability models. A segment assigned early may not reach later rules, and a later rule may depend on context created by earlier classifications. This is one reason integrated mode retains audit metadata and semantic artifacts rather than treating a final label as self-explanatory.

### 6.2 Geometric Features

PCA feature extraction produces descriptors including linearity, planarity, sphericity, omnivariance, anisotropy, surface variation, and verticality [7]. These descriptors support the geometric classifier by distinguishing planar surfaces, elongated elements, compact objects, and noisy clusters. The local research corpus identifies geometric features and neighborhood topology as central inputs to indoor recognition workflows [20].

### 6.3 Known Geometry Classifier Constraints

The deterministic classifier is strongest for broad architectural surfaces and repeated geometric patterns. It is weaker for:

- Occluded openings.
- Closed or covered windows.
- Thin finish layers.
- Sparse scans.
- Over-segmented or under-segmented regions.
- Non-standard construction details.
- HVAC and service elements requiring richer topology or domain-specific fitting.

These limitations are consistent with the project limitation notes and with broader Scan-to-BIM literature on indoor complexity [18][20].

## 7. RandLA-Net / Model Runtime Documentation

[FIGURE PLACEHOLDER: RandLA Scene-Level Inference Flow]

The current learned runtime is a local scene-level RandLA-style semantic segmentation sidecar. It is not used as a BIM exporter, not used as a geometric segmenter, and not called once per deterministic segment. The active flow is:

1. C# exports a reduced scene bundle.
2. The Python sidecar receives the scene request through `POST /predict_randla`.
3. The worker returns point-indexed predictions.
4. C# validates response completeness and schema.
5. C# aggregates predictions to deterministic segments.
6. C# applies model-only or integrated fusion behavior depending on runtime mode [4][5][6][16].

### 7.1 Scene Bundle

The interop writer emits a scene bundle that includes:

- `scene.xyz`: reduced scene point coordinates.
- `scene.rgb.csv`: RGB values when available.
- `scene.metadata.json`: point count, RGB availability, segment assignment availability, and related metadata [6].

The master architecture identifies the reduced-scene semantic output as the active learned-model path and explicitly distinguishes it from older BIM-Net per-segment inference [12].

### 7.2 Request and Response Contract

The active request includes scene file paths, label-space information, runtime profile settings, and expected point count. The response contains schema metadata, status, point count, label space, checkpoint identity, timing/diagnostic information, and a prediction for each point index [5]. Validation enforces:

- Response schema version.
- Matching point count.
- Matching or expected label space.
- One prediction per point.
- No duplicate point indices.
- Confidence values in the valid range [5].

Feature 008 also states that corrected RandLA runtime behavior requires one prediction for every requested reduced point and that fusion begins only after valid point-wise evidence is available [11].

### 7.3 Label Mapping

The active label mapper supports `s3dis13` labels including ceiling, floor, wall, beam, column, window, door, and clutter-like classes [5]. It also includes a scan-to-BIM label mapping variant. The default runtime config uses `s3dis13` [3].

### 7.4 Segment Aggregation

RandLA predicts point labels, while the rest of the pipeline operates on deterministic segments. The aggregator groups point predictions by segment assignment, counts matched points, computes coverage, identifies the winning label, calculates vote ratio and mean confidence, and reports acceptance or rejection reasons [5][16].

The default learned-evidence gates are:

- Minimum coverage: 0.50.
- Minimum winning vote ratio: 0.70.
- Minimum mean confidence: 0.70 [3][5][11].

Under feature 010, these gates remain useful evidence fields, but priority class labels can override geometry even when the learned vote is not accepted by the older gate policy [4][10].

### 7.5 Runtime Configuration

The active runtime config identifies:

- Sidecar endpoint: `http://127.0.0.1:8000`.
- Prediction path: `/predict_randla`.
- Default timeout: 180 seconds.
- Label space: `s3dis13`.
- Default voxel size: 0.02.
- Maximum points per scene: 120000.
- Local conda environment and TensorFlow 1 style sidecar settings [2][3][12].

The config also keeps dense BIM-Net settings disabled, which reinforces the current RandLA scene-level path and the retirement of the older BIM-Net branch as active behavior [3][11][12].

## 8. Geometry + Model Fusion / Integration

[FIGURE PLACEHOLDER: Geometry + Model Fusion Flow]

Fusion is the central policy layer of the current pipeline. It receives deterministic geometry classifications and learned segment evidence, then emits final segment classifications and point-level semantic artifacts.

### 8.1 Prior Fusion Contract

The feature 007 and feature 008 contracts establish the earlier fusion foundation:

- RandLA scene prediction is validated before use.
- Point predictions are aggregated onto deterministic segments.
- Learned evidence can be accepted or rejected based on coverage, vote ratio, and confidence.
- Geometry plausibility checks can validate whether a learned label is geometrically reasonable.
- Accepted learned evidence can influence segment labels.
- Rejected or missing learned evidence falls back to geometry or review behavior [11].

### 8.2 Feature 010 Policy Change

Feature 010 changes the policy for specific priority labels. Doors, beams, walls, and windows from model evidence override geometry regardless of confidence, acceptance status, or geometry plausibility [10]. The feature exists because the prior gate-heavy policy could preserve incorrect geometry labels when the model identified the intended architectural class.

The implementation encodes this policy by defining priority labels and creating model-priority classifications. The stage records audit fields that distinguish:

- Model priority override.
- Acceptance gate bypass.
- Geometry plausibility bypass.
- Geometry label replaced by model label.
- Fallback and review reasons [4].

Tests confirm model-priority behavior for door and beam cases, preservation of RandLA beam labels, floor behavior, geometry fallback, geometry door review without model support, window rejection under prior conditions, and occluded window continuation review behavior [15].

### 8.3 Point-Level Semantic Artifacts

Integrated mode writes point-level semantic label artifacts where model-priority classes can appear visually even when segment-level geometry originally disagreed [4]. Semantic artifact tests cover integrated point-level behavior, including model door evidence appearing over a wall-like segment [15].

### 8.4 Door and Window Completion

Feature 010 gives special attention to doors and windows. The current policy preserves door evidence as semantic classification output and keeps blind-covered window completion behavior before final review/export classification [10]. The former post-fusion door completion JSON/XYZ artifacts have been retired; the segment classification stage now writes semantic outputs without synthetic door rectangle artifacts [4].

The current implementation should be understood as semantic completion and audit support, not proof of final production BIM door/window family placement. That distinction matters for evaluation and export scope.

## 9. Stage Contracts and Data Flow

[FIGURE PLACEHOLDER: Stage Contract Data-Flow Diagram]

The pipeline is organized around staged artifacts. Each stage consumes explicit context from prior stages and emits artifacts or state for later stages [13].

| Stage | Input | Output | Required | Optional | Producer | Consumer | Validation | Evidence |
|---|---|---|---|---|---|---|---|---|
| Read point cloud | Input path, format config | In-memory point cloud, ingest report | Source point cloud | E57 resolution, warnings | `ReadPointCloudStage` | Density reduction, reports | File parse, metadata/warning capture | [7] |
| Density reduction | Raw point cloud, reduction config | Filtered point cloud, cleaning report | In-memory cloud | Voxel/hybrid reduction, SOR, radius filtering | `DensityReductionStage` | Normals, segmentation | Point count and cleaning report | [7] |
| Scan quality preflight | Reduced cloud, quality thresholds | Quality status/report | Classification enabled | Threshold tuning | Preflight stage via runner | Runtime gate/audit | Density/coverage thresholds | [1][3] |
| Normal estimation | Reduced cloud | Normals | Reduced point cloud | Configured radius/neighbors | Normal stage | DBSCAN/region growing/PCA | Stage success and context availability | [1] |
| DBSCAN | Points/normals | Cluster context | Reduced point cloud | DBSCAN tuning | DBSCAN stage | Region growing | Cluster generation | [1] |
| Region growing | Points/normals/clusters | Segments, point-to-segment assignments, segmented XYZ | Normals and reduced cloud | Output artifact flag | `RegionGrowingStage` | PCA, classification, RandLA aggregation | Segment count and assignment availability | [7] |
| PCA feature extraction | Segments and assigned points | Segment features CSV | Segments | Feature CSV flag | `PcaFeatureExtractionStage` | Rule classifier, BIM export | Feature table emission | [7] |
| Geometric classification | Segment features, rules, thresholds | Tier-B classifications | Segment features | Geometry rule config | Rule classifier / `SegmentClassificationStage` | Fusion, BIM export | Confidence/review thresholds | [4][8][9] |
| Scene interop export | Reduced cloud, segments, assignments, RGB | Scene bundle | Reduced cloud and assignments | RGB CSV | `SceneInteropArtifactWriter` | RandLA sidecar | Bundle metadata | [6] |
| RandLA prediction | Scene bundle, runtime config | Point predictions | Sidecar endpoint and valid response | Diagnostics/timing | Python sidecar via C# client | Aggregator | Schema, count, label-space, confidence validation | [5][11] |
| Aggregation | Point predictions, segment assignments | Segment learned evidence | Predictions and assignments | Rejection reasons | `RandLaSegmentAggregator` | Fusion/model-only classifications | Coverage/vote/confidence gates | [5][16] |
| Fusion | Geometry classifications, learned evidence, policy | Final classifications and semantic labels | Geometry output | Learned evidence | `SegmentClassificationStage` | BIM export, API artifacts, UI | Policy tests and artifact checks | [4][10][15] |
| BIM export | Classifications, segment features, export config | IFC and BIM handoff artifacts | Classifications/features | Export mode | `BimExportStage` | API/UI/downloads | Candidate mapping and confidence gates | [23] |
| API job artifact registration | Output directory and known suffixes | Job artifacts | Job id/output root | Upload flow | API job processor | UI/download clients | Artifact existence/type mapping | [14] |

### 9.1 Artifact Naming and Consumption

The artifact schema defines suffixes for ingest, cleaning, HVAC fits, BIM handoff, `building.ifc`, and Revit QA-related outputs [23]. Door completion artifact suffixes are retired. API code maps known artifact names such as `segment_classifications.csv`, `semantic_labels.xyz`, `model_semantic_labels.xyz`, and `building.ifc` into downloadable job artifacts [14].

### 9.2 Required vs Optional Boundaries

The model path requires scene bundle prerequisites: reduced cloud, segments, point-to-segment assignments, and sidecar availability. If these are unavailable in integration mode, the pipeline can degrade to geometry behavior with audit status. If unavailable in model mode, the stage throws because model mode is intended to show model-only behavior rather than silently substitute Tier-B output [4].

## 10. Implementation Details

### 10.1 Runtime Configuration

`PipelineConfig.cs` defines the primary runtime options, including classification mode, export mode, artifact flags, sidecar settings, RandLA endpoint, timeouts, label space, and fusion thresholds [2]. `config/pipeline_runtime.yaml` supplies default sidecar and classifier values [3].

Important defaults include:

- Classification mode: integration.
- RandLA endpoint: `http://127.0.0.1:8000`.
- Prediction path: `/predict_randla`.
- Label space: `s3dis13`.
- Timeout: 180 seconds.
- Max points: 120000.
- Min coverage: 0.50.
- Min winning vote ratio: 0.70.
- Min mean confidence: 0.70.
- IFC export mode enabled through export config where selected [2][3][23].

### 10.2 CLI and Batch Execution

The CLI supports classification mode selection through `--classification-mode` and related aliases [2]. The project also includes a PowerShell batch runner for comparing integration, model, and geometry modes across rooms/areas, writing outputs into mode-specific folders and selecting the relevant semantic artifact for each mode [24].

This mode-comparison tooling is important for visual and quantitative evaluation because it produces parallel outputs for the same input scan.

### 10.3 API Layer

The API exposes job creation and upload endpoints. `POST /v1/jobs` creates pipeline jobs from request options, while upload flow supports `.xyz` inputs and stores job artifacts [14]. The job processor executes the pipeline and registers output artifacts such as filtered point clouds, normals, segmented outputs, feature CSVs, classifications, semantic labels, model semantic labels, BIM handoff files, IFC files, and preflight reports [14].

The API request model defaults `RunSegmentClassification` to true and maps request options into `PipelineConfig`, including export behavior [14].

### 10.4 UI Layer

The Studio UI includes raw, segmented, and classified point cloud views, plus export/download behavior [14]. The viewer supports mode-aware rendering for raw, segmented, and classified artifacts, and the view model loads point cloud data according to the selected mode [14].

UI evidence currently supports placeholder planning for screenshots. The report does not include actual screenshots because the requested visual assets were not provided in this documentation pass.

### 10.5 BIM Export Implementation

The active export code builds candidates from segment classifications and PCA features, applies confidence and unsupported-label filters, maps supported labels to IFC element types, and writes IFC4 STEP output [23]. Current mappings include wall-like labels to `IfcWall`, floor labels to `IfcSlab`, ceiling labels to `IfcCovering`, and columns to `IfcColumn` [23].

Door and window semantic evidence exists in classification/fusion artifacts, but the active candidate mapping evidence reviewed here does not establish full production-quality IFC door/window object placement. That is a documentation and implementation boundary to preserve until dedicated IFC export documentation is supplied.

## 11. Evaluation Criteria and Assessment

[FIGURE PLACEHOLDER: Evaluation Workflow Diagram]

The project contains several levels of validation evidence:

- Unit tests for configuration parsing and invalid thresholds.
- Fusion tests for feature 010 priority behavior.
- Semantic artifact writer tests for integrated point-level outputs.
- BIM export tests for artifact generation.
- Ground-truth evaluator tests for mismatch and over-segmentation behavior.
- Documentation chapters describing artifact-based validation and validation limitations [15][17].

| Criterion | Component | Evidence available | Missing evidence | Figure | Status |
|---|---|---|---|---|---|
| Pipeline runs in expected stage order | Runner/orchestration | Active stage list and runtime summary code [1] | End-to-end screenshot/log bundle for representative rooms | `[FIGURE PLACEHOLDER: Runtime Execution Summary Screenshot]` | implemented |
| Geometry mode skips RandLA | Config/stage logic | `ShouldAttemptRandLa` and geometry-mode early return [2][4] | Visual comparison for multiple rooms | `[FIGURE PLACEHOLDER: Geometry Run Result Comparison]` | implemented |
| Model mode fails when learned evidence unavailable | Segment classification | Model-mode error behavior [4] | Failure-mode screenshot/log example | `[FIGURE PLACEHOLDER: Model Mode Missing Sidecar Error]` | implemented |
| Integrated mode uses model priority for door/beam/wall/window | Fusion | Feature 010 contract, implementation, tests [4][10][15] | Broader dataset-level metrics | `[FIGURE PLACEHOLDER: Priority Label Override Audit]` | tested |
| Floors are preserved under feature 010 policy | Fusion | Spec and tests [10][15] | Quantitative floor recall/precision across rooms | `[FIGURE PLACEHOLDER: Floor Preservation Evaluation]` | tested locally |
| RandLA response completeness | RandLA contract/client | Response validator and feature 008 contract [5][11] | Production sidecar health dashboard | `[FIGURE PLACEHOLDER: RandLA Response Completeness Check]` | implemented |
| Segment aggregation quality | RandLA aggregator | Coverage/vote/confidence fields and rejection reasons [5][16] | Statistical report over multiple scans | `[FIGURE PLACEHOLDER: Segment Vote Distribution Plot]` | implemented |
| Door/window completion behavior | Fusion/completion | Feature 010 and stage artifact writing [4][10] | Visual before/after examples and export verification | `[FIGURE PLACEHOLDER: Door and Window Completion Evidence]` | partial |
| IFC export artifact generation | BIM export | Export code, config, tests [23][15] | Dedicated IFC documentation and model screenshots | `[FIGURE PLACEHOLDER: IFC Export Output]` | placeholder narrative |
| UI artifact inspection | Studio UI | Viewer modes and export page code [14] | Actual UI screenshots | `[FIGURE PLACEHOLDER: UI Classified Viewer Screenshot]` | implemented, undocumented visually |
| Research alignment | Documentation | Local review docs support staged Scan-to-BIM framing [19][20] | Formal bibliography with page-level references from original PDFs | `[FIGURE PLACEHOLDER: Literature-to-Pipeline Traceability Matrix]` | documented with caveats |

### 11.1 Suggested Quantitative Metrics

The current repository has tests for evaluator behavior, but this documentation pass did not find a complete benchmark table for real room datasets. Recommended quantitative metrics are:

- Point-level semantic accuracy for model output.
- Segment-level classification accuracy.
- Per-class precision, recall, and F1.
- Coverage ratio for RandLA predictions.
- Winning vote ratio distribution by segment.
- Mean confidence distribution by class.
- Geometry/model disagreement rate.
- Override rate for door, beam, wall, and window classes.
- Review-required rate.
- IFC candidate acceptance rate.
- Exported element count by IFC type.

### 11.2 Qualitative Review Criteria

Qualitative review should inspect:

- Whether raw scans are correctly loaded and scaled.
- Whether segmentation boundaries align with visible surfaces.
- Whether geometry-only labels are plausible.
- Whether model-only labels identify elements missed by geometry.
- Whether integrated output improves target elements without damaging stable classes.
- Whether door/window completions are visually credible.
- Whether exported IFC elements correspond to visible classified geometry.

The validation chapter emphasizes artifact-based validation and notes that current evidence is strongest when artifacts can be inspected at each stage rather than only at the final output [17].

## 12. Visual Documentation Plan

This section defines the required visual placeholders. Each placeholder should eventually be replaced with a screenshot, diagram, or rendered artifact generated from representative project outputs.

### 12.1 Architecture and Data Flow Figures

[FIGURE PLACEHOLDER: Scan-to-BIM System Architecture Diagram]

Purpose: show API/UI, pipeline runner, deterministic stages, RandLA sidecar, fusion, artifacts, and export outputs.

[FIGURE PLACEHOLDER: Stage Contract Data-Flow Diagram]

Purpose: show stage inputs, outputs, required artifacts, optional artifacts, and consumer relationships.

[FIGURE PLACEHOLDER: Runtime Mode Decision Tree]

Purpose: show how `geometry`, `model`, and `integration` modes choose whether to call RandLA and how they handle missing learned evidence.

[FIGURE PLACEHOLDER: Geometric Rule Hierarchy Diagram]

Purpose: show deterministic classification order and element rule families.

[FIGURE PLACEHOLDER: RandLA Scene-Level Inference Flow]

Purpose: show reduced-scene export, sidecar prediction, response validation, point-to-segment aggregation, and learned evidence table.

[FIGURE PLACEHOLDER: Geometry + Model Fusion Flow]

Purpose: show geometry classifications, learned votes, priority class policy, fallback/review behavior, and final artifacts.

[FIGURE PLACEHOLDER: Evaluation Workflow Diagram]

Purpose: show raw input, mode comparison, artifact inspection, quantitative metrics, and export validation.

[FIGURE PLACEHOLDER: Literature-to-Pipeline Traceability Matrix]

Purpose: show how research concepts map to implementation stages and project artifacts.

### 12.2 Required Point Cloud Comparison Figures

[FIGURE PLACEHOLDER: Multiple Rooms — Raw Point Cloud vs Incorporated Scan]

Purpose: compare original room scans against incorporated or prepared scan representations.

[FIGURE PLACEHOLDER: Raw Point Cloud vs Geometry Run vs Model Run vs Integrated Run]

Purpose: show the same room through raw, geometry-only, model-only, and integrated outputs.

[FIGURE PLACEHOLDER: Geometry-Only Classification Output]

Purpose: show deterministic Tier-B labels and review-required regions.

[FIGURE PLACEHOLDER: RandLA/Model-Only Classification Output]

Purpose: show model-only semantic labels and model evidence artifacts.

[FIGURE PLACEHOLDER: Integrated Geometry + RandLA Output]

Purpose: show final fused output and priority-label corrections.

[FIGURE PLACEHOLDER: IFC Export Output]

Purpose: show IFC output once dedicated export documentation is supplied.

### 12.3 Required UI Figures

[FIGURE PLACEHOLDER: Pipeline Mode Selection UI]

Purpose: show mode selection for geometry, model, and integrated runs.

[FIGURE PLACEHOLDER: Raw Point Cloud Viewer]

Purpose: show raw input inspection in the UI.

[FIGURE PLACEHOLDER: Geometry Classification Result View]

Purpose: show geometry-only result visualization.

[FIGURE PLACEHOLDER: RandLA/Model Result View]

Purpose: show model-only semantic result visualization.

[FIGURE PLACEHOLDER: Integrated Result View]

Purpose: show fused result visualization.

[FIGURE PLACEHOLDER: Element Inspection and Details Panel]

Purpose: show per-element classification metadata, confidence, source, override reason, and review flags.

[FIGURE PLACEHOLDER: Export and Output Screen]

Purpose: show downloadable artifacts, including IFC when available.

### 12.4 Visual Evidence Requirements

Each final figure should include:

- Dataset or room identifier.
- Runtime mode.
- Input file or job id.
- Config profile.
- Timestamp or run id.
- Artifact path.
- Legend for labels/colors.
- Any known caveat, such as missing RGB, sidecar unavailable, or export placeholder status.

## 13. Discussion

The current pipeline is strongest as an inspectable hybrid system. It does not hide point cloud uncertainty behind a single final BIM object. Instead, it exposes intermediate artifacts and lets geometry, learned semantics, and export behavior be evaluated separately.

The most important architectural decision is the scene-level learned model seam. Calling RandLA once over the reduced scene preserves neighborhood context better than isolated per-segment calls and matches the semantic-segmentation role described in local implementation notes [12][16]. C# remains responsible for deterministic validation and fusion, which keeps sidecar uncertainty from directly mutating pipeline state without audit.

Feature 010 introduces a purposeful shift toward model authority for doors, beams, walls, and windows. This may improve target element recognition, especially where geometry rules over-reject occluded or visually ambiguous elements. It also increases the need for evaluation because bypassing confidence and plausibility gates can preserve weak or incorrect model predictions. The implementation partly addresses this by recording audit metadata and preserving tests for priority behavior [4][10][15].

The geometric classifier remains valuable even after model integration. It supplies deterministic fallback, stable floor/ceiling/wall-like baselines, structural context, and review behavior. It also allows model-only outputs to be compared against a reproducible non-learned baseline.

The IFC path is promising but should be documented carefully. Active code writes IFC4 STEP output for supported element mappings, but the documentation reviewed here does not yet prove production-level BIM completeness, Revit-family placement, or full door/window export behavior [18][23]. The report therefore preserves an explicit IFC documentation placeholder.

## 14. Limitations

### 14.1 Scope Limitations

The project is not yet documented as a complete automated BIM authoring system. Local limitation notes describe the output as a pipeline with meaningful BIM-oriented artifacts, not a fully mature BIM product [18]. HVAC is partially prepared but not a complete MEP modeling solution [18].

### 14.2 Validation Limitations

Tests cover important policies, but repository evidence does not yet include a broad benchmark over multiple real scans with quantitative class metrics. Existing validation is strongest at artifact, contract, and targeted behavior-test levels [15][17].

### 14.3 Learned Model Limitations

The RandLA sidecar is local and configuration-dependent. The reviewed evidence supports scene-level prediction, response validation, aggregation, and fusion, but does not establish retraining, domain adaptation, or broad generalization to all building types [3][5][16][18].

Feature 010 priority behavior intentionally bypasses earlier confidence and plausibility gates for selected classes. This should be evaluated carefully because the same mechanism that corrects geometry false negatives can also amplify model false positives [10].

### 14.4 Geometry Limitations

Rule-based classification depends on segmentation quality, normal estimation, PCA descriptors, thresholds, and room geometry assumptions. Occlusion, sparse data, curved surfaces, unusual construction details, clutter, and partial scans can degrade performance [9][18][20].

### 14.5 Documentation Limitations

The local documentation inventory contains stale references to feature 008 as the active plan, while repository instructions and current Spec Kit metadata identify feature 010 as active [10][22]. Older handoff notes reference BIM-Net++ as a design direction, but active architecture and runtime config show RandLA scene-level integration and disabled dense BIM-Net settings [3][12][21].

### 14.6 Visual Limitations

This report contains figure placeholders rather than screenshots. The UI and artifacts exist in code, but representative visual evidence should be captured from real runs before this document is considered final for presentation or publication.

## 15. Conclusion

The PointCloudPipeline Scan-to-BIM system is best understood as a deterministic C# geometry pipeline with a contracted scene-level RandLA semantic inference seam and explicit geometry/model fusion policies. The active implementation supports raw preprocessing, segmentation, PCA feature extraction, geometry-only classification, model-only semantic labeling, integrated fusion, and a v1 IFC handoff path.

The current feature 010 policy gives model evidence priority for doors, beams, walls, and windows, while preserving floor behavior and recording audit metadata. This resolves a practical class of geometry/model conflicts but increases the importance of visual and quantitative validation.

The next documentation milestone should replace the figure placeholders with real screenshots and artifact captures, complete the IFC export documentation section, reconcile stale documentation references, and add a benchmark-style evaluation table across representative rooms.

## References

[1] `PipelineRunner/Program.cs`, active orchestration and runtime summary: stage list and sidecar handling around lines 49-78; runtime config summary around lines 100-166; structured run summary around lines 295-348.

[2] `PointCloudEngine/Pipeline/PipelineConfig.cs`, active runtime options and CLI: `ClassificationMode` around lines 37-42; `ShouldAttemptRandLa` around lines 77-81; defaults around lines 122-174; CLI flags around lines 375-443; config construction around lines 587-670; classification-mode aliases around lines 1316-1341; feature/export/RandLA config records around lines 1709-1781.

[3] `config/pipeline_runtime.yaml`, active sidecar/classification defaults: sidecar settings around lines 4-18; classifier endpoint, label-space, timeout, point cap, and evidence thresholds around lines 20-29; disabled dense BIM-Net config around lines 30-35; export mode around lines 37-38.

[4] `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`, active classification/fusion behavior: geometry classification and mode branching around lines 20-122; RandLA attempt prerequisites around lines 125-153; scene bundle export around lines 156-162; model-only classifications around lines 165-221; integrated final classifications around lines 223-330; geometry/model conflict handling around lines 344-430; priority labels and model-priority classification around lines 609-724; artifact writing around lines 1136-1193.

[5] RandLA runtime code: `PointCloudEngine/Classification/RandLaScenePrediction.cs`, response schema and validation around lines 6-143; `PointCloudEngine/Classification/RandLaSceneClassifier.cs`, request/HTTP client behavior around lines 19-92; `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`, aggregation, acceptance, and rejection reasons around lines 35-218; `PointCloudEngine/Classification/RandLaLabelMapper.cs`, `s3dis13` and scan-to-BIM label mappings around lines 17-44; `PointCloudEngine/Classification/RandLaGeometryPlausibility.cs`, geometry plausibility checks around lines 22-64.

[6] `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`, reduced-scene interop bundle: scene file paths and RGB/metadata outputs around lines 13-80.

[7] Point cloud IO and deterministic stages: `PointCloudEngine/IO/XyzFileHandler.cs`, XYZ read/write behavior around lines 9-159 and segmented RGB writing around lines 199-220; `ReadPointCloudStage.cs`, ingest behavior around lines 14-50; `DensityReductionStage.cs`, reduction/filtering/report behavior around lines 18-162; `RegionGrowingStage.cs`, segmentation and assignment outputs around lines 18-90; `PcaFeatureExtractionStage.cs`, PCA descriptors and CSV output around lines 24-56.

[8] Geometric classifier implementation/configuration: `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`, active rule-based classifier implementation; `config/geometric_rules.yaml`, confidence, wall/floor/ceiling/HVAC/structural/door/window thresholds around lines 18-174; `config/tier_b_thresholds.yaml`, baseline floor/ceiling/wall/PCA thresholds.

[9] `plans/Geometric_Classifier_Element_Detection_Rules.md`, active rule documentation: purpose and sources around lines 3-15; vocabulary around lines 28-37; measurements around lines 48-68; global classification order around lines 71-99; element rules around lines 101-482; threshold snapshot around lines 496-530; future tuning notes around lines 537-547.

[10] `specs/010-tune-geo-model-results/plan.md`, `spec.md`, and `contracts/geo-model-integration-policy-contract.md`: feature 010 summary and policy around plan lines 1-20 and 81-144; requirements and success criteria around spec lines 10-150; contract inputs, acceptance policy, class policies, provenance, and validation requirements around contract lines 1-141.

[11] Prior RandLA/fusion contracts: `specs/007-randla-geometric-fusion/contracts/segment-fusion-contract.md`, reduced-scene inputs, learned evidence, acceptance thresholds, geometry plausibility, outcomes, and failure semantics; `specs/008-integrate-randla-runtime/spec.md`, corrected runtime and reduced-scene source-of-truth assumptions; `specs/008-integrate-randla-runtime/contracts/corrected-randla-runtime-contract.md`, prediction completeness and fusion boundary; `specs/008-integrate-randla-runtime/contracts/runtime-defaults-contract.md`, runtime defaults and mode behavior; `specs/008-integrate-randla-runtime/contracts/area-runner-contract.md`, area-runner output conventions.

[12] `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`, canonical architecture: current learned-model seam around lines 6-24; backend status around lines 129-150; runtime defaults around lines 159-164; prediction completeness and priority labels around lines 166-249; runtime config/modes around lines 253-262; artifacts around lines 287-321; batch output structure around lines 327-355; validation references around lines 365-369.

[13] Stage and artifact contracts under `specs/007-randla-geometric-fusion/contracts/` and `specs/008-integrate-randla-runtime/contracts/`, especially runtime defaults, scene observation, segment fusion, corrected RandLA runtime, and area runner contracts.

[14] API and UI implementation: `PointCloudPipeline.Api/Program.cs`, job creation/upload/artifact download and artifact suffix mapping; `PointCloudPipeline.Api/Jobs/PipelineJobProcessor.cs`, artifact registration; `PointCloudPipeline.Api/Jobs/CreateJobRequest.cs`, request-to-config mapping; `ScanToBim.Studio.Ui/src/App.tsx`, app routing; `ScanToBim.Studio.Ui/src/pages/StudioPages.tsx`, view tabs and export page; `ScanToBim.Studio.Ui/src/components/PointCloudViewer.tsx`, raw/segmented/classified display modes; `ScanToBim.Studio.Ui/src/viewModels/studioViewModels.ts`, mode-aware point cloud loading and IFC export.

[15] Test evidence: `tests/PointCloudPipeline.Tests/Pipeline/PipelineConfigTests.cs`, classification alias and threshold tests; `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`, model-priority, floor preservation, fallback, door/window review tests; `tests/PointCloudPipeline.Tests/IO/SemanticFieldArtifactWriterTests.cs`, integrated semantic artifact behavior; `tests/PointCloudPipeline.Tests/Pipeline/BimExportStageTests.cs`, BIM export behavior; `tests/evaluation/test_ground_truth_evaluator.py`, evaluator behavior.

[16] `D:\ITI\pco data\1st review\pdf\011-documentation\RandLA_Net_Implementation_Explainer.md`, local implementation explainer: RandLA as point-labeling model around lines 1-26; scene-level decision around lines 50-72; C# geometry plus RandLA service around lines 76-100; scene bundle and response fields around lines 192-235; aggregation around lines 278-312; final flow around lines 316-348.

[17] `D:\ITI\pco data\1st review\pdf\011-documentation\Chapter_10_Testing_and_Validation.md`, validation documentation: multi-stage validation philosophy around lines 5-23; artifact validation around lines 218-239; API/runtime validation around lines 241-253; validation limits around lines 255-279; evidence summary around lines 300-314.

[18] `D:\ITI\pco data\1st review\pdf\011-documentation\Chapter_12_Limitations.md`, limitation documentation: scope limits around lines 20-40; HVAC limits around lines 42-61; BIM/IFC/Revit productionization limits around lines 63-82; validation breadth limits around lines 84-104; learned-model limits around lines 106-127; documentation consistency around lines 170-187; summary gaps around lines 219-226.

[19] Local converted review document: `D:\ITI\pco data\researches\pdfs\2026  Automated scan-to-BIM for construction digital transformation review .docx`, converted during this documentation pass to `.tmp/research-doc-extract/automated_scan_to_bim_2026.md`; Scan-to-BIM workflow framing, filtering/downsampling, semantic segmentation, geometric feature extraction, and IFC/Revit context around extracted lines 7-29, 95-143, 158-193, 252-255, and 325-386.

[20] Local converted review document: `D:\ITI\pco data\researches\pdfs\2026 Indoor scan-to-BIM workflows Progress challenges and future review.docx`, converted during this documentation pass to `.tmp/research-doc-extract/indoor_scan_to_bim_2026.md`; indoor Scan-to-BIM automation paths, segmentation/classification/modeling distinctions, topology/geometric feature use, and limitations around extracted lines 69-125 and 206-249.

[21] `plans/engineering_handoff_hybrid_scan_to_bim.md`, historical handoff note: older BIM-Net++/Tier-A design direction and acceptance-gate framing around lines 1-5, 65-76, 175-237, and 771-780. Treated as historical unless corroborated by active runtime code.

[22] `plans/Documentation_Inventory_and_Research_Traceability.md`, documentation inventory and traceability: canonical docs list around lines 36-40; preprocessing/geometry/RandLA/fusion/IFC documentation inventory around lines 62-159; external corpus highlights around lines 179-184; source-of-truth notes and stale active-plan reference around lines 186-195.

[23] BIM export implementation and artifacts: `PointCloudEngine/Pipeline/Stages/BimExportStage.cs`, export-stage behavior around lines 15-43; `PointCloudEngine/Bim/BimExportCandidateBuilder.cs`, confidence filtering and IFC type mapping around lines 29-180; `PointCloudEngine/Bim/IfcStepWriter.cs`, IFC4 STEP writing and product entities around lines 16-146; `PointCloudEngine/Artifacts/ArtifactSchemas.cs`, artifact suffixes around lines 7-18; `config/bim_export.yaml`, export defaults, confidence threshold, and label promotion policy.

[24] `execution/run_classification_modes.ps1`, mode-comparison runner: semantic artifact selection around lines 216-219; mode folder conventions around lines 346-349; run/skip/failure loop around lines 358-405; summary JSON behavior around line 439.

## Appendix A: Method-to-Code Evidence Map

| Method or concept | Active implementation evidence | Documentation evidence | Status |
|---|---|---|---|
| Point cloud read/write | `XyzFileHandler`, `ReadPointCloudStage` | Master architecture, artifact docs | implemented |
| Density reduction | `DensityReductionStage` | Master architecture, research review context | implemented |
| Normal estimation | Runner stage order | Master architecture | implemented |
| DBSCAN clustering | Runner stage order | Master architecture | implemented |
| Region growing segmentation | `RegionGrowingStage` | Master architecture | implemented |
| PCA features | `PcaFeatureExtractionStage` | Geometric classifier docs | implemented |
| Rule-based classification | `RuleBasedSegmentClassifier`, geometry YAML | Rule documentation | implemented |
| Scene-level RandLA export | `SceneInteropArtifactWriter` | RandLA explainer, specs 007/008 | implemented |
| RandLA prediction validation | `RandLaScenePrediction`, `RandLaSceneClassifier` | Feature 008 contract | implemented |
| Segment aggregation | `RandLaSegmentAggregator` | RandLA explainer, feature 007 contract | implemented |
| Geometry/model fusion | `SegmentClassificationStage` | Feature 010 contract | implemented/tested |
| Semantic artifacts | `SegmentClassificationStage`, semantic writer tests | Master architecture | implemented/tested |
| Door/window completion | `SegmentClassificationStage`, feature 010 | Master architecture | partial |
| API job execution | API program/job processor | Architecture docs | implemented |
| Studio UI views | React pages/viewer/view models | Visual placeholders | implemented, visually undocumented |
| IFC export | BIM export stage/candidate builder/writer | Placeholder in this report | implemented, documentation incomplete |

## Appendix B: Runtime Mode Comparison

| Mode | RandLA sidecar | Geometry classifier | Final authority | Expected semantic artifact | Failure behavior | Best use |
|---|---|---|---|---|---|---|
| Geometry | Not called | Used | Geometry rules | `semantic_labels.xyz` | Continues without learned evidence | Deterministic baseline and fallback |
| Model | Required | Computed only as prerequisite context where needed, not final fallback | RandLA/model evidence only | `model_semantic_labels.xyz` | Fails if learned evidence unavailable | Isolating model behavior |
| Integration | Called when prerequisites and sidecar are available | Used | Feature 010 fusion policy; model priority for door/beam/wall/window | `semantic_labels.xyz` plus model artifacts where enabled | Degrades/audits learned unavailability except where mode requires model | Production comparison and fused output |

## Appendix C: Documentation Gap Log

| Gap | Evidence | Impact | Recommended action |
|---|---|---|---|
| IFC narrative intentionally incomplete | Active IFC code exists, but requested section is placeholder | Users may overestimate export maturity | Add dedicated IFC export documentation, screenshots, and element mapping table |
| Visual screenshots missing | UI and artifacts exist in code, no supplied screenshots | Report remains visually incomplete | Capture required UI and point-cloud comparison figures |
| Active-plan inconsistency | AGENTS/current Spec Kit says feature 010; inventory references feature 008 | Confusing source authority | Update documentation inventory to feature 010 |
| Historical BIM-Net references | Older handoff notes describe BIM-Net++ Tier-A | Can mislead readers about active runtime | Label as historical or move to legacy context |
| Limited quantitative benchmark evidence | Tests exist, but broad dataset metrics not found | Cannot claim production accuracy | Add benchmark suite and metrics table |
| HVAC maturity unclear | Candidate rules exist, limitation docs call HVAC partial | MEP expectations need control | Document HVAC as candidate/review workflow until finalized |
| Door/window IFC placement not established | Semantic labels and completion artifacts exist; export mapping evidence limited | Export claims must be constrained | Add explicit door/window export design or state unsupported |
| Research sources are converted local documents | Extracted docs are useful but fragmentary | Page-accurate literature claims are limited | Add formal bibliography metadata and page-level references from originals |

## Appendix D: ADR Candidates

### ADR-001: Use deterministic C# pipeline as orchestration and fusion authority

**Context:** Point cloud processing requires reproducible stage execution, artifact generation, and audit behavior. Learned model outputs are probabilistic and need validation before use.

**Current decision:** Keep C# as the stage orchestration, validation, aggregation, fusion, artifact, API, and export authority. Use learned runtimes as sidecar evidence providers.

**Consequences:** The system is more inspectable and testable. Sidecar outputs cannot directly overwrite final classifications without C# policy. The cost is additional integration code and artifact contracts.

**Evidence:** Active runner, config, SegmentClassificationStage, RandLA validation code, feature 008/010 contracts [1][2][4][5][10][11].

**Status:** accepted/implemented.

### ADR-002: Use scene-level RandLA inference instead of per-segment learned inference

**Context:** Semantic segmentation models rely on scene context. Earlier per-segment model concepts risk losing neighborhood information.

**Current decision:** Export one reduced scene bundle and call the RandLA worker once per scene, then aggregate point predictions back to deterministic segments.

**Consequences:** The model sees richer spatial context. C# must maintain point-to-segment assignments and aggregation logic. Scene response completeness becomes a critical contract.

**Evidence:** Master architecture, SceneInteropArtifactWriter, RandLA client/validator/aggregator, RandLA explainer, feature 008 contract [5][6][11][12][16].

**Status:** accepted/implemented.

### ADR-003: Preserve geometry-only and model-only modes beside integrated mode

**Context:** Evaluation requires isolating deterministic and learned behavior.

**Current decision:** Support `geometry`, `model`, and `integration` classification modes through CLI/config and batch runner workflows.

**Consequences:** Users can compare outputs and debug disagreements. The implementation must maintain separate artifact semantics and failure behavior for each mode.

**Evidence:** `ClassificationMode`, mode aliases, SegmentClassificationStage mode branching, area/mode runner [2][4][24].

**Status:** accepted/implemented.

### ADR-004: Give model evidence priority for doors, beams, walls, and windows

**Context:** Previous gate-heavy fusion could reject useful model detections for architecturally important classes.

**Current decision:** For doors, beams, walls, and windows, model evidence overrides geometry regardless of confidence, acceptance status, or geometry plausibility, with audit metadata.

**Consequences:** Target classes may improve in integrated output. False-positive risk increases and must be evaluated with visual and quantitative evidence.

**Evidence:** Feature 010 plan/spec/contract, SegmentClassificationStage priority-label implementation, fusion tests [4][10][15].

**Status:** accepted/implemented for current feature.

### ADR-005: Keep IFC export as v1 handoff until dedicated export documentation is complete

**Context:** Active code writes IFC artifacts for supported labels, but full production export scope is not yet documented.

**Current decision:** Treat IFC as a v1 handoff path and keep this report's IFC workflow section as a placeholder pending dedicated documentation.

**Consequences:** Export claims remain accurate and constrained. Future documentation can expand the section with screenshots, mapping tables, and Revit/IFC validation evidence.

**Evidence:** BIM export code/config, limitation docs, requested placeholder section [18][23].

**Status:** proposed documentation ADR; implementation exists.

### ADR-006: Use artifact-first validation

**Context:** Final BIM output alone does not explain where an error originated.

**Current decision:** Validate and document intermediate artifacts at each stage, including filtered clouds, segmented clouds, feature CSVs, classification CSVs, semantic labels, model semantic labels, completion artifacts, and IFC outputs.

**Consequences:** Debugging is more reliable, and mode comparisons are easier. Documentation must maintain artifact naming and visual evidence.

**Evidence:** Artifact schemas, API artifact registration, validation chapter, tests [14][15][17][23].

**Status:** accepted/documented.
