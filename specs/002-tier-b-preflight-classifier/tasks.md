# Tasks: Tier-B Preflight Classifier

**Input**: Design documents from `specs/002-tier-b-preflight-classifier/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: No formal test project exists in the solution. Use build and deterministic smoke-test validation tasks from `quickstart.md`.

**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel with other marked tasks in the same phase because it touches different files and has no dependency on incomplete tasks.
- **[Story]**: Maps task to the user story in `spec.md`.
- Every task includes an exact file path.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Add shared config surfaces and clarify the repo state before implementation.

- [X] T001 Create default scan-quality thresholds in `config/scan_quality_thresholds.yaml`.
- [X] T002 Create default Tier-B thresholds in `config/tier_b_thresholds.yaml`.
- [X] T003 [P] Review current label contract in `PointCloudEngine/Classification/SegmentLabel.cs` and confirm `HvacCandidate` must be appended without changing existing enum values.
- [X] T004 [P] Review current runner and density-reduction flow in `PipelineRunner/Program.cs` and `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs` to place reduced-cloud persistence before preflight.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Define shared data contracts and geometry fields required by multiple user stories.

**CRITICAL**: No user story work should begin until this phase is complete.

- [X] T005 Add `HvacCandidate` to the end of `PointCloudEngine/Classification/SegmentLabel.cs` without changing existing numeric meanings.
- [X] T006 Add `CentroidZ`, `NormalZ`, `AreaM2`, and `AABBAspectRatio` properties to `PointCloudEngine/Features/SegmentFeatures.cs`.
- [X] T007 Implement finite fallback values for new fields on small or degenerate segments in `PointCloudEngine/Features/PcaFeatureExtractor.cs`.
- [X] T008 Compute `CentroidZ`, `NormalZ`, `AreaM2`, and `AABBAspectRatio` for normal segments in `PointCloudEngine/Features/PcaFeatureExtractor.cs`.
- [X] T009 Update feature CSV headers and rows for the new fields in `PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`.
- [X] T010 Define preflight report and Z-band C# data structures in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T011 Define Tier-B threshold C# data structures and YAML loading behavior in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T012 Run `dotnet build` to verify foundational C# feature and label contract changes compile.

**Checkpoint**: Shared geometry fields, label vocabulary, and C# threshold/report shapes are ready.

---

## Phase 3: User Story 1 - Gate Low-Quality Scans Before Export (Priority: P1) MVP

**Goal**: Persist the Stage 1 reduced cloud, derive Z-bands and scan-quality metrics from that reduced artifact, fail fast on bad scans, and prevent model output after preflight failure.

**Independent Test**: Run preflight on a valid reduced room scan, a sparse scan, an incomplete scan, and a degenerate Z-histogram scan; valid input succeeds with two Z-bands at least 2 meters apart, while invalid inputs exit non-zero with clear errors.

### Implementation for User Story 1

- [X] T013 [US1] Persist the post-density-reduction cloud as a reduced `.xyz` artifact before preflight in `PipelineRunner/Program.cs`.
- [X] T014 [US1] Ensure reduced-cloud persistence uses the existing XYZ writer/format conventions in `PointCloudEngine/IO/XyzFileHandler.cs`.
- [X] T015 [US1] Implement `.xyz` loading and CLI argument parsing in `ml/scan_quality_preflight.py`.
- [X] T016 [US1] Implement scan-quality threshold YAML loading and validation in `ml/scan_quality_preflight.py`.
- [X] T017 [US1] Implement 2 cm Z-histogram smoothing and peak selection in `ml/scan_quality_preflight.py`.
- [X] T018 [US1] Implement FWHM Z-band bracketing with minimum half-band handling in `ml/scan_quality_preflight.py`.
- [X] T019 [US1] Implement hard failure for fewer than two valid peaks or peak centers less than 2 meters apart in `ml/scan_quality_preflight.py`.
- [X] T020 [US1] Implement point-density and degree-of-completeness metrics in `ml/scan_quality_preflight.py`.
- [X] T021 [US1] Write successful `preflight.json` schema version `1.0` output in `ml/scan_quality_preflight.py`.
- [X] T022 [US1] Return non-zero exit codes and clear stderr messages for quality gate failures in `ml/scan_quality_preflight.py`.
- [X] T023 [US1] Invoke `ml/scan_quality_preflight.py` against the reduced `.xyz` artifact before classification/model export in `PipelineRunner/Program.cs`.
- [X] T024 [US1] Abort the runner on non-zero preflight exit before any downstream model output in `PipelineRunner/Program.cs`.
- [X] T025 [US1] Run the valid preflight smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.
- [X] T026 [US1] Run the sparse-cloud failure smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.
- [X] T027 [US1] Run the incomplete-cloud failure smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.
- [X] T028 [US1] Run the degenerate Z-histogram failure smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.

**Checkpoint**: User Story 1 is independently functional and protects the handoff from low-quality scans.

---

## Phase 4: User Story 2 - Classify Core Building Elements Without the Learned Sidecar (Priority: P1)

**Goal**: Replace placeholder classifications with deterministic Tier-B labels using Z-bands, configured thresholds, and segment features.

**Independent Test**: Run classification on a synthetic indoor scan while the learned sidecar is unavailable; output contains at least one `Floor`, one `Ceiling`, one `Wall`, and zero `Unknown` labels.

### Implementation for User Story 2

- [X] T029 [US2] Implement `ZBands` validation and helper methods in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T030 [US2] Implement `TierBThresholds` validation and default values in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T031 [US2] Implement the Floor rule in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T032 [US2] Implement the Ceiling rule in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T033 [US2] Implement the Wall rule in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T034 [US2] Implement the HvacCandidate rule in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T035 [US2] Implement the Clutter fallback rule in `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T036 [US2] Load `preflight.json` and `config/tier_b_thresholds.yaml` for classification in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T037 [US2] Replace `PlaceholderSegmentClassifier` usage with `RuleBasedSegmentClassifier` in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T038 [US2] Log Tier-B classification counts and verify zero `Unknown` labels in `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`.
- [X] T039 [US2] Run `dotnet build` after Tier-B classifier integration.
- [X] T040 [US2] Run the Tier-B classification smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.

**Checkpoint**: User Story 2 is independently functional when the learned sidecar is offline.

---

## Phase 5: User Story 3 - Tune Tier-B Rules From Configuration (Priority: P2)

**Goal**: Make scan-quality and Tier-B thresholds explicit durable tuning surfaces.

**Independent Test**: Change threshold values, rerun representative scans, and verify preflight pass/fail decisions and Tier-B labels reflect the adjusted configuration.

### Implementation for User Story 3

- [X] T041 [US3] Document scan-quality threshold defaults and validation comments in `config/scan_quality_thresholds.yaml`.
- [X] T042 [US3] Document Tier-B threshold defaults and validation comments in `config/tier_b_thresholds.yaml`.
- [X] T043 [US3] Add optional preflight threshold path resolution to `PipelineRunner/Program.cs`.
- [X] T044 [US3] Add optional Tier-B threshold path resolution to `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T045 [US3] Validate missing or malformed scan-quality threshold config errors through `ml/scan_quality_preflight.py`.
- [X] T046 [US3] Validate missing or malformed Tier-B threshold config errors through `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`.
- [X] T047 [US3] Run a threshold-adjustment smoke test using `config/scan_quality_thresholds.yaml`.
- [X] T048 [US3] Run a threshold-adjustment smoke test using `config/tier_b_thresholds.yaml`.

**Checkpoint**: User Story 3 is independently tunable from configuration.

---

## Phase 6: User Story 4 - Enrich Segment Measurements for Review and Classification (Priority: P2)

**Goal**: Ensure new segment measurements are visible, finite, and reusable by classification and downstream handoff artifacts.

**Independent Test**: Extract features for representative horizontal, vertical, elongated, and compact segments and verify finite centroid height, normal orientation, projected area, and aspect ratio values.

### Implementation for User Story 4

- [X] T049 [US4] Verify horizontal-segment feature behavior through feature CSV output in `PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`.
- [X] T050 [US4] Verify vertical-segment feature behavior through feature CSV output in `PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`.
- [X] T051 [US4] Verify degenerate-segment feature behavior through feature CSV output in `PointCloudEngine/IO/SegmentFeatureCsvWriter.cs`.
- [X] T052 [US4] Run the feature CSV inspection smoke test from `specs/002-tier-b-preflight-classifier/quickstart.md`.
- [X] T053 [US4] Confirm downstream feature consumers still compile after field additions in `PointCloudEngine/Features/SegmentFeatures.cs`.
- [X] T054 [US4] Document that future segment handoff serializers must carry the new feature fields in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.

**Checkpoint**: User Story 4 measurements are available and finite for review/classification.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Complete documentation, validation, and cleanup that spans all stories.

- [X] T055 Update architecture/stage/config notes and Tier-2 intent-vs-code notes for T2 in `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
- [X] T056 Confirm legacy docs under `plans/legacy/` are not used as active T2 guidance in `plans/legacy/PROJECT_ARCHITECTURE_CURRENT_STATE.md`.
- [X] T057 [P] Update Python preflight usage notes in `ml/README.md`.
- [X] T058 [P] Update implementation notes in `specs/002-tier-b-preflight-classifier/quickstart.md` if smoke-test commands changed during implementation.
- [X] T059 Run full quickstart validation in `specs/002-tier-b-preflight-classifier/quickstart.md`.
- [X] T060 Run final `dotnet build` from repository root.
- [X] T061 Review `git status --short` and ensure generated `.tmp/` artifacts are not staged.

---

## Phase 8: Traycer Review Remediation

**Purpose**: Address verified post-implementation review findings without changing the clarified fail-fast Z-band decision.

- [X] T062 [US1] Gate `ScanQualityPreflightStage` so structural-only C# runs skip preflight when classification and building-model export are disabled in `PipelineRunner/Program.cs`.
- [X] T063 [US1] Add or verify an early no-op guard for non-handoff runs in `PointCloudEngine/Pipeline/Stages/ScanQualityPreflightStage.cs` if the stage remains in the runner stage list.
- [X] T064 [US1] Run a structural-only smoke test with an invalid `--python-exe` to prove Python/SciPy is not required when classification/export is disabled.
- [X] T065 [US1] Replace XY-column DOC calculation with local 3D voxel-subvolume occupancy percentiles in `ml/scan_quality_preflight.py`.
- [X] T066 [US1] Validate `doc_p50` and `doc_p10` semantics against valid and incomplete generated fixtures in `ml/scan_quality_preflight.py`.
- [X] T067 [US1] Verify degenerate and too-close Z-band cases still exit non-zero and do not synthesize fallback bands in `ml/scan_quality_preflight.py`.
- [X] T068 [US1] Update DOC wording and no-fallback wording in `config/scan_quality_thresholds.yaml`, `ml/README.md`, and `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
- [X] T069 [US2] Re-run Tier-B classification smoke test to verify `RuleBasedSegmentClassifier.LoadPreflightReport()` accepts the updated DOC-bearing report.
- [X] T070 Run `dotnet build` from repository root after remediation changes.
- [X] T071 Run `speckit-analyze` after remediation task updates and confirm no high-severity artifact inconsistencies remain.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 Setup**: No dependencies.
- **Phase 2 Foundational**: Depends on Phase 1; blocks all user stories.
- **Phase 3 US1**: Depends on Phase 2; MVP scope.
- **Phase 4 US2**: Depends on Phase 2 and needs a successful preflight artifact from US1 for full runner validation.
- **Phase 5 US3**: Depends on US1 for scan-quality config validation and US2 for Tier-B config validation.
- **Phase 6 US4**: Depends on Phase 2; can run after feature extraction changes are present and can proceed in parallel with US1/US2 smoke work.
- **Phase 7 Polish**: Depends on the desired user stories being complete.
- **Phase 8 Traycer Review Remediation**: Depends on the initial T2 implementation and clarified review decisions.

### User Story Dependencies

- **US1 (P1)**: MVP; can be tested independently after foundational geometry/data-contract setup.
- **US2 (P1)**: Needs foundational feature fields and label contract; full pipeline validation benefits from US1 preflight output.
- **US3 (P2)**: Depends on US1 and US2 because it tunes their thresholds.
- **US4 (P2)**: Depends on foundational feature extraction changes; supports US2 but remains independently inspectable through CSV output.

### Parallel Opportunities

- T003 and T004 can run in parallel during setup.
- US1 Python tasks T015-T022 are mostly isolated from runner integration T013-T014 and T023-T024 until final validation.
- US2 rule tasks T031-T035 can be split after T029-T030.
- US3 documentation/config comments T041-T042 can run in parallel.
- Polish documentation tasks T057-T058 can run in parallel with canonical-doc updates T055-T056 after behavior stabilizes.
- T062/T063 and T065 can proceed in parallel because runner gating and Python DOC changes touch different files; T069/T070 depend on both.

---

## Parallel Example: User Story 1

```text
Task: "Implement .xyz loading and CLI argument parsing in ml/scan_quality_preflight.py"
Task: "Persist the post-density-reduction cloud as a reduced .xyz artifact before preflight in PipelineRunner/Program.cs"
```

After those land, finish metrics/Z-band logic and runner abort behavior, then run the four smoke tests.

---

## Parallel Example: User Story 2

```text
Task: "Implement the Floor rule in PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs"
Task: "Implement the Ceiling rule in PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs"
Task: "Implement the Wall rule in PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs"
Task: "Implement the HvacCandidate rule in PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs"
```

These rule tasks can be split once `ZBands` and `TierBThresholds` validation exist.

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 and Phase 2.
2. Complete Phase 3 User Story 1.
3. Stop and validate valid, sparse, incomplete, and degenerate preflight behavior.
4. Confirm runner aborts before model output when preflight fails.

### Incremental Delivery

1. Ship US1 to protect the pipeline with preflight.
2. Ship US2 to replace `Unknown` placeholder output with Tier-B labels.
3. Ship US3 to make tuning safe and durable.
4. Ship US4 verification and feature visibility.
5. Finish canonical docs and full quickstart validation.

### Validation Gates

- Preflight valid scan exits `0` and writes `preflight.json`.
- Sparse scan exits non-zero.
- Incomplete scan exits non-zero.
- DOC uses local 3D voxel-subvolume occupancy percentiles, not XY-column vertical-span ratios.
- Degenerate or too-close Z peaks exit non-zero.
- Structural-only C# runs skip preflight and do not require Python/SciPy.
- `dotnet build` succeeds.
- Tier-B labels include `Floor`, `Ceiling`, and `Wall` on a synthetic indoor scan.
- Tier-B leaves zero `Unknown` labels.
- Feature CSV includes finite `centroid_z`, `normal_z`, `area_m2`, and `aabb_aspect_ratio` values.

---

## Notes

- The current code has `SegmentLabel.Pipe` and `SegmentLabel.Duct`, but T2 requires `HvacCandidate` before later HVAC fitting assigns final pipe/duct semantics.
- Do not stage `.tmp/` artifacts created during smoke tests.
- Keep the pre-existing untracked architecture document separate unless intentionally adding it to this feature.
