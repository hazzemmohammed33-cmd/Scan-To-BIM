# Data Model: LLM Spatial Context & Autonomous Review Pass

**Feature**: `016-llm-spatial-review`

---

## Extended Candidate Summary (LLM Input Unit)

This is the stripped view of a pipeline candidate sent to the LLM inside `_model_handoff_view`. Fields marked **NEW** are added by this feature.

```python
{
    # --- Existing fields (unchanged) ---
    "candidate_id":           str,        # e.g. "revit_segment_000042"
    "source_ids":             list[str],  # e.g. ["segment_000042"]
    "category":               str,        # "Wall" | "Floor" | "Ceiling" | "Column" | "Beam" | "Door" | "Window"
    "rule_status":            str,        # e.g. "strong_wall_candidate", "review_confidence_below_export_threshold"
    "confidence":             float,      # 0.0–1.0, from classifier
    "has_executable_geometry": bool,      # True if geometry_for_revit is populated
    "has_inferred_geometry":   bool,      # True if geometry was inferred, not directly detected

    # --- NEW fields ---
    "point_count":            int | None,   # Number of points in segment; null if unavailable
    "area_m2":                float | None, # PCA-computed surface area; null if unavailable
    "classification_source":  str | None,   # "randla" | "tier_b" | "geometry" | "unclassified"; null if unavailable
    "approximate_dimension_m": float | None # Wall → length_m; Floor/Ceiling → area_m2 from bbox; null otherwise
}
```

### Source Mapping (compact handoff → candidate summary)

| Summary field | JSON path in `*_ai_revit_review.json` |
|---|---|
| `point_count` | `candidate.evidence.point_count` |
| `area_m2` | `candidate.evidence.area_m2` |
| `classification_source` | `candidate.evidence.source` |
| `approximate_dimension_m` (Wall) | `candidate.geometry_for_revit.length_m` |
| `approximate_dimension_m` (Floor/Ceiling) | `candidate.geometry_for_revit.area_m2` |
| `approximate_dimension_m` (other) | `null` |

---

## LLM Decision (Unchanged)

`AiActionDecision` — the per-candidate output from the LLM. No schema changes.

```python
{
    "action":      "create_wall" | "create_floor" | "create_ceiling" | "merge_wall_fragments" | "ignore" | "review",
    "source_ids":  list[str],   # must reference known source_ids from input
    "confidence":  float,       # 0.0–1.0
    "reason":      str          # ≤12 words
}
```

---

## Revit Action (Unchanged)

`RevitAction` — the final hydrated action in the output plan. No schema changes.
`reason` and `confidence` on every action already satisfy the FR-009 audit trail requirement.

---

## Minimum Plausible Dimension Thresholds (Prompt-Hardcoded)

These live in the `_ollama_plan_payload` prompt string only — not in config.

| Category | Field checked | Threshold | Routing on breach |
|---|---|---|---|
| Wall | `approximate_dimension_m` (length) | < 0.5 m | `review` or `ignore` |
| Floor | `approximate_dimension_m` (area) | < 0.5 m² | `review` or `ignore` |
| Ceiling | `approximate_dimension_m` (area) | < 0.5 m² | `review` or `ignore` |

---

## Token Budget

| Parameter | Old value | New value |
|---|---|---|
| `DEFAULT_MAX_OUTPUT_TOKENS` | 2048 | 8192 |

---

## Timeout

| Call path | Timeout |
|---|---|
| `_request_ollama_decisions` (planning) | 60 seconds (new, overrides global) |
| `/ai/chat/stream` (chat) | 300 seconds (unchanged) |
| Health / version probes | 5 seconds (unchanged) |
