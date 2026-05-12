# Tasks: Hybrid Scan-to-BIM Engineering Handoff Review

**Input**: Design documents from `specs/001-bimnet-sidecar-handoff/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: No formal test project exists in the solution. Use build and smoke-test validation tasks from `quickstart.md` unless a later change adds a test project.

**Organization**: Tasks are grouped by user story so each story can be implemented and validated independently.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare shared dependencies and confirm tracked artifact policy before feature work.

- [X] T001 Add `YamlDotNet` package reference to `PointCloudEngine/PointCloudEngine.csproj`.
- [X] T002 [P] Verify `ml/requirements.txt` keeps required T1 pins for torch, FastAPI, uvicorn, pydantic, numpy, scipy, open3d, and ifcopenshell.
- [X] T003 [P] Update `.gitignore` so `ml/weights/*` is ignored while `ml/weights/.gitkeep` and `ml/weights/SHA256SUMS` remain trackable.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Runtime configuration and shared sidecar state needed by all stories.

**CRITICAL**: No user story work should begin until this phase is complete.

- [X] T004 Implement runtime YAML loading types and built-in defaults in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T005 Implement CLI-over-YAML-over-default precedence in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T006 Add validation for absolute BIM-Net endpoint URI, confidence threshold, export mode, poll interval, and poll timeout in `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T007 Ensure `PipelineContext.SidecarAvailable` remains observed runtime state, not a YAML/CLI input, in `PointCloudEngine/Pipeline/PipelineContext.cs`.
- [X] T008 Update configuration summary logging for effective sidecar, threshold, poll, and export settings in `PipelineRunner/Program.cs`.
- [X] T009 [P] Ensure `config/pipeline_runtime.yaml` matches `specs/001-bimnet-sidecar-handoff/contracts/runtime-options.md`.

**Checkpoint**: Effective runtime config can be resolved from defaults, YAML, and CLI before sidecar or pipeline behavior changes are validated.

---

## Phase 3: User Story 1 - Run BIM-Net++ Classification Sidecar (Priority: P1) MVP

**Goal**: The BIM-Net++ sidecar starts, reports model readiness through `/health`, and serves synthetic prediction requests.

**Independent Test**: Start the sidecar manually and verify `GET /health` plus `POST /predict_bimnet` using a synthetic 96 x 96 x 96 all-false grid.

### Implementation for User Story 1

- [X] T010 [US1] Implement SHA-256 validation against `ml/weights/SHA256SUMS` during sidecar startup in `ml/bimnet_worker.py`.
- [X] T011 [US1] Change `GET /health` in `ml/bimnet_worker.py` to return `{"status":"ok"}` only when weights are valid and the model is loaded.
- [X] T012 [US1] Return HTTP 503 from `GET /health` in `ml/bimnet_worker.py` when weights are missing, checksum validation fails, or model loading fails.
- [X] T013 [US1] Keep `POST /predict_bimnet` validation aligned with `specs/001-bimnet-sidecar-handoff/contracts/bimnet-sidecar.openapi.yaml` in `ml/bimnet_worker.py`.
- [X] T014 [US1] Update manual sidecar examples to use `--host 127.0.0.1` in `ml/README.md`.
- [X] T015 [US1] Run the manual sidecar health smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [X] T016 [US1] Run the synthetic `POST /predict_bimnet` smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.

**Checkpoint**: User Story 1 is complete when `/health` is a truthful readiness gate and synthetic prediction returns `{segment_id, labels, confidences}`.

---

## Phase 4: User Story 2 - Auto-Launch Sidecar Before Pipeline Execution (Priority: P2)

**Goal**: The C# runner auto-launches a local sidecar only when appropriate and waits until it becomes ready.

**Independent Test**: Stop any manual sidecar, run `dotnet run --project PipelineRunner`, and confirm the runner launches a loopback sidecar, polls `/health`, and proceeds when ready.

### Implementation for User Story 2

- [X] T017 [US2] Change sidecar launch arguments from `--host 0.0.0.0` to `--host 127.0.0.1` in `PipelineRunner/Program.cs`.
- [X] T018 [US2] Add loopback endpoint detection before auto-launch in `PipelineRunner/Program.cs`.
- [X] T019 [US2] Skip auto-launch for non-loopback BIM-Net endpoints and log that the endpoint will only be polled in `PipelineRunner/Program.cs`.
- [X] T020 [US2] Use configured poll interval and timeout values from `PipelineConfig` in `PipelineRunner/Program.cs`.
- [X] T021 [US2] Prevent duplicate sidecar launch when initial `/health` succeeds in `PipelineRunner/Program.cs`.
- [X] T022 [US2] Run the runner auto-launch smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [X] T023 [US2] Verify the auto-launched sidecar bind command uses `--host 127.0.0.1` and not `--host 0.0.0.0` in `PipelineRunner/Program.cs`.

**Checkpoint**: User Story 2 is complete when the runner can start the local sidecar, wait for readiness, avoid duplicate launches, and never bind auto-launched sidecars to non-loopback interfaces.

---

## Phase 5: User Story 3 - Continue With Tier-B When Sidecar Is Unavailable (Priority: P3)

**Goal**: Pipeline execution degrades gracefully to Tier-B-only behavior when the sidecar cannot become ready.

**Independent Test**: Run the pipeline with a dead endpoint and confirm it logs a Tier-B-only warning, sets sidecar availability false, and does not crash.

### Implementation for User Story 3

- [X] T024 [US3] Ensure `PipelineRunner/Program.cs` sets `PipelineContext.SidecarAvailable` to false for failed local launch, failed polling, and unreachable non-loopback endpoint paths.
- [X] T025 [US3] Ensure Tier-B-only warning text is emitted consistently from `PipelineRunner/Program.cs`.
- [X] T026 [US3] Ensure Revit and Both export modes log "Phase-2 stub, skipping" without changing IFC behavior in `PipelineRunner/Program.cs`.
- [X] T027 [US3] Verify `--bimnet-endpoint`, `--conda-env`, `--export-mode`, and `--tier-a-threshold` override YAML values via `PointCloudEngine/Pipeline/PipelineConfig.cs`.
- [X] T028 [US3] Run the dead endpoint fallback smoke test from `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [X] T029 [US3] Run `dotnet run --project PipelineRunner -- --export-mode revit` and verify the Phase-2 stub message.

**Checkpoint**: User Story 3 is complete when sidecar failure never crashes startup and unsupported export modes remain parsed stubs.

---

## Phase 6: User Story 4 - Preserve Model Artifact Traceability (Priority: P4)

**Goal**: Model integrity and licensing are clear and reviewable without committing the weights binary.

**Independent Test**: Inspect checksum metadata, license note, and Git status with local weights present.

### Implementation for User Story 4

- [X] T030 [US4] Recompute SHA-256 for `ml/weights/bim_net_plus_plus_weights.pth` and update `ml/weights/SHA256SUMS` if the digest differs.
- [X] T031 [US4] Confirm `ml/README.md` documents the non-commercial BIM-Net++ weights license constraint and checksum verification flow.
- [X] T032 [US4] Run `git status --short --ignored ml/weights` and confirm the weights binary is ignored while `ml/weights/SHA256SUMS` remains tracked.
- [X] T033 [US4] Verify `ml/bimnet_worker.py` fails readiness when checksum metadata is present and the digest does not match.

**Checkpoint**: User Story 4 is complete when checksum, license, and ignore behavior are all reviewable.

---

## Phase 7: Scope Guardrails & Polish

**Purpose**: Final verification, docs, and consistency checks across all stories.

- [X] T034 Confirm no C# `ISegmentClassifier` HTTP adapter or caller-side segment-to-voxel conversion was added for T1 in `PointCloudEngine/Classification/ISegmentClassifier.cs`.
- [X] T035 Confirm sidecar availability is reported only as readiness for later Tier-A integration in `PipelineRunner/Program.cs`.
- [X] T036 Create or update only the mandated architecture doc at `real data research/PROJECT_ARCHITECTURE_CURRENT_STATE.md`.
- [X] T037 Create or update only the mandated structural pipeline doc at `real data research/structural element detection pipeline edits.md`.
- [X] T038 [P] Update `specs/001-bimnet-sidecar-handoff/quickstart.md` if actual verification commands differ after implementation.
- [X] T039 Run `dotnet build .\PointCloudPipeline.slnx`.
- [X] T040 Run full quickstart validation in `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [X] T041 Review `specs/001-bimnet-sidecar-handoff/contracts/bimnet-sidecar.openapi.yaml` and `specs/001-bimnet-sidecar-handoff/contracts/runtime-options.md` against final behavior.

---

## Phase 8: Sidecar Runtime Requirements Split

**Purpose**: Preserve the original handoff dependency pins while giving the BIM-Net++ sidecar a reproducible Windows Python 3.11 runtime file.

- [X] T042 Add tested sidecar runtime dependency file at `ml/requirements-sidecar.txt`.
- [X] T043 Update sidecar setup documentation to use `ml/requirements-sidecar.txt` in `ml/README.md`.
- [X] T044 Update quickstart sidecar environment setup to use `ml/requirements-sidecar.txt` in `specs/001-bimnet-sidecar-handoff/quickstart.md`.
- [X] T045 Confirm `ml/requirements.txt` remains the original handoff pin file with `ifcopenshell==0.7.0`.
- [X] T046 Verify `conda run -n scan2bim python -m pip install -r ml\requirements-sidecar.txt` succeeds.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; can start immediately.
- **Foundational (Phase 2)**: Depends on Setup; blocks user story implementation.
- **US1 (Phase 3)**: Depends on Foundational; establishes sidecar readiness and prediction contract.
- **US2 (Phase 4)**: Depends on Foundational and should be validated after US1 readiness semantics are correct.
- **US3 (Phase 5)**: Depends on Foundational; can be implemented after or alongside US2 if `PipelineRunner/Program.cs` edits are coordinated.
- **US4 (Phase 6)**: Depends on Setup; can run alongside US2/US3 except for `ml/bimnet_worker.py` checksum-readiness coordination with US1.
- **Scope/Polish (Phase 7)**: Depends on selected user stories being complete.
- **Sidecar Runtime Requirements Split (Phase 8)**: Depends on US1 sidecar validation and preserves the executable environment setup discovered during implementation.

### User Story Dependencies

- **US1**: MVP, no dependency on other user stories after Foundational.
- **US2**: Depends on US1's `/health` readiness contract for final validation.
- **US3**: Depends on runtime config and runner sidecar paths; independent from US1 prediction correctness.
- **US4**: Supports US1 readiness validation but can be reviewed independently.

### Parallel Opportunities

- T002 and T003 can run in parallel.
- T009 can run in parallel with T004-T008.
- US4 documentation/checksum tasks can run in parallel with C# runner tasks after checksum behavior is coordinated.
- T038 can run in parallel with T036-T037 after implementation behavior is known.
- T042-T045 touch independent documentation/dependency files and can be reviewed together after US1 validation.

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
4. Deliver US4 traceability.
5. Deliver scope guardrails and mandated docs.

### Notes

- `[P]` tasks use different files or can be safely validated independently.
- Coordinate tasks that edit `PipelineRunner/Program.cs` and `ml/bimnet_worker.py` to avoid overlapping changes.
- If `real data research/` remains absent, create only the two mandated docs named in T036 and T037.
- Do not add C# `ISegmentClassifier` HTTP adapter wiring or caller-side voxelization in T1.
- Keep `ml/requirements.txt` as the original handoff pin file; use `ml/requirements-sidecar.txt` for tested sidecar environment creation.
