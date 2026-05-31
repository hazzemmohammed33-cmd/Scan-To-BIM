# Tasks: RandLA Geometric Fusion

**Input**: Design documents from `/specs/007-randla-geometric-fusion/`
**Prerequisites**: plan.md, spec.md, research.md, data-model.md, quickstart.md, contracts/
**Tests**: Included because the feature changes classifier behavior, runtime defaults, handoff contracts, and offline fallback semantics; FR-024 requires a dedicated .NET test project.
**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on incomplete tasks)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`, `US5`)
- Every task includes an exact repository path

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Confirm the active 007 workspace and create the validation harness required by the clarified spec.

- [X] T001 Verify `.specify/feature.json` points to `specs/007-randla-geometric-fusion` before implementation starts.
- [X] T002 Update the Spec Kit marker in `AGENTS.md` to reference `specs/007-randla-geometric-fusion/plan.md`.
- [X] T003 [P] Add ignore coverage for disposable RandLA TF1 event logs and observation outputs in `.gitignore`.
- [X] T004 [P] Verify the RandLA TF1 dependency pins and validation command are documented in `ml/README.md`.
- [X] T005 Create the dedicated xUnit .NET test project in `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`.
- [X] T006 Add a project reference from `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj` to `PointCloudEngine/PointCloudEngine.csproj`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Reconcile source-of-truth defaults and shared evidence models before story work.

**CRITICAL**: No user story work should begin until this phase is complete.

- [X] T007 Update built-in RandLA fusion defaults to coverage `0.50`, winning vote `0.60`, and mean confidence `0.70` in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T008 Update checked-in runtime defaults to coverage `0.50`, winning vote `0.60`, and mean confidence `0.70` in `config/pipeline_runtime.yaml`.
- [X] T009 Add finite `[0, 1]` validation for CLI-provided RandLA thresholds in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T010 Decouple `classification.tier_a_confidence_threshold` from `randla_min_mean_confidence` so Tier-A changes do not silently override fusion defaults in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T011 [P] Add focused tests for RandLA default values, config precedence, CLI precedence, and invalid threshold rejection in `tests/PointCloudPipeline.Tests/Pipeline/PipelineConfigTests.cs`.
- [X] T012 Define learned-evidence status, competing-class summary, and fusion-outcome model fields in `PointCloudEngine/Classification/SegmentClassification.cs`.
- [X] T013 Extend `RandLaScenePrediction` validation support for point count, duplicate point indices, confidence bounds, and schema compatibility in `PointCloudEngine/Classification/RandLaScenePrediction.cs`.
- [X] T014 [P] Add unit coverage for invalid learned prediction handoff cases in `tests/PointCloudPipeline.Tests/Classification/RandLaScenePredictionTests.cs`.

**Checkpoint**: Runtime defaults, test harness, and shared contracts are ready; user stories can proceed.

---

## Phase 3: User Story 1 - Observe RandLA Scene Predictions (Priority: P1) MVP

**Goal**: Run RandLA alone on `office_1` plus one configurable second representative room and inspect raw point-wise predictions without segment voting or geometry override.

**Independent Test**: Run the checkpoint restore probe and official-style observation commands for `office_1` and one configurable second room; inspect summary JSON plus colored PLY output.

### Tests for User Story 1

- [X] T015 [P] [US1] Add Python compile coverage for `ml/randla_official_s3dis_observe.py` in `tests/ml/test_randla_official_s3dis_observe.py`.
- [X] T016 [P] [US1] Add observation contract validation for explicit `--room-id`, explicit `--observation-role`, summary fields, and annotation-metric isolation in `tests/ml/test_randla_official_s3dis_observe.py`.

### Implementation for User Story 1

- [X] T017 [US1] Ensure `ml/randla_official_s3dis_observe.py` requires `--room-id` and `--observation-role`, then emits `schema_version`, `room_id`, `observation_role`, raw category histogram, mapped label histogram, confidence stats, checkpoint identity, and visual output paths.
- [X] T018 [US1] Ensure `ml/randla_official_s3dis_observe.py` reports annotation accuracy only when annotation files are provided and never adds annotation labels to model input features.
- [X] T019 [US1] Document the S3DIS 13-category set and project label mapping used by observation in `ml/README.md`.
- [X] T020 [US1] Add checkpoint restore validation instructions using `ml/randla_tf1_restore_probe.py` to `specs/007-randla-geometric-fusion/quickstart.md`.
- [X] T020a [US1] Replace nearest-centroid full-cloud projection with deterministic voxel-membership projection for sharper RandLA-only observation boundaries in `ml/randla_official_s3dis_observe.py`.
- [X] T020b [US1] Record the RandLA-only `room_source` and document when to use annotation-order official baselines versus merged room text in `ml/randla_official_s3dis_observe.py` and `ml/README.md`.
- [X] T021 [US1] Run the `office_1` official-style observation smoke with `--room-id office_1 --observation-role fixed_baseline` and save outputs under `.tmp/randla_observe/office_1_official_s3dis`.
- [X] T022 [US1] Run one configurable second representative room observation smoke with `--room-id <second_room> --observation-role configurable_second_room` and save outputs under `.tmp/randla_observe/<second_room>_official_s3dis`.

**Checkpoint**: RandLA-only observation is usable without fusion and the two-room gate is satisfied.

---

## Phase 4: User Story 2 - Vote RandLA Evidence Onto Geometric Segments (Priority: P2)

**Goal**: Aggregate scene-level RandLA point predictions onto existing reduced-scene geometric segments.

**Independent Test**: Given reduced point assignments and RandLA predictions, every segment receives learned evidence with coverage, winner, vote ratio, confidence, competing classes, checkpoint identity, and status.

### Tests for User Story 2

- [X] T023 [P] [US2] Add aggregation tests for accepted, unavailable, unmappable, below-threshold, mixed-vote, and top-competing-class cases in `tests/PointCloudPipeline.Tests/Classification/RandLaSegmentAggregatorTests.cs`.
- [X] T024 [P] [US2] Add reduced-scene point identity mismatch tests for point-count mismatch, duplicate point index, and out-of-range point index cases in `tests/PointCloudPipeline.Tests/Classification/RandLaSegmentAggregatorTests.cs`.

### Implementation for User Story 2

- [X] T025 [US2] Extend `RandLaSegmentVote` with raw winning class ID/name, mapped label, top competing classes, label space, checkpoint area, checkpoint snapshot, status, and rejection reason in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`.
- [X] T026 [US2] Update `RandLaSegmentAggregator.Aggregate` to emit one learned evidence record per segment, including unavailable evidence for segments without learned coverage in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`.
- [X] T027 [US2] Update `RandLaSegmentAggregator.Aggregate` to compute evidence only from `ReducedPointSegmentAssignments` and reject impossible point identities in `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`.
- [X] T028 [US2] Update aggregation logging for accepted, unavailable, invalid, unmappable, and below-threshold counts in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.

**Checkpoint**: Segment-level learned evidence exists before final fusion decisions.

---

## Phase 5: User Story 3 - Produce Trusted Final Segment Labels (Priority: P3)

**Goal**: Produce one final segment classification by combining learned evidence with deterministic geometry plausibility and fallback.

**Independent Test**: Run classification with geometry features and RandLA evidence; verify each segment has one final label, confidence, decision outcome, and provenance.

### Tests for User Story 3

- [X] T029 [P] [US3] Add plausibility-gate tests for wall, floor, ceiling, beam, column, door, window, furniture, and clutter labels in `tests/PointCloudPipeline.Tests/Classification/RandLaGeometryPlausibilityTests.cs`.
- [ ] T030 [P] [US3] Add final fusion decision tests for agreement, learned accepted after geometry check, geometry fallback, below threshold, invalid evidence, and review-required outcomes in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T030a [P] [US3] Add fusion policy tests for raw furniture classes mapping to `Clutter`/`ReviewRequired` while preserving raw furniture provenance in `tests/PointCloudPipeline.Tests/Classification/RandLaSegmentAggregatorTests.cs`.
- [X] T030b [P] [US3] Add board rectangular completion tests for partial raw RandLA `board` evidence plus planar wall support in `tests/PointCloudPipeline.Tests/Classification/BoardCompletionTests.cs`.
- [X] T030c [P] [US3] Add beam and column geometric rule restoration tests in `tests/PointCloudPipeline.Tests/Classification/RuleBasedSegmentClassifierTests.cs`.
- [X] T030d [P] [US3] Add fusion policy coverage for geometry-only window fragments retained near RandLA window evidence and isolated geometry-only windows routed to clutter in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T030e [P] [US3] Add fusion policy coverage for accepted RandLA `window` evidence overriding wall-like geometric labels in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T030f [P] [US3] Add fusion policy coverage for geometry-only beam/column labels routed to review when accepted RandLA structural evidence is absent in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T030g [P] [US3] Add fusion policy coverage preventing non-window thin fragments from being promoted to `Window` by proximity alone in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.
- [X] T030h [P] [US3] Add fusion policy coverage for soft below-threshold RandLA window evidence anchoring geometric-window proximity while far geometric windows become clutter in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFusionTests.cs`.

### Implementation for User Story 3

- [X] T031 [US3] Implement deterministic learned-label plausibility checks in `PointCloudEngine/Classification/RandLaGeometryPlausibility.cs`.
- [X] T032 [US3] Update `BuildFinalClassifications` to require accepted learned evidence plus passing geometry plausibility before learned labels control final labels in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T033 [US3] Update `BuildFinalClassifications` to distinguish `learned_and_geometry_agree`, `learned_accepted_after_geometry_check`, `geometry_fallback`, `below_learned_threshold`, `invalid_learned_evidence`, and `review_required` in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T034 [US3] Preserve deterministic Tier-B labels as fallback for unavailable, invalid, incomplete, or rejected learned evidence in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035 [US3] Ensure final classification still throws on `SegmentLabel.Unknown` after fusion in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035a [US3] Restore beam and column rules in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs` and `config/geometric_rules.yaml`.
- [X] T035b [US3] Preserve raw RandLA furniture class names in learned evidence and final artifacts while keeping final project labels as `Clutter` or `ReviewRequired` in `PointCloudEngine/Classification/RandLaLabelMapper.cs` and `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`.
- [X] T035c [US3] Implement board completion seeded by raw RandLA `board` evidence and validated by rectangular wall-plane geometry in `PointCloudEngine/Classification/BoardCompletion.cs`.
- [X] T035d [US3] Ensure geometric segment boundaries control final extents for beam, column, wall, ceiling, and board outputs when raw RandLA point boundaries bleed into adjacent elements in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035e [US3] Implement learned-neighborhood support for geometric window fragments so nearby missed panes can remain windows while isolated geometry-only window candidates become clutter in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035f [US3] Implement accepted RandLA `window` priority over wall-like geometric labels with explicit fusion provenance in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035g [US3] Require accepted RandLA structural evidence before final `Beam` or `Column` labels are allowed in integrated runs in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035h [US3] Preserve S3DIS `window` and `door` as project `Window`/`Door` mappings while keeping furniture and board raw names in evidence artifacts in `PointCloudEngine/Classification/RandLaLabelMapper.cs` and `ml/randla_official_s3dis_observe.py`.
- [X] T035i [US3] Remove proximity-only thin-fragment window promotion so non-window wall/finish/clutter/review segments are not invented as windows in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T035j [US3] Treat strong soft RandLA `Window` votes as window anchors for proximity while preventing far geometric windows from surviving learned fusion in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.

**Checkpoint**: Final segment labels are controlled by deterministic fusion policy, not raw RandLA votes alone.

---

## Phase 6: User Story 4 - Preserve Reviewable Provenance (Priority: P4)

**Goal**: Make every final label explainable without re-running inference.

**Independent Test**: Inspect CSV/JSON artifacts from a run with agreement, accepted learned evidence, fallback, invalid evidence, below-threshold evidence, and review-required cases.

### Tests for User Story 4

- [X] T036 [P] [US4] Add artifact writer tests for learned evidence, geometry evidence, fusion outcome, thresholds, checkpoint identity, and rejection reason fields in `tests/PointCloudPipeline.Tests/IO/SegmentClassificationArtifactWriterTests.cs`.
- [ ] T037 [P] [US4] Add semantic field artifact regression coverage for final label colors after fusion in `tests/PointCloudPipeline.Tests/IO/SemanticFieldArtifactWriterTests.cs`.

### Implementation for User Story 4

- [X] T038 [US4] Extend `SegmentClassification` with fusion outcome, learned coverage, learned winning vote ratio, learned mean confidence, plausibility result, and fallback reason fields in `PointCloudEngine/Classification/SegmentClassification.cs`.
- [X] T039 [US4] Extend CSV and JSON output with schema-versioned fusion provenance fields in `PointCloudEngine/IO/SegmentClassificationArtifactWriter.cs`.
- [X] T040 [US4] Include effective RandLA thresholds and routing choices in the structured run summary in `PipelineRunner/Program.cs`.
- [ ] T041 [US4] Include effective RandLA thresholds and learned provenance in scene bundle or classification metadata where applicable in `PointCloudEngine/IO/SceneInteropArtifactWriter.cs`.
- [X] T042 [US4] Update semantic visualization output to continue using final segment labels while preserving provenance in adjacent JSON artifacts in `PointCloudEngine/IO/SemanticFieldArtifactWriter.cs`.

**Checkpoint**: Artifacts explain why every final label was chosen.

---

## Phase 7: User Story 5 - Degrade Safely When RandLA Is Unavailable (Priority: P5)

**Goal**: Keep deterministic classification complete when RandLA is disabled, unreachable, malformed, or schema-incompatible.

**Independent Test**: Run classification with the RandLA worker stopped and with malformed learned evidence; verify final labels come from geometry and degraded operation is recorded.

### Tests for User Story 5

- [ ] T043 [P] [US5] Add worker-unavailable fallback tests in `tests/PointCloudPipeline.Tests/Pipeline/SegmentClassificationStageFallbackTests.cs`.
- [ ] T044 [P] [US5] Add malformed worker response tests for invalid schema, missing predictions, point-count mismatch, and non-finite confidence in `tests/PointCloudPipeline.Tests/Classification/RandLaSceneClassifierTests.cs`.

### Implementation for User Story 5

- [X] T045 [US5] Harden `RandLaSceneClassifier.TryPredict` to reject malformed, incomplete, or schema-incompatible learned responses with diagnostics in `PointCloudEngine/Classification/RandLaSceneClassifier.cs`.
- [X] T046 [US5] Record degraded learned-unavailable operation at run level and segment level in `PointCloudEngine/Pipeline/PipelineContext.cs`.
- [X] T047 [US5] Update `SegmentClassificationStage` to emit degraded fallback classifications without learned evidence provenance but with degraded-operation provenance when the worker is unavailable in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T047a [US5] Require an existing RandLA sidecar to expose a compatible `POST /predict_randla` route before treating health as learned-worker availability in `PipelineRunner/Program.cs`.
- [X] T047b [US5] Raise the default RandLA request timeout to 180 seconds across `PointCloudEngine/Pipeline/PipelineConfig.cs`, `config/pipeline_runtime.yaml`, and runtime-default documentation so office-sized custom TF1 bridge runs are consumed instead of timing out.
- [X] T047c [US5] Route the `custom_tf1_xyzrgb_bridge` worker through official-style S3DIS 0.04m subcloud inference and deterministic voxel-membership projection back to every requested scene point in `ml/randla_worker.py` and `ml/randla_official_s3dis_observe.py`.
- [ ] T048 [US5] Add worker-off quickstart validation steps and expected artifact checks to `specs/007-randla-geometric-fusion/quickstart.md`.

**Checkpoint**: The pipeline remains usable offline and never pretends learned evidence exists when it does not.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Keep implementation, docs, contracts, and validation artifacts aligned.

- [X] T049 [P] Update the canonical architecture with 007 fusion routing, thresholds, artifacts, observation path, validation project, and fallback behavior in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
- [X] T050 [P] Update runtime setup, checkpoint placement, checkpoint restore validation, and observation/fusion examples in `ml/README.md`.
- [X] T051 [P] Reconcile threshold defaults and routing behavior across `specs/007-randla-geometric-fusion/contracts/runtime-defaults-contract.md`, `specs/007-randla-geometric-fusion/quickstart.md`, `config/pipeline_runtime.yaml`, `PointCloudEngine/Pipeline/PipelineConfig.cs`, `PipelineRunner/Program.cs`, and xUnit tests in `tests/PointCloudPipeline.Tests`.
- [X] T052 Run `dotnet build .\PipelineRunner\PipelineRunner.csproj` from the repository root.
- [X] T053 Run xUnit tests with `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj` from the repository root.
- [X] T054 Run `conda run -n randla-tf1 python -m py_compile ml/randla_official_s3dis_observe.py ml/randla_custom_bridge.py ml/randla_multiblock_room_infer.py ml/randla_phase3_builder.py ml/randla_tf1_restore_probe.py`.
- [X] T055 Run the checkpoint restore command from `specs/007-randla-geometric-fusion/quickstart.md`.
- [ ] T056 Run the worker-on fusion smoke command from `specs/007-randla-geometric-fusion/quickstart.md` and inspect `.tmp/007_fusion_smoke`.
- [ ] T057 Run the worker-off fallback smoke command from `specs/007-randla-geometric-fusion/quickstart.md` and inspect `.tmp/007_fusion_smoke`.
- [X] T058 Confirm `.tmp/`, checkpoint binaries, TensorBoard event logs, the `tmp/randla_official_reference/RandLA-Net` checkout, and generated smoke artifacts are not staged with `git status --short`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup completion and blocks all user stories.
- **User Stories (Phases 3-7)**: Depend on Foundational completion.
- **Polish (Phase 8)**: Depends on the desired user stories being complete.

### User Story Dependencies

- **US1 (P1)**: Can start after Foundational; no dependency on other stories.
- **US2 (P2)**: Can start after Foundational; independent of final fusion but requires scene prediction contract.
- **US3 (P3)**: Depends on US2 evidence shape.
- **US4 (P4)**: Depends on US2 evidence shape and US3 final decision outcomes.
- **US5 (P5)**: Can start after Foundational; integrates with US3/US4 outcome names when available.

### Within Each User Story

- Tests should be written or updated before implementation where practical.
- Models and contracts before services/stages.
- Validation and artifact writing before smoke runs.
- Each story checkpoint should be independently demonstrable.

### Parallel Opportunities

- T003 and T004 can run in parallel after T001.
- T011 and T014 can run in parallel with model/default updates once the test project exists.
- US1 tests T015-T016 can run in parallel with documentation T019-T020.
- US2 tests T023-T024 can run in parallel before aggregator implementation.
- US3 tests T029-T030 can run in parallel before plausibility/fusion implementation.
- US4 tests T036-T037 can run in parallel before artifact writer changes.
- US5 tests T043-T044 can run in parallel before fallback hardening.
- Polish documentation tasks T049-T051 can run in parallel after behavior stabilizes.

---

## Parallel Example: User Story 1

```text
Task: "Add Python compile coverage for ml/randla_official_s3dis_observe.py in tests/ml/test_randla_official_s3dis_observe.py"
Task: "Add observation contract validation for explicit --room-id, explicit --observation-role, summary fields, and annotation-metric isolation in tests/ml/test_randla_official_s3dis_observe.py"
```

## Parallel Example: User Story 4

```text
Task: "Add artifact writer tests for learned evidence, geometry evidence, fusion outcome, thresholds, checkpoint identity, and rejection reason fields in tests/PointCloudPipeline.Tests/IO/SegmentClassificationArtifactWriterTests.cs"
Task: "Add semantic field artifact regression coverage for final label colors after fusion in tests/PointCloudPipeline.Tests/IO/SemanticFieldArtifactWriterTests.cs"
```

---

## Implementation Strategy

### MVP First (US1 Only)

1. Complete Phase 1 and Phase 2.
2. Complete Phase 3 to observe RandLA alone.
3. Validate checkpoint restore, `office_1`, and one configurable second-room observation before trusting fusion work.

### Incremental Delivery

1. Observation baseline: US1.
2. Segment evidence summaries: US2.
3. Trusted final labels: US3.
4. Reviewable artifacts: US4.
5. Offline and invalid-evidence fallback: US5.

### Validation Gates

1. Defaults agree across code, config, CLI examples, tests, contracts, docs, and smoke artifacts.
2. Learned evidence never controls a final label without threshold pass and geometry plausibility pass.
3. Worker-off and invalid learned evidence runs still complete with deterministic labels.
4. Generated `.tmp/`, `tmp/`, checkpoint, and TensorBoard event artifacts stay untracked.

---

## Extension Hooks

**Optional Pre-Hook**: git
Command: `/speckit.git.commit`
Description: Auto-commit before task generation

Prompt: Commit outstanding changes before task generation?
To execute: `/speckit.git.commit`

**Optional Hook**: git
Command: `/speckit.git.commit`
Description: Auto-commit after task generation

Prompt: Commit after task generation?
To execute: `/speckit.git.commit`
