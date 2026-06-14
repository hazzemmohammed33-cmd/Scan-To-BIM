# Implementation Plan: LLM Spatial Context & Autonomous Review Pass

**Branch**: `016-llm-spatial-review` | **Date**: 2026-06-13 | **Spec**: [spec.md](spec.md)  
**Input**: Feature specification from `specs/016-llm-spatial-review/spec.md`

## Summary

Fix silent JSON truncation, expose spatial signals to the LLM planning pass, and connect the Studio's main review queue to normalized Revit blocking approvals. Classification uncertainty and topology diagnostics remain advisory. The goal is ≤7 actions requiring a human decision before drawing.

## Technical Context

**Language/Version**: Python 3.11, C#/.NET 10, TypeScript/React
**Primary Dependencies**: FastAPI, Pydantic, httpx, Ollama API (all existing)
**Storage**: `*_ai_revit_review.json` artifacts in `.tmp/` (read-only from sidecar perspective)
**Testing**: Focused pytest suite for the Python sidecar plus end-to-end local Ollama smoke test
**Target Platform**: Windows workstation with local Ollama instance
**Project Type**: Python sidecar, Pipeline API, and Studio WebView
**Performance Goals**: LLM review pass completes within 60 seconds for 40 candidates
**Constraints**: Backward-compatible classification correction path, offline-safe deterministic fallback, normalized geometry remains deterministic
**Scale/Scope**: Single room: typically 25–40 sub-threshold candidates; obvious spatial noise is resolved deterministically and remaining model candidates are processed in bounded batches of 8 under one planning deadline

## Constitution Check

### Deterministic Execution Boundaries

**Pass.** The spatial scalars (`area_m2`, `point_count`, `source`, `length_m`) are computed deterministically by `BimExportStage` → `AiRevitReviewArtifactWriter` and written to `*_ai_revit_review.json` before the sidecar is invoked. The sidecar reads them as inputs — it does not compute geometry. The boundary is preserved: C# computes, Python LLM reads.

### Versioned Handoff Contracts

**Pass with doc update required.** The compact handoff format (`*_ai_revit_review.json`) already contains the needed fields. The `_model_handoff_view` schema in the sidecar is extended with new **optional** fields (null-safe reads via `.get()`). The output `RevitActionPlan` schema is unchanged. `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated to document the extended candidate summary fields.

### Fail-Fast Quality Gates

**Pass.** FR-005 adds a completeness check: if the LLM omits decisions for any input candidate, those candidates fall back to `review`. FR-010 adds a 60-second timeout with the same fallback. Both prevent partial/invalid plans from propagating downstream.

### Canonical Documentation

**Update required.** `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must document:
- Extended `_model_handoff_view` candidate summary fields
- `DEFAULT_MAX_OUTPUT_TOKENS = 8192`
- Autonomous review pass behavior (fewer human-queue items)

### Local/Offline-Safe Operation

**Pass.** When Ollama is unreachable, the existing fallback (all candidates → `review`) is unchanged. The new spatial signals are additive; their absence does not affect offline operation.

### Runtime Source-of-Truth Defaults

**Pass.** `DEFAULT_MAX_OUTPUT_TOKENS` in `ollama_revit_sidecar.py` is the single authoritative token budget. Minimum dimension thresholds live in the prompt string only (no hidden config). After update, the value is 8,192.

## Project Structure

### Documentation (this feature)

```text
specs/016-llm-spatial-review/
├── plan.md          ← this file
├── research.md      ← Phase 0 (complete)
├── data-model.md    ← Phase 1 (complete)
├── quickstart.md    ← Phase 1 (complete)
└── tasks.md         ← Phase 2 (/speckit-tasks command, not yet created)
```

### Source Code

```text
ml/
└── ollama_revit_sidecar.py    ← ALL changes here

plans/
└── Scan-to-BIM_Pipeline_—_Master_Architecture.md    ← doc update required
```

The corrective queue implementation changes the API and Studio UI but adds no database or cloud dependency.

## Implementation Checklist

The original LLM changes remain in `ml/ollama_revit_sidecar.py`; the corrective implementation also updates the review API, Studio UI, and local service launcher.

### Change 1 — Token Budget (FR-002)

```python
# Line: DEFAULT_MAX_OUTPUT_TOKENS = 2048
# Change to:
DEFAULT_MAX_OUTPUT_TOKENS = 8192
```

### Change 2 — Extended Candidate Summary in `_model_handoff_view` (FR-001, FR-007)

For each candidate dict, add after existing fields:

```python
evidence = c.get("evidence", {})
geo = c.get("geometry_for_revit", {})
category = c.get("category", "")

# dimension scalar: category-specific
if category == "Wall":
    approx_dim = geo.get("length_m")
elif category in ("Floor", "Ceiling"):
    approx_dim = geo.get("area_m2")
else:
    approx_dim = None

summary["point_count"] = evidence.get("point_count")
summary["area_m2"] = evidence.get("area_m2")
summary["classification_source"] = evidence.get("source")
summary["approximate_dimension_m"] = approx_dim
```

### Change 3 — Planning Request Timeout (FR-010)

In `_request_ollama_decisions`, add a 60-second timeout override (the current path uses `DEFAULT_OLLAMA_TIMEOUT_SECONDS = 300`).

```python
PLANNING_TIMEOUT_SECONDS = 60  # module-level constant, near DEFAULT_MAX_OUTPUT_TOKENS
```

Pass this as the timeout for the planning HTTP call only. Chat and health paths keep their existing timeouts.

### Change 4 — Prompt Update in `_ollama_plan_payload` (FR-006, FR-004)

Add to the system/user prompt:

```text
Each candidate now includes spatial signals: point_count, area_m2, 
classification_source (pipeline-provided, including randla|tier_b|fusion|geometry|unclassified), and
approximate_dimension_m (wall length or floor/ceiling area in metres).

Use approximate_dimension_m as a sanity check:
- Wall < 0.5 m → route to review or ignore
- Floor/Ceiling < 0.5 m² → route to review or ignore

When spatial fields are null, the candidate lacks geometric evidence — 
use confidence as the primary signal and prefer review when confidence < 0.8.
```

### Change 5 — Completeness Validation (FR-003, FR-005)

After parsing the LLM response, check that every input `candidate_id` (or `source_ids` key) has a corresponding decision. For any missing candidate, inject a fallback:

```python
{"action": "review", "source_ids": [...], "confidence": 0.0, "reason": "llm_decision_missing"}
```

### Doc Update — Architecture Doc (canonical docs rule)

In `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`, update the LLM candidate summary table to show the extended fields, and update the autonomous review pass description.

## Complexity Tracking

No constitution violations. Bounded batching and tolerant decision-only JSON parsing are required because real rooms can exceed 40 ambiguous candidates and local models may wrap otherwise valid JSON in Markdown fences. The sidecar retains deterministic geometry ownership and applies category, geometry, and confidence gates before accepting an LLM `create_*` decision.

## Corrective Implementation

- Route candidates below documented spatial thresholds to deterministic `ignore`, while plausible openings and structural candidates remain `review`.
- Plan at most 8 remaining model candidates per Ollama request under one shared 60-second deadline.
- Retry omitted or invalid batch candidates individually within the remaining deadline.
- Preserve successful batch decisions and route only unresolved batches to `review`.
- Recover valid JSON objects or arrays wrapped in explanatory text or Markdown fences.
- Quarantine unknown model source IDs and retry only the affected candidate instead of replacing the complete plan.
- Permit non-strong `create_wall`, `create_floor`, and `create_ceiling` decisions only when category and deterministic executable geometry match and confidence is at least `0.8` (`0.9` for inferred geometry).
- Preserve deterministic strong-candidate creates regardless of model output.
- Validate with `tests/ml/test_ollama_revit_sidecar.py`.

## Phase Gate

- [x] Phase 0 research complete (`research.md`)
- [x] Phase 1 design complete (`data-model.md`, `contracts/` N/A, `quickstart.md`)
- [x] Phase 2 tasks complete (`tasks.md`)
- [x] Corrective implementation complete
