# Tasks: Geometric Rule Segmenter and Classifier

**Input**: Design documents from `specs/005-geometric-rule-classifier/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: Formal TDD was not requested. Validation tasks are included where required by the constitution, contracts, and quickstart.

**Organization**: Tasks are grouped by user story to enable independent implementation and testing.

## Phase 1: Setup

**Purpose**: Prepare shared project structure, configuration files, and validation scaffolding.

- [x] T001 Document that `.tmp/005-geometric-rule-classifier/` smoke directories are created at runtime and remain untracked in `specs/005-geometric-rule-classifier/quickstart.md`
- [x] T002 [P] Add geometric rule defaults file in `config/geometric_rules.yaml`
- [x] T003 [P] Add layout rule defaults file in `config/layout_rules.yaml`
- [x] T004 [P] Add BIM export defaults including `final_export_min_confidence: 0.85`, required fit/support gates, and review exclusion flags in `config/bim_export.yaml`
- [x] T005 Document deterministic E57 ingest and IFC export tooling decisions before adding dependencies in `specs/005-geometric-rule-classifier/research.md`
- [x] T006 [P] Add contract validation script skeleton in `ml/validate_artifacts.py`

---

## Phase 2: Foundational

**Purpose**: Shared contracts, models, artifact helpers, and fail-fast validation required before any user story can be completed.

**Critical**: No user story work should be considered complete until this phase is complete.

- [x] T007 Add shared artifact schema constants and status enums in `PointCloudEngine/IO/ArtifactSchemas.cs`
- [x] T008 Add method ID registry helper for spec method references in `PointCloudEngine/IO/MethodReferenceRegistry.cs`
- [x] T009 Add source provenance model in `PointCloudEngine/Models/SourceProvenance.cs`
- [x] T010 Add scan field metadata model for XYZ/RGB/intensity preservation in `PointCloudEngine/Models/PointCloudMetadata.cs`
- [x] T011 Update point cloud container to carry optional metadata in `PointCloudEngine/Models/PointCloud.cs`
- [x] T012 Add project/local transform model in `PointCloudEngine/Models/ProjectLocalTransform.cs`
- [x] T013 Add candidate status and promotion status enums in `PointCloudEngine/Models/CandidateStatus.cs`
- [x] T014 Add durable JSON writer options helper in `PointCloudEngine/IO/JsonArtifactWriter.cs`
- [x] T015 Add schema-version validation helper in `PointCloudEngine/IO/ArtifactSchemaValidator.cs`
- [x] T016 Add pipeline artifact path properties for ingest, cleaning, layout, MEP, handoff, and QA in `PointCloudEngine/Pipeline/PipelineContext.cs`
- [x] T017 Extend pipeline configuration with input format, partition, registration, layout, and BIM export options in `PointCloudEngine/Pipeline/PipelineConfig.cs`
- [x] T018 Validate new CLI/config ranges and precedence in `PointCloudEngine/Pipeline/PipelineConfig.cs`
- [x] T019 Update pipeline runner configuration summary for new input, partition, registration, and export settings in `PipelineRunner/Program.cs`
- [x] T020 Add deterministic run summary fields for new artifacts in `PipelineRunner/Program.cs`
- [x] T021 [P] Add validation support for ingest and cleaning reports in `ml/validate_artifacts.py`
- [x] T022 [P] Add validation support for layout, MEP, BIM handoff, and QA reports in `ml/validate_artifacts.py`
- [x] T023 Update quickstart validation command behavior in `ml/README.md`
- [x] T024 Run baseline build before story work with `PointCloudPipeline.slnx`
- [x] T025 Confirm generated intermediates remain ignored in `.gitignore`

**Checkpoint**: Foundation ready. User story implementation can begin.

---

## Phase 3: User Story 1 - Clean and Downsample Point Clouds (Priority: P1) - MVP

**Goal**: Configurable deterministic ingest, cleaning, downsampling, and reports for raw E57/fallback scans.

**Independent Test**: Run a representative indoor scan through statistical filtering, radius filtering, conditional filtering, and voxel-grid downsampling; verify normalized cloud artifacts and reports with method IDs.

### Implementation for User Story 1

- [x] T026 [P] [US1] Add raw scan input model and ingest report DTOs in `PointCloudEngine/IO/IngestReport.cs`
- [x] T027 [P] [US1] Add cleaning report DTOs in `PointCloudEngine/IO/CleaningReport.cs`
- [x] T028 [US1] Add E57/fallback reader facade using the documented tooling decision in `PointCloudEngine/IO/E57PointCloudReader.cs`
- [x] T029 [US1] Update XYZ reader to preserve optional RGB/intensity columns when present in `PointCloudEngine/IO/XyzFileHandler.cs`
- [x] T030 [US1] Add ingest report writer in `PointCloudEngine/IO/IngestReportWriter.cs`
- [x] T031 [US1] Add cleaning report writer in `PointCloudEngine/IO/CleaningReportWriter.cs`
- [x] T032 [US1] Update read stage to dispatch E57/fallback input and emit ingest report in `PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs`
- [x] T033 [US1] Implement conditional/pass-through filter support in `PointCloudEngine/Filters/ConditionalPassThroughFilter.cs`
- [x] T034 [US1] Add radius outlier filter support in `PointCloudEngine/Filters/RadiusOutlierRemovalFilter.cs`
- [x] T035 [US1] Update density reduction stage to emit cleaning report count deltas and method IDs for voxel-grid and statistical outlier filtering in `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs`
- [x] T036 [US1] Add partition metadata and bounded-memory status for runs above 50M points in `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs`
- [x] T037 [US1] Validate US1 smoke commands and artifact reports against `specs/005-geometric-rule-classifier/quickstart.md`
- [ ] T038 [US1] Wire deterministic E57 reader/converter adapter behind the existing facade and validate E57 metadata preservation in `PointCloudEngine/IO/E57PointCloudReader.cs`

**Checkpoint**: User Story 1 works independently and can be demonstrated as the MVP ingest/clean/downsample route.

---

## Phase 4: User Story 2 - Run Deterministic Segmentation and Classification (Priority: P1)

**Goal**: Segment and classify indoor scan regions using deterministic geometry, color evidence, and documented rule provenance.

**Independent Test**: Run segmentation/classification on a representative indoor room with learned prediction disabled and verify segment labels, feature records, classification JSON/CSV, and a candidate-type-colored semantic XYZ artifact for visual inspection.

### Implementation for User Story 2

- [x] T039 [P] [US2] Extend segment feature DTO with RGB/intensity summaries and density fields in `PointCloudEngine/Features/SegmentFeatures.cs`
- [x] T040 [US2] Compute color/intensity summaries for segments in `PointCloudEngine/Features/PcaFeatureExtractor.cs`
- [x] T041 [US2] Add method ID and decision provenance fields to classifications in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T042 [US2] Extend semantic label vocabulary for door, window, stair, review, deferred, and architectural fragment candidate states in `PointCloudEngine/Classification/SegmentLabel.cs`
- [x] T043 [US2] Load geometric rule thresholds, including conservative HVAC extent/support and horizontal-run gates, from `config/geometric_rules.yaml` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T044 [US2] Add color-aware door/opening review flags in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T045 [US2] Add residual reason and method IDs to segment classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [x] T046 [US2] Add deterministic label-to-RGB palette mapping for candidate visualization in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T047 [US2] Update semantic point artifact propagation for new labels and review states in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T048 [US2] Write candidate-type-colored semantic XYZ output `*_semantic_candidates.xyz` in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T049 [US2] Include semantic XYZ path and palette mapping in segment classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [x] T050 [US2] Update segment classification stage to make geometric labels authoritative in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T051 [US2] Ensure learned outputs remain separate comparison data in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T052 [US2] Validate deterministic rerun stability for segment IDs, labels, confidence tiers, and palette colors using `ml/validate_artifacts.py`
- [x] T053 [US2] Run US2 quickstart classification smoke with learned sidecars unavailable and inspect `*_semantic_candidates.xyz`, including false-HVAC architectural plane checks, in `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: User Story 2 works independently after US1 and produces auditable geometric classifications.

---

## Phase 5: User Story 2A - Structural Context Refinement (Priority: P1)

**Goal**: Recover wall/floor/ceiling context before secondary HVAC, beam, and opening labels so visual QA does not confuse architectural planes, beams, windows, and MEP candidates.

**Independent Test**: Run segmentation/classification on the representative office scan and verify obvious wall/floor fragments are recovered from generic clutter, wall-adjacent cyan candidates are downgraded from HVAC, beam candidates include ceiling/span evidence, and window/door review candidates include color/depth evidence.

### Implementation for User Story 2A

- [x] T054 [P] [US2] Add structural context evidence fields to segment classifications in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T055 [P] [US2] Add structural context thresholds for wall/floor recovery, HVAC wall clearance, beam ceiling/span checks, and opening color/depth review in `config/geometric_rules.yaml`
- [x] T056 [US2] Implement structural context pass to recover large planar wall/floor/ceiling fragments before secondary labels in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T057 [US2] Implement wall-clearance downgrade for early HVAC candidates in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T058 [US2] Implement beam candidate checks using ceiling distance, horizontal elongation, and wall-span context in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T059 [US2] Implement window/door review checks using wall association, color/intensity contrast, opening-size heuristics, and optional wall-plane offset in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T060 [US2] Serialize structural context evidence in CSV/JSON classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [x] T061 [US2] Update candidate color palette for beam/window/door/review differentiation in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T062 [US2] Validate structural context evidence and palette consistency in `ml/validate_artifacts.py`
- [x] T063 [US2] Run office-scene smoke validation for clutter recovery, HVAC wall clearance, beam context, and window/door review using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Structural context is available before US3 layout and before any MEP/HVAC fitting consumes candidates.

---

## Phase 5B: User Story 2B - Wall-First Beam and Opening Correction (Priority: P1)

> Superseded active vocabulary note: Phase 16 replaces active `Wall`/`WallCandidate`/`Beam`/`Column` outputs with `FinishSurface`/`FinishSurfaceCandidate` or review/clutter. Completed tasks in earlier phases are historical implementation steps and should be read through that finish-surface policy.

**Goal**: Improve visual QA reliability by recovering fragmented wall patches before beam/opening rules, rejecting deep or low furniture-like beam false positives, keeping beam/opening-like candidates review-only in US2B, and ensuring door/window candidates are vertical wall-associated regions.

**Independent Test**: Run segmentation/classification on the representative office scan and verify grey coplanar wall patches move out of generic clutter where wall context supports them, no floor-to-ceiling/deep/furniture-height element is labeled `Beam`, true beam-like ceiling-side spans remain `ReviewRequired` with depth/span evidence, door/window-like regions remain review-only with opening evidence, and horizontal furniture-like planes are not labeled door/window/opening.

### Implementation for User Story 2B

- [x] T064 [P] [US2] Add wall-fragment recovery, beam Z-depth/bottom-height/span-mode, vertical opening association, and review-subtype color thresholds in `config/geometric_rules.yaml`
- [x] T065 [P] [US2] Extend structural context evidence with beam depth, beam bottom height, beam span mode, opening orientation, wall-plane association, and review subtype in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T066 [US2] Recover coplanar fragmented wall patches below final wall area thresholds before secondary label checks in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T067 [US2] Reject floor-to-ceiling, overly deep, or furniture-height elongated segments from beam routing in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T068 [US2] Support beam span modes for wall-to-wall spans and ceiling-side wall-line runs while routing passing beam-like candidates to `ReviewRequired` with evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T069 [US2] Require door/window/opening candidates to be vertical and wall-plane-associated, with plausible width/height/sill bands, while routing them to review-only labels in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T070 [US2] Route horizontal furniture-like opening candidates to clutter/review rather than door/window/opening labels in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T071 [US2] Validate new beam/opening/review-subtype context evidence fields and method IDs in `ml/validate_artifacts.py`
- [x] T072 [US2] Update semantic visual QA colors and legend so review subtypes can be distinguished without changing authoritative labels in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T073 [US2] Run office-scene smoke validation for wall recovery, beam depth rejection, review-only ceiling-side beam evidence, review-only vertical opening evidence, and subtype-colored review XYZ output using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Wall recovery is stable enough that beam, opening, and HVAC candidate rules consume structural context instead of clutter gaps.

---

## Phase 6: User Story 3 - Reconstruct Architectural Layout From Geometry (Priority: P1)

**Goal**: Reconstruct walls, floors, ceilings, slab/storey candidates, zones, openings, and layout topology using traditional geometry.

**Independent Test**: Run layout reconstruction on a room/floor scan and verify registration status, slab/storey/wall/zone/opening candidates, line topology, support counts, fit metrics, and warnings.

### Implementation for User Story 3

- [ ] T074 [P] [US3] Add registration DTOs in `PointCloudEngine/Registration/RegistrationReport.cs`
- [ ] T075 [P] [US3] Add layout candidate DTOs in `PointCloudEngine/Layout/LayoutCandidate.cs`
- [ ] T076 [P] [US3] Add storey and space candidate DTOs in `PointCloudEngine/Layout/StoreySpaceCandidates.cs`
- [ ] T077 [US3] Implement single-scan skipped and multi-scan registration report behavior in `PointCloudEngine/Pipeline/Stages/RegistrationStage.cs`
- [ ] T078 [US3] Implement Z histogram slab candidate extraction in `PointCloudEngine/Layout/SlabDetector.cs`
- [ ] T079 [US3] Implement storey split bounds and cloud index output in `PointCloudEngine/Layout/StoreySplitter.cs`
- [ ] T080 [US3] Implement plane and surface fitting service for walls/floors/ceilings in `PointCloudEngine/Layout/PlaneSurfaceFitter.cs`
- [ ] T081 [US3] Implement projected wall histogram and contour extraction in `PointCloudEngine/Layout/WallContourExtractor.cs`
- [ ] T082 [US3] Implement iterative RANSAC line extraction and colinear merge in `PointCloudEngine/Layout/WallLineExtractor.cs`
- [ ] T083 [US3] Implement zone/space candidate extraction from wall centerlines in `PointCloudEngine/Layout/ZoneExtractor.cs`
- [ ] T084 [US3] Implement opening candidate extraction from wall-face histograms in `PointCloudEngine/Layout/OpeningCandidateExtractor.cs`
- [ ] T085 [US3] Add layout artifact writer for registration, slab, storey, layout, space, and opening JSON in `PointCloudEngine/IO/LayoutArtifactWriter.cs`
- [ ] T086 [US3] Add layout reconstruction stage after classification in `PointCloudEngine/Pipeline/Stages/LayoutReconstructionStage.cs`
- [ ] T087 [US3] Insert registration and layout stages in pipeline order in `PipelineRunner/Program.cs`
- [ ] T088 [US3] Validate US3 layout artifacts with `ml/validate_artifacts.py`

**Checkpoint**: User Story 3 works independently after the foundation and produces reviewable architectural layout artifacts.

---

## Phase 7: User Story 5 - Hand Off to Revit/BIM Software (Priority: P1)

**Goal**: Export validated geometry candidates through documented BIM handoff contracts, IFC4 output, and Revit/IFC QA without promoting weak candidates.

**Independent Test**: Produce `segments.json`, `layout_graph.json`, `bim_handoff.json`, optional IFC4 output, and Revit/IFC QA from a representative scan.

### Implementation for User Story 5

- [ ] T089 [P] [US5] Add BIM handoff object DTOs in `PointCloudEngine/Bim/BimHandoffObject.cs`
- [ ] T090 [P] [US5] Add IFC/Revit QA DTOs in `PointCloudEngine/Bim/IfcRevitQaReport.cs`
- [ ] T091 [US5] Implement project/local transform resolution in `PointCloudEngine/Bim/ProjectTransformResolver.cs`
- [ ] T092 [US5] Implement BIM category and IFC entity mapping in `PointCloudEngine/Bim/BimCategoryMapper.cs`
- [ ] T093 [US5] Implement final-export promotion gate for validated high-confidence objects in `PointCloudEngine/Bim/FinalExportGate.cs`
- [ ] T094 [US5] Implement BIM handoff artifact writer in `PointCloudEngine/IO/BimHandoffArtifactWriter.cs`
- [ ] T095 [US5] Implement BIM export stage in `PointCloudEngine/Pipeline/Stages/BimExportStage.cs`
- [ ] T096 [US5] Implement deterministic IFC export sidecar skeleton using the documented tooling decision in `ml/ifc_export.py`
- [ ] T097 [US5] Implement Revit/ReCap point-cloud link QA status in `PointCloudEngine/Bim/RevitPointCloudLinkQa.cs`
- [ ] T098 [US5] Add IFC/Revit QA report writer in `PointCloudEngine/IO/IfcRevitQaWriter.cs`
- [ ] T099 [US5] Insert BIM export stage and export-mode handling in `PipelineRunner/Program.cs`
- [ ] T100 [US5] Validate US5 handoff, promotion gate, and QA artifacts with `ml/validate_artifacts.py`

**Checkpoint**: User Story 5 works independently with architectural candidates and review-safe BIM handoff output.

---

## Phase 8: User Story 4 - Generate Rule-Based MEP/HVAC Candidates (Priority: P2)

**Goal**: Detect visible pipe, duct, elbow, and connection candidates using deterministic geometry and review-gated fit metrics.

**Independent Test**: Run candidate detection on a scan with visible pipes or ducts and verify cylinder/duct fit metrics plus endpoint/topology candidates.

### Implementation for User Story 4

- [ ] T101 [P] [US4] Add MEP candidate DTOs in `PointCloudEngine/Fitting/MepCandidate.cs`
- [ ] T102 [P] [US4] Add MEP fit artifact writer in `PointCloudEngine/IO/MepFitArtifactWriter.cs`
- [ ] T103 [US4] Implement pipe cylinder fitting service in `PointCloudEngine/Fitting/PipeCylinderFitter.cs`
- [ ] T104 [US4] Implement normal-region-growing pipe extraction helper in `PointCloudEngine/Fitting/NormalRegionPipeExtractor.cs`
- [ ] T105 [US4] Implement pipe-run similarity and joint recovery helper in `PointCloudEngine/Fitting/PipeRunTopologyBuilder.cs`
- [ ] T106 [US4] Implement cross-section slice fitting for pipe and duct candidates in `PointCloudEngine/Fitting/CrossSectionSliceFitter.cs`
- [ ] T107 [US4] Implement duct profile and OBB fitting helper in `PointCloudEngine/Fitting/DuctProfileFitter.cs`
- [ ] T108 [US4] Implement deterministic MEP sidecar entry point in `ml/hvac_fit.py`
- [ ] T109 [US4] Add MEP candidate pipeline stage or sidecar wrapper in `PointCloudEngine/Pipeline/Stages/MepCandidateStage.cs`
- [ ] T110 [US4] Validate US4 MEP fit artifacts and review-required routing with `ml/validate_artifacts.py`

**Checkpoint**: User Story 4 works independently as review-gated MEP candidate extraction.

---

## Phase 9: User Story 6 - Compare Against Optional Learned Path (Priority: P3)

**Goal**: Keep optional learned output separate for research comparison while geometric labels remain authoritative for handoff.

**Independent Test**: Enable optional learned output on the same scan and verify geometric labels remain the promoted architectural handoff labels.

### Implementation for User Story 6

- [ ] T111 [US6] Add comparison-only learned output status to classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [ ] T112 [US6] Update semantic prediction merger to prohibit learned override in geometric-primary mode in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [ ] T113 [US6] Add structured comparison summary fields in `PipelineRunner/Program.cs`
- [ ] T114 [US6] Validate optional learned path disabled behavior with `ml/validate_artifacts.py`
- [ ] T115 [US6] Document comparison-only learned path in `ml/README.md`

**Checkpoint**: User Story 6 works independently and cannot override geometric handoff labels.

---

## Final Phase: Polish and Cross-Cutting Concerns

**Purpose**: Validation, documentation, and cleanup across all implemented stories.

- [ ] T116 [P] Update canonical architecture implementation status in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T117 [P] Update feature quickstart with final command examples in `specs/005-geometric-rule-classifier/quickstart.md`
- [ ] T118 [P] Update contracts if implemented artifact fields differ in `specs/005-geometric-rule-classifier/contracts/`
- [ ] T119 Run full build validation with `PointCloudPipeline.slnx`
- [ ] T120 Run quickstart smoke validation and record artifact locations in `specs/005-geometric-rule-classifier/quickstart.md`
- [ ] T121 Run contract validation across generated smoke artifacts with `ml/validate_artifacts.py`
- [ ] T122 Confirm no generated `.tmp/` artifacts are staged using `.gitignore`
- [ ] T123 Review all emitted method IDs against the registry in `specs/005-geometric-rule-classifier/spec.md`

---

## Phase 10: User Story 2C - Boundary-Supported Ceiling and Wall Recovery (Priority: P1)

**Goal**: Recover dominant ceiling spans and major wall fragments before clutter/HVAC routing, while keeping lamps and low horizontal furniture/floor-like patches out of ceiling/HVAC labels.

**Independent Test**: Run segmentation/classification on the representative office scan and verify the dominant ceiling span is `CeilingCandidate`/`Ceiling`, tiny lamp/fixture segments are not `CeilingCandidate`, major finish-line fragments around windows/beams become `FinishSurfaceCandidate`/`FinishSurface`, and low horizontal furniture-like patches are not `HvacCandidate`.

### Implementation for User Story 2C

- [x] T124 [P] [US2] Add ceiling footprint/boundary support, wall-line grouping, and low-horizontal-HVAC rejection thresholds in `config/geometric_rules.yaml`
- [x] T125 [P] [US2] Extend structural context evidence with footprint coverage, room-boundary support, and wall-line support fields in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T126 [US2] Build room boundary context from recovered floor/ceiling/finish candidates for classification rules in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T127 [US2] Recover large ceiling spans from clutter using ceiling Z-band plus footprint/boundary support before wall/beam/HVAC routing in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T128 [US2] Prevent tiny overhead lamp/fixture segments from becoming `CeilingCandidate` unless attached to dominant ceiling support in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T129 [US2] Recover low-planarity thin vertical finish-line fragments around windows/beams/occlusions into `FinishSurfaceCandidate` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T130 [US2] Reject low, flat, short, furniture/floor-like horizontal patches from `HvacCandidate` before MEP fitting in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T131 [US2] Validate ceiling footprint, wall-line, and low-horizontal-HVAC evidence in `ml/validate_artifacts.py`
- [x] T132 [US2] Run office-scene smoke validation for ceiling recovery, lamp rejection, wall-fragment recovery, and no low-horizontal `HvacCandidate` using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Boundary-supported ceiling/finish candidates are reliable enough for later layout extraction to consume them instead of generic clutter.

---

## Phase 11: User Story 2D - Structural Assemblies, Columns, and Door-Panel Review (Priority: P1)

**Goal**: Use grouped structural assemblies and orientation gates to fix remaining wall/ceiling/door/column visual QA issues without reintroducing furniture false positives.

**Independent Test**: Run segmentation/classification on the representative office scan and verify vertical segments are never `CeilingCandidate`, coplanar finish fragments above/below beam-like obstructions assemble into finish candidates, isolated table fragments do not remain finish candidates, door-panel-like yellow/cable-tray-shaped segments route to opening review instead of `CableTray`, and slender floor-to-ceiling strips between finish candidates route to `FinishSurfaceCandidate` or review with evidence.

### Implementation for User Story 2D

- [x] T133 [P] [US2] Add coplanar assembly, vertical-ceiling rejection, column context, and active-cabletray-disable thresholds in `config/geometric_rules.yaml`
- [x] T134 [P] [US2] Extend structural context evidence with orientation, coplanar assembly ID, coplanar neighbor IDs, assembly area/support, column span ratio, and column support mode in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T135 [US2] Build deterministic coplanar structural assemblies from neighboring wall/floor/ceiling candidates in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T136 [US2] Apply final wall/floor/ceiling area/support thresholds to assemblies and demote isolated furniture/table-like structural fragments in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T137 [US2] Recover upper finish fragments when coplanar with lower finish assemblies and supported by matching boundaries in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T138 [US2] Add explicit vertical-orientation rejection before any `CeilingCandidate` routing in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T139 [US2] Disable active `CableTray` output for US2 office-scene classification and route cable-tray-like narrow vertical door-panel evidence to door/opening evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T140 [US2] Add column-like context routing for slender vertical floor-to-ceiling candidates between or adjacent to finish candidates in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T141 [US2] Validate assembly, orientation, cabletray-disable, and column evidence in `ml/validate_artifacts.py`
- [x] T142 [US2] Run office-scene smoke validation for no vertical `CeilingCandidate`, upper-finish recovery, no isolated table finish candidates, zero active `CableTray`, and column-like evidence using `specs/005-geometric-rule-classifier/quickstart.md`
- [x] T143 [US2] Update canonical architecture implementation status and visual QA notes after US2D implementation in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`

**Checkpoint**: Structural labels are assembly-aware and orientation-safe enough for layout extraction to consume them without obvious vertical ceiling, table-as-wall, or door-as-cabletray errors.

---

## Phase 12: User Story 2E - Mixed-Orientation Split, Column-Like Evidence, and No CableTray (Priority: P1)

**Goal**: Fix the remaining visual QA failures by preventing over-merged finish/window/ceiling shells from becoming ceiling candidates, routing supported column-like visible surfaces with context evidence, removing `CableTray` from all outputs, and recovering the upper finish fragment above the beam-like obstruction.

**Independent Test**: Run segmentation/classification on the representative office scan and verify the blue side/window segment is no longer `CeilingCandidate`, the visible column-like surface is `FinishSurfaceCandidate` or review with context evidence, `CableTray` is absent from labels and palette metadata, the door-panel-like strip is door/opening review or door evidence, and the finish surface above the beam-like obstruction is `FinishSurfaceCandidate`/`FinishSurface` or targeted upper-finish review rather than generic clutter.

### Implementation for User Story 2E

- [x] T144 [P] [US2] Add mixed-orientation ceiling rejection, ceiling max Z-depth/point-purity, final-column support, and no-cabletray palette/output thresholds in `config/geometric_rules.yaml`
- [x] T145 [P] [US2] Extend structural context evidence with mixed-orientation split/block reason, ceiling vertical-depth ratio, ceiling point-purity, and post-beam wall recovery source IDs in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T146 [US2] Implement mixed-orientation shell detection before ceiling routing, using full-room `size_z`, ceiling-band point purity or subsegment evidence, and vertical side extent checks in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T147 [US2] Split or block over-merged wall/window/ceiling segments so vertical side/window points cannot inherit `CeilingCandidate` color from a ceiling-dominant segment in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T148 [US2] Route supported slender floor-to-ceiling column-like visible surfaces to `FinishSurfaceCandidate` when adjacent-finish, between-finish, or room-boundary support exists, even if one neighboring finish surface is still only candidate/review context in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T149 [US2] Remove `CableTray` from active classifier labels, candidate palette metadata, review subtype colors, and semantic XYZ output contracts in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T150 [US2] Keep cabletray-shaped narrow vertical evidence only as door/opening evidence and ensure the observed door-panel-like strip routes to door evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T151 [US2] Implement post-beam wall recovery retry for cluttered upper wall fragments using beam-adjacent lower wall plane, shared wall-line/boundary support, and coplanar assembly evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T152 [US2] Update artifact validation to fail any `CableTray` label/palette entry, any full-room-depth `CeilingCandidate`, and any supported column routed only to generic `ReviewRequired` in `ml/validate_artifacts.py`
- [x] T153 [US2] Update visual QA quickstart expected results for mixed-orientation ceiling split, column-like finish-surface routing, no `CableTray` palette, and upper-finish recovery in `specs/005-geometric-rule-classifier/quickstart.md`
- [x] T154 [US2] Run office-scene smoke validation for no mixed vertical `CeilingCandidate`, column-like finish-surface routing, no `CableTray`, door/opening evidence, and upper-finish recovery using `specs/005-geometric-rule-classifier/quickstart.md`
- [x] T155 [US2] Update canonical architecture implementation status after US2E implementation in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`

**Checkpoint**: The representative office visual QA no longer has blue vertical/window walls, pink supported columns, yellow cabletray confusion, or generic-clutter upper wall fragments above the beam.

---

## Phase 13: User Story 2F - Window-Aware Wall Review and Vertical-Safe Mixed Coloring (Priority: P1)

**Goal**: Improve the wall-with-window case by using RGB spread and wall-plane evidence for `Window` candidates, while ensuring mixed-orientation visual QA never colors vertical points as ceiling.

**Independent Test**: Run segmentation/classification on the representative office scan and verify strong wall-associated window evidence can emit `Window`, the window/wall mixed shell records RGB spread evidence, and `*_semantic_candidates.xyz` colors top-slice ceiling hints only for horizontal-normal points while vertical side points use wall/window/review colors.

### Implementation for User Story 2F

- [x] T156 [P] [US2] Add RGB spread feature fields for window/glass-frame evidence in `PointCloudEngine/Features/SegmentFeatures.cs`
- [x] T157 [US2] Compute RGB luminance standard deviation and channel range in `PointCloudEngine/Features/PcaFeatureExtractor.cs`
- [x] T158 [US2] Emit RGB spread feature columns in `PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`
- [x] T159 [US2] Add window candidate thresholds for RGB spread, color contrast, and wall-plane offset in `config/geometric_rules.yaml`
- [x] T160 [US2] Route strong wall-associated window candidates to `Window` while keeping door candidates review-only in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T161 [US2] Add RGB spread evidence fields to classification context artifacts in `PointCloudEngine/Classification/SegmentClassification.cs`
- [x] T162 [US2] Restrict mixed-orientation semantic XYZ ceiling color to horizontal-normal top-slice points and color vertical points as wall/window hints in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T163 [US2] Update artifact validation for `Window` evidence and RGB spread fields in `ml/validate_artifacts.py`
- [x] T164 [US2] Update spec, plan, data model, contracts, quickstart, and canonical architecture for window-aware wall review and vertical-safe mixed coloring

**Checkpoint**: The representative office visual QA no longer shows vertical ceiling-colored strips on the window wall, and window evidence is explicit rather than hidden inside generic review.

---

## Phase 14: User Story 2G - Unified Wall Visuals and Window Sill Guard (Priority: P1)

**Goal**: Make finish-surface visual QA easier by giving `FinishSurface` and `FinishSurfaceCandidate` one shared finish color while preserving authoritative promotion labels, and prevent floor-adjacent trim/strips from being colored as window hints.

**Independent Test**: Run segmentation/classification on the representative office scan and verify `FinishSurface`/`FinishSurfaceCandidate` share one finish inspection color in `*_semantic_candidates.xyz`, JSON labels remain distinct, and yellow window hints do not appear below the sill-height guard on the window finish surface.

### Implementation for User Story 2G

- [x] T165 [US2] Use a shared finish inspection RGB for `FinishSurface` and `FinishSurfaceCandidate` while preserving distinct JSON labels in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T166 [US2] Add a sill-height guard for mixed-segment window point coloring so floor-adjacent strips remain wall/review colored in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T167 [US2] Update spec, plan, data model, contracts, quickstart, and canonical architecture for shared wall visual color and window sill guard
- [x] T168 [US2] Run office-scene smoke validation for shared wall color, preserved wall labels, and no floor-adjacent window-colored strip using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA reads walls as one wall category, while downstream artifacts still retain candidate/final promotion safety.

---

## Phase 15: User Story 7 - Researcher Ground-Truth Evaluation (Priority: P3)

**Goal**: Compare pipeline segmentation/classification output against researcher segmented/labelled TXT-derived ground truth and produce actionable mismatch reports.

**Independent Test**: Convert one labelled researcher room, run the pipeline on the matching raw input, and verify the evaluator reports segment id, pipeline label, researcher-majority label, point support, purity, coverage, split/merge diagnostics, and category confusion rows.

### Tests for User Story 7

- [x] T169 [P] [US7] Add ground-truth evaluator fixture data in `tests/evaluation/fixtures/`
- [x] T170 [P] [US7] Add per-segment predicted-versus-actual fixture test in `tests/evaluation/test_ground_truth_evaluator.py`
- [x] T171 [P] [US7] Add segmentation split/merge and mixed-label fixture test in `tests/evaluation/test_ground_truth_evaluator.py`
- [x] T172 [P] [US7] Add unmapped-label and strict-mode fail-fast fixture test in `tests/evaluation/test_ground_truth_evaluator.py`

### Implementation for User Story 7

- [x] T173 [US7] Create evaluation label map for researcher labels and pipeline final/candidate/review labels in `config/evaluation_label_map.yaml`
- [x] T174 [US7] Implement deterministic ground-truth evaluator CLI, input loading, label-map validation, and fail-fast diagnostics in `ml/evaluate_ground_truth.py`
- [x] T175 [US7] Implement point matching, per-segment researcher-majority label calculation, purity, coverage, and match/mismatch status in `ml/evaluate_ground_truth.py`
- [x] T176 [US7] Implement over-segmentation, under-segmentation, mixed-label, unmatched-pipeline, and unmatched-ground-truth diagnostics in `ml/evaluate_ground_truth.py`
- [x] T177 [US7] Implement category metrics and confusion matrix outputs in `ml/evaluate_ground_truth.py`
- [x] T178 [US7] Write `evaluation_report.json`, `segment_comparisons.csv`, `segmentation_diagnostics.csv`, `category_metrics.csv`, `confusion_matrix.csv`, and `summary.md` from `ml/evaluate_ground_truth.py`
- [x] T179 [US7] Update `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md` with final evaluation field names if implementation changes them
- [x] T180 [US7] Update `specs/005-geometric-rule-classifier/quickstart.md` with the final runnable ground-truth evaluation command
- [x] T181 [US7] Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` if evaluator artifacts, CLI flags, config defaults, or project layout changed
- [x] T182 [US7] Run ground-truth evaluation smoke using `ml/s3dis_converter.py`, current pipeline artifacts, and `.tmp/005-geometric-rule-classifier/ground_truth_eval/`

**Checkpoint**: The report answers "segment X is labelled as Y by our pipeline but actually Z according to researchers" without opening the point cloud viewer.

---

## Phase 16: User Story 2H - Finish-Surface-First Classification (Priority: P1)

**Goal**: Retire unreliable hidden structural beam/column semantics and classify visible finish surfaces as `FinishSurface`/`FinishSurfaceCandidate`.

**Independent Test**: Run segmentation/classification on the representative office scan and verify active outputs contain no final `Beam` or `Column` labels, prior `Wall`/`WallCandidate` outputs are replaced by `FinishSurface`/`FinishSurfaceCandidate`, the horizontal finish surface above the door frame and below the ceiling is recovered as finish surface, small vertical coplanar strips are recovered as finish surface, and the previously false beam/clutter element remains clutter/review unless visible finish-surface evidence passes.

### Tests for User Story 2H

- [x] T183 [P] [US2] Add artifact validation that fails active `Beam`, `Column`, `Wall`, or `WallCandidate` labels after the finish-surface pivot in `ml/validate_artifacts.py`
- [x] T184 [P] [US2] Add/extend office-scene smoke assertions for finish-surface recovery above door frame, small vertical finish strips, and false-beam clutter preservation in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2H

- [x] T185 [US2] Add `FinishSurface` and `FinishSurfaceCandidate` labels while retiring active `Wall`, `WallCandidate`, `Beam`, and `Column` emissions in `PointCloudEngine/Classification/SegmentLabel.cs`
- [x] T186 [US2] Rename wall-surface routing/evidence to finish-surface routing/evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T187 [US2] Remove active beam promotion/review routing and keep beam-like geometry clutter/review unless finish-plane evidence passes in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T188 [US2] Remove active column promotion/routing and keep column-like geometry as finish surface only when visible finish-plane evidence passes in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T189 [US2] Recover horizontal finish surfaces above door/opening frames and below the ceiling band using planar support plus adjacent finish/opening span evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T190 [US2] Recover small vertical finish strips when plane equation, orientation, and proximity match a nearby finish plane in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T191 [US2] Update semantic candidate palette and metadata for shared `FinishSurface`/`FinishSurfaceCandidate` inspection color in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T192 [US2] Update classification artifact writer/validator expectations for finish-surface labels and retired hidden-structure labels in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs` and `ml/validate_artifacts.py`
- [x] T193 [US2] Update evaluation label map so researcher `wall`/`beam`/`column` compare to pipeline `finish_surface` policy rather than retired hidden-structure labels in `config/evaluation_label_map.yaml`
- [x] T194 [US2] Update spec, plan, data model, contracts, quickstart, tasks, and canonical architecture after finish-surface-first implementation
- [x] T195 [US2] Run office-scene smoke validation and ground-truth evaluation after finish-surface pivot using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: The classifier describes visible finish surfaces without claiming hidden beams or columns, and the ground-truth mismatch report is focused on finish/floor/ceiling/opening/window/clutter behavior.

---

## Phase 17: User Story 2I - Connected Finish and Window-Neighborhood Recovery (Priority: P1)

**Goal**: Recover door-frame side strips, upper horizontal finish slices, and thin connected finish strips without swallowing furniture/clutter, and promote nearby window fragments only with window-anchor evidence.

**Independent Test**: Run segmentation/classification on the representative office scan and verify connected horizontal/vertical finish recoveries include aggregate assembly evidence, window-neighbor promotion requires anchor/RGB/frame evidence, and unsupported nearby clutter/review fragments remain non-window labels.

### Tests for User Story 2I

- [x] T196 [P] [US2] Extend artifact validation for connected finish recovery and window-neighbor evidence in `ml/validate_artifacts.py`
- [x] T197 [P] [US2] Extend quickstart visual QA expectations for connected finish recovery and window-neighbor guard evidence in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2I

- [x] T198 [US2] Add connected finish and window-neighbor thresholds in `config/geometric_rules.yaml`
- [x] T199 [US2] Add guarded connected finish recovery for horizontal upper slices and thin vertical strips in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T200 [US2] Add guarded window-neighborhood promotion requiring anchor plus local RGB/frame evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T201 [US2] Update spec, plan, data model, contracts, tasks, quickstart, and canonical architecture for connected finish/window-neighborhood behavior
- [x] T202 [US2] Run build, artifact validation, ground-truth evaluator tests, and office-scene smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show the door-frame/soffit/strip finish fragments as finish only when supported by a real finish assembly, while window promotion stays evidence-gated.

---

## Phase 18: User Story 2J - Targeted Review Routing and Beam-Like Finish Semantics (Priority: P1)

**Goal**: Make `ReviewRequired` mean plausible target-category ambiguity only, route furniture/lamp/fixture residuals to `Clutter`, and fold the old "maybe beam" path into finish-surface candidate semantics.

**Independent Test**: Run segmentation/classification on the representative office scan and verify low flat furniture-like, flat horizontal reject, and unsupported generic residual segments are `Clutter`; differently colored or isolated finish-like fragments remain reviewable only with plausible target-category evidence; and no segment emits `beam_like_review` or generic "maybe beam" review while beam-like visible finish faces become `FinishSurfaceCandidate`.

### Tests for User Story 2J

- [x] T203 [P] [US2] Extend artifact validation so `beam_like_review` is no longer an active review subtype/outcome and furniture-like residual reasons must emit `Clutter` in `ml/validate_artifacts.py`
- [x] T204 [P] [US2] Extend quickstart visual QA expectations for target-category-only review routing and beam-like finish semantics in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2J

- [x] T205 [US2] Tighten low/flat furniture-like and unsupported generic residual routing from `ReviewRequired` to `Clutter` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T206 [US2] Replace beam-like review routing with `FinishSurfaceCandidate` when visible finish-plane/span/assembly evidence passes, otherwise `Clutter`, in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T207 [US2] Remove active `beam_like_review` inspection subtype use from semantic candidate coloring while preserving historical contract compatibility where needed in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T208 [US2] Update evaluation label map so researcher furniture primarily accepts pipeline `Clutter`, with `ReviewRequired` no longer accepted as a generic furniture match in `config/evaluation_label_map.yaml`
- [x] T209 [US2] Update spec, plan, data model, contracts, tasks, quickstart, and canonical architecture for target-category-only review semantics and beam-like finish routing
- [x] T210 [US2] Run build, artifact validation, ground-truth evaluator tests, and 0.02 m office-scene smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA review colors should point to real target-category ambiguity, while furniture/lamp/fixture clutter is consistently grey and old "maybe beam" output no longer appears.

---

## Phase 19: User Story 2K - Vertical-Band Review Suppression (Priority: P1)

**Goal**: Remove remaining furniture/lamp review noise by suppressing `ReviewRequired` when the entire segment is below scene mid-height or above the detected ceiling level.

**Independent Test**: Run segmentation/classification on the representative office scan and verify no `ReviewRequired` segment has full Z extent below scene mid-height or fully above the ceiling level; those segments are `Clutter` with explicit suppression evidence while middle-band target-category ambiguities may remain reviewable.

### Tests for User Story 2K

- [x] T211 [P] [US2] Extend artifact validation for below-mid-height and above-ceiling review suppression outcomes in `ml/validate_artifacts.py`
- [x] T212 [P] [US2] Extend quickstart visual QA expectations for vertical-band review suppression in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2K

- [x] T213 [US2] Add scene Z bounds and post-decision `ReviewRequired` suppression for full-below-mid-height and full-above-ceiling segments in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T214 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for vertical-band review suppression
- [x] T215 [US2] Run build, artifact validation, ground-truth evaluator tests, and 0.02 m office-scene smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show lower furniture remnants and above-ceiling lamp/fixture strips as grey clutter, while true middle-band target ambiguity can remain magenta review.

---

## Phase 20: User Story 2L - Door Width and HVAC Ceiling-Band Guards (Priority: P1)

**Goal**: Prevent skinny wall strips from becoming door/opening review candidates and prevent sofa-height elongated furniture from becoming HVAC candidates.

**Independent Test**: Run segmentation/classification on the representative office scans and verify `Door` rows from door routing are at least 0.60 m wide, sofa-height/low elongated furniture does not emit `HvacCandidate`, and below-ceiling-service-band HVAC-shaped rejects emit `Clutter` with ceiling-distance evidence.

### Tests for User Story 2L

- [x] T216 [P] [US2] Extend artifact validation for below-ceiling HVAC rejection evidence in `ml/validate_artifacts.py`
- [x] T217 [P] [US2] Extend quickstart visual QA expectations for 0.60 m door width and ceiling-band HVAC guards in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2L

- [x] T218 [US2] Tighten door-panel-like fallback width to 0.60 m in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T219 [US2] Add HVAC max ceiling-distance threshold and below-ceiling-service-band clutter routing in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T220 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for door-width and HVAC ceiling-band guards
- [x] T221 [US2] Run build, artifact validation, ground-truth evaluator tests, office_1 smoke, and office_2 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should not show narrow wall strips as door/opening review or sofa-height furniture as cyan HVAC.

---

## Phase 21: User Story 2M - Strong-Color Window Recovery (Priority: P1)

**Goal**: Recover obvious cool/dark or high-contrast window surfaces that are wall-associated but slightly taller than the strict default window height cap.

**Independent Test**: Run segmentation/classification on the representative office scans and verify clearly different cool/dark wall-associated window surfaces emit `Window` while still satisfying plausible width, sill-band, and vertical association constraints.

### Tests for User Story 2M

- [x] T222 [P] [US2] Extend quickstart visual QA expectations for strong-color window recovery in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2M

- [x] T223 [US2] Add configurable `window_strong_color_max_height_m` threshold in `config/geometric_rules.yaml` and threshold loading in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T224 [US2] Update window routing so cool/dark or high-contrast RGB evidence can emit `Window` up to 2.40 m height when wall association, width, and sill-band constraints pass in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [x] T225 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for strong-color window recovery
- [x] T226 [US2] Run build, artifact validation, ground-truth evaluator tests, office_1 smoke, and office_2 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show the office window as yellow `Window` when its cool/dark color is distinct from surrounding finish surfaces.

---

## Phase 22: User Story 2N - Window Neighbor Strip Suppression (Priority: P1)

**Goal**: Prevent thin painted column/finish strips near a true window from being promoted as separate `Window` segments.

**Independent Test**: Run segmentation/classification on the representative office scans and verify window-neighbor-promoted `Window` segments satisfy at least 0.40 m visible width and 0.50 m2 area; thinner paint/finish strips route to finish/review/clutter instead.

### Tests for User Story 2N

- [X] T227 [P] [US2] Extend quickstart visual QA expectations for window-neighbor width/area strip suppression in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2N

- [X] T228 [US2] Add configurable `window_neighbor_min_width_m` and `window_neighbor_min_area_m2` thresholds in `config/geometric_rules.yaml` and threshold loading in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T229 [US2] Apply window-neighbor width/area gates before emitting `Window` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T230 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for window-neighbor strip suppression
- [X] T231 [US2] Run build, artifact validation, ground-truth evaluator tests, office_2 smoke, and office_3 TXT smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should keep the real window yellow while painted column/finish strips near it no longer appear as separate window segments.

---

## Phase 23: User Story 2O - Direct Window Surface-Shape Gate (Priority: P1)

**Goal**: Prevent low-planarity/high-linearity painted finish or column strips from being emitted as direct color-based `Window` segments while preserving narrow planar windows.

**Independent Test**: Run segmentation/classification on the representative office 3 and office 2 scans and verify the office 3 low-planarity strip no longer emits `Window`, while the planar office 2 strong-color window remains `Window`.

### Tests for User Story 2O

- [X] T232 [P] [US2] Extend quickstart visual QA expectations for direct color-based window surface-shape gating in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2O

- [X] T233 [US2] Add configurable `window_color_surface_min_planarity` and `window_color_surface_max_linearity` thresholds in `config/geometric_rules.yaml` and threshold loading in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T234 [US2] Apply direct color-based window surface-shape gates before emitting `Window` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T235 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for direct window surface-shape gating
- [X] T236 [US2] Run build, artifact validation, ground-truth evaluator tests, office_2 smoke, and office_3 TXT smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show the office 3 strip-like painted patch as non-window while preserving planar yellow window surfaces.

---

## Phase 24: User Story 2P - Office 3 Door and Small Coplanar Finish Recovery (Priority: P1)

**Goal**: Recover the visually distinct office 3 door as `Door` and recover small grey coplanar wall fragments as `FinishSurfaceCandidate`.

**Independent Test**: Run segmentation/classification on the representative office 3 scan and verify the door-like segment emits `Door` with boundary/color evidence, while small aligned grey wall fragments emit `FinishSurfaceCandidate` with small-coplanar finish evidence.

### Tests for User Story 2P

- [X] T237 [P] [US2] Extend quickstart visual QA expectations for door-panel boundary review and small coplanar finish recovery in `specs/005-geometric-rule-classifier/quickstart.md`

### Implementation for User Story 2P

- [X] T238 [US2] Add configurable small coplanar finish thresholds in `config/geometric_rules.yaml` and threshold loading in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T239 [US2] Add door-panel boundary/color review before generic finish promotion in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T240 [US2] Add small coplanar finish-patch recovery in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T241 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for door-panel boundary review and small coplanar finish recovery
- [X] T242 [US2] Run build, artifact validation, ground-truth evaluator tests, office_2 smoke, and office_3 TXT smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show the office 3 door in opening-review color and aligned small grey wall pieces as finish-colored candidates.

---

## Phase 25: User Story 2Q - RGB-Aware Region Growing Boundaries (Priority: P1)

**Goal**: Split coplanar but color-distinct surfaces, such as the office 3 wood door and painted wall, during segmentation rather than trying to recover them after PCA/classification.

**Independent Test**: Run segmentation/classification on office 3 and verify region growing reports the RGB boundary gate, segment count increases modestly, and the wood door leaf emits `Door` as a separate segment.

### Tests for User Story 2Q

- [ ] T243 [P] [US2] Extend quickstart and CLI contract expectations for RGB-aware region-growing boundaries in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/pipeline-cli.md`

### Implementation for User Story 2Q

- [ ] T244 [US2] Add RGB boundary parameters and CLI flags in `PointCloudEngine/Pipeline/PipelineConfig.cs` and `PipelineRunner/Program.cs`
- [ ] T245 [US2] Apply RGB boundary gating during region growing in `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs` and `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- [ ] T246 [US2] Tighten window-neighbor area default to 0.50 m2 in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs` to offset smaller color-split fragments
- [ ] T247 [US2] Update spec, plan, data model, contracts, tasks, and canonical architecture for RGB-aware segmentation and the window-neighbor default change
- [ ] T248 [US2] Run build, artifact validation, ground-truth evaluator tests, office_2 smoke, and office_3 TXT smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA should show the wood door as its own Door segment while avoiding new tiny window-neighbor false positives.

---

## Phase 26: User Story 2R - Unified Door Label and Floor-Contact Guard (Priority: P1)

**Goal**: Retire active `DoorOpeningReview` output, use `Door` for all detected door evidence, and block elevated wall/corner patches from door-panel routing.

**Independent Test**: Run segmentation/classification on office 3 and verify the true wood door emits `Door`, no segment emits `DoorOpeningReview`, and elevated wall/corner patches whose bottom is more than 0.20 m above the floor band do not emit `Door`.

### Tests for User Story 2R

- [X] T249 [P] [US2] Extend artifact validation for `Door` evidence and retired `DoorOpeningReview` output in `ml/validate_artifacts.py`
- [X] T250 [P] [US2] Update quickstart and segment classification contracts for unified `Door` output and the 0.20 m door-panel floor-contact guard in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`

### Implementation for User Story 2R

- [X] T251 [US2] Retire active `DoorOpeningReview` label usage and route door-panel/opening evidence to `Door` in `PointCloudEngine/Classification/SegmentLabel.cs`, `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`, and `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [X] T252 [US2] Add configurable `door_panel_max_floor_gap_m` threshold and apply it to door-panel-like routing in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T253 [US2] Update evaluation fixture and label map for unified `Door` output in `tests/evaluation/fixtures/pipeline/segment_classifications.json` and `config/evaluation_label_map.yaml`
- [X] T254 [US2] Update spec, plan, data model, tasks, and canonical architecture for unified door output and floor-contact guards
- [X] T255 [US2] Run build, artifact validation, ground-truth evaluator tests, and office_3 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA and authoritative CSV/JSON should use a single yellow `Door` category for detected doors, while elevated normal wall pieces remain finish/review/clutter.

---

## Phase 27: User Story 2S - Office 4 Window/Finish Segmentation Guards (Priority: P1)

**Goal**: Split real Office 4 window panes from the surrounding finish surface and prevent oversized mixed wall/window leftovers or low table/furniture strips from becoming `Window` or `FinishSurfaceCandidate`.

**Independent Test**: Run segmentation/classification on office 4 and verify the default RGB boundary reports 25.0, actual window panes can emit `Window`, the large wall body does not emit `Window`, and low connected table/furniture strips whose top is below 1.00 m above the floor do not emit `FinishSurfaceCandidate`.

### Tests for User Story 2S

- [X] T256 [P] [US2] Update quickstart and classification artifact contracts for Office 4 mixed window area guards and low connected-finish strip rejection in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`
- [X] T257 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for default 25 RGB segmentation, window max-area routing, and low connected-finish top-height guards

### Implementation for User Story 2S

- [X] T258 [US2] Lower the default RGB region-growing boundary threshold from 45.0 to 25.0 in `PointCloudEngine/Pipeline/PipelineConfig.cs` and `PointCloudEngine/Segmentation/RegionGrowingSegmenter.cs`
- [X] T259 [US2] Add configurable `window_max_segment_area_m2` and apply it to direct, wall-plane, anchor, and neighbor `Window` routing in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T260 [US2] Add configurable `connected_finish_vertical_min_top_above_floor_m` and apply it to connected vertical finish-strip recovery in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T261 [US2] Run build, artifact validation, ground-truth evaluator tests, and office_4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Office 4 visual QA should show only plausible window-scale panes as yellow `Window`, while the surrounding wall/finish body and low table/furniture strips stay out of false window/finish outputs.

---

## Phase 28: User Story 2T - Office 2 Noisy Window Recovery (Priority: P1)

**Goal**: Recover correctly segmented Office 2 window panes that have strong RGB/glass evidence but slightly weaker planarity and larger area than the Office 4 guard initially allowed.

**Independent Test**: Run segmentation/classification on office 2 and verify the correctly segmented window emits `Window`, while the Office 4 room-scale mixed wall/window body remains non-window.

### Tests for User Story 2T

- [X] T262 [P] [US2] Update quickstart and classification artifact contracts for the Office 2 noisy-window threshold relaxation in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`
- [X] T263 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for the 5.00 m2 window area cap and 0.50 direct-window planarity gate

### Implementation for User Story 2T

- [X] T264 [US2] Raise `window_max_segment_area_m2` to 5.00 and lower `window_color_surface_min_planarity` to 0.50 in `config/geometric_rules.yaml` and `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T265 [US2] Run build, artifact validation, ground-truth evaluator tests, office_2 smoke validation, and office_4 regression validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Office 2 visual QA should show the correctly segmented window as yellow `Window`; Office 4 should still show only plausible window-scale panes as `Window`.

---

## Phase 29: User Story 2U - Office Window Instance Consolidation (Priority: P1)

**Goal**: Keep the representative office physical-window count stable while preserving yellow visualization for close pane/frame fragments that form the same window.

**Independent Test**: Run segmentation/classification on offices 1, 2, 3, and 4 and verify each scan emits exactly one distinct physical `window_instance_id`; offices with close oversegmented fragments may emit multiple `Window` labels, but secondary fragments record shared `window_instance_*` evidence instead of becoming separate physical windows.

### Tests for User Story 2U

- [X] T266 [P] [US2] Update quickstart and classification artifact contracts for one-primary-window instance evidence in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`
- [X] T267 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for window instance consolidation and the `classify.window_instance_consolidation` method ID

### Implementation for User Story 2U

- [X] T268 [US2] Add window instance evidence fields to `PointCloudEngine/Classification/SegmentClassification.cs`
- [X] T269 [US2] Implement post-classification window instance grouping, primary/secondary role selection, guarded secondary fragment promotion, and configurable thresholds in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs` and `config/geometric_rules.yaml`
- [X] T270 [US2] Run build, artifact validation, ground-truth evaluator tests, and offices 1-4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Offices 1, 2, 3, and 4 each emit one physical `window_instance_id`; close oversegmented window fragments remain visually yellow and auditable through shared instance evidence instead of inflating the physical window count.

---

## Phase 30: User Story 2V - Office 3 Large Strong-Color Window Guard (Priority: P1)

**Goal**: Recover the large real Office 3 glass panel while preventing beige wall-colored fallback candidates from becoming the selected window.

**Independent Test**: Run segmentation/classification on offices 1, 2, 3, and 4 and verify Office 3 segment 20 emits `Window`, Office 3 segment 13 remains non-window, and all four offices still report exactly one distinct physical `window_instance_id`.

### Tests for User Story 2V

- [X] T271 [P] [US2] Update quickstart and classification artifact contracts for guarded large strong-color window routing in `specs/005-geometric-rule-classifier/quickstart.md` and `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`
- [X] T272 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for the strong average glass-color area cap and fallback guard

### Implementation for User Story 2V

- [X] T273 [US2] Add guarded strong-color window thresholds and config mapping in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`, `PointCloudEngine/Pipeline/GeometricRuleConfig.cs`, and `config/geometric_rules.yaml`
- [X] T274 [US2] Require average glass-like color for no-window fallback candidates while keeping RGB spread/range/contrast as supporting evidence in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T275 [US2] Run build, artifact validation, ground-truth evaluator tests, and offices 1-4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Office 3 emits the real large glass segment as `Window`, the beige wall-colored patch remains non-window, and offices 1-4 still count one physical window instance each.

---

## Phase 31: User Story 2W - Secondary Window Pane Fragment Recovery (Priority: P1)

**Goal**: Recover small top or continuation pane fragments as visual `Window` members of an already-selected physical window without letting those fragments create a new physical window.

**Independent Test**: Run segmentation/classification on offices 1, 2, 3, and 4 and verify each scan still reports one distinct physical `window_instance_id`, Office 2 top pane fragments are `secondary_fragment` windows, and Office 3 top/continuation fragment joins the selected primary window.

### Tests for User Story 2W

- [X] T276 [P] [US2] Update quickstart and classification artifact contracts for post-primary secondary window fragment recovery
- [X] T277 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for secondary fragments that cannot create new physical windows

### Implementation for User Story 2W

- [X] T278 [US2] Add post-primary secondary fragment expansion in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T279 [US2] Gate secondary fragments by proximity, skinny geometry, cool/dark or blue-shifted average color, and RGB texture support in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T280 [US2] Run build, artifact validation, ground-truth evaluator tests, and offices 1-4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: The four representative offices keep one physical window instance each, while Office 2 and Office 3 show the missing top/continuation panes as secondary yellow window fragments.

---

## Phase 32: User Story 2X - Unified Ceiling Visuals and Low Furniture Finish Guard (Priority: P1)

**Goal**: Make ceiling/candidate visual QA less confusing by using one ceiling RGB while blocking low floor-adjacent table/furniture pieces from small-coplanar finish-patch recovery.

**Independent Test**: Run segmentation/classification on offices 1, 2, 3, and 4 and verify `Ceiling` and `CeilingCandidate` share one inspection RGB, Office 3 table-like low vertical fragments emit `Clutter`, and existing window counts remain stable.

### Tests for User Story 2X

- [X] T281 [P] [US2] Update quickstart and classification artifact contracts for unified ceiling inspection color and low small-coplanar furniture guards
- [X] T282 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for ceiling palette sharing and low furniture finish rejection

### Implementation for User Story 2X

- [X] T283 [US2] Use the same inspection RGB for `Ceiling` and `CeilingCandidate` in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [X] T284 [US2] Add configurable low floor-adjacent furniture guards to small coplanar finish-patch recovery in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs` and `config/geometric_rules.yaml`
- [X] T285 [US2] Run build, artifact validation, ground-truth evaluator tests, and offices 1-4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Visual QA shows one ceiling color for ceiling/final-candidate distinctions, while low table/furniture strips in Office 3 remain grey clutter instead of finish-colored candidates.

---

## Phase 33: User Story 2Y - Small Nearby Window Fragment Promotion (Priority: P1)

**Goal**: Recover tiny missing vertical frame/glass leftovers near an already-selected physical window as secondary `Window` fragments without increasing physical window counts.

**Independent Test**: Run segmentation/classification on offices 1, 2, 3, and 4 and verify tiny vertical fragments below the configured point-count threshold and within the configured 3D distance threshold can become secondary `Window` members, while each office still reports one distinct physical `window_instance_id`.

### Tests for User Story 2Y

- [X] T286 [P] [US2] Update quickstart and classification artifact contracts for small point-count secondary window fragment promotion
- [X] T287 [P] [US2] Update spec, plan, data model, tasks, and canonical architecture for post-primary point-count/distance window fragments

### Implementation for User Story 2Y

- [X] T288 [US2] Add configurable small secondary window fragment point-count, vertical-orientation, and distance thresholds in `config/geometric_rules.yaml` and threshold loading in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T289 [US2] Promote tiny nearby vertical fragments as `secondary_fragment` windows only after primary window instance selection in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [X] T290 [US2] Run build, artifact validation, ground-truth evaluator tests, and offices 1-4 smoke validation using `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: Missing tiny vertical pieces around the selected window appear yellow as secondary fragments, while physical window counts remain based on one shared instance ID per office.

---

## Dependencies and Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: no dependencies.
- **Foundational (Phase 2)**: depends on setup and blocks all user stories.
- **US1 Clean/Downsample (Phase 3)**: depends on foundational work.
- **US2 Segmentation/Classification (Phase 4)**: depends on US1 artifacts and foundational models.
- **US2A Structural Context Refinement (Phase 5)**: depends on US2 outputs and blocks reliable HVAC/beam/opening refinement.
- **US2B Finish-First Beam-Like and Opening Correction (Phase 5B)**: depends on US2A outputs and blocks US3/US4 from consuming unreliable finish/beam-like/opening candidates.
- **US2C Boundary-Supported Ceiling and Wall Recovery (Phase 10)**: depends on US2B outputs and blocks US3/US4 from consuming unreliable ceiling/wall/HVAC candidates.
- **US2D Finish Assemblies, Column-Like Evidence, and Door-Panel Review (Phase 11)**: depends on US2C outputs and blocks US3/US4 from consuming vertical ceiling false positives, isolated furniture finish candidates, and door/cabletray confusion.
- **US2E Mixed-Orientation Split, Column-Like Finish Routing, and No CableTray (Phase 12)**: depends on US2D outputs and blocks US3/US4 from consuming over-merged ceiling/finish shells, review-only supported column-like surfaces, and cabletray palette/label confusion.
- **US2F Window-Aware Wall Review and Vertical-Safe Mixed Coloring (Phase 13)**: depends on US2E outputs and blocks US3/US4 from consuming window-wall review gaps or inspection artifacts where vertical wall/window points appear as ceiling.
- **US2G Unified Wall Visuals and Window Sill Guard (Phase 14)**: depends on US2F outputs and blocks visual QA confusion between wall labels and false low window-colored strips.
- **US7 Ground-Truth Evaluation (Phase 15)**: depends on US2 classification artifacts and converted researcher labels; it is not required for geometric-primary delivery but is required for repeatable benchmark feedback.
- **US2H Finish-Surface-First Classification (Phase 16)**: depends on US7 evaluation feedback and supersedes active beam/column/wall semantics before more layout/BIM work consumes classifier labels.
- **US2I Connected Finish and Window-Neighborhood Recovery (Phase 17)**: depends on US2H visible finish semantics and blocks downstream layout/BIM from consuming unsupported door-frame/window-neighbor clutter.
- **US2J Targeted Review Routing and Beam-Like Finish Semantics (Phase 18)**: depends on US2I connected finish semantics and blocks downstream layout/BIM from consuming furniture/lamp review noise or retired beam-like review semantics.
- **US2K Vertical-Band Review Suppression (Phase 19)**: depends on US2J target-category-only review semantics and blocks downstream layout/BIM from consuming remaining low furniture or above-ceiling lamp review noise.
- **US2L Door Width and HVAC Ceiling-Band Guards (Phase 20)**: depends on US2K review suppression and blocks downstream layout/BIM from consuming narrow false door candidates or low furniture HVAC false positives.
- **US2M Strong-Color Window Recovery (Phase 21)**: depends on US2L door/HVAC guards and blocks downstream layout/BIM from losing visually obvious colored window surfaces to generic finish labels.
- **US2N Window Neighbor Strip Suppression (Phase 22)**: depends on US2M strong-color window recovery and blocks downstream layout/BIM from consuming thin painted column/finish strips as separate window fragments.
- **US2O Direct Window Surface-Shape Gate (Phase 23)**: depends on US2N window-neighbor suppression and blocks downstream layout/BIM from consuming strip-like painted finish surfaces as direct color windows.
- **US2P Office 3 Door and Small Coplanar Finish Recovery (Phase 24)**: depends on US2O direct window surface-shape gating and blocks downstream layout/BIM from losing real door panels to finish labels or small coplanar wall pieces to clutter.
- **US2Q RGB-Aware Region Growing Boundaries (Phase 25)**: depends on US2P door/small-coplanar recovery and blocks downstream layout/BIM from consuming color-merged door/wall segments that should have split before PCA features.
- **US2R Unified Door Label and Floor-Contact Guard (Phase 26)**: depends on US2Q RGB-aware segmentation and blocks downstream layout/BIM from consuming duplicate door categories or elevated wall/corner false doors.
- **US2S Office 4 Window/Finish Segmentation Guards (Phase 27)**: depends on US2R unified door output and blocks downstream layout/BIM from consuming oversized mixed wall/window false windows or low furniture/table finish strips.
- **US2T Office 2 Noisy Window Recovery (Phase 28)**: depends on US2S guards and blocks downstream layout/BIM from losing correctly segmented but noisy/larger window panes to finish-surface fallback.
- **US2U Office Window Instance Consolidation (Phase 29)**: depends on US2T noisy-window recovery and blocks downstream layout/BIM from treating close pane/frame fragments as separate physical windows while preserving visual window coverage.
- **US2V Office 3 Large Strong-Color Window Guard (Phase 30)**: depends on US2U instance consolidation and blocks downstream layout/BIM from consuming a beige wall patch as the selected physical window while the real large glass panel is missed.
- **US2W Secondary Window Pane Fragment Recovery (Phase 31)**: depends on US2V guarded primary selection and blocks visual QA from missing top/continuation panes that are too small to be standalone windows.
- **US2X Unified Ceiling Visuals and Low Furniture Finish Guard (Phase 32)**: depends on US2W and blocks visual QA confusion between ceiling states while preventing low furniture from using small-coplanar finish recovery.
- **US2Y Small Nearby Window Fragment Promotion (Phase 33)**: depends on US2W/US2X and blocks visual QA from leaving tiny close frame/glass leftovers grey when a physical window instance already exists.
- **US3 Layout (Phase 6)**: depends on US1/US2/US2A/US2B/US2C/US2D/US2E outputs for cleaned clouds, segments, features, and recovered structural context.
- **US5 BIM Handoff (Phase 7)**: depends on US3 layout candidates; can initially run on architectural candidates before US4.
- **US4 MEP (Phase 8)**: depends on US1/US2/US2A outputs; integrates into US5 once MEP candidates exist.
- **US6 Learned Comparison (Phase 9)**: depends on US2 classification artifacts.
- **Polish**: depends on all desired user stories.

### User Story Dependencies

- **US1 (P1)**: MVP and prerequisite for all downstream geometry.
- **US2 (P1)**: prerequisite for layout, MEP candidate selection, and comparison.
- **US2A (P1)**: required before US3/US4 so structural candidates are recovered before HVAC, beam, and opening refinement.
- **US2B (P1)**: required before US3/US4 so fragmented wall recovery, beam depth/span rules, and vertical opening association are corrected before layout and MEP fitting consume labels.
- **US2C (P1)**: required before US3/US4 so dominant ceiling spans, wall-line fragments, and low-horizontal false HVAC candidates are corrected before layout and MEP fitting consume labels.
- **US2D (P1)**: required before US3/US4 so structural assemblies, vertical ceiling rejection, column evidence, and door-panel review are corrected before layout and MEP fitting consume labels.
- **US2E (P1)**: required before US3/US4 so mixed finish/ceiling shells, column-like finish routing, no-cabletray contracts, and upper-finish recovery are corrected before layout and BIM handoff consume labels.
- **US2F (P1)**: required before US3/US4 so window-bearing wall evidence and vertical-safe mixed coloring are corrected before layout and BIM handoff consume labels.
- **US2G (P1)**: required before US3/US4 so inspection artifacts show wall geometry consistently without losing authoritative candidate/final wall labels.
- **US2H (P1)**: required before US3/US4 so downstream stages consume visible `FinishSurface`/`FinishSurfaceCandidate` surfaces rather than unreliable hidden `Beam`/`Column` structural claims.
- **US2I (P1)**: required before US3/US4 so connected finish fragments and window-neighbor labels are evidence-gated before layout/BIM consumption.
- **US2J (P1)**: required before US3/US4 so `ReviewRequired` carries only target-category ambiguity and beam-like visible finish faces are consumed as finish candidates or clutter, not retired beam review.
- **US2K (P1)**: required before US3/US4 so below-mid-height furniture and above-ceiling fixture remnants cannot survive as `ReviewRequired`.
- **US2L (P1)**: required before US3/US4 so door/opening review and HVAC candidates satisfy minimum real-world geometry guards.
- **US2M (P1)**: required before US3/US4 so obvious colored window surfaces are available to layout/opening stages.
- **US2N (P1)**: required before US3/US4 so window-neighbor fragments satisfy visible width/area gates instead of coloring thin paint strips as windows.
- **US2O (P1)**: required before US3/US4 so direct color windows also satisfy planar surface-shape evidence.
- **US2P (P1)**: required before US3/US4 so door panels and small coplanar finish patches carry the correct door/finish semantics.
- **US2Q (P1)**: required before US3/US4 so segmentation itself respects strong RGB boundaries before classification.
- **US2R (P1)**: required before US3/US4 so door evidence uses a single `Door` label and elevated wall/corner patches cannot pass the door-panel path.
- **US2S (P1)**: required before US3/US4 so Office 4 window/finish segmentation does not over-promote room-scale mixed wall bodies or low furniture strips.
- **US2T (P1)**: required before US3/US4 so correctly segmented Office 2 windows with strong RGB evidence remain available to layout/opening stages.
- **US2U (P1)**: required before US3/US4 so one physical window does not become multiple physical window instances when segmentation splits close pane/frame fragments.
- **US2V (P1)**: required before US3/US4 so fallback window recovery cannot select beige wall patches over large average-glass-color window panes.
- **US2W (P1)**: required before US3/US4 so small real pane fragments are visually attached to selected window instances without changing physical counts.
- **US2X (P1)**: required before US3/US4 so ceiling visual QA remains readable and low table/furniture strips are not consumed as finish evidence.
- **US2Y (P1)**: required before US3/US4 so tiny close window leftovers are visually attached to selected window instances without changing physical counts.
- **US3 (P1)**: prerequisite for architectural BIM handoff.
- **US5 (P1)**: primary downstream value once US3 exists.
- **US4 (P2)**: can start after US2 and integrate into handoff after US5 gate exists.
- **US6 (P3)**: comparison only and not required for geometric-primary delivery.
- **US7 (P3)**: evaluation only and can run after US2 artifacts exist; it can use existing researcher TXT conversion via `ml/s3dis_converter.py`.

---

## Parallel Execution Examples

### Setup

```text
Task: "T002 Add geometric rule defaults file in config/geometric_rules.yaml"
Task: "T003 Add layout rule defaults file in config/layout_rules.yaml"
Task: "T004 Add BIM export defaults including final_export_min_confidence in config/bim_export.yaml"
Task: "T006 Add contract validation script skeleton in ml/validate_artifacts.py"
```

### User Story 1

```text
Task: "T026 Add raw scan input model and ingest report DTOs in PointCloudEngine/IO/IngestReport.cs"
Task: "T027 Add cleaning report DTOs in PointCloudEngine/IO/CleaningReport.cs"
```

### User Story 3

```text
Task: "T074 Add registration DTOs in PointCloudEngine/Registration/RegistrationReport.cs"
Task: "T075 Add layout candidate DTOs in PointCloudEngine/Layout/LayoutCandidate.cs"
Task: "T076 Add storey and space candidate DTOs in PointCloudEngine/Layout/StoreySpaceCandidates.cs"
```

### User Story 5

```text
Task: "T089 Add BIM handoff object DTOs in PointCloudEngine/Bim/BimHandoffObject.cs"
Task: "T090 Add IFC/Revit QA DTOs in PointCloudEngine/Bim/IfcRevitQaReport.cs"
```

### User Story 2D

```text
Task: "T133 [P] [US2] Add coplanar assembly, vertical-ceiling rejection, column context, and active-cabletray-disable thresholds in config/geometric_rules.yaml"
Task: "T134 [P] [US2] Extend structural context evidence with assembly and column fields in PointCloudEngine/Classification/SegmentClassification.cs"
```

### User Story 2E

```text
Task: "T144 [P] [US2] Add mixed-orientation ceiling rejection and no-cabletray output thresholds in config/geometric_rules.yaml"
Task: "T145 [P] [US2] Extend structural context evidence with mixed-orientation and post-beam wall recovery fields in PointCloudEngine/Classification/SegmentClassification.cs"
Task: "T149 [US2] Remove CableTray from active palette/output contracts in PointCloudEngine/IO/SemanticFieldArtifactWriter.cs"
```

---

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational tasks.
2. Complete US1 for E57/fallback ingest, cleaning, downsampling, reports, and partition metadata.
3. Validate US1 independently with quickstart smoke commands.

### Incremental Delivery

1. Add US2 deterministic classification and semantic artifacts.
2. Add US2A structural context refinement for wall/floor recovery, HVAC clearance, beam context, and opening review.
3. Add US2B wall-first beam/opening correction before consuming classifier output downstream.
4. Add US2C boundary-supported ceiling/wall recovery and low-horizontal HVAC rejection before layout/MEP consumption.
5. Add US2D structural assembly validation, vertical ceiling rejection, column evidence, and door-panel review.
6. Add US2E mixed-orientation split/blocking, final column promotion, permanent no-cabletray outputs, and post-beam wall recovery.
7. Add US2F window-aware wall review and vertical-safe mixed coloring.
8. Add US2G unified wall visuals and window sill guard.
9. Add US2H finish-surface-first semantics, US2I connected finish/window-neighborhood recovery, US2J targeted review routing, US2K vertical-band review suppression, US2L door/HVAC geometry guards, US2M strong-color window recovery, US2N window-neighbor strip suppression, US2O direct window surface-shape gating, US2P door/small-coplanar finish recovery, US2Q RGB-aware region-growing boundaries, US2R unified door/floor-contact guards, US2S Office 4 window/finish segmentation guards, US2T Office 2 noisy-window recovery, US2U window instance consolidation, US2V Office 3 large strong-color window guarding, US2W secondary window pane fragment recovery, US2X unified ceiling visuals/low furniture finish guard, and US2Y small nearby window fragment promotion.
10. Add US3 layout reconstruction from geometry.
11. Add US5 BIM handoff and final-export gating.
12. Add US4 MEP/HVAC candidates.
13. Add US6 optional learned comparison safeguards.

### Validation Rhythm

- Run `dotnet build .\PointCloudPipeline.slnx` after each story.
- Run relevant quickstart smoke commands after each story.
- Run `python .\ml\validate_artifacts.py` once validators exist.
- Keep generated artifacts under `.tmp/` and untracked.

## Summary

- Total tasks: 290
- US1 tasks: 13
- US2 tasks: 15
- US2A tasks: 10
- US2B tasks: 10
- US2C tasks: 9
- US2D tasks: 11
- US2E tasks: 12
- US2F tasks: 9
- US2G tasks: 4
- US2H tasks: 13
- US2I tasks: 7
- US2J tasks: 8
- US2K tasks: 5
- US2L tasks: 6
- US2M tasks: 5
- US2N tasks: 5
- US2O tasks: 5
- US2P tasks: 6
- US2Q tasks: 6
- US2R tasks: 7
- US2S tasks: 6
- US2T tasks: 4
- US2U tasks: 5
- US2V tasks: 5
- US2W tasks: 5
- US2X tasks: 5
- US2Y tasks: 5
- US3 tasks: 15
- US5 tasks: 12
- US4 tasks: 10
- US6 tasks: 5
- Suggested MVP scope: Phase 1, Phase 2, and Phase 3 (US1)
