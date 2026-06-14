# Quickstart: LLM Spatial Context & Autonomous Review Pass

**Feature**: `016-llm-spatial-review`

---

## Prerequisites

- Ollama running locally with `gemma4:12b-it-qat` and `qwen3:8b` installed
- Python 3.11 virtual environment active: `.venv\Scripts\activate`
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

Expected response includes `"configured_model": "gemma4:12b-it-qat"`,
`"fallback_model": "qwen3:8b"`, `"python_version"`, `"module_path"`, and
`"source_fingerprint"`.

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

1. Call `GET /v1/jobs/{id}/review-queue`.
2. Confirm `pending_count` equals normalized actions with required pending approval and is ≤7.
3. Confirm classification uncertainty and topology diagnostics appear only in their advisory collections.
4. Save action-ID approvals through `POST /v1/jobs/{id}/review/confirm`; drawing uses the resulting `*_normalized_room_shell_plan_reviewed.json`.

---

## Run Existing Tests

The handoff writer already emits spatial scalars. The API and Studio corrective implementation define which downstream items actually block Revit drawing.
