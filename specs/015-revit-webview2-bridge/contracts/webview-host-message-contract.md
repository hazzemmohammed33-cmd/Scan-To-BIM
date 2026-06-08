# Contract: WebView2 Native Host Messages

## Trusted Origins

Production accepts only the configured packaged virtual origin, for example:

```text
https://scan-to-bim-studio.example
```

Developer mode may additionally accept the exact configured localhost origin.
Navigation and messages from every other origin are rejected.

## Web To WPF

V1 accepts exactly one message:

```json
{
  "schema_version": "1.0",
  "type": "draw_action_plan",
  "request_id": "b9cf8ab6-77b7-49a1-9eb8-f9fd3d907bbb",
  "job_id": "4d91a4fd",
  "payload": {
    "action_plan_path": "D:\\jobs\\Area\\Room\\IntegratedMode\\room_normalized_room_shell_plan_reviewed.json"
  }
}
```

Rules:

- Reject unknown or extra executable message types.
- Resolve the full path and require it to remain inside the API-configured job
  output directory.
- Do not trust approvals, identity, counts, geometry, document IDs, commands,
  or Revit parameters supplied by JavaScript.
- Reject a second request while one is queued or executing.
- `WebMessageReceived` may validate, queue, and call `ExternalEvent.Raise`;
  it must not open a transaction or modify a Revit document.

## WPF To Web

The host may post notifications:

```json
{
  "schema_version": "1.0",
  "type": "draw_state_changed",
  "request_id": "b9cf8ab6-77b7-49a1-9eb8-f9fd3d907bbb",
  "payload": {
    "state": "rejected",
    "code": "active_document_changed",
    "message": "Reload and validate the reviewed plan for the active document."
  }
}
```

Allowed states are `queued`, `executing`, `succeeded`, `rejected`, and
`failed`. Successful completion includes the execution-result artifact path;
the UI then reloads the durable result through the API.

## ExternalEvent Gate

Inside `Execute(UIApplication)`, revalidate:

1. Active document exists and matches the captured runtime binding.
2. Canonical plan path is still inside the approved job directory.
3. Exact bytes and identity match the queued request snapshot.
4. Current 014 schema validation passes.
5. Required approvals and coordinate authorization pass.
6. Existing duplicate-ledger and preflight rules pass.

Only then may the shared 014 executor open its transaction.
