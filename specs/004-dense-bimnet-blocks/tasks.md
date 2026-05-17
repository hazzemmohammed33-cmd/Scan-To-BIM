# Tasks: Dense BIM-Net Block Semantic Prior

**Input**: Design documents from `/specs/004-dense-bimnet-blocks/`  
**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: Story validation is required through deterministic build and smoke commands in `specs/004-dense-bimnet-blocks/quickstart.md`.

**Organization**: Tasks are grouped by user story to enable independent implementation and validation of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`)
- Include exact file paths in every task

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare configuration, contracts, and existing sidecar surfaces for dense block inference.

- [x] T001 Verify active feature documents and locked decisions in `specs/004-dense-bimnet-blocks/spec.md`
- [x] T002 Review current pooled sidecar behavior in `ml/bimnet_worker.py`
- [x] T003 [P] Review current per-segment BIM-Net caller in `PointCloudEngine/Classification/BimNetSegmentClassifier.cs`
- [x] T004 [P] Review output artifact naming conventions in `PointCloudEngine/Pipeline/PipelineContext.cs`
- [x] T005 Add dense BIM-Net runtime option placeholders to `config/pipeline_runtime.yaml`
- [x] T006 Update dense block quickstart command notes in `specs/004-dense-bimnet-blocks/quickstart.md` if actual CLI names change during implementation

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core data structures and contracts required before user-story routing work.

**CRITICAL**: No user story implementation starts before this phase is complete.

- [x] T007 Add dense block configuration fields and validation in `PointCloudEngine/Pipeline/PipelineConfig.cs`
- [x] T008 Add dense semantic runtime state fields in `PointCloudEngine/Pipeline/PipelineContext.cs`
- [x] T009 [P] Implement scene block and occupancy grid data structures in `PointCloudEngine/Classification/DenseBlockGrid.cs`
- [x] T010 [P] Implement merged semantic field data structures in `PointCloudEngine/Classification/DenseSemanticField.cs`
- [x] T011 [P] Implement dense prediction merger skeleton in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T012 [P] Add dense BIM-Net request/response DTOs in `PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs`
- [x] T013 Add `POST /predict_bimnet_dense` request/response models in `ml/bimnet_worker.py`
- [x] T014 Implement dense sidecar response shape validation in `ml/bimnet_worker.py`
- [x] T015 Add dense artifact writer skeleton in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T016 Update generated dense artifact ignore patterns in `.gitignore`

**Checkpoint**: Foundation ready - user story implementation can proceed.

---

## Phase 3: User Story 1 - Inspect Dense Architectural Predictions (Priority: P1) MVP

**Goal**: Produce dense architectural predictions over fixed-resolution 2 cm scene blocks and reviewer-visible QA artifacts.

**Independent Test**: Run the dense endpoint smoke test and the sidecar-available runner flow from `specs/004-dense-bimnet-blocks/quickstart.md`; verify dense semantic output is produced for covered occupied space.

### Implementation for User Story 1

- [x] T017 [P] [US1] Implement 2 cm voxel occupancy generation for one 1.92 m block in `PointCloudEngine/Classification/DenseBlockGrid.cs`
- [x] T018 [P] [US1] Implement 50% overlap block enumeration with 0.96 m stride over the reduced cloud in `PointCloudEngine/Classification/DenseBlockGrid.cs`
- [x] T019 [US1] Skip empty dense blocks before sidecar calls in `PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs`
- [x] T020 [US1] Implement dense sidecar client call to `/predict_bimnet_dense` in `PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs`
- [x] T021 [US1] Return dense per-voxel labels and confidences from BIM-Net logits without pooled averaging in `ml/bimnet_worker.py`
- [x] T022 [US1] Validate dense sidecar output tensor shapes and confidence ranges in `PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs`
- [x] T023 [US1] Project dense block voxel predictions back to reduced-cloud point coordinates in `PointCloudEngine/Classification/DenseSemanticField.cs`
- [x] T024 [US1] Implement confidence-weighted voting by class for overlapping block predictions in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T025 [US1] Write `*_dense_semantic_field.json` in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T026 [US1] Write `*_dense_semantic_labels.xyz` QA visualization in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T027 [US1] Wire dense block prediction path behind `--dense-bimnet-blocks` in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T028 [US1] Log dense block counts, covered point counts, merge statistics, and elapsed dense-inference time in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T029 [US1] Run dense endpoint smoke validation from `specs/004-dense-bimnet-blocks/quickstart.md`
- [x] T030 [US1] Run sidecar-available dense classification smoke validation from `specs/004-dense-bimnet-blocks/quickstart.md`

**Checkpoint**: User Story 1 is independently functional and produces inspectable dense semantic outputs.

---

## Phase 4: User Story 2 - Preserve Geometric Fallback for Residual Regions (Priority: P1)

**Goal**: Route low-confidence, unlabeled, clutter, sidecar-failed, deferred architectural, and HVAC-like regions to deterministic geometric fallback or reviewer attention.

**Independent Test**: Run dense prediction with sidecar unavailable and with low-confidence/clutter/deferred outputs; verify Tier-B still completes and residual routing artifacts identify fallback or reviewer-attention regions.

### Implementation for User Story 2

- [x] T031 [P] [US2] Define residual reason constants and routing model in `PointCloudEngine/Classification/DenseSemanticField.cs`
- [x] T032 [US2] Implement low-confidence residual detection in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T033 [US2] Implement clutter, unknown-class, uncovered, and deferred-architecture residual detection in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T034 [US2] Integrate HVAC-like residual detection using `RuleBasedSegmentClassifier.IsHvacCandidate` in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T035 [US2] Preserve deterministic Tier-B classifications for residual regions in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T036 [US2] Implement sidecar-unavailable dense fallback behavior in `PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs`
- [x] T037 [US2] Write `*_dense_residual_routing.json` residual counts, including deferred door/window/stair regions, in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T038 [US2] Ensure dense BIM-Net failures do not suppress existing `*_segment_classifications.csv` output in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T039 [US2] Run sidecar-unavailable fallback smoke validation from `specs/004-dense-bimnet-blocks/quickstart.md`

**Checkpoint**: User Story 2 is independently functional and preserves deterministic fallback.

---

## Phase 5: User Story 3 - Control Fragmentation During Replacement (Priority: P2)

**Goal**: Group wall, floor, and ceiling predictions into deterministic semantic candidates, then detect and report fragmented architectural dense predictions before downstream handoff treats them as coherent BIM elements.

**Independent Test**: Run dense block prediction on a scan where walls/floors/ceilings cross block boundaries and inspect candidate IDs in `*_dense_semantic_field.json` plus fragmentation entries in `*_dense_residual_routing.json`.

### Implementation for User Story 3

- [x] T040 [P] [US3] Add class component tracking and semantic candidate ID fields to `PointCloudEngine/Classification/DenseSemanticField.cs`
- [x] T041 [US3] Implement connected-component counting for wall, floor, and ceiling point predictions in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T042 [US3] Assign deterministic wall, floor, and ceiling semantic candidate IDs and compute `fragmentation_score`, `component_count`, and `small_component_count` in `PointCloudEngine/Classification/SemanticPredictionMerger.cs`
- [x] T043 [US3] Add semantic candidate summaries to `*_dense_semantic_field.json` in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T044 [US3] Add fragmentation warnings to `*_dense_residual_routing.json` in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`
- [x] T045 [US3] Route over-fragmented architectural regions to fallback or reviewer-attention status in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T046 [US3] Log wall, floor, and ceiling candidate and fragmentation summaries in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T047 [US3] Run fragmentation and semantic candidate review validation from `specs/004-dense-bimnet-blocks/quickstart.md`

**Checkpoint**: User Story 3 is independently functional and groups coherent wall/floor/ceiling predictions or flags fragmented architectural predictions.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Final consistency, quality gates, docs, and reproducibility checks.

- [x] T048 [P] Update dense endpoint contract examples in `specs/004-dense-bimnet-blocks/contracts/dense-bimnet-sidecar-contract.md` if implementation changes fields
- [x] T049 [P] Update semantic field and residual contracts in `specs/004-dense-bimnet-blocks/contracts/semantic-field-contract.md` and `specs/004-dense-bimnet-blocks/contracts/residual-routing-contract.md`
- [x] T050 [P] Update current-state diagnosis and solution notes in `plans/Segmentation_and_TierB_Classification_Current_State.md`
- [x] T051 Update canonical architecture behavior, artifacts, and handoff intent in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- [x] T052 Run full build validation with `dotnet build .\PointCloudPipeline.slnx`
- [x] T053 Run full quickstart validation in `specs/004-dense-bimnet-blocks/quickstart.md`
- [x] T054 Confirm generated dense artifacts remain untracked and disposable per `.gitignore`
- [x] T055 Review `specs/004-dense-bimnet-blocks/plan.md`, `specs/004-dense-bimnet-blocks/spec.md`, and `specs/004-dense-bimnet-blocks/tasks.md` for consistency

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: No dependencies.
- **Phase 2 (Foundational)**: Depends on Phase 1; blocks all user stories.
- **Phase 3 (US1)**: Depends on Phase 2; establishes dense prediction and QA artifacts.
- **Phase 4 (US2)**: Depends on Phase 2 and integrates with US1 outputs when available; preserves fallback behavior independently.
- **Phase 5 (US3)**: Depends on US1 semantic field output and US2 residual routing model.
- **Phase 6 (Polish)**: Depends on desired user stories being complete.

### User Story Dependencies

- **US1 (P1)**: Starts after foundational tasks; MVP dense prediction path.
- **US2 (P1)**: Starts after foundational tasks; can be developed alongside US1 after shared models exist, but full validation benefits from US1 outputs.
- **US3 (P2)**: Depends on dense semantic field and residual routing from US1/US2.

### Within Each User Story

- Data structures before sidecar/client integration.
- Sidecar and client contracts before stage wiring.
- Stage wiring before quickstart validation.
- Artifact writers before reviewer-facing QA validation.

### Parallel Opportunities

- Setup review tasks T003 and T004 can run in parallel.
- Foundational model/client/writer skeletons T009-T012 and T015 can run in parallel.
- US1 block enumeration and sidecar dense output tasks T017, T018, and T021 can run in parallel.
- US2 residual model task T031 can run in parallel with sidecar fallback task T036.
- US3 class component field task T040 can run in parallel with documentation polish tasks after US3 scope is clear.
- Polish contract/doc tasks T048-T050 can run in parallel.

---

## Parallel Example: User Story 1

```bash
Task: "T017 [US1] Implement 2 cm voxel occupancy generation in PointCloudEngine/Classification/DenseBlockGrid.cs"
Task: "T018 [US1] Implement 50% overlap block enumeration in PointCloudEngine/Classification/DenseBlockGrid.cs"
Task: "T021 [US1] Return dense per-voxel labels and confidences in ml/bimnet_worker.py"
```

## Parallel Example: User Story 2

```bash
Task: "T031 [US2] Define residual reason constants and routing model in PointCloudEngine/Classification/DenseSemanticField.cs"
Task: "T036 [US2] Implement sidecar-unavailable dense fallback behavior in PointCloudEngine/Classification/BimNetBlockSemanticClassifier.cs"
```

---

## Implementation Strategy

### MVP First (US1)

1. Complete Phase 1 and Phase 2.
2. Deliver Phase 3 (US1) to produce dense semantic field and dense semantic XYZ QA outputs.
3. Stop and inspect dense predictions on the S3DIS smoke room before deeper fallback/reconstruction work.

### Incremental Delivery

1. Ship US1 dense prediction and QA artifacts.
2. Add US2 residual routing and Tier-B fallback guarantees.
3. Add US3 fragmentation reporting and reviewer/fallback routing for split architectural predictions.
4. Finish with canonical docs, contract alignment, and full quickstart validation.

### Team Parallelization

1. One engineer handles Python dense endpoint work in `ml/bimnet_worker.py`.
2. One engineer handles C# block generation, sidecar client, and merge models in `PointCloudEngine/Classification/`.
3. One engineer handles stage wiring, artifact writers, contracts, quickstart, and documentation.

---

## Notes

- `[P]` tasks are parallelizable only when they do not edit the same file or depend on unfinished tasks.
- Keep dense BIM-Net architectural ownership separate from HVAC, which remains deterministic/geometric.
- Preserve the current Tier-B path as the required offline fallback.
- Generated dense semantic and residual artifacts must stay ignored unless a tracked schema/example is explicitly requested.
