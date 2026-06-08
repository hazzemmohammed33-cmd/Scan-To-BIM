# Contract: Local AI Plan Refinement

## Web To API

```http
POST /v1/jobs/{jobId}/revit-chat
```

```json
{
  "schema_version": "1.0",
  "request_id": "8b57a35d-2584-45f8-a47f-05c5a43d6484",
  "source_plan_identity": "sha256",
  "message": "Approve the two windows and use 200 mm for wall_02."
}
```

The API resolves current job artifacts and sends bounded context to the local
Ollama sidecar. It never forwards arbitrary client file paths.

## Sidecar Patch

```json
{
  "schema_version": "1.0",
  "explanation": "Approved two window openings and adjusted one wall.",
  "operations": [
    {
      "op": "set_approval",
      "action_id": "opening_window_01",
      "state": "approved"
    },
    {
      "op": "set_wall_thickness",
      "action_id": "wall_02",
      "thickness_m": 0.2
    }
  ]
}
```

The model may emit only documented operations. It may not emit paths, source
geometry, coordinate transforms, shell commands, code, arbitrary Revit
parameters, or an execution operation.

## Deterministic Application

The API passes the patch to the deterministic reviewed-plan editor, which:

1. Verifies exact source identity.
2. Verifies action and source provenance.
3. Applies operation-specific ranges and category rules.
4. Runs the current 014 plan validator.
5. Writes a new reviewed plan atomically.
6. Regenerates the 014 execution preview.

## API Response

```json
{
  "schema_version": "1.0",
  "request_id": "8b57a35d-2584-45f8-a47f-05c5a43d6484",
  "assistant_message": "Approved two window openings and adjusted one wall.",
  "reviewed_plan_identity": "sha256",
  "reviewed_plan_path": "D:\\jobs\\...\\room_normalized_room_shell_plan_reviewed.json",
  "execution_preview_path": "D:\\jobs\\...\\room_revit_execution_preview.json",
  "draw_eligible": true
}
```

## Execution Separation

Chat never posts to `window.chrome.webview`, raises `ExternalEvent`, or creates
Revit elements. Requests such as "draw it" may return a summary or
`persist_current_approvals`, but execution still requires an explicit Draw
button click.
