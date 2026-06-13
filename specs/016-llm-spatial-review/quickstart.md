# Quickstart: LLM Spatial Context & Autonomous Review Pass

**Feature**: `016-llm-spatial-review`

---

## Prerequisites

- Ollama running locally with at least one supported model installed (`qwen3:8b` or better)
- Python virtual environment active: `.venv\Scripts\activate`
- An existing `*_ai_revit_review.json` artifact from a previous pipeline run (or use the phase 6 test fixture at `ml/artifacts/phase6_worker_test_scene/`)

---

## Start the Updated Sidecar

```powershell
.venv\Scripts\activate
uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765 --reload
```

Verify it starts cleanly:

```powershell
curl http://127.0.0.1:8765/health
```

Expected response includes `"configured_model"` and `"vram_available_mib"`.

---

## Smoke Test: Token Budget Fix

Submit a compact handoff with enough candidates to previously cause truncation. Use the phase 6 fixture or any real scan output:

```powershell
curl -X POST http://127.0.0.1:8765/ai/plan-file `
  -H "Content-Type: application/json" `
  -d '{"input_path": "ml/artifacts/phase6_worker_test_scene/scene.metadata.json", "force": true}'
```

**Pass criteria**: Response is valid JSON, `plan.actions` count equals the number of non-strong candidates in the input (no truncation).

Candidates below the documented spatial thresholds are deterministically ignored before model planning. Remaining executable candidates are planned in batches of 8 under one shared 60-second deadline. Omitted or invalid batch candidates are retried individually within the remaining deadline, and successful decisions are retained.

---

## Smoke Test: Spatial Signals in LLM Input

To verify the LLM now receives spatial signals, add a temporary `print` to `_model_handoff_view` in `ollama_revit_sidecar.py` before calling the endpoint, then inspect the logged candidate summaries. Each candidate summary should now include `point_count`, `area_m2`, `classification_source`, and `approximate_dimension_m` (or `null` if unavailable).

---

## Automated Sidecar Validation

```powershell
.venv\Scripts\python.exe -m pytest tests\ml\test_ollama_revit_sidecar.py -q
```

The suite verifies the 60-second planning deadline, batch completeness, fenced JSON recovery, spatial fields, strong-candidate preservation, and guarded autonomous `create_*` decisions.

---

## Validate Reduced Review Queue

After processing a room scan end-to-end through the API:

1. Check the resulting `*_ai_revit_action_plan.json` — actions with `"action": "review"` are the items that reach the human queue.
2. For a typical room, this count should be ≤7.
3. Actions with `"action": "create_*"` are auto-approved and carry the LLM's `reason` and `confidence` as the audit record.

---

## Run Existing Tests

No C# changes are required for this feature; the handoff writer already emits the spatial scalar fields.
