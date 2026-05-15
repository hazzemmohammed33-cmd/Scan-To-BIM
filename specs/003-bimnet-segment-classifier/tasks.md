# Tasks: Tier-A Segment Classification Handoff

**Input**: Design documents from `/specs/003-bimnet-segment-classifier/`
**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: Story validation is required through deterministic build and smoke commands in `specs/003-bimnet-segment-classifier/quickstart.md`.

**Organization**: Tasks are grouped by user story to enable independent implementation and validation of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Include exact file paths in every task

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare branch-local implementation surfaces and runtime configuration for T3.

- [X] T001 Verify current feature documents and task assumptions in specs/003-bimnet-segment-classifier/spec.md
- [X] T002 Review runtime defaults and sidecar options in config/pipeline_runtime.yaml
- [X] T003 [P] Confirm sidecar request/response compatibility in ml/bimnet_worker.py
- [X] T004 [P] Add or refresh T3 execution notes in specs/003-bimnet-segment-classifier/quickstart.md

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core shared implementation required before user-story-specific routing work.

**CRITICAL**: No user story implementation starts before this phase is complete.

- [X] T005 Add Tier-A routing state container and failure counters in PointCloudEngine/Pipeline/PipelineContext.cs
- [X] T006 Add configurable preflight artifact path semantics (configured fail-fast vs unconfigured continue) in PointCloudEngine/Pipeline/PipelineConfig.cs
- [X] T007 [P] Add Tier-A class-id mapping helper contract in PointCloudEngine/Classification/BimNetLabelMapper.cs
- [X] T008 [P] Add HTTP sidecar client abstraction for per-segment prediction in PointCloudEngine/Classification/BimNetSegmentClassifier.cs
- [X] T009 Enforce canonical provenance value constants (`tier_a`, `tier_b`) in PointCloudEngine/Classification/SegmentClassification.cs

**Checkpoint**: Foundation ready - user story implementation can proceed.

---

## Phase 3: User Story 1 - Use Learned Labels When Available (Priority: P1)

**Goal**: Use Tier-A predictions for eligible segments when sidecar is available and confidence is sufficient.

**Independent Test**: Run sidecar-on smoke flow from specs/003-bimnet-segment-classifier/quickstart.md section "Sidecar available path" and verify eligible segments can be emitted from `tier_a`.

### Implementation for User Story 1

- [X] T010 [P] [US1] Implement segment eligibility gate (`point_count >= 64`, non-degenerate geometry) in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T011 [P] [US1] Implement occupancy-grid conversion (96x96x96 boolean grid) for eligible segments in PointCloudEngine/Classification/BimNetSegmentClassifier.cs
- [X] T012 [US1] Implement sidecar call path (`POST /predict_bimnet`) and response parsing in PointCloudEngine/Classification/BimNetSegmentClassifier.cs
- [X] T013 [US1] Implement Tier-A label mapping including door/window/stair -> `Clutter` in PointCloudEngine/Classification/BimNetLabelMapper.cs
- [X] T014 [US1] Integrate accepted Tier-A result routing (`confidence >= 0.75`) into PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T015 [US1] Add sidecar-available story validation command notes and expected outputs in specs/003-bimnet-segment-classifier/quickstart.md

**Checkpoint**: User Story 1 is independently functional and testable.

---

## Phase 4: User Story 2 - Preserve Reliable Fallback Classification (Priority: P2)

**Goal**: Ensure deterministic Tier-B completion when Tier-A is unavailable, uncertain, malformed, or repeatedly failing.

**Independent Test**: Run sidecar-off and timeout smoke flows from specs/003-bimnet-segment-classifier/quickstart.md and verify full completion with Tier-B labels.

### Implementation for User Story 2

- [X] T016 [P] [US2] Implement 5-second per-segment Tier-A timeout handling in PointCloudEngine/Classification/BimNetSegmentClassifier.cs
- [X] T017 [US2] Implement unknown class-id rejection to Tier-B in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T018 [US2] Implement low-confidence (<0.75) Tier-A rejection to Tier-B in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T019 [US2] Implement consecutive Tier-A failure counter and disable-after-3 circuit breaker in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T020 [US2] Apply sidecar-unavailable-at-run-start fallback behavior using runtime sidecar status in PipelineRunner/Program.cs
- [X] T021 [US2] Add fallback validation command notes and expected outputs in specs/003-bimnet-segment-classifier/quickstart.md

**Checkpoint**: User Story 2 is independently functional and testable.

---

## Phase 5: User Story 3 - Keep HVAC Candidates on Tier-B (Priority: P3)

**Goal**: Bypass Tier-A for HVAC-like candidates and classify those segments through Tier-B only.

**Independent Test**: Run classification on HVAC-like candidate segments with sidecar both available and unavailable and verify `tier_b` output for those segments.

### Implementation for User Story 3

- [X] T022 [P] [US3] Implement HVAC-candidate precheck helper based on segment features in PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs
- [X] T023 [US3] Integrate HVAC candidate Tier-A bypass routing in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T024 [US3] Add HVAC bypass scenario validation notes in specs/003-bimnet-segment-classifier/quickstart.md

**Checkpoint**: User Story 3 is independently functional and testable.

---

## Phase 6: User Story 4 - Expose Classification Provenance (Priority: P3)

**Goal**: Emit provenance and confidence metadata in every final classification record.

**Independent Test**: Inspect output records from sidecar-on and sidecar-off runs and verify every record has valid `source` and confidence semantics.

### Implementation for User Story 4

- [X] T025 [P] [US4] Ensure Tier-A final records set `Source=tier_a` and accepted confidence in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T026 [P] [US4] Ensure Tier-B final records set `Source=tier_b` and `Confidence=0` in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T027 [US4] Add provenance summary logging for auditability in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T028 [US4] Document provenance invariants for reviewers in specs/003-bimnet-segment-classifier/contracts/classification-provenance-contract.md

**Checkpoint**: User Story 4 is independently functional and testable.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final consistency, quality gates, and canonical documentation updates.

- [X] T029 [P] Update canonical architecture behavior/config/contracts in plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md
- [X] T030 [P] Align implementation notes and constraints in specs/003-bimnet-segment-classifier/plan.md
- [ ] T031 Run full T3 build and smoke validation checklist from specs/003-bimnet-segment-classifier/quickstart.md
- [X] T032 Confirm generated artifacts remain untracked and disposable per policy in ./.gitignore
- [X] T033 Add explicit Tier-B thresholds loading and config validation task coverage (FR-015) in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs
- [X] T034 Add explicit active-classifier-path verification to ensure PlaceholderSegmentClassifier is not selected (FR-016, SC-006) in specs/003-bimnet-segment-classifier/quickstart.md
- [X] T035 [P] Add runtime/log assertion task for active classifier selection evidence in PipelineRunner/Program.cs

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: No dependencies.
- **Phase 2 (Foundational)**: Depends on Phase 1; blocks all user stories.
- **Phases 3-6 (User Stories)**: Depend on Phase 2 completion.
- **Phase 7 (Polish)**: Depends on completion of targeted user stories.

### User Story Dependencies

- **US1 (P1)**: Starts after Phase 2.
- **US2 (P2)**: Starts after Phase 2; depends logically on US1 wiring points in stage routing.
- **US3 (P3)**: Starts after Phase 2; integrates with same routing surface as US1/US2.
- **US4 (P3)**: Starts after Phase 2; finalizes record semantics for all stories.

### Within Each User Story

- Eligibility/mapping helpers before routing integration.
- Routing integration before story-specific validation updates.
- Provenance invariants validated after all routing rules are in place.

### Parallel Opportunities

- Foundation tasks `T007` and `T008` can run in parallel.
- US1 tasks `T010` and `T011` can run in parallel.
- US2 tasks `T016` and `T017` can run in parallel.
- US4 tasks `T025` and `T026` can run in parallel.
- Polish documentation tasks `T029` and `T030` can run in parallel.

---

## Parallel Example: User Story 1

```bash
Task: "T010 [US1] Implement segment eligibility gate in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs"
Task: "T011 [US1] Implement occupancy-grid conversion in PointCloudEngine/Classification/BimNetSegmentClassifier.cs"
```

## Parallel Example: User Story 2

```bash
Task: "T016 [US2] Implement 5-second timeout handling in PointCloudEngine/Classification/BimNetSegmentClassifier.cs"
Task: "T017 [US2] Implement unknown class-id rejection in PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs"
```

---

## Implementation Strategy

### MVP First (US1)

1. Complete Phase 1 and Phase 2.
2. Deliver Phase 3 (US1) and validate sidecar-on behavior.
3. Stop and verify acceptance for learned-label path.

### Incremental Delivery

1. Add US2 for robust fallback and circuit-breaker behavior.
2. Add US3 HVAC bypass safeguards.
3. Add US4 provenance guarantees.
4. Finish with Phase 7 cross-cutting validation and canonical docs.

### Team Parallelization

1. One engineer handles sidecar client + mapping (`BimNetSegmentClassifier.cs`, `BimNetLabelMapper.cs`).
2. One engineer handles stage routing + provenance (`SegmentClassificationStage.cs`).
3. One engineer handles docs/contracts/quickstart and validation scripts.

---

## Notes

- `[P]` tasks are parallelizable only when they do not edit the same file.
- Keep task commits scoped to one story or one logical slice.
- Preserve deterministic fallback as non-negotiable completion path.
- Ensure canonical architecture doc is updated in the same change when behavior/config/contracts change.





