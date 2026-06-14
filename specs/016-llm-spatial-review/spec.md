# Feature Specification: LLM Spatial Context & Autonomous Review Pass

**Feature Branch**: `016-llm-spatial-review`  
**Created**: 2026-06-13  
**Status**: Draft  
**Input**: User description: "LLM review pass with spatial context and fixed max_tokens — allow the LLM to handle sub-threshold element review autonomously instead of requiring user to review 20-30 items per room."

## User Scenarios & Testing *(mandatory)*

### User Story 1 — Room Processed Without Manual Review Bottleneck (Priority: P1)

A BIM technician uploads a room scan and triggers processing. Today they face a review queue of 20-30 elements before anything can be drawn in Revit. After this feature, the LLM handles the review pass autonomously for elements it can confidently decide on, and the technician only sees a small set of genuinely ambiguous items (target: 3-7 per room).

**Why this priority**: The review bottleneck is the primary friction in the daily workflow. Eliminating it for confident elements directly reduces per-room processing time.

**Independent Test**: Upload a room scan, trigger processing, and confirm the resulting review queue contains only elements flagged as ambiguous — not all sub-threshold elements.

**Acceptance Scenarios**:

1. **Given** a processed room with 25 sub-threshold candidates, **When** the LLM review pass runs, **Then** candidates the LLM decides on with high confidence are auto-resolved and only genuinely ambiguous ones surface to the user.
2. **Given** a candidate the LLM marks `review`, **When** the user opens the review UI, **Then** the candidate appears with the LLM's stated reason for deferring.
3. **Given** a room where all candidates are unambiguous, **When** the LLM review pass completes, **Then** zero items appear in the human review queue and the plan is immediately draw-eligible.

---

### User Story 2 — LLM Makes Better Decisions Using Spatial Signals (Priority: P2)

The LLM currently receives only category label, confidence score, and whether geometry is executable. It has no way to detect obviously spurious elements (e.g., a "wall" that is 0.3m long) or to distinguish a well-sampled surface from a sparse one. After this feature, the LLM receives additional non-geometric scalar signals that let it flag or downgrade suspicious candidates without touching any coordinates.

**Why this priority**: Spatial signals directly improve the quality of LLM decisions — fewer false approvals and fewer unnecessary review deferrals.

**Independent Test**: Submit a candidate set containing one obviously undersized wall (< 0.5m) alongside normal candidates. Confirm the LLM routes the undersized one to `ignore` or `review` rather than `create_wall`.

**Acceptance Scenarios**:

1. **Given** a wall candidate with an approximate length under 0.5 m, **When** the LLM review pass runs, **Then** the candidate is routed to `review` or `ignore`, not `create_wall`.
2. **Given** a floor candidate with very low point coverage, **When** the LLM review pass runs, **Then** the candidate's low coverage is reflected in the LLM's reasoning.
3. **Given** a candidate whose geometry was inferred rather than directly detected, **When** the LLM review pass runs, **Then** the LLM treats it with lower confidence than a directly detected equivalent.

---

### User Story 3 — Full Candidate Set Processed Without Truncation (Priority: P1)

Rooms typically produce 25-40 sub-threshold candidates. The current output token limit causes the LLM response to be silently truncated mid-JSON when candidate count is high, producing an invalid plan. After this feature, the token limit is sized to accommodate the realistic maximum candidate count for a single room without truncation.

**Why this priority**: Truncation is a correctness bug — it silently corrupts the action plan. This must be fixed before the review pass feature is useful.

**Independent Test**: Submit a candidate set of 40 elements and confirm the LLM returns a complete, valid JSON response covering all 40.

**Acceptance Scenarios**:

1. **Given** a room with 40 sub-threshold candidates, **When** the LLM review pass runs, **Then** the response JSON is complete and passes schema validation.
2. **Given** the LLM response, **When** it is parsed, **Then** every input candidate has a corresponding decision in the output — no candidates are silently dropped.
3. **Given** a truncation event in previous runs, **When** the same scan is reprocessed after the fix, **Then** the plan is complete and draw-eligible.

---

### Edge Cases

- What happens when the LLM review pass exceeds the 60-second timeout mid-response? (All unresolved candidates fall back to `review`.)
- What happens when the LLM returns a decision for an unknown `source_id` not in the candidate set? (The invalid source is discarded, only the affected candidate is retried or routed to `review`, and valid decisions are preserved.)
- What happens when the LLM response is valid JSON but missing decisions for some candidates?
- How does the system handle a room where all candidates have geometry flagged as inferred (no directly detected geometry)?
- What happens if spatial scalar values are unavailable for a candidate (e.g., point count not computed)?

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The LLM planning input MUST include the following scalar signals per candidate, in addition to current fields: approximate dimension (length for walls, area for floors/ceilings), point count, the pipeline-provided classification source (including `randla`, `tier_b`, `fusion`, `geometry`, or `unclassified`), and a flag indicating whether geometry was inferred rather than directly detected.
- **FR-002**: The LLM output token budget MUST be set to **8,192 tokens**, providing sufficient headroom to cover 40 candidates (~120 tokens per decision) with ~60% headroom for verbose reasons and JSON envelope overhead.
- **FR-003**: The LLM review pass MUST produce a decision (`create_*`, `review`, or `ignore`) for every candidate in the input — no candidate may be silently omitted from the output.
- **FR-004**: Candidates for which spatial scalar data is unavailable MUST still be included in the LLM input with missing fields set to null. The LLM prompt MUST explicitly note when a candidate has no spatial scalars available, so the model can factor in the missing context rather than treating silence as normal coverage.
- **FR-005**: The system MUST validate LLM output completeness after the review pass; if any input candidate lacks a corresponding output decision, the missing ones MUST be routed to `review` rather than silently dropped.
- **FR-006**: The LLM prompt MUST instruct the model to use approximate dimension signals as a sanity check — flagging candidates below minimum plausible thresholds for their category.
- **FR-007**: The spatial scalar fields MUST NOT include coordinates, centerlines, profiles, or any geometry that grants the LLM influence over Revit parameter values.
- **FR-008**: The existing deterministic strong-candidate bypass (candidates already classified as `strong_wall_candidate`, etc.) MUST remain unaffected by this change.
- **FR-009**: Every action the LLM auto-approves (routes to `create_*` without human intervention) MUST be tagged in the action plan JSON with the LLM's reason string and confidence score, so decisions are auditable after the fact without UI changes.
- **FR-010**: The LLM review pass MUST enforce a 60-second timeout. If the timeout is breached, all candidates that did not receive a decision MUST be routed to `review` — the plan must never be left in a partial or unresolvable state.

### Key Entities

- **Candidate Summary** (LLM input unit): The stripped view of a pipeline candidate sent to the LLM — currently category/confidence/rule_status/source_ids/has_executable_geometry; extended by this feature with dimension scalar, point count, classification source, and geometry inferred flag.
- **LLM Review Decision**: The LLM's per-candidate output of action type + confidence + reason string.
- **Review Queue**: The set of candidates surfaced to the human user after the LLM review pass — should contain only items the LLM explicitly routed to `review`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: The normalized Revit blocking-approval queue contains 7 or fewer items for a typical room. Low-confidence classifier rows, LLM deferrals resolved by topology, and read-only topology diagnostics are measured separately and MUST NOT inflate this queue.
- **SC-002**: LLM response is complete and passes schema validation for rooms with up to 40 sub-threshold candidates at an 8,192-token output budget, with zero truncation failures.
- **SC-003**: Every input candidate has a corresponding output decision — 0% silent omission rate.
- **SC-004**: Decisions on candidates with approximate dimension below minimum plausible threshold (e.g., wall < 0.5m, floor < 0.5m²) route to `review` or `ignore` in at least 90% of cases.
- **SC-005**: No regression in strong-candidate auto-approval rate — deterministic bypasses remain 100% effective.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: `ollama_revit_sidecar.py` owns the LLM interaction. The spatial scalar fields must be derived and attached by the deterministic C# pipeline before the handoff JSON is written — the sidecar reads them as inputs, never computes geometry itself.
- **Handoff contracts**: The `_model_handoff_view` schema in `ollama_revit_sidecar.py` is extended with new optional scalar fields. The `*_ai_revit_review.json` compact handoff artifact (written by `BimExportStage`) must include the new scalars for the sidecar to read them. `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated to document the extended candidate summary contract.
- **Fail-fast gates**: If the LLM response is truncated or fails schema validation, the system must fall back to routing all unresolved candidates to `review` — never silently produce an incomplete plan.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated to document the extended LLM candidate summary fields and the autonomous review pass behavior.
- **Local/offline behavior**: When Ollama is unreachable, the existing fallback (all candidates routed to `review`) remains unchanged. The new spatial signals are additive — their absence does not block offline operation.
- **Runtime defaults/source of truth**: `DEFAULT_MAX_OUTPUT_TOKENS` in `ollama_revit_sidecar.py` is set to **8,192** and is the authoritative token budget. The minimum plausible dimension thresholds used in the prompt must be documented in the prompt string itself, not hardcoded elsewhere.

## Clarifications

### Session 2026-06-13

- Q: What should the exact output token budget be? → A: 8,192 tokens
- Q: Should auto-approved decisions be auditable after the fact? → A: Logged in action plan JSON only — each auto-approved action tagged with LLM reason and confidence
- Q: Where should minimum plausible dimension thresholds live? → A: Hardcoded in the LLM prompt string only — no config overhead until real data shows per-project tuning is needed
- Q: What timeout should the review pass use, and what should happen on breach? → A: 60-second timeout; all unresolved candidates fall back to `review`
- Q: Should candidates with all spatial scalars null bypass the LLM? → A: No — LLM still decides, but the prompt explicitly surfaces that scalars are unavailable so the model can factor in missing context

## Assumptions

- The C# `BimExportStage` already computes approximate dimensions and point counts for candidates as part of the existing geometry export — these values need to be surfaced in the compact handoff JSON, not computed from scratch.
- The classification source is already tracked in the segment classification artifacts and is available at export time. It is an open pipeline-produced string; current values include `randla`, `tier_b`, `fusion`, `geometry`, and `unclassified`.
- A "typical room" for SC-001 measurement is defined as a single enclosed room scan with 1,000–50,000 points.
- "Human review queue" means normalized actions with `parameters.approval.required=true` and `state=pending`. Classification uncertainty and topology diagnostics remain visible as advisory evidence.
- Minimum plausible dimension thresholds (wall < 0.5m, floor/ceiling < 0.5m²) are hardcoded in the LLM prompt string. They are heuristic starting values; promotion to configurable project context is deferred until real scan data justifies it.
- Mobile or multi-room batch processing is out of scope for this feature — single-room processing flow only.
