# Tasks: RandLA-Net Review and Experimental Pipeline Integration

**Input**: Design documents from `/specs/006-randla-net-review/`
**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/, quickstart.md

**Tests**: Validation is required through `dotnet build`, worker health checks, checkpoint readiness checks, RandLA-on smoke runs, geometry-only verification, and worker-off fallback runs from `specs/006-randla-net-review/quickstart.md`.

**Organization**: Tasks are grouped by user story so the review findings, worker seam, TensorFlow checkpoint reality, deterministic aggregation, and operator-facing updates can be implemented and validated incrementally.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`)
- Include exact file paths in every task

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Reconfirm the current learned-model seam and align the active feature package with the real repo state.

- [x] T001 Review the current learned-model seam in PipelineRunner/Program.cs, PointCloudEngine/Pipeline/PipelineConfig.cs, PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs, PointCloudEngine/Classification/BimNetSegmentClassifier.cs, and ml/bimnet_worker.py
- [x] T002 Review the reduced-scene interop assumptions in ml/POINTCLOUD_INTEROP_CONTRACT.md, ml/README.md, config/pipeline_runtime.yaml, and the available TensorFlow checkpoint bundles under Trained Model/RandLA-Net/
- [x] T003 [P] Confirm the active Spec Kit feature points to specs/006-randla-net-review in AGENTS.md and .specify/feature.json
- [x] T004 [P] Refresh specs/006-randla-net-review/spec.md, research.md, data-model.md, contracts/, and quickstart.md to match the paper review plus the actual pipeline seam and checkpoint format

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Put the shared runtime, identity-preservation, and contract surfaces in place before user-story work begins.

**CRITICAL**: No user-story implementation should begin until this phase is complete.

- [x] T005 Add RandLA runtime settings, checkpoint-directory selection, and remove BIM-Net-only active wording in PointCloudEngine/Pipeline/PipelineConfig.cs and config/pipeline_runtime.yaml
- [x] T006 Add RandLA startup, health-check, checkpoint-summary, and runtime summary updates in PipelineRunner/Program.cs
- [x] T007 Preserve reduced-cloud point-to-segment assignment state in PointCloudEngine/Pipeline/PipelineContext.cs and PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs
- [x] T008 [P] Add scene-bundle export support in PointCloudEngine/IO/SceneInteropArtifactWriter.cs
- [x] T009 [P] Add RandLA request/response model types plus checkpoint identity fields in PointCloudEngine/Classification/RandLaScenePrediction.cs
- [x] T010 [P] Add RandLA label-space mapping support in PointCloudEngine/Classification/RandLaLabelMapper.cs

**Checkpoint**: The runtime can describe the new learned seam, preserve point identity, and expose the contracts needed for implementation.

---

## Phase 3: User Story 1 - Run RandLA-Net On The Reduced Scene (Priority: P1)

**Goal**: Replace the old BIM-Net per-segment voxel inference path with one scene-level RandLA prediction flow over the reduced cloud.

**Independent Test**: Follow quickstart steps 1-4a and verify that one reduced-scene bundle is exported, one merged RandLA prediction set is produced for the run, and the worker reports a valid checkpoint bundle before it becomes healthy.

### Implementation for User Story 1

- [x] T011 [P] [US1] Implement the RandLA worker entrypoint and TensorFlow checkpoint loading in ml/randla_worker.py
- [x] T012 [P] [US1] Implement the C# RandLA HTTP client in PointCloudEngine/Classification/RandLaSceneClassifier.cs
- [x] T013 [US1] Export the reduced-scene bundle from PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs using PointCloudEngine/IO/SceneInteropArtifactWriter.cs
- [x] T014 [US1] Replace the active BIM-Net call path with the RandLA scene request in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [x] T015 [US1] Handle worker-side internal chunking or equivalent merged processing in ml/randla_worker.py while preserving original point indices
- [x] T016 [US1] Log geometry-only mode and learned-request metadata in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs and ml/randla_worker.py
- [x] T017 [US1] Validate area-specific checkpoint bundles (`checkpoint`, `.meta`, `.index`, `.data-*`) before worker health reports ready in ml/randla_worker.py

**Checkpoint**: RandLA runs against the reduced scene, the old per-segment voxel request is no longer the active inference path, learned predictions preserve reduced-cloud point identity, and worker readiness depends on a complete checkpoint set.

---

## Phase 4: User Story 2 - Convert RandLA Point Labels Into Final Segment Labels (Priority: P1)

**Goal**: Turn RandLA per-point predictions into final segment labels while preserving deterministic fallback behavior.

**Independent Test**: Run the pipeline with RandLA on and confirm that accepted learned evidence labels some segments while weak, partial, wrong-checkpoint, or missing evidence falls back cleanly to Tier-B.

### Implementation for User Story 2

- [x] T018 [P] [US2] Implement deterministic point-to-segment vote aggregation in PointCloudEngine/Classification/RandLaSegmentAggregator.cs
- [x] T019 [US2] Integrate RandLA vote acceptance and Tier-B fallback in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [x] T020 [US2] Extend PointCloudEngine/Classification/SegmentClassification.cs to carry any additional provenance or evidence summary fields required by the final artifacts
- [x] T021 [US2] Update PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs to emit RandLA or Tier-B provenance plus debug-friendly evidence details
- [x] T022 [US2] Reject partial, unmappable, non-finite, or wrong-checkpoint learned evidence in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs and PointCloudEngine/Classification/RandLaSegmentAggregator.cs

**Checkpoint**: Final segment classifications remain complete for the run, but the learned path now comes from RandLA aggregation instead of BIM-Net segment logits.

---

## Phase 5: User Story 3 - Make The RandLA Experiment Operable And Reviewable (Priority: P2)

**Goal**: Make the operator-facing flow, contracts, and review package clearly describe RandLA instead of BIM-Net.

**Independent Test**: Start the worker, run the pipeline, and verify that logs, config, contracts, and quickstart all point to RandLA as the active learned-model path and identify the active checkpoint bundle.

### Implementation for User Story 3

- [x] T023 [P] [US3] Update ml/POINTCLOUD_INTEROP_CONTRACT.md for the RandLA scene-level request path, checkpoint identity, and geometry-only behavior
- [x] T024 [P] [US3] Update ml/README.md with RandLA worker expectations, TensorFlow checkpoint bundle requirements, startup flow, and review caveats
- [x] T025 [US3] Update plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md for the new active learned-model seam and checkpoint-loading assumptions
- [x] T026 [US3] Update specs/006-randla-net-review/quickstart.md with the actual worker command, checkpoint readiness check, health check, and smoke-test flow
- [x] T027 [US3] Document whether PointCloudEngine/Classification/BimNetSegmentClassifier.cs remains archived or is removed from the active path in specs/006-randla-net-review/plan.md

**Checkpoint**: Another developer can read the docs and understand exactly how the RandLA paper findings and the actual checkpoint files map onto the current pipeline and runtime behavior.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Final verification, consistency, and validation.

- [x] T028 [P] Run dotnet build PointCloudPipeline.slnx
- [x] T029 [P] Run the RandLA worker health check from specs/006-randla-net-review/quickstart.md
- [x] T030 Run a RandLA-on smoke pipeline run and verify reduced-scene export, learned evidence, final segment classifications, checkpoint identity, and provenance artifacts
- [x] T031 Run a geometry-only smoke pipeline run and verify the downgrade is logged explicitly
- [x] T032 Run a worker-off smoke pipeline run and verify full Tier-B fallback completion
- [x] T033 Confirm specs/006-randla-net-review/spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, and tasks.md still match the implemented workflow

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: No dependencies.
- **Phase 2 (Foundational)**: Depends on Phase 1 and blocks all user-story implementation.
- **Phase 3 (US1)**: Depends on Phase 2.
- **Phase 4 (US2)**: Depends on Phase 3 because aggregation needs point-wise RandLA predictions and preserved point assignments.
- **Phase 5 (US3)**: Depends on the active RandLA path from Phase 3 and the final aggregation behavior from Phase 4.
- **Phase 6 (Polish)**: Depends on all desired user stories.

### User Story Dependencies

- **US1 (P1)**: First implementation milestone; establishes the scene-level RandLA inference path and checkpoint bootstrap path.
- **US2 (P1)**: Depends on US1 because segment voting needs scene predictions plus preserved point-to-segment assignments.
- **US3 (P2)**: Depends on US1 and US2 because the docs and review package should describe the actual implemented path.

### Parallel Opportunities

- T008, T009, and T010 can run in parallel.
- T011 and T012 can run in parallel.
- T018 and T021 can run in parallel after the shared provenance shape is agreed.
- T023 and T024 can run in parallel.
- T028 and T029 can run in parallel.

---

## Parallel Example: User Story 1

```text
Task: "T011 [US1] Implement the RandLA worker entrypoint and TensorFlow checkpoint loading in ml/randla_worker.py"
Task: "T012 [US1] Implement the C# RandLA HTTP client in PointCloudEngine/Classification/RandLaSceneClassifier.cs"
```

## Parallel Example: User Story 2

```text
Task: "T018 [US2] Implement deterministic point-to-segment vote aggregation in PointCloudEngine/Classification/RandLaSegmentAggregator.cs"
Task: "T021 [US2] Update PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs to emit RandLA or Tier-B provenance plus debug-friendly evidence details"
```

---

## Implementation Strategy

### MVP First

1. Finish the foundational runtime, point-assignment, export, and checkpoint-selection work.
2. Make one RandLA scene request per run.
3. Aggregate learned evidence back to segments and keep Tier-B as fallback.
4. Validate with RandLA-on, geometry-only, and worker-off runs.

### Incremental Delivery

1. US1 proves that RandLA is wired in the correct scene-level point-cloud shape and can load the available checkpoint bundles.
2. US2 proves that final segment labels still work end to end through deterministic aggregation plus fallback.
3. US3 makes the new path understandable and maintainable for the team.

### Team Parallelization

1. One contributor can own the Python worker path in `ml/`.
2. One contributor can own the C# client plus aggregation files in `PointCloudEngine/Classification/`.
3. One contributor can own config, startup flow, docs, and validation commands.

