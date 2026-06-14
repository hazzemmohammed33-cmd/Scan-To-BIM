# Research: LLM Spatial Context & Autonomous Review Pass

**Phase 0 — Research findings for `016-llm-spatial-review`**

---

## Decision 1: C# Pipeline Changes Required?

**Decision**: No C# changes are needed to emit spatial signals. C# API changes are required to expose the normalized blocking-approval queue and persist reviewed normalized plans.

**Rationale**: All required spatial signals already exist in the `*_ai_revit_review.json` compact handoff artifact, written by `AiRevitReviewArtifactWriter`. The serializer uses `JsonNamingPolicy.SnakeCaseLower`, so field names in JSON are:

| Signal | JSON path in compact handoff | Source |
|--------|------------------------------|--------|
| Point count | `evidence.point_count` | `SegmentFeatures.PointCount` |
| Surface area | `evidence.area_m2` | `SegmentFeatures.AreaM2` |
| Classification source | `evidence.source` | `SegmentClassification.Source` |
| Wall length | `geometry_for_revit.length_m` | Computed from AABB in `BuildGeometry` |
| Floor/ceiling area | `geometry_for_revit.area_m2` | Computed from AABB in `BuildGeometry` |
| Geometry inferred | `inference.has_inferred_geometry` | Already in current `_model_handoff_view` |

The only changes needed are in `ml/ollama_revit_sidecar.py`.

**Alternatives considered**: Adding new fields to `BimExportCandidate` or surfacing them explicitly in `BimExportStage`. Rejected — unnecessary, the data is already emitted.

---

## Decision 2: Token Budget

**Decision**: `DEFAULT_MAX_OUTPUT_TOKENS = 8192`

**Rationale**: At ~120 tokens per JSON decision object (action type, source_ids, confidence, 12-word reason), 40 candidates require ~4,800 tokens. 8,192 provides ~60% headroom for the JSON envelope, `message_to_user`, and verbose reasons on ambiguous candidates. The previous value of 2,048 truncated responses for rooms with >17 candidates.

**Alternatives considered**: 4,096 (too tight for verbose responses on 40 candidates), 16,384 (unnecessary latency on smaller models).

---

## Decision 3: Timeout Strategy

**Decision**: Add a dedicated 60-second timeout to `_request_ollama_decisions` (the planning path), separate from the existing `DEFAULT_OLLAMA_TIMEOUT_SECONDS = 300` used for health/version checks.

**Rationale**: The planning request is the only time-sensitive call (blocks UI). Chat streaming (`/ai/chat/stream`) should keep the 5-minute timeout. Health and version checks are fast by definition. Isolating the timeout to the planning function avoids touching unrelated endpoints.

**Alternatives considered**: Global timeout reduction (breaks chat streaming), 120 seconds (user preference was 60), no change (leaves stalled-UI risk).

---

## Decision 4: Audit Trail for Auto-Approved Decisions

**Decision**: No schema changes needed — FR-009 is already satisfied.

**Rationale**: `RevitAction` already includes `reason: str` and `confidence: float` on every action. Actions the LLM routes to `create_*` already carry the LLM's stated reason and confidence. The audit trail exists in every action plan JSON today.

**Alternatives considered**: Adding a new `auto_approved: bool` flag to `RevitAction`. Rejected — redundant, since any `create_*` action not in the `review` state already implies LLM approval.

---

## Decision 5: Null Spatial Scalar Handling in Prompt

**Decision**: Include candidates with all-null scalars in the LLM input; explicitly flag them in the prompt so the model knows to treat them with lower confidence.

**Rationale**: A candidate with no spatial context may still have a valid category and confidence from the classifier. Routing it to `review` unconditionally would widen the human queue for a case the LLM might still handle correctly (e.g., high-confidence `strong_floor_candidate` with no area scalar).

**Implementation**: The prompt will include a note: "Candidates with null spatial fields have limited geometric evidence — treat their confidence score as the primary signal and prefer `review` when confidence is below 0.8."

---

## Decision 6: Where to Extract Spatial Signals in `_model_handoff_view`

**Decision**: Read `evidence.point_count`, `evidence.area_m2`, `evidence.source` directly from the candidate dict. For the dimension scalar, read from `geometry_for_revit` (category-specific: `length_m` for walls, `area_m2` for floors/ceilings). Use `.get()` with `None` default throughout.

**Rationale**: The compact handoff is the `*_ai_revit_review.json` file (`artifact_type = "ai_revit_review_handoff"`). All these fields are in the top-level candidate object alongside `category`, `rule_status`, and `confidence` that are already extracted.

---

## Summary of Changes Required

All changes are confined to `ml/ollama_revit_sidecar.py`:

1. `DEFAULT_MAX_OUTPUT_TOKENS`: `2048` → `8192`
2. `_model_handoff_view`: add `point_count`, `area_m2`, `classification_source`, `approximate_dimension_m` fields per candidate
3. `_request_ollama_decisions`: add 60-second timeout (override `DEFAULT_OLLAMA_TIMEOUT_SECONDS`)
4. `_ollama_plan_payload` prompt: add spatial signals guidance and null-scalar handling note
5. Resolve obvious spatial noise deterministically, then plan remaining model-visible candidates in bounded groups of 8 under one shared 60-second deadline
6. Accept recoverable wrapped JSON and retain valid per-action decisions
7. Gate non-strong autonomous creates by category, deterministic geometry, and confidence
8. `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`: document extended candidate summary fields and corrected planning behavior

The corrected end-to-end implementation adds a backward-compatible API queue contract and keeps existing artifact schema versions.
