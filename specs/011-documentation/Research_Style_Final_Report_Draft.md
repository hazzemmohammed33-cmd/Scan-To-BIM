# Research-Style Final Report Draft: Hybrid Scan-to-BIM Point Cloud Pipeline

Document status: primary research draft for technical review, validation evidence, and figure insertion.  
Source order used: active implementation evidence, Geo-Model Integration Policy Specifications, canonical architecture documentation, stage contracts, traceability inventory, engineering handoff notes, and external research literature.

## Abstract

This report documents the current hybrid Scan-to-BIM pipeline as an evidence-driven system for converting indoor point cloud data into semantic element classifications, visual review artifacts, and an initial BIM handoff/IFC export. The implemented workflow is not a single monolithic machine-learning model; it is a layered pipeline that combines deterministic point-cloud preprocessing, region-growing segmentation, geometric rule classification, a scene-level RandLA-Net semantic inference lane, model/geometry fusion, and BIM export stages [2, 1]. This design follows the broader scan-to-BIM research pattern in which raw scan data is cleaned, reduced, segmented, semantically enriched, reconstructed as architectural elements, and finally transferred to BIM authoring or exchange environments [11, 12].

The current production path supports three classification modes: a deterministic geometry-only run, a RandLA/model-only inspection run, and an integrated run that fuses learned and geometric evidence [2, 3, 7]. The latest integration policy gives priority to learned labels for Door, Beam, Wall, Window, and Floor while preserving coverage, confidence, and geometry plausibility fields as audit metadata rather than hard vetoes for these priority labels [3, 8]. This policy was introduced to correct cases in which valid learned detections were previously suppressed by conservative geometric plausibility gates [8]. The pipeline also emits structured artifacts for traceability, including segment classification CSV output, semantic XYZ visualizations, scene bundles for learned inference, scan-quality preflight summaries, BIM handoff JSON, and `building.ifc` [1, 3, 9].

The report also distinguishes implemented behavior from research motivation. External scan-to-BIM literature supports the need for automation, semantic segmentation, instance/object recognition, rule-based geometric reasoning, and parametric BIM transfer, but the repository evidence shows the present system is best described as an inspectable hybrid pipeline with an initial IFC handoff rather than a mature fully automated BIM authoring system [9, 11, 12].

## Figure Placeholder Register

Figure 1. Overall hybrid Scan-to-BIM architecture showing deterministic stages, RandLA worker, fusion, artifacts, UI/API, and IFC handoff.  
Placeholder: `[INSERT ARCHITECTURE DIAGRAM - pipeline stages and data flow]`

Figure 2. Multiple-room raw scan versus incorporated/processed scan view.  
Placeholder: `[INSERT MULTIPLE ROOMS - RAW POINT CLOUD VS INCORPORATED/PROCESSED SCAN]`

Figure 3. Four-way visual comparison: raw point cloud, geometry-only run, model-only run, integrated run.  
Placeholder: `[INSERT QUAD COMPARISON - RAW / GEO RUN / MODEL RUN / INTEGRATION RUN]`

Figure 4. RandLA-alone workflow from scene bundle generation through point-wise prediction and model semantic artifact.  
Placeholder: `[INSERT RANDLA-ALONE WORKFLOW SCREENSHOT OR DIAGRAM]`

Figure 5. Geometry-only workflow showing segmentation, PCA features, geometric rules, and final deterministic labels.  
Placeholder: `[INSERT GEO-ONLY WORKFLOW DIAGRAM OR ARTIFACT VIEW]`

Figure 6. UI import/upload view with area and room naming.  
Placeholder: `[INSERT UI SCREENSHOT - IMPORT/UPLOAD VIEW]`

Figure 7. UI job status and processing stages view.  
Placeholder: `[INSERT UI SCREENSHOT - JOB STATUS / PIPELINE STAGES]`

Figure 8. UI point-cloud viewer: raw, segmented, classified, and model semantic views.  
Placeholder: `[INSERT UI SCREENSHOTS - VIEWER RAW / SEGMENTED / CLASSIFIED / MODEL]`

Figure 9. UI artifact/export panel showing semantic artifacts, handoff JSON, and IFC download.  
Placeholder: `[INSERT UI SCREENSHOT - ARTIFACTS AND EXPORT PANEL]`

Figure 10. Scan-quality preflight or validation view.  
Placeholder: `[INSERT UI/API SCREENSHOT - PREFLIGHT / QUALITY VALIDATION]`

Figure 11. IFC export documentation and Revit/BIM handoff result.  
Placeholder: `[INSERT IFC EXPORT DOCUMENTATION AND RESULT SCREENSHOTS]`

## 1. Introduction

Building Information Modeling has expanded from design and construction coordination into operation, maintenance, energy management, safety management, and facility lifecycle workflows; this expansion increases the demand for accurate as-is digital building models [11, 13]. Scan-to-BIM addresses this need by transforming laser-scan or depth-derived point clouds into structured geometric and semantic building information [11, 12]. In practice, the task is difficult because indoor point clouds are noisy, incomplete, cluttered, unevenly sampled, and often lack direct object identity information [11, 12].

Construction point-cloud research has also expanded across progress monitoring, quality control, asset documentation, and digital-twin workflows, which makes reliable point-cloud processing and interpretation a practical industry requirement rather than only a modeling exercise [14]. The current project is positioned inside that broader point-cloud application space, but its implemented focus is indoor semantic interpretation and Scan-to-BIM handoff [2, 1, 9].

Manual scan-to-BIM workflows remain labor-intensive because point clouds must be interpreted, segmented, matched to architectural elements, and remodeled in BIM tools [12]. Review literature describes manual and semi-manual workflows using tools such as CloudCompare, Trimble RealWorks, Autodesk ReCap, CloudWorx, and SketchUp, and reports that manual modeling can require substantial time for dense building environments [12]. Automated scan-to-BIM research therefore focuses on data cleaning, downsampling, segmentation, semantic classification, object reconstruction, and BIM conversion [11, 12].

The project documented here implements a hybrid strategy. Deterministic code performs ingestion, density reduction, scan-quality checks, normal estimation, optional DBSCAN filtering, region-growing segmentation, PCA feature extraction, rule-based geometric classification, learned semantic inference, fusion, and BIM export [2, 1]. The learned branch uses a scene-level RandLA-style worker for point-wise semantic prediction instead of the older per-segment voxel model concept [1, 7]. The geometry branch remains important because it provides deterministic evidence, conservative fallback behavior, and explainable rules for floors, ceilings, finish surfaces, doors, windows, HVAC candidates, and review states [4, 5].

This report is written as a research-style system document: it connects current implementation facts to source references, keeps numeric citations after stated facts, and separates verified implementation behavior from planned or future work. The goal is to produce a defensible final-report draft that can be expanded with screenshots, result tables, and IFC export evidence.

## 2. Source Hierarchy and Traceability Method

The documentation was generated using a source hierarchy that gives priority to active implementation over older planning material. The order used is active code and configuration, Geo-Model Integration Policy Specifications, the canonical master architecture, stage contracts, traceability inventory, engineering handoff notes, and external research dossiers [2, 1, 8].

This hierarchy is necessary because several older documents describe previous or proposed paths that no longer represent the active runtime. For example, older notes discuss BIM-Net-style per-segment voxel classification, while the current architecture and implementation use a scene-level RandLA-style worker with point-wise predictions aggregated back to deterministic segments [1, 3, 7]. The canonical architecture explicitly treats older architecture notes as historical unless the user asks for historical context [1].

The report therefore uses older handoff and research dossiers for motivation, requirements, and research provenance, but implementation claims are cited to active configuration evidence, architecture documentation, contracts, and the latest specifications. This reduces the risk of documenting a planned workflow as if it were active behavior [1, 2, 8].

## 3. System Overview

The active pipeline is a staged C# workflow whose runtime execution sequence performs point-cloud reading, density reduction, scan-quality preflight when classification is requested, normal estimation, optional DBSCAN noise removal, region-growing segmentation, PCA feature extraction, segment classification, and BIM export [2]. Runtime behavior is controlled through configuration settings, command-line options, and YAML configuration, with command-line arguments taking precedence over YAML and defaults in the relevant contracts [2, 5, 7].

The default processing density uses a voxel size of 0.02 m in the current pipeline configuration, and this value is also used as part of the validation profile for integrated RandLA runtime testing [2, 7]. When segment classification is requested, the default classification mode is integration unless explicitly changed to geometry-only or model-only [2, 7]. The command-line parser accepts `integration`, `geometry`/`geo`/`geometrical`/`tier-b`, and `model`/`randla`/`learned` aliases for classification mode selection [2].

The active learned runtime is configured through `config/pipeline_runtime.yaml`, which selects the `custom_tf1_xyzrgb_bridge` backend, the `randla-tf1` environment, a balanced multiblock profile, a coverage target of 1.0, a maximum of 64 blocks, a center voxel size of 0.75 m, and a minimum new-point contribution of 1 point per block [2]. The same runtime configuration points the classification endpoint to `/predict_randla`, sets a timeout of 180 seconds, limits request size to 120,000 points, and uses acceptance thresholds of 0.50 minimum coverage, 0.70 minimum winning-vote ratio, and 0.70 minimum mean confidence [2].

The scan-quality preflight is a hard gate for integrated UI jobs, and the configured thresholds require a 10th-percentile point density of at least 50 points per cubic meter and a 10th-percentile depth-of-coverage value of at least 0.5 [1]. This gate is intended to prevent learned and geometric stages from being interpreted as reliable when the room scan is too sparse or incomplete for supported classification behavior [1].

The repository also includes a studio/API workflow. The API accepts room uploads with area and room naming, writes jobs under `.tmp/<AreaName>/<RoomName>/IntegratedMode/`, and exposes artifact downloads for semantic labels, model semantic labels, preflight output, BIM handoff JSON, and `building.ifc` [9]. The React/Vite studio UI includes artifact and export affordances for the same outputs, including IFC and handoff JSON downloads [9].

## 4. Implemented Processing Stages

### 4.1 Point-Cloud Ingestion and Density Reduction

The first pipeline stage reads the input point cloud and passes it to the density reduction stage [2]. Current architecture documentation states that the pipeline accepts point-cloud inputs and preserves a reduced-point workflow for downstream segmentation, classification, and learned inference [1]. The pipeline configuration default voxel size is 0.02 m, which reduces data volume while preserving a reviewable point set for segmentation and semantic artifact generation [2].

Density reduction is consistent with scan-to-BIM research practice, where downsampling is commonly used to reduce computation while preserving relevant geometric structure [11, 12]. External review notes identify voxel-grid downsampling as a common preprocessing method in automated scan-to-BIM pipelines [11].

### 4.2 Scan-Quality Preflight

When classification is requested, the pipeline runs a scan-quality preflight stage before normal estimation and segmentation [2]. In the current architecture, this stage is a hard gate for integrated UI jobs and uses configured point-density and depth-of-coverage thresholds [1]. The purpose of this gate is to identify rooms whose scan quality is insufficient for reliable semantic classification or BIM handoff [1, 12].

### 4.3 Normal Estimation, Optional DBSCAN, and Region Growing

The pipeline estimates normals, optionally applies DBSCAN-based noise removal, and then performs region-growing segmentation [2]. Earlier current-state documentation records default geometric-processing settings such as normal-neighborhood size, segmentation-neighborhood size, angular threshold, minimum segment size, curvature threshold, and optional DBSCAN parameters [5]. The master architecture notes that the region-growing stage preserves reduced-point-to-segment assignment, which is required for later aggregation of point-wise learned predictions into segment-level classifications [1].

Region-growing segmentation is a common point-cloud processing strategy because it groups points by local smoothness, normal similarity, curvature, and neighborhood structure [12, 16]. In this pipeline, segmentation is not the final semantic answer; it creates the deterministic segments on which PCA features, geometric rules, learned aggregation, and BIM export decisions operate [2, 1, 3].

### 4.4 PCA Feature Extraction

After segmentation, the pipeline computes PCA-derived segment features [2]. The geometric classifier rules use features including normals, planarity, linearity, sphericity, axis-aligned bounding-box extents, area, centroid/min/max coordinates, point count, optional RGB statistics, and floor/ceiling Z-band information [4]. These features support geometric decisions such as horizontal surface detection, vertical finish-surface detection, door/window candidate reasoning, HVAC candidate detection, and review labeling [4].

Feature-based classification aligns with scan-to-BIM literature that describes object recognition from geometric, shape, and neighborhood topology features, including approaches based on rule systems, random forests, and deep learning [12]. The present implementation emphasizes deterministic rules for explainability and uses learned predictions as a complementary semantic evidence source rather than replacing geometric processing entirely [1, 3, 4].

## 5. Classification Modes

The pipeline supports three classification modes: geometry-only, model-only, and integration [2, 3, 7]. These modes are important for evaluation because they allow the same input scan to be inspected as raw geometry, deterministic classification, learned semantic prediction, and final fused output [7].

### 5.1 Geometry-Only Run

In geometry mode, the pipeline skips RandLA health checks and learned inference, then uses deterministic Tier-B geometric rules to classify segments [2, 3, 7]. The `SegmentClassificationStage` logs that RandLA is skipped in geometry mode, and the mode runner script does not pass a RandLA endpoint for geometry runs [3, 7]. The external mode runner stores geometry output under a `geometrical run` folder and names the primary view with a `geometricalMode.xyz` suffix [7].

The geometry-only workflow is derived from the geometric-rule classifier specification and contracts. The intended process is to read and reduce the scan, compute normals, perform segmentation, extract features, apply deterministic classifier rules, emit segment classification artifacts, and produce visual semantic candidate artifacts for inspection [5]. The geometry-only path is valuable because it can run offline without the learned worker and provides conservative explainability when model evidence is unavailable or unsupported [3, 4, 5].

Figure 5 should show the geometry-only path from input point cloud through segmentation, PCA feature extraction, rule classification, and output artifacts.

### 5.2 RandLA/Model-Only Run

In model mode, the pipeline uses the scene-level RandLA-style worker to produce learned semantic evidence without applying the final integration policy [3, 7]. The implemented model-only branch requires RandLA predictions and votes, writes classifications with `source = randla_model_only`, uses a `model_only` decision tier, marks geometry plausibility as not applied, and emits `*_model_semantic_labels.xyz` for learned semantic inspection [3]. The mode runner stores this output under a `model run` folder and prefers `*_model_semantic_labels.xyz` as the primary model-mode visual artifact [7].

The RandLA-alone process is documented as a scene-level point-labeling workflow rather than a BIM exporter or a geometric segmenter [7]. The C# pipeline exports a reduced scene bundle containing `scene.xyz`, `scene.rgb.csv`, and `scene.metadata.json`; the worker returns point-indexed class predictions and confidence values; and the pipeline converts point-wise labels into segment-level votes [7]. This design preserves C# ownership of preprocessing and segmentation while using RandLA as an external semantic service [7].

RandLA-Net itself is a neural architecture for efficient semantic segmentation of large-scale 3D point clouds and was originally published for large-scale point-cloud semantic segmentation, including S3DIS-style indoor scene labels [10]. In this repository, the active implementation uses a project-specific bridge and checkpoint configuration, and the canonical architecture cautions that the custom multiblock bridge is the current compatibility source of truth until official-path parity is proven [1].

Figure 4 should show the RandLA-alone path from scene bundle creation to worker inference, response validation, segment vote aggregation, and model semantic visualization.

### 5.3 Integrated Run

Integration mode is the default classification mode when classification is requested [2, 7]. It runs the deterministic geometric classifier and the learned RandLA evidence path, then fuses both sources into final segment classifications [1, 3, 7, 8]. The mode runner stores integrated output under an `integration run` folder, names the primary view with an `integrationMode.xyz` suffix, and appends the door-completion overlay for integration results when present [7].

The latest Geo-Model Integration Policy makes model labels authoritative for Door, Beam, Wall, Window, and Floor [3, 8]. For Door, Beam, Wall, and Window, learned coverage, confidence, acceptance, and geometry plausibility statuses remain recorded as audit metadata, but they do not veto the priority model label [3, 8]. Floor also receives point-level priority in the semantic artifact so that learned floor evidence is preserved visually in integrated output [1, 3].

This policy was introduced because earlier confidence/plausibility gates could suppress valid learned detections and leave integrated results visually closer to conservative geometry-only output than to the intended hybrid interpretation [8]. The current code builds explicit fallback reasons such as model priority overriding the acceptance gate or bypassing geometry plausibility when applicable [3]. The resulting segment classification artifact records both the final label and the evidence metadata needed to audit why that label was selected [3, 8].

Integrated mode still preserves deterministic behavior for non-priority labels and unsupported cases. Geometry-only doors without model support become `ReviewRequired`, model wall evidence can reject geometry door/window labels, and occluded-window completion uses learned anchors plus deterministic boundary evidence rather than free-form hallucinated geometry [1, 3, 4, 8].

Figure 3 should compare the same room as raw point cloud, geometry-only output, model-only output, and integrated output.

## 6. RandLA Learned Evidence Contract

The learned worker contract requires complete point-wise predictions for the reduced scene. The response schema must include version `1.1.0`, a matching `point_count`, label-space metadata, checkpoint identity, and one unique valid prediction for every requested point index [6]. Confidence values must be finite and within the valid range [0, 2] [6].

The segment aggregator maps point predictions back to segment assignments, computes matched and mapped point counts, derives per-segment coverage, selects the winning raw class, maps it into the pipeline label space, computes the winning vote ratio, and calculates mean confidence [6]. A learned vote is considered accepted only when it has a mapped label and meets the configured minimum coverage, vote, and confidence thresholds [2, 6]. In the current configuration, these thresholds are 0.50 coverage, 0.70 winning-vote ratio, and 0.70 mean confidence [2].

For priority labels in integrated mode, acceptance status is recorded but does not automatically block the label [3, 8]. This distinction is central to the current architecture: validation metadata remains visible for audit, while final semantic authority is adjusted for labels where learned point-level evidence is intended to supersede conservative geometry [3, 8].

## 7. Geometric Classifier Element Detection Rules

The deterministic geometric classifier emits a current vocabulary that includes `FinishSurface`, `FinishSurfaceCandidate`, `Floor`, `FloorCandidate`, `Ceiling`, `CeilingCandidate`, `Door`, `Window`, `HvacCandidate`, `ReviewRequired`, and `Clutter` [4]. The shared enum and fusion paths still include labels such as `Wall`, `Beam`, and `Column`, but the Tier-B geometric classifier mostly emits visible finish surfaces rather than hidden structural wall labels [4].

The classifier is feature-driven. It evaluates normal orientation, planarity, linearity, sphericity, axis-aligned extents, footprint area, segment centroid and bounds, point count, optional RGB statistics, and global floor/ceiling Z-band context [4]. The global rule order starts with floor detection, ceiling blocking, ceiling detection, floor candidates, beam-like finish candidates, ceiling candidates, fragment handling, door/window review logic, window neighbor promotion, column-like context, finish-surface detection, wall/finish recovery, beam-like context, rejection, HVAC detection, and final clutter assignment [4].

Floor and ceiling rules emphasize broad horizontal surfaces. The configured rule file requires a minimum floor/ceiling area of 4.0 square meters, a horizontal normal threshold of 0.85, and a planarity threshold of 0.40 for these surfaces [4]. Finish-surface rules emphasize vertical planar elements, using a finish normal absolute threshold of 0.20, a finish planarity threshold of 0.50, and a minimum finish height of 1.5 m [4].

Door candidate logic uses dimensional constraints such as door width between 0.60 m and 2.40 m and minimum door height of 1.7 m [4]. Window logic uses width, height, area, sill height, neighbor evidence, and RGB/contrast evidence; configured examples include window width between 0.50 m and 3.00 m, standard window height between 0.40 m and 2.00 m, strong-color height up to 2.40 m, standard area up to 5.0 square meters, strong-color area up to 7.0 square meters, and sill height above 0.40 m and at or below 1.25 m [4].

HVAC candidate detection is intentionally conservative. The configured HVAC rules require at least 96 points, length of at least 1.2 m, cross-section at or below 0.6 m, and ceiling-distance context at or below 0.75 m [4]. This prevents common scan fragments or furniture-like clutter from being prematurely promoted into service elements [4].

The integrated fusion layer modifies how some geometric outputs are treated. Model-priority labels Door, Beam, Wall, Window, and Floor can override geometric classification in integrated mode, while geometry-only door detections without learned support are downgraded to review [3, 4, 8]. This makes the geometric classifier both an independent baseline and an audit source for the integrated decision [3, 4, 8].

## 8. Artifact and Provenance Model

The pipeline is designed to leave inspectable artifacts at each important decision boundary. Current architecture documentation lists segment classification CSV output, semantic label XYZ output, door-completion JSON and XYZ, scene bundle files, preflight JSON, BIM handoff JSON, and `building.ifc` [1]. The API job processor also records filtered point cloud, normals, segmented cloud, feature output, classification output, semantic artifacts, model semantic artifacts, BIM handoff, IFC, and preflight artifacts [9].

Point-cloud artifacts can become large and difficult to manage, so predictable file naming, scoped job directories, and explicit artifact endpoints are part of the practical documentation story as well as the software architecture [9, 21]. The current API layout supports this by exposing known artifact kinds through job-scoped routes rather than relying on informal file browsing [9].

The segment classification CSV writer emits fields for segment index, final label, source, confidence, decision tier, fusion outcome, promotion status, residual reason, method IDs, context evidence, learned evidence status, learned coverage ratio, learned winning-vote ratio, learned mean confidence, learned raw class identity, mapped label, top competing classes, geometry plausibility status, fallback reason, RandLA label space, checkpoint area, checkpoint snapshot, evidence summary, and palette color [3]. These fields support auditability because the final label is not separated from the evidence that produced it [3, 8].

Semantic XYZ writers distinguish visual review artifacts from authoritative classification records. The model-only writer emits RandLA prediction coloring, while the integrated writer applies model-priority coloring for Door, Beam, Wall, Window, and Floor and omits unsegmented reduced points from the segment-bounded integrated view [3, 8]. This distinction is important because visual colors are inspection aids, whereas segment classification JSON/CSV records remain the authoritative semantic output [3, 5].

Door and window completion artifacts are treated separately from ordinary classification outputs. The current architecture records `*_door_completion.json` and `*_door_completion.xyz`, and the integration mode runner appends the completion overlay to the integrated view when present [1, 7]. The latest tuning specification also requires completion-first behavior for blind-covered windows when indentation or non-color boundary evidence supports the inference [8].

## 9. BIM Handoff and IFC Export

The current pipeline includes a BIM export stage that writes both a BIM handoff JSON file and a `building.ifc` file when supported features and classifications are available [2, 1, 9]. The stage skips export when Revit-only export mode is requested or when required features/classifications are missing [9]. The export candidate builder applies final-export gates, excludes unsupported geometry, maps supported labels to IFC categories, and records method identifiers for IFC/Revit handoff [9].

The active BIM export configuration uses IFC4, a final export minimum confidence of 0.85, source-coordinate preservation, review/blocked/unsupported-geometry exclusion, and requirements for fit/support metrics before final export [9]. The same configuration notes that Revit point-cloud linking requires ReCap indexing, which means the IFC handoff and Revit authoring workflow remain related but distinct deliverables [9].

At the current maturity level, IFC export should be documented as an initial handoff artifact rather than a complete industrial Scan-to-BIM authoring solution. External evaluation chapters identify BIM/IFC/Revit productionization as an area that still requires stronger validation, richer authoring behavior, and downstream QA evidence [12]. The final version of this report should include dedicated IFC export screenshots, validation notes, and user-provided export documentation.

Placeholder: `[INSERT IFC EXPORT DOCUMENTATION - workflow, screenshots, file examples, Revit/IFC viewer result, known limitations]`

## 10. UI and Integrated Run Workflow

The studio/API workflow supports room upload, integrated processing, artifact listing, semantic review, and artifact download [9]. Uploads include area and room naming and are written into a predictable `.tmp/<AreaName>/<RoomName>/IntegratedMode/` layout with uploaded input under `Input/` [9]. API artifact endpoints expose semantic labels, model semantic labels, preflight output, BIM handoff JSON, and `building.ifc` [9].

The UI should be documented as a review and handoff surface rather than only as a launcher. Suggested screenshots include import/upload, job status, raw viewer, segmented viewer, classified/integrated viewer, model semantic viewer, preflight status, artifact list, and export panel [9]. These views demonstrate that the system supports not only computation but also visual inspection and traceable deliverable access [9, 12].

Placeholder: `[INSERT UI VIEW SET - import, status, viewer, artifacts, export, preflight]`

## 11. Comparison of Raw, Geometry, Model, and Integration Runs

The mode comparison script is a central evaluation tool because it runs integration, model, and geometry modes into separate output folders using consistent naming [7]. It defaults to a RandLA endpoint at `http://127.0.0.1:8002/predict_randla`, uses voxel size 0.02 m, passes scan-quality thresholds, clears stale worker ports unless instructed otherwise, and skips existing artifacts unless forced [7]. Geometry mode does not pass a RandLA endpoint, while integration and model modes use the learned worker endpoint [7].

The comparison should be presented as both a figure and a table because each mode answers a different evaluation question. The raw point cloud shows scan input quality and coverage; geometry mode shows deterministic rule behavior; model mode shows learned point-label evidence; and integration mode shows final fusion behavior [1, 3, 7].

| View | What it demonstrates | Primary artifacts | Interpretation |
| --- | --- | --- | --- |
| Raw point cloud | Input density, room coverage, occlusion, clutter | Input `.xyz`/point cloud | Establishes whether the scan is suitable for classification and BIM handoff [1]. |
| Geometry run | Deterministic segmentation and rule output without learned evidence | `*_semantic_labels.xyz`, `*_segment_classifications.csv` | Baseline for explainable geometric rules and fallback behavior [3, 4, 5]. |
| Model run | RandLA point-wise semantic evidence without final fusion | `*_model_semantic_labels.xyz`, model-only classifications | Shows learned semantic labels and confidence/vote behavior [3, 7]. |
| Integration run | Final model-priority and geometry-fusion output | `*_semantic_labels.xyz`, classifications, completion overlays, BIM handoff, IFC | Main deliverable mode for hybrid Scan-to-BIM review and export [1, 3, 8, 9]. |

Placeholder: `[INSERT FIGURE - RAW POINT CLOUD / GEO RUN / MODEL RUN / INTEGRATION RUN]`

## 12. Research Context

Scan-to-BIM research commonly divides the problem into data acquisition, preprocessing, segmentation, classification or recognition, geometric reconstruction, and BIM transfer [11, 12]. External review notes describe data cleaning, statistical/radius/conditional filtering, voxel downsampling, semantic segmentation, instance segmentation, and conversion into BIM objects as recurring components of automated scan-to-BIM systems [11]. The current repository follows this broad structure but implements it as a deterministic C# pipeline with an external learned inference worker and traceable artifact outputs [2, 1, 3].

Rule-based methods remain relevant in scan-to-BIM because building interiors contain strong geometric regularities such as vertical walls/finish surfaces, horizontal floors and ceilings, planar openings, and elongated service elements [11, 12]. Review notes identify RANSAC, geometric hashing, plane detection, line detection, surface fitting, geometric features, and neighborhood topology as common strategies for object extraction and classification [11, 12]. The present geometric classifier reflects this tradition by relying on normals, planarity, extents, area, height, sill position, neighbor evidence, and conservative review rules [4].

Deep learning is also important because semantic segmentation models can label points directly from scene context and can recognize classes that are difficult to capture with local hand-written rules alone [10, 11, 12]. RandLA-Net is especially relevant because it targets efficient semantic segmentation of large-scale point clouds [10]. The project uses RandLA-style learned evidence at scene level, then aggregates predictions back to deterministic segments instead of treating the neural model as a complete BIM generator [1, 3, 7].

Related scan-to-BIM work also explores instance segmentation, automated indoor model generation, point-cloud-to-IFC conversion, MEP modeling, and deep learning segmentation for BIM-oriented point clouds [15, 17, 18, 19, 20]. The hybrid design is therefore aligned with the research direction that combines geometric structure, semantic segmentation, and downstream BIM conversion. Its current contribution is practical orchestration and traceability: every learned decision is recorded with coverage, confidence, vote, mapping, checkpoint, and fallback metadata, while every final classification remains tied to segment geometry and artifacts [3, 6, 8].

## 13. Evaluation Framework

The evaluation should assess the pipeline at multiple levels: scan input quality, stage execution, deterministic geometry output, learned semantic output, fusion behavior, artifact completeness, UI/API workflow, and BIM/IFC handoff [1, 7, 8, 12]. This is consistent with the external evaluation chapters, which emphasize stage-level validation, semantic validation, learned-path validation, runtime/artifact validation, degraded/fallback behavior, and API/runtime validation [12].

Stage-level validation should verify that each required stage completes in order: read, reduce, preflight, normals, optional DBSCAN, region growing, PCA features, classification, and BIM export [2, 1]. Artifact validation should verify that the expected files exist for the selected mode, including semantic visualizations, classification CSV, model semantic output where applicable, preflight output, completion overlays, handoff JSON, and IFC where export is supported [1, 3, 9].

Learned-path validation should check that the worker returns complete point-wise predictions, that every requested point receives exactly one valid prediction, that label space and checkpoint identity are recorded, and that confidence values are finite and within range [6]. Segment-level validation should check learned coverage, winning-vote ratio, mean confidence, mapped label, top competing classes, evidence status, and final fusion outcome [6, 3, 8].

Fusion validation should specifically test the latest priority-label policy. Door, Beam, Wall, Window, and Floor learned labels should be preserved according to the current model-priority rules, while coverage, confidence, acceptance, and geometry plausibility remain available for audit [3, 8]. Geometry-only door detections without model support should become review cases, and window completion should be tested with the relevant boundary evidence rather than treated as unconstrained semantic filling [3, 4, 8].

BIM/IFC validation should verify which classified segments become final export candidates, which are excluded because of confidence/review/unsupported-geometry gates, and whether the resulting handoff JSON and IFC file represent the intended supported subset [9, 22]. The final report should avoid claiming full production BIM maturity until this validation is supported by repeatable Revit/IFC viewer evidence and downstream QA artifacts [9, 12].

## 14. Current Findings and System Maturity

The strongest current capability is the existence of an end-to-end inspectable pipeline from point cloud input through segmentation, semantic classification, visual artifacts, and initial BIM handoff/IFC output [2, 1, 9]. The pipeline is also mode-comparable: geometry-only, model-only, and integrated outputs can be generated for the same room and inspected side by side [7]. This is valuable for research reporting because it lets the project show how deterministic rules, learned labels, and fusion affect the same physical scene [7].

The second strong capability is provenance. The segment classification CSV records final labels together with source, decision tier, fusion outcome, learned evidence, geometry plausibility, fallback reason, label-space identity, checkpoint identity, and evidence summary [3]. This makes the system more defensible than a black-box semantic output because reviewers can inspect both the decision and the evidence behind the decision [3, 8].

The third strong capability is the explicit separation between workflows. Geometry-only mode provides an offline deterministic baseline; model-only mode provides learned semantic inspection; and integration mode provides the final hybrid result [2, 3, 7]. This separation supports evaluation, debugging, and research explanation [7].

The main maturity limitation is that the BIM output should be described as an initial handoff rather than complete automated BIM authoring. The export stage writes `building.ifc` and handoff JSON for supported final candidates, but richer Revit QA, production BIM object authoring, and broad dataset validation remain future work unless supported by additional evidence [9, 12]. The external evaluation chapters also identify validation breadth, learned runtime sensitivity, IFC/Revit productionization, and UI/product polish as continuing work areas [12].

## 15. Suggested Chapter Structure for the Final Submitted Report

1. Introduction and motivation  
Explain BIM lifecycle value, scan-to-BIM automation needs, and why hybrid geometry/ML is used [11, 12, 13].

2. Research background  
Summarize scan-to-BIM stages, rule-based geometric reasoning, semantic segmentation, RandLA-Net, and BIM/IFC handoff [10, 11, 12].

3. System architecture  
Describe the three-layer project architecture, deterministic execution scripts/stages, orchestration, active code/config source hierarchy, and artifact strategy [2, 1].

4. Methodology  
Describe ingestion, reduction, preflight, normals, DBSCAN, region growing, PCA features, geometry classifier rules, RandLA scene bundle, learned aggregation, and fusion [2, 3, 6, 4, 7].

5. Workflow modes  
Document geometry-only, model-only/RandLA-alone, and integrated runs with mode-specific artifacts and screenshots [3, 7].

6. Implementation  
Document CLI/API/UI, runtime configuration, worker endpoint, artifact directories, and export behavior [2, 9].

7. Evaluation and results  
Use raw/geo/model/integration comparisons, scan-quality checks, classification artifacts, learned evidence metrics, and IFC handoff validation [3, 7, 8, 9, 12].

8. Discussion  
Explain strengths, limitations, model-priority policy, traceability, and remaining validation/productionization gaps [8, 12].

9. Conclusion and future work  
Summarize the implemented contribution and identify next work: broader benchmark validation, richer BIM export/QA, Revit integration evidence, UI polish, and learned model comparison [9, 12].

## 16. Image and Screenshot Requests for Final Assembly

Please provide the following visuals for final assembly:

1. Multiple rooms: raw point cloud versus incorporated/processed scan.
2. Four-way comparison: raw point cloud, geometry run, model run, integration run.
3. RandLA-alone workflow artifact view or diagram.
4. Geometry-only workflow artifact view or diagram.
5. Integrated mode final semantic artifact view.
6. Door/window completion overlay example if available.
7. UI import/upload view.
8. UI job status/progress view.
9. UI raw point cloud viewer.
10. UI segmented/classified viewer.
11. UI model semantic viewer.
12. UI artifact/export panel.
13. UI IFC/handoff download view.
14. Scan-quality preflight pass/fail view if available.
15. IFC export documentation screenshots, including IFC viewer or Revit-related evidence.

## 17. Limitations and Future Work

The current system has not yet been documented as a broadly benchmarked industrial Scan-to-BIM product. The evidence supports a working hybrid pipeline, traceable semantic artifacts, mode comparisons, UI/API artifact access, and initial IFC handoff, but final claims should remain bounded by available validation screenshots, room-level test cases, and export QA evidence [2, 1, 9, 12].

Future work should prioritize repeatable benchmark runs across multiple room types, quantitative comparison between geometry-only, model-only, and integrated outputs, stronger object-level validation against annotated ground truth, richer IFC/Revit QA, and production documentation for the export handoff [7, 8, 9, 12]. Additional work should also compare the current RandLA runtime against alternative semantic segmentation models or updated checkpoints where the project has appropriate training and validation data [10, 12].

## References

[1] PointCloudPipeline Development Team, *Scan-to-BIM Pipeline Master Architecture*, internal technical architecture documentation, 2026.

[2] PointCloudPipeline Development Team, *Pipeline Runtime Configuration and Execution Specification*, internal technical specification, 2026.

[3] PointCloudPipeline Development Team, *Segment Classification and Semantic Artifact Specification*, internal technical specification, 2026.

[4] PointCloudPipeline Development Team, *Geometric Classifier Element Detection Rules*, internal technical specification, 2026.

[5] PointCloudPipeline Development Team, *Geometric Rule Classifier Specifications*, internal technical specification, 2026.

[6] PointCloudPipeline Development Team, *RandLA-Geometric Fusion Specifications*, internal technical specification, 2026.

[7] PointCloudPipeline Development Team, *RandLA Runtime Integration Specifications*, internal technical specification, 2026.

[8] PointCloudPipeline Development Team, *Geo-Model Integration Policy Specifications*, internal technical specification, 2026.

[9] PointCloudPipeline Development Team, *Scan-to-BIM Studio Application and BIM Handoff Technical Specification*, internal technical specification, 2026.

[10] Q. Hu et al., "RandLA-Net: Efficient Semantic Segmentation of Large-Scale Point Clouds," in *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117, 2020.

[11] K. You, K. Chen, and F. Xue, "Automated scan-to-BIM for construction digital transformation: Conceptual framework, processing methods and best-practice guidelines," *Automation in Construction*, vol. 182, art. 106755, 2026.

[12] Y. Chen and X. Luo, "Indoor scan-to-BIM workflows: Progress, challenges, and future directions (2014-2024)," *Automation in Construction*, vol. 181, 2026.

[13] R. Volk, J. Stengel, and F. Schultmann, "Building Information Modeling (BIM) for existing buildings - Literature review and future needs," *Automation in Construction*, vol. 38, pp. 109-127, 2014.

[14] Q. Wang and M.-K. Kim, "Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018," *Advanced Engineering Informatics*, vol. 39, pp. 306-319, 2019.

[15] D. Campagnolo, E. Camuffo, U. Michieli, P. Borin, S. Milani, and A. Giordano, "Fully automated scan-to-BIM via point cloud instance segmentation," in *IEEE International Conference on Image Processing (ICIP)*, pp. 291-295, 2023.

[16] M. Ruan and Q. Liu, "Automatic region-growing system for the segmentation of large point clouds," *Automation in Construction*, vol. 138, art. 104250, 2022.

[17] J. Martens and J. Blankenbach, "VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation," *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, vol. 91, no. 4, pp. 273-294, 2023.

[18] S. Zbirovsky and V. Nezerka, "Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format," *Automation in Construction*, vol. 177, art. 106303, 2025.

[19] B. Wang, C. Yin, H. Luo, J. C. P. Cheng, and Q. Wang, "Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data," *Automation in Construction*, vol. 125, art. 103615, 2021.

[20] Y. Perez-Perez, M. Golparvar-Fard, and K. El-Rayes, "Scan2BIM-Net: Deep learning method for segmentation of point clouds for scan-to-BIM," *Journal of Construction Engineering and Management*, vol. 147, no. 9, art. 04021107, 2021.

[21] S. J. S. Khalsa, C. J. Pritchard, and B. Veenendaal, "A Review of Options for Storage and Access of Point Cloud Data in the Cloud," 2022.

[22] buildingSMART International, *Industry Foundation Classes (IFC) Official Specification*, buildingSMART technical standard.


