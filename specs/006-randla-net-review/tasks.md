# Tasks: RandLA-Net Review, Custom Bridge, and Pipeline Integration

**Input**: Design documents from `/specs/006-randla-net-review/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: Validation is required through `dotnet build`, Python `py_compile`, worker health checks, offline custom-bridge commands, multi-block inference, and end-to-end pipeline runs documented in `quickstart.md`.

**Organization**: Tasks are grouped by user story and lifecycle stage so this file records both the completed implementation history and the remaining execution work.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Include exact file paths in every task

## Phase 1: Setup And Existing-Seam Review

**Purpose**: Reconfirm the current learned-model seam and align the feature package with the actual repository state.

- [x] T001 Review the active learned-model seam in `PipelineRunner/Program.cs`, `PointCloudEngine/Pipeline/PipelineConfig.cs`, `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`, `PointCloudEngine/Classification/BimNetSegmentClassifier.cs`, and `ml/bimnet_worker.py`
- [x] T002 Review reduced-scene interop assumptions in `specs/006-randla-net-review/Implementation Plans/POINTCLOUD_INTEROP_CONTRACT.md`, `ml/pointcloud_interop_schema.json`, `ml/README.md`, `config/pipeline_runtime.yaml`, and the checkpoint bundles under `Trained Model/RandLA-Net/`
- [x] T003 [P] Confirm the active Spec Kit feature points to `specs/006-randla-net-review` in `AGENTS.md` and `.specify/feature.json`
- [x] T004 [P] Refresh the `006` design package in `specs/006-randla-net-review/` to match the RandLA paper review, the checkpoint format, and the intended scene-level worker seam

---

## Phase 2: Foundational Runtime And Identity Work

**Purpose**: Put the shared runtime, export, and point-identity surfaces in place before the learned path is exercised.

**CRITICAL**: No user-story implementation should begin until this phase is complete.

- [x] T005 Add RandLA runtime settings, checkpoint-directory selection, and active-path naming in `PointCloudEngine/Pipeline/PipelineConfig.cs` and `config/pipeline_runtime.yaml`
- [x] T006 Add RandLA startup, health-check, checkpoint-summary, and runtime summary updates in `PipelineRunner/Program.cs`
- [x] T007 Preserve reduced-cloud point-to-segment assignment state in `PointCloudEngine/Pipeline/PipelineContext.cs` and `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- [x] T008 [P] Add scene-bundle export support in `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`
- [x] T009 [P] Add RandLA request/response model types plus checkpoint identity fields in `PointCloudEngine/Classification/RandLaScenePrediction.cs`
- [x] T010 [P] Add RandLA label-space mapping support in `PointCloudEngine/Classification/RandLaLabelMapper.cs`

**Checkpoint**: The runtime can describe the new learned seam, preserve point identity, and expose the contract surfaces needed for the worker path.

---

## Phase 3: User Story 1 - Run RandLA-Net On The Reduced Scene (Priority: P1)

**Goal**: Replace the active BIM-Net per-segment voxel path with one scene-level RandLA prediction flow over the reduced cloud.

**Independent Test**: Follow quickstart steps 2-8 and verify that one reduced-scene bundle is exported, one merged RandLA prediction set is produced for the run, and the worker reports a valid checkpoint bundle before it becomes healthy.

### Implementation for User Story 1

- [x] T011 [P] [US1] Implement the RandLA worker entrypoint and checkpoint-aware startup in `ml/randla_worker.py`
- [x] T012 [P] [US1] Implement the C# RandLA HTTP client in `PointCloudEngine/Classification/RandLaSceneClassifier.cs`
- [x] T013 [US1] Export the reduced-scene bundle from `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` using `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`
- [x] T014 [US1] Replace the active BIM-Net call path with the RandLA scene request in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T015 [US1] Handle worker-side merged processing while preserving original point indices in `ml/randla_worker.py`
- [x] T016 [US1] Log geometry-only mode and learned-request metadata in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` and `ml/randla_worker.py`
- [x] T017 [US1] Validate area-specific checkpoint bundles before worker health reports ready in `ml/randla_worker.py`

### Offline custom bridge work supporting User Story 1

- [x] T018 [P] [US1] Implement the strict `office_1.txt` reader and deterministic `XYZRGB` feature preparation in `ml/randla_custom_bridge.py`
- [x] T019 [P] [US1] Implement the offline RandLA hierarchy builder in `ml/randla_phase3_builder.py`
- [x] T020 [P] [US1] Implement TF1 checkpoint inspection and offline inference in `ml/randla_phase4_tf1_inspect.py` and `ml/randla_phase4_tf1_infer.py`
- [x] T021 [US1] Implement point-indexed scene packaging in `ml/randla_phase5_scene_packager.py`
- [x] T022 [US1] Extend the bridge to multi-block room coverage in `ml/randla_multiblock_room_infer.py`

**Checkpoint**: RandLA runs against the reduced scene, the old per-segment voxel request is no longer the active inference path, and the custom bridge proves the checkpoint can run on the intended contract.

---

## Phase 4: User Story 2 - Convert RandLA Point Labels Into Final Segment Labels (Priority: P1)

**Goal**: Turn RandLA per-point predictions into final segment labels while preserving deterministic fallback behavior.

**Independent Test**: Run the pipeline with RandLA on and confirm that accepted learned evidence labels some segments while weak, partial, wrong-checkpoint, or missing evidence falls back cleanly to Tier-B.

### Implementation for User Story 2

- [x] T023 [P] [US2] Implement deterministic point-to-segment vote aggregation in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`
- [x] T024 [US2] Integrate RandLA vote acceptance and Tier-B fallback in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- [x] T025 [US2] Extend `PointCloudEngine/Classification/SegmentClassification.cs` to carry provenance and evidence summary fields
- [x] T026 [US2] Update `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs` to emit RandLA or Tier-B provenance plus checkpoint details
- [x] T027 [US2] Reject partial, unmappable, non-finite, or wrong-checkpoint learned evidence in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs` and `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`

**Checkpoint**: Final segment classifications remain complete for the run, but the learned path now comes from RandLA aggregation instead of BIM-Net segment logits.

---

## Phase 5: User Story 3 - Make The RandLA Experiment Operable And Reviewable (Priority: P2)

**Goal**: Make the operator-facing flow, contracts, and review package accurately describe the working RandLA path.

**Independent Test**: Start the worker, run the pipeline, and verify that logs, config, contracts, and quickstart all point to RandLA as the active learned-model path and identify the active checkpoint bundle.

### Implementation for User Story 3

- [x] T028 [P] [US3] Update `specs/006-randla-net-review/contracts/randla-predict-contract.md` and supporting interop notes for the RandLA scene-level request path, checkpoint identity, and geometry-only behavior
- [x] T029 [P] [US3] Update `ml/README.md` with worker expectations, checkpoint requirements, startup flow, and custom-bridge notes
- [x] T030 [US3] Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` for the new active learned-model seam and checkpoint-loading assumptions
- [x] T031 [US3] Update `specs/006-randla-net-review/quickstart.md` with the actual worker command, checkpoint readiness check, and smoke-test flow
- [x] T032 [US3] Document archived BIM-Net components and active RandLA ownership in `specs/006-randla-net-review/plan.md`

**Checkpoint**: Another developer can read the docs and understand how the paper findings, checkpoint format, custom bridge, and current pipeline seam fit together.

---

## Phase 6: User Story 4 - Harden The Validated Path For Repeatable Team Use (Priority: P3)

**Goal**: Turn the completed implementation history into a clean continuation plan for defaults, tuning, and broader validation.

**Independent Test**: A maintainer can open `spec.md`, `plan.md`, `tasks.md`, and `quickstart.md` and identify completed phases, remaining work, system requirements, validation artifacts, and the recommended next execution order without relying on chat history.

### Implementation for User Story 4

- [x] T033 [P] [US4] Preserve RGB through point representation and reduction in `PointCloudEngine/Models/PointCloud.cs`, `PointCloudEngine/IO/XyzFileHandler.cs`, and `PointCloudEngine/Filters/VoxelGridFilter.cs`
- [x] T034 [US4] Enable RGB-backed scene bundle export in `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`
- [x] T035 [US4] Fix worker-side RGB CSV BOM tolerance in `ml/randla_worker.py`
- [x] T036 [US4] Replace deprecated FastAPI startup registration with lifespan startup in `ml/randla_worker.py`
- [x] T037 [US4] Record the completed implementation state and remaining hardening tracks in `specs/006-randla-net-review/spec.md`, `plan.md`, `quickstart.md`, and `tasks.md`

### Remaining execution tasks for User Story 4

- [x] T038 [US4] Decide and implement the default backend strategy in `PipelineRunner/Program.cs`, `PointCloudEngine/Pipeline/PipelineConfig.cs`, and `config/pipeline_runtime.yaml`
- [x] T039 [US4] Pass backend and TensorFlow environment settings through auto-launch when appropriate in `PipelineRunner/Program.cs` and `config/pipeline_runtime.local.yaml`
- [x] T040 [P] [US4] Tune and document scan-quality threshold profiles for learned evaluation runs in `config/scan_quality_thresholds.yaml`, `specs/006-randla-net-review/quickstart.md`, and `ml/README.md`
- [x] T041 [P] [US4] Tune multi-block coverage defaults and record tradeoffs in `ml/randla_worker.py`, `ml/randla_multiblock_room_infer.py`, and `ml/README.md`
- [x] T042 [US4] Validate at least one additional room/scene and record the results in `specs/006-randla-net-review/quickstart.md` and `ml/artifacts/`
- [x] T043 [US4] Remove stale experimental or geometry-only wording that no longer matches the validated path in `ml/README.md`, `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`, and any affected runtime summaries

**Checkpoint**: The project has one documented continuation plan for taking the validated path from “working experiment” to “repeatable team workflow.”

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final verification, consistency, and reusable validation evidence.

- [x] T044 [P] Run `dotnet build PointCloudPipeline.slnx`
- [x] T045 [P] Run Python compile validation for `ml/randla_worker.py` and custom bridge modules
- [x] T046 Run an offline custom-bridge validation flow and persist summaries under `ml/artifacts/`
- [x] T047 Run a phase-7 end-to-end pipeline validation and inspect `.tmp/phase7_full_run_relaxed_v2/`
- [x] T048 Confirm `scene.metadata.json` shows `rgb_available=true` and `geometry_only=false` for the validated RGB-backed run
- [x] T049 Re-run end-to-end validation once the final backend/default/tuning decisions are chosen and update `specs/006-randla-net-review/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1**: No dependencies.
- **Phase 2**: Depends on Phase 1 and blocks all user-story implementation.
- **Phase 3**: Depends on Phase 2.
- **Phase 4**: Depends on Phase 3 because aggregation needs scene predictions plus preserved point assignments.
- **Phase 5**: Depends on Phases 3 and 4 because docs should describe the actual implemented path.
- **Phase 6**: Depends on the validated implementation from Phases 3-5 and turns it into a continuation roadmap.
- **Phase 7**: Depends on all desired implementation and documentation work.

### User Story Dependencies

- **US1 (P1)**: First implementation milestone; establishes the scene-level RandLA inference path and custom bridge.
- **US2 (P1)**: Depends on US1 because segment voting needs scene predictions plus preserved point-to-segment assignments.
- **US3 (P2)**: Depends on US1 and US2 because the docs should describe the actual implemented path.
- **US4 (P3)**: Depends on the validated path from US1-US3 and focuses on continuation, defaults, and tuning.

### Historical Execution Order

1. T038
2. T039
3. T040 and T041 in parallel
4. T042
5. T043
6. T049

### Parallel Opportunities

- T018, T019, and T020 could run in parallel historically.
- T028 and T029 could run in parallel historically.
- T040 and T041 can run in parallel now.

---

## Parallel Example: Hardening Work

```text
Task: "T040 [US4] Tune and document scan-quality threshold profiles in config/scan_quality_thresholds.yaml, specs/006-randla-net-review/quickstart.md, and ml/README.md"
Task: "T041 [US4] Tune multi-block coverage defaults and record tradeoffs in ml/randla_worker.py, ml/randla_multiblock_room_infer.py, and ml/README.md"
```

---

## Implementation Strategy

### What is already complete

1. The custom bridge and offline checkpoint path are complete.
2. The worker seam is complete.
3. RGB-enabled C# export is complete.
4. End-to-end validation is complete.

### What should happen next

1. The hardening sequence is complete for the current custom bridge path.
2. Any next work is now optional follow-up or a new feature track.

### Team Parallelization

1. One contributor can own runtime/default selection in `PipelineRunner/` and `config/`.
2. One contributor can own worker/coverage tuning in `ml/`.
3. One contributor can own docs/validation matrix updates in `specs/006-randla-net-review/`, `ml/README.md`, and `plans/`.
