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

**Checkpoint**: User Story 1 works independently and can be demonstrated as the MVP ingest/clean/downsample route.

---

## Phase 4: User Story 2 - Run Deterministic Segmentation and Classification (Priority: P1)

**Goal**: Segment and classify indoor scan regions using deterministic geometry, color evidence, and documented rule provenance.

**Independent Test**: Run segmentation/classification on a representative indoor room with learned prediction disabled and verify segment labels, feature records, and semantic point artifacts.

### Implementation for User Story 2

- [ ] T038 [P] [US2] Extend segment feature DTO with RGB/intensity summaries and density fields in `PointCloudEngine/Features/SegmentFeatures.cs`
- [ ] T039 [US2] Compute color/intensity summaries for segments in `PointCloudEngine/Features/PcaFeatureExtractor.cs`
- [ ] T040 [US2] Add method ID and decision provenance fields to classifications in `PointCloudEngine/Classification/SegmentClassification.cs`
- [ ] T041 [US2] Extend semantic label vocabulary for door, window, stair, review, and deferred states in `PointCloudEngine/Classification/SegmentLabel.cs`
- [ ] T042 [US2] Load geometric rule thresholds from `config/geometric_rules.yaml` in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [ ] T043 [US2] Add color-aware door/opening review flags in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- [ ] T044 [US2] Add residual reason and method IDs to segment classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [ ] T045 [US2] Update semantic point artifact propagation for new labels and review states in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [ ] T046 [US2] Update segment classification stage to make geometric labels authoritative in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [ ] T047 [US2] Ensure learned outputs remain separate comparison data in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [ ] T048 [US2] Validate deterministic rerun stability for segment IDs and labels using `ml/validate_artifacts.py`
- [ ] T049 [US2] Run US2 quickstart classification smoke with learned sidecars unavailable in `specs/005-geometric-rule-classifier/quickstart.md`

**Checkpoint**: User Story 2 works independently after US1 and produces auditable geometric classifications.

---

## Phase 5: User Story 3 - Reconstruct Architectural Layout From Geometry (Priority: P1)

**Goal**: Reconstruct walls, floors, ceilings, slab/storey candidates, zones, openings, and layout topology using traditional geometry.

**Independent Test**: Run layout reconstruction on a room/floor scan and verify registration status, slab/storey/wall/zone/opening candidates, line topology, support counts, fit metrics, and warnings.

### Implementation for User Story 3

- [ ] T050 [P] [US3] Add registration DTOs in `PointCloudEngine/Registration/RegistrationReport.cs`
- [ ] T051 [P] [US3] Add layout candidate DTOs in `PointCloudEngine/Layout/LayoutCandidate.cs`
- [ ] T052 [P] [US3] Add storey and space candidate DTOs in `PointCloudEngine/Layout/StoreySpaceCandidates.cs`
- [ ] T053 [US3] Implement single-scan skipped and multi-scan registration report behavior in `PointCloudEngine/Pipeline/Stages/RegistrationStage.cs`
- [ ] T054 [US3] Implement Z histogram slab candidate extraction in `PointCloudEngine/Layout/SlabDetector.cs`
- [ ] T055 [US3] Implement storey split bounds and cloud index output in `PointCloudEngine/Layout/StoreySplitter.cs`
- [ ] T056 [US3] Implement plane and surface fitting service for walls/floors/ceilings in `PointCloudEngine/Layout/PlaneSurfaceFitter.cs`
- [ ] T057 [US3] Implement projected wall histogram and contour extraction in `PointCloudEngine/Layout/WallContourExtractor.cs`
- [ ] T058 [US3] Implement iterative RANSAC line extraction and colinear merge in `PointCloudEngine/Layout/WallLineExtractor.cs`
- [ ] T059 [US3] Implement zone/space candidate extraction from wall centerlines in `PointCloudEngine/Layout/ZoneExtractor.cs`
- [ ] T060 [US3] Implement opening candidate extraction from wall-face histograms in `PointCloudEngine/Layout/OpeningCandidateExtractor.cs`
- [ ] T061 [US3] Add layout artifact writer for registration, slab, storey, layout, space, and opening JSON in `PointCloudEngine/IO/LayoutArtifactWriter.cs`
- [ ] T062 [US3] Add layout reconstruction stage after classification in `PointCloudEngine/Pipeline/Stages/LayoutReconstructionStage.cs`
- [ ] T063 [US3] Insert registration and layout stages in pipeline order in `PipelineRunner/Program.cs`
- [ ] T064 [US3] Validate US3 layout artifacts with `ml/validate_artifacts.py`

**Checkpoint**: User Story 3 works independently after the foundation and produces reviewable architectural layout artifacts.

---

## Phase 6: User Story 5 - Hand Off to Revit/BIM Software (Priority: P1)

**Goal**: Export validated geometry candidates through documented BIM handoff contracts, IFC4 output, and Revit/IFC QA without promoting weak candidates.

**Independent Test**: Produce `segments.json`, `layout_graph.json`, `bim_handoff.json`, optional IFC4 output, and Revit/IFC QA from a representative scan.

### Implementation for User Story 5

- [ ] T065 [P] [US5] Add BIM handoff object DTOs in `PointCloudEngine/Bim/BimHandoffObject.cs`
- [ ] T066 [P] [US5] Add IFC/Revit QA DTOs in `PointCloudEngine/Bim/IfcRevitQaReport.cs`
- [ ] T067 [US5] Implement project/local transform resolution in `PointCloudEngine/Bim/ProjectTransformResolver.cs`
- [ ] T068 [US5] Implement BIM category and IFC entity mapping in `PointCloudEngine/Bim/BimCategoryMapper.cs`
- [ ] T069 [US5] Implement final-export promotion gate for validated high-confidence objects in `PointCloudEngine/Bim/FinalExportGate.cs`
- [ ] T070 [US5] Implement BIM handoff artifact writer in `PointCloudEngine/IO/BimHandoffArtifactWriter.cs`
- [ ] T071 [US5] Implement BIM export stage in `PointCloudEngine/Pipeline/Stages/BimExportStage.cs`
- [ ] T072 [US5] Implement deterministic IFC export sidecar skeleton using the documented tooling decision in `ml/ifc_export.py`
- [ ] T073 [US5] Implement Revit/ReCap point-cloud link QA status in `PointCloudEngine/Bim/RevitPointCloudLinkQa.cs`
- [ ] T074 [US5] Add IFC/Revit QA report writer in `PointCloudEngine/IO/IfcRevitQaWriter.cs`
- [ ] T075 [US5] Insert BIM export stage and export-mode handling in `PipelineRunner/Program.cs`
- [ ] T076 [US5] Validate US5 handoff, promotion gate, and QA artifacts with `ml/validate_artifacts.py`

**Checkpoint**: User Story 5 works independently with architectural candidates and review-safe BIM handoff output.

---

## Phase 7: User Story 4 - Generate Rule-Based MEP/HVAC Candidates (Priority: P2)

**Goal**: Detect visible pipe, duct, elbow, and connection candidates using deterministic geometry and review-gated fit metrics.

**Independent Test**: Run candidate detection on a scan with visible pipes or ducts and verify cylinder/duct fit metrics plus endpoint/topology candidates.

### Implementation for User Story 4

- [ ] T077 [P] [US4] Add MEP candidate DTOs in `PointCloudEngine/Fitting/MepCandidate.cs`
- [ ] T078 [P] [US4] Add MEP fit artifact writer in `PointCloudEngine/IO/MepFitArtifactWriter.cs`
- [ ] T079 [US4] Implement pipe cylinder fitting service in `PointCloudEngine/Fitting/PipeCylinderFitter.cs`
- [ ] T080 [US4] Implement normal-region-growing pipe extraction helper in `PointCloudEngine/Fitting/NormalRegionPipeExtractor.cs`
- [ ] T081 [US4] Implement pipe-run similarity and joint recovery helper in `PointCloudEngine/Fitting/PipeRunTopologyBuilder.cs`
- [ ] T082 [US4] Implement cross-section slice fitting for pipe and duct candidates in `PointCloudEngine/Fitting/CrossSectionSliceFitter.cs`
- [ ] T083 [US4] Implement duct profile and OBB fitting helper in `PointCloudEngine/Fitting/DuctProfileFitter.cs`
- [ ] T084 [US4] Implement deterministic MEP sidecar entry point in `ml/hvac_fit.py`
- [ ] T085 [US4] Add MEP candidate pipeline stage or sidecar wrapper in `PointCloudEngine/Pipeline/Stages/MepCandidateStage.cs`
- [ ] T086 [US4] Validate US4 MEP fit artifacts and review-required routing with `ml/validate_artifacts.py`

**Checkpoint**: User Story 4 works independently as review-gated MEP candidate extraction.

---

## Phase 8: User Story 6 - Compare Against Optional Learned Path (Priority: P3)

**Goal**: Keep optional learned output separate for research comparison while geometric labels remain authoritative for handoff.

**Independent Test**: Enable optional learned output on the same scan and verify geometric labels remain the promoted architectural handoff labels.

### Implementation for User Story 6

- [ ] T087 [US6] Add comparison-only learned output status to classification artifacts in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`
- [ ] T088 [US6] Update semantic prediction merger to prohibit learned override in geometric-primary mode in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [ ] T089 [US6] Add structured comparison summary fields in `PipelineRunner/Program.cs`
- [ ] T090 [US6] Validate optional learned path disabled behavior with `ml/validate_artifacts.py`
- [ ] T091 [US6] Document comparison-only learned path in `ml/README.md`

**Checkpoint**: User Story 6 works independently and cannot override geometric handoff labels.

---

## Final Phase: Polish and Cross-Cutting Concerns

**Purpose**: Validation, documentation, and cleanup across all implemented stories.

- [ ] T092 [P] Update canonical architecture implementation status in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [ ] T093 [P] Update feature quickstart with final command examples in `specs/005-geometric-rule-classifier/quickstart.md`
- [ ] T094 [P] Update contracts if implemented artifact fields differ in `specs/005-geometric-rule-classifier/contracts/`
- [ ] T095 Run full build validation with `PointCloudPipeline.slnx`
- [ ] T096 Run quickstart smoke validation and record artifact locations in `specs/005-geometric-rule-classifier/quickstart.md`
- [ ] T097 Run contract validation across generated smoke artifacts with `ml/validate_artifacts.py`
- [ ] T098 Confirm no generated `.tmp/` artifacts are staged using `.gitignore`
- [ ] T099 Review all emitted method IDs against the registry in `specs/005-geometric-rule-classifier/spec.md`

---

## Dependencies and Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: no dependencies.
- **Foundational (Phase 2)**: depends on setup and blocks all user stories.
- **US1 Clean/Downsample (Phase 3)**: depends on foundational work.
- **US2 Segmentation/Classification (Phase 4)**: depends on US1 artifacts and foundational models.
- **US3 Layout (Phase 5)**: depends on US1/US2 outputs for cleaned clouds, segments, and features.
- **US5 BIM Handoff (Phase 6)**: depends on US3 layout candidates; can initially run on architectural candidates before US4.
- **US4 MEP (Phase 7)**: depends on US1/US2 outputs; integrates into US5 once MEP candidates exist.
- **US6 Learned Comparison (Phase 8)**: depends on US2 classification artifacts.
- **Polish**: depends on all desired user stories.

### User Story Dependencies

- **US1 (P1)**: MVP and prerequisite for all downstream geometry.
- **US2 (P1)**: prerequisite for layout, MEP candidate selection, and comparison.
- **US3 (P1)**: prerequisite for architectural BIM handoff.
- **US5 (P1)**: primary downstream value once US3 exists.
- **US4 (P2)**: can start after US2 and integrate into handoff after US5 gate exists.
- **US6 (P3)**: comparison only and not required for geometric-primary delivery.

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
Task: "T050 Add registration DTOs in PointCloudEngine/Registration/RegistrationReport.cs"
Task: "T051 Add layout candidate DTOs in PointCloudEngine/Layout/LayoutCandidate.cs"
Task: "T052 Add storey and space candidate DTOs in PointCloudEngine/Layout/StoreySpaceCandidates.cs"
```

### User Story 5

```text
Task: "T065 Add BIM handoff object DTOs in PointCloudEngine/Bim/BimHandoffObject.cs"
Task: "T066 Add IFC/Revit QA DTOs in PointCloudEngine/Bim/IfcRevitQaReport.cs"
```

---

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational tasks.
2. Complete US1 for E57/fallback ingest, cleaning, downsampling, reports, and partition metadata.
3. Validate US1 independently with quickstart smoke commands.

### Incremental Delivery

1. Add US2 deterministic classification and semantic artifacts.
2. Add US3 layout reconstruction from geometry.
3. Add US5 BIM handoff and final-export gating.
4. Add US4 MEP/HVAC candidates.
5. Add US6 optional learned comparison safeguards.

### Validation Rhythm

- Run `dotnet build .\PointCloudPipeline.slnx` after each story.
- Run relevant quickstart smoke commands after each story.
- Run `python .\ml\validate_artifacts.py` once validators exist.
- Keep generated artifacts under `.tmp/` and untracked.

## Summary

- Total tasks: 99
- US1 tasks: 12
- US2 tasks: 12
- US3 tasks: 15
- US5 tasks: 12
- US4 tasks: 10
- US6 tasks: 5
- Suggested MVP scope: Phase 1, Phase 2, and Phase 3 (US1)
