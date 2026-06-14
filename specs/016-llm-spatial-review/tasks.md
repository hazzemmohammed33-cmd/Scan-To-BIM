# Tasks: LLM Spatial Context & Autonomous Review Pass

**Input**: Design documents from `specs/016-llm-spatial-review/`  
**Prerequisites**: plan.md ✓, spec.md ✓, research.md ✓, data-model.md ✓, quickstart.md ✓

**Scope**: All 11 tasks modify `ml/ollama_revit_sidecar.py` (5 code changes) or docs (1 update). No C# changes. No new files.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (no dependency on incomplete tasks in the same phase)
- **[Story]**: Maps to user story from spec.md (US1/US2/US3)

---

## Phase 1: Setup (Baseline Verification)

**Purpose**: Confirm the current sidecar state before any edits.

- [x] T001 Verify sidecar starts cleanly with `uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765` and `/health` returns 200, noting current `DEFAULT_MAX_OUTPUT_TOKENS` value in `ml/ollama_revit_sidecar.py`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Token budget and timeout constants — must be in place before any user story work.

**⚠️ CRITICAL**: Phases 3–5 depend on these constants existing.

- [x] T002 [P] Raise `DEFAULT_MAX_OUTPUT_TOKENS` from `2048` to `8192` in `ml/ollama_revit_sidecar.py`
- [x] T003 [P] Add `PLANNING_TIMEOUT_SECONDS = 60` constant adjacent to `DEFAULT_MAX_OUTPUT_TOKENS` in `ml/ollama_revit_sidecar.py`

**Checkpoint**: Both constants in place — user story phases can proceed.

---

## Phase 3: User Story 3 — Full Candidate Set Without Truncation (Priority: P1) 🎯 MVP

**Goal**: Fix the correctness bug where the LLM response is silently truncated for rooms with >17 candidates, leaving the plan in an invalid state.

**Independent Test**: POST a 40-candidate compact handoff to `/ai/plan-from-compact`; response is valid JSON and `plan.actions` count equals the number of non-strong candidates.

- [x] T004 [US3] Apply `PLANNING_TIMEOUT_SECONDS` as the HTTP timeout for the Ollama request inside `_request_ollama_decisions` in `ml/ollama_revit_sidecar.py` (overrides the global `DEFAULT_OLLAMA_TIMEOUT_SECONDS = 300` for the planning path only)
- [x] T005 [US3] Add post-parse completeness check in the planning response handler in `ml/ollama_revit_sidecar.py`: after parsing LLM decisions, compare input candidate IDs against output decision `source_ids`; inject `{"action": "review", "source_ids": [...], "confidence": 0.0, "reason": "llm_decision_missing"}` for any candidate with no matching decision

**Checkpoint**: Truncation bug fixed and completeness guaranteed — US3 acceptance criteria met.

---

## Phase 4: User Story 2 — Spatial Signals in LLM Input (Priority: P2)

**Goal**: Expose existing scalar signals from the compact handoff to the LLM so it has context beyond category/confidence.

**Independent Test**: Add a temporary `print(candidate_summary)` to `_model_handoff_view`; submit a handoff and confirm each summary includes `point_count`, `area_m2`, `classification_source`, and `approximate_dimension_m` (or `null`).

- [x] T006 [US2] Extend `_model_handoff_view` in `ml/ollama_revit_sidecar.py` to read `evidence.point_count`, `evidence.area_m2`, and `evidence.source` from each candidate dict (using `.get()` with `None` default) and include them as `point_count`, `area_m2`, and `classification_source` in the returned summary
- [x] T007 [US2] Extend `_model_handoff_view` in `ml/ollama_revit_sidecar.py` to compute `approximate_dimension_m`: read `geometry_for_revit.length_m` when category is `"Wall"`, `geometry_for_revit.area_m2` when category is `"Floor"` or `"Ceiling"`, and `None` otherwise; include as `approximate_dimension_m` in the summary

**Checkpoint**: Spatial signals flowing to LLM — US2 acceptance criteria met.

---

## Phase 5: User Story 1 — Reduced Human Review Queue (Priority: P1)

**Goal**: Instruct the LLM how to use the new spatial signals to route candidates autonomously, reducing the human review queue from 20–30 items to ≤7.

**Independent Test**: Process a room scan end-to-end; verify that the resulting `*_ai_revit_action_plan.json` contains ≤7 `"action": "review"` entries and all `create_*` entries carry non-empty `reason` and `confidence > 0`.

- [x] T008 [US1] Update `_ollama_plan_payload` in `ml/ollama_revit_sidecar.py`: add prompt instructions describing the 4 new spatial fields, dimension sanity-check thresholds (Wall `approximate_dimension_m < 0.5` → `review`/`ignore`; Floor/Ceiling `approximate_dimension_m < 0.5` → `review`/`ignore`), and null-scalar note ("candidates with null spatial fields lack geometric evidence — use confidence as the primary signal and prefer `review` when confidence < 0.8")

**Checkpoint**: All three user stories complete — end-to-end behavior matches spec acceptance criteria.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [x] T009 [P] Update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`: document extended `_model_handoff_view` candidate summary fields (`point_count`, `area_m2`, `classification_source`, `approximate_dimension_m`), updated `DEFAULT_MAX_OUTPUT_TOKENS = 8192`, and autonomous review pass behavior
- [x] T010 Run quickstart.md smoke tests: start sidecar, verify `/health`, submit 40-candidate handoff and confirm complete JSON response, verify action plan has `reason` and `confidence` on all `create_*` actions
- [x] T011 Confirm `.tmp/` and generated smoke-test artifacts are not staged before committing

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Phase 1 — BLOCKS Phases 3–5
- **US3 (Phase 3)**: Depends on Phase 2 (needs `PLANNING_TIMEOUT_SECONDS`)
- **US2 (Phase 4)**: Depends on Phase 2; independent of Phase 3
- **US1 (Phase 5)**: Depends on Phase 4 (spatial signals must exist to write prompt about them)
- **Polish (Phase 6)**: Depends on Phases 3–5 all complete

### User Story Dependencies

- **US3** and **US2** can start simultaneously after Phase 2 completes
- **US1** must wait for **US2** (prompt can't reference signals that aren't in the view yet)

### Within Each Phase

- T002 and T003 are [P] (different constant declarations, same file different lines)
- T006 and T007 are sequential (both extend `_model_handoff_view` — edit the same function)
- T009 is [P] with T010/T011 (doc edit vs. runtime validation vs. git check)

---

## Parallel Example: Foundational Phase

```text
# These two constant additions can be done in one edit or two passes:
T002: DEFAULT_MAX_OUTPUT_TOKENS = 8192
T003: PLANNING_TIMEOUT_SECONDS = 60
```

## Parallel Example: After Phase 2 Complete

```text
# US3 and US2 can be worked in parallel once constants exist:
Developer A: T004 → T005 (timeout + completeness validation)
Developer B: T006 → T007 (extend _model_handoff_view)
```

---

## Implementation Strategy

### MVP First (US3 Only — Correctness Fix)

1. Phase 1: Setup verification
2. Phase 2: Token budget + timeout constants
3. Phase 3 (US3): Timeout enforcement + completeness validation
4. **STOP and VALIDATE**: Submit 40-candidate handoff, confirm complete JSON response
5. Ship as a hotfix — this alone eliminates the truncation correctness bug

### Full Feature (All Stories)

1. MVP above
2. Phase 4 (US2): Extend `_model_handoff_view` with spatial signals
3. Phase 5 (US1): Update prompt with spatial guidance
4. **VALIDATE**: End-to-end room scan — confirm ≤7 review items
5. Phase 6: Doc update + smoke tests + git hygiene check

---

## Task Summary

| Phase | Tasks | Story | Notes |
|-------|-------|-------|-------|
| 1 Setup | T001 | — | Baseline verification |
| 2 Foundational | T002, T003 | — | Constants, [P] |
| 3 US3 P1 🎯 | T004, T005 | US3 | Correctness bug fix |
| 4 US2 P2 | T006, T007 | US2 | Spatial signals |
| 5 US1 P1 | T008 | US1 | Prompt update |
| 6 Polish | T009, T010, T011 | — | Doc + validation |

**Total**: 11 tasks | **MVP**: T001–T005 (5 tasks) | **Parallel opportunities**: T002‖T003, T004‖T006

---

## Phase 7: Corrective Implementation After Acceptance Audit

- [x] T012 Deterministically ignore candidates below documented spatial thresholds, retain plausible openings/unsupported categories for review, and batch remaining model-visible candidates in groups of at most 8 under one shared 60-second deadline in `ml/ollama_revit_sidecar.py`
- [x] T013 Recover fenced or wrapped decision-only JSON, preserve valid per-action decisions, and retry omitted/invalid batch candidates individually within the shared deadline in `ml/ollama_revit_sidecar.py`
- [x] T014 Route timeout, invalid, truncated, missing, or unknown-source decisions to per-candidate recovery or `review` without discarding successful decisions in `ml/ollama_revit_sidecar.py`
- [x] T015 Replace the blanket non-strong create downgrade with deterministic category, geometry, and confidence approval gates in `ml/ollama_revit_sidecar.py`
- [x] T016 Add focused regression coverage for batching, timeout fallback, JSON recovery, spatial signals, and guarded autonomous creates in `tests/ml/test_ollama_revit_sidecar.py`
- [x] T017 Reconcile the canonical architecture, active spec, plan, and quickstart with the corrected runtime behavior

## Phase 8: Real Revit Review Queue and Runtime Reproducibility

- [x] T018 Add a normalized blocking-review queue API with source identity, action-ID decisions, and non-blocking diagnostics.
- [x] T019 Persist reviewed normalized plans through the bounded review editor and regenerate the reviewed execution preview.
- [x] T020 Switch the Studio main counter to normalized pending approvals and retain classifier uncertainty in a collapsed diagnostics editor.
- [x] T021 Use `gemma4:12b-it-qat` as the primary planner with `qwen3:8b` runtime fallback, publish model/Python/module/source identity in sidecar health, and add safe repo-owned service restart validation.
- [x] T022 Rebuild `.venv` on Python 3.11 with pinned compatible dependencies and surface deterministic fallback mode in job status.
- [x] T023 Validate the exact `office_1` scan artifacts: 3 blocking approvals, 30 classifier diagnostics, and 19 non-blocking topology diagnostics.
