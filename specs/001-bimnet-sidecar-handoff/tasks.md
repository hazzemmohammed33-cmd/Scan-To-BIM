# Tasks: Hybrid Scan-to-BIM Engineering Handoff Review

**Input**: Design documents from `specs/001-bimnet-sidecar-handoff/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: No formal test project exists in the solution. Use build and smoke-test validation tasks from `quickstart.md` unless a later change adds a test project.

**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare shared dependencies and confirm tracked artifact policy before feature work.

- [ ] T001 Add a structured YAML parser dependency to `PointCloudEngine/PointCloudEngine.csproj`.
- [ ] T002 [P] Verify `ml/requirements.txt` keeps required T1 pins for torch, FastAPI, uvicorn, pydantic, numpy, scipy, open3d, and ifcopenshell.
- [ ] T003 [P] Update `.gitignore` so `ml/weights/*` is ignored while `ml/weights/.gitkeep` and `ml/weights/SHA256SUMS` remain trackable.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Runtime configuration and shared sidecar state needed by all stories.

**CRITICAL**: No user story work should begin until this phase is complete.

- [ ] T004 Implement runtime YAML loading types and defaults in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [ ] T005 Implement CLI-over-YAML-over-default precedence in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [ ] T006 Add validation for absolute BIM-Net endpoint URI, confidence threshold, export mode, poll interval, and poll timeout in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [ ] T007 Update configuration summary logging for effective sidecar, threshold, poll, and export settings in `PipelineRunner/Program.cs`.
- [ ] T008 [P] Ensure `config/pipeline_runtime.yaml` matches the runtime options contract in `specs/001-bimnet-sidecar-handoff/contracts/runtime-options.md`.

**Checkpoint**: Effective runtime config can be resolved from defaults, YAML, and CLI before sidecar or pipeline behavior changes are validated.

---

## Phase 3: User Story 1 - Run BIM-Net++ Classification Sidecar (Priority: P1) MVP

**Goal**: The BIM-Net++ sidecar starts, reports model readiness through `/health`, and serves synthetic prediction requests.

**Independent Test**: Start the sidecar manually and verify `GET /health` plus `POST /predict_bimnet` using a synthetic 96 x 96 x 96 all-false grid.

### Implementation for User Story 1

- [ ] T009 [US1] Implement SHA-256 validation against `ml/weights/SHA256SUMS` during sidecar startup in `ml/bimnet_worker.py`.
- [ ] T010 [US1] Change `GET /health` in `ml/bimnet_worker.py` to return `{"status":"ok"}` only when weights are valid and the model is loaded.
- [ ] T011 [US1] Return HTTP 503 from `GET /health` in `ml/bimnet_worker.py` when weights are missing, checksum validation fails, or model loading fails.
- [ ] T012 [US1] Keep `POST /predict_bimnet` validation aligned with `specs/001-bimnet-sidecar-handoff/contracts/bimnet-sidecar.openapi.yaml` in `ml/bimnet_worker.py`.
- [ ] T013 [US1] Update manual sidecar examples to use `--host 127.0.0.1` in `ml/README.md`.
- [ ] T014 [US1] Run the manual sidecar health smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [ ] T015 [US1] Run the synthetic `POST /predict_bimnet` smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.

**Checkpoint**: User Story 1 is complete when `/health` is a truthful readiness gate and synthetic prediction returns `{segment_id, labels, confidences}`.

---

## Phase 4: User Story 2 - Auto-Launch Sidecar Before Pipeline Execution (Priority: P2)

**Goal**: The C# runner auto-launches a local sidecar only when appropriate and waits until it becomes ready.

**Independent Test**: Stop any manual sidecar, run `dotnet run --project PipelineRunner`, and confirm the runner launches a loopback sidecar, polls `/health`, and proceeds when ready.

### Implementation for User Story 2

- [ ] T016 [US2] Change sidecar launch arguments from `--host 0.0.0.0` to `--host 127.0.0.1` in `PipelineRunner/Program.cs`.
- [ ] T017 [US2] Add loopback endpoint detection before auto-launch in `PipelineRunner/Program.cs`.
- [ ] T018 [US2] Skip auto-launch for non-loopback BIM-Net endpoints and log that the endpoint will only be polled in `PipelineRunner/Program.cs`.
- [ ] T019 [US2] Use configured poll interval and timeout values from `PipelineConfig` in `PipelineRunner/Program.cs`.
- [ ] T020 [US2] Prevent duplicate sidecar launch when initial `/health` succeeds in `PipelineRunner/Program.cs`.
- [ ] T021 [US2] Run the runner auto-launch smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.

**Checkpoint**: User Story 2 is complete when the runner can start the local sidecar, wait for readiness, and avoid duplicate launches.

---

## Phase 5: User Story 3 - Continue With Tier-B When Sidecar Is Unavailable (Priority: P3)

**Goal**: Pipeline execution degrades gracefully to Tier-B-only behavior when the sidecar cannot become ready.

**Independent Test**: Run the pipeline with a dead endpoint and confirm it logs a Tier-B-only warning, sets sidecar availability false, and does not crash.

### Implementation for User Story 3

- [ ] T022 [US3] Ensure `PipelineRunner/Program.cs` sets `PipelineContext.SidecarAvailable` to false for failed local launch, failed polling, and unreachable non-loopback endpoint paths.
- [ ] T023 [US3] Ensure Tier-B-only warning text is emitted consistently from `PipelineRunner/Program.cs`.
- [ ] T024 [US3] Ensure Revit and Both export modes log "Phase-2 stub, skipping" without changing IFC behavior in `PipelineRunner/Program.cs`.
- [ ] T025 [US3] Verify `--bimnet-endpoint`, `--conda-env`, `--export-mode`, and `--tier-a-threshold` override YAML values via `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [ ] T026 [US3] Run the dead endpoint fallback smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [ ] T027 [US3] Run `dotnet run --project PipelineRunner -- --export-mode revit` and verify the Phase-2 stub message.

**Checkpoint**: User Story 3 is complete when sidecar failure never crashes startup and unsupported export modes remain parsed stubs.

---

## Phase 6: User Story 4 - Preserve Model Artifact Traceability (Priority: P4)

**Goal**: Model integrity and licensing are clear and reviewable without committing the weights binary.

**Independent Test**: Inspect checksum metadata, license note, and Git status with local weights present.

### Implementation for User Story 4

- [ ] T028 [US4] Recompute SHA-256 for `ml/weights/bim_net_plus_plus_weights.pth` and update `ml/weights/SHA256SUMS` if the digest differs.
- [ ] T029 [US4] Confirm `ml/README.md` documents the non-commercial BIM-Net++ weights license constraint and checksum verification flow.
- [ ] T030 [US4] Run `git status --short --ignored ml/weights` and confirm the weights binary is ignored while `ml/weights/SHA256SUMS` remains tracked.
- [ ] T031 [US4] Verify `ml/bimnet_worker.py` fails readiness when checksum metadata is present and the digest does not match.

**Checkpoint**: User Story 4 is complete when checksum, license, and ignore behavior are all reviewable.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final verification, docs, and consistency checks across all stories.

- [ ] T032 Update mandated pipeline living docs for sidecar behavior, runtime config, CLI flags, export stubs, and artifacts in `real data research/PROJECT_ARCHITECTURE_CURRENT_STATE.md`.
- [ ] T033 Update structural Tier-2/Tier-B intent and fallback notes in `real data research/structural element detection pipeline edits.md`.
- [ ] T034 [P] Update `specs/001-bimnet-sidecar-handoff/quickstart.md` if actual verification commands differ after implementation.
- [ ] T035 Run `dotnet build .\PointCloudPipeline.slnx`.
- [ ] T036 Run full quickstart validation in `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [ ] T037 Review `specs/001-bimnet-sidecar-handoff/contracts/bimnet-sidecar.openapi.yaml` and `specs/001-bimnet-sidecar-handoff/contracts/runtime-options.md` against final behavior.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; can start immediately.
- **Foundational (Phase 2)**: Depends on Setup; blocks user story implementation.
- **US1 (Phase 3)**: Depends on Foundational; establishes sidecar readiness and prediction contract.
- **US2 (Phase 4)**: Depends on Foundational and should be validated after US1 readiness semantics are correct.
- **US3 (Phase 5)**: Depends on Foundational; can be implemented after or alongside US2 if `PipelineRunner/Program.cs` edits are coordinated.
- **US4 (Phase 6)**: Depends on Setup; can run alongside US2/US3 except for `ml/bimnet_worker.py` checksum-readiness coordination with US1.
- **Polish (Phase 7)**: Depends on selected user stories being complete.

### User Story Dependencies

- **US1**: MVP, no dependency on other user stories after Foundational.
- **US2**: Depends on US1's `/health` readiness contract for final validation.
- **US3**: Depends on runtime config and runner sidecar paths; independent from US1 prediction correctness.
- **US4**: Supports US1 readiness validation but can be reviewed independently.

### Parallel Opportunities

- T002 and T003 can run in parallel.
- T008 can run in parallel with T004-T007.
- US4 documentation/checksum tasks can run in parallel with C# runner tasks after checksum behavior is coordinated.
- T034 can run in parallel with T032-T033 after implementation behavior is known.

---

## Parallel Example: User Story 4

```text
Task: "Confirm ml/README.md documents the non-commercial BIM-Net++ weights license constraint and checksum verification flow."
Task: "Run git status --short --ignored ml/weights and confirm the weights binary is ignored while ml/weights/SHA256SUMS remains tracked."
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 and Phase 2.
2. Complete Phase 3.
3. Stop and validate sidecar `/health` and synthetic prediction before touching runner auto-launch behavior.

### Incremental Delivery

1. Deliver US1 sidecar readiness and prediction.
2. Deliver US2 auto-launch for local sidecars.
3. Deliver US3 fallback/export/config behavior.
4. Deliver US4 traceability and final documentation.

### Notes

- `[P]` tasks use different files or can be safely validated independently.
- Coordinate tasks that edit `PipelineRunner/Program.cs` and `ml/bimnet_worker.py` to avoid overlapping changes.
- If the mandated `real data research/` docs are absent, create only those mandated paths and document the new sidecar/runtime behavior there.
