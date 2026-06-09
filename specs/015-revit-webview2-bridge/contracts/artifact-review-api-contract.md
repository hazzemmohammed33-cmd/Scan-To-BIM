# Contract: Reviewed Action Plan API

All routes require the existing local API authentication and job ownership.

## Required Job Artifact Chain

Before review is available, API job orchestration publishes:

```text
*_ai_revit_review.json
-> *_ai_revit_action_plan.json
-> *_normalized_room_shell_plan.json
-> *_revit_execution_preview.json
```

The API invokes the current local sidecar and deterministic 014 scripts for
these transitions. If AI planning is unavailable or invalid, the API invokes the
deterministic fallback planner and still writes `*_ai_revit_action_plan.json`.
It does not reproduce planning, topology, or preview logic inside endpoint
handlers.

## Deterministic Fallback Plan

Fallback plan rules:

- Input is the exact current `*_ai_revit_review.json`.
- Output is the normal `*_ai_revit_action_plan.json` with
  `artifact_type: "ai_revit_action_plan"`.
- Strong deterministic wall/floor/ceiling candidates MAY become create actions.
- Door/window/column/beam and ambiguous candidates become `review`.
- Unknown or unsupported candidates become `ignore`.
- Source IDs, coordinate status, confidence, and concise reasons are preserved.
- The plan includes `planning_model: "deterministic_fallback"` and
  `planning_degraded_reason`.
- The plan always requires user confirmation.

## Persist Review Decisions

```http
POST /v1/jobs/{jobId}/revit-review
```

```json
{
  "schema_version": "1.0",
  "source_plan_kind": "normalized_room_shell_plan",
  "source_plan_identity": "sha256",
  "decisions": [
    {"action_id": "opening_window_01", "state": "approved"},
    {"action_id": "wall_inferred_04", "state": "rejected"}
  ]
}
```

Success:

```json
{
  "schema_version": "1.0",
  "job_id": "4d91a4fd",
  "reviewed_plan_path": "D:\\jobs\\...\\room_normalized_room_shell_plan_reviewed.json",
  "reviewed_plan_identity": "sha256",
  "execution_preview_path": "D:\\jobs\\...\\room_revit_execution_preview.json",
  "unresolved_required_count": 0,
  "draw_eligible": true
}
```

## Validation

- Resolve the source plan from the job artifact catalog; do not accept an
  arbitrary source path from the client.
- Require exact source identity to prevent stale review writes.
- Require every action ID to exist and every state to be allowed.
- Apply decisions to a cloned plan and preserve geometry, source provenance,
  transforms, schema, and artifact type.
- Run current 014 validation and preview generation before atomically replacing
  reviewed outputs.
- A failed write or preview leaves the previous reviewed plan untouched.
- Main review rows come only from actionable review data. For integrated
  classification review this means literal `ReviewRequired` labels plus
  non-`Clutter` labels below the 85% confidence threshold.
- High-confidence concrete labels are not review rows, even when legacy
  promotion/fusion metadata contains `review_only`.
- Non-`ReviewRequired` low-confidence rows expose an accept-current-label
  checkbox and a concrete relabel dropdown; literal `ReviewRequired` rows
  require manual classification and do not expose that checkbox.
- Diagnostics are returned separately.

## Artifact Publication

Publish artifact kinds:

- `reviewed_action_plan`
- `normalized_room_shell_plan`
- `revit_execution_preview.json`
- `revit_execution_result.json` when later available

The reviewed plan is immutable for a given identity. A later review/chat update
writes a new exact identity before Draw becomes eligible again.

## Errors

Use stable codes including:

- `job_not_found`
- `source_plan_missing`
- `source_identity_changed`
- `unknown_action_id`
- `invalid_review_state`
- `required_approval_unresolved`
- `plan_validation_failed`
- `preview_generation_failed`
