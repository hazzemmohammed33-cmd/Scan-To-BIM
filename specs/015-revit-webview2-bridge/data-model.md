# Data Model: Revit WebView2 Execution Bridge

## StudioSession

Represents the single modeless Studio instance for a Revit application session.

| Field | Type | Rules |
|---|---|---|
| `session_id` | GUID | Created once per Revit add-in session |
| `window_state` | enum | `closed`, `initializing`, `ready`, `degraded`, `closing` |
| `ui_origin` | URI | Packaged virtual origin or explicit developer localhost |
| `active_job_id` | string? | Must resolve through the local API |
| `document_binding` | DocumentBinding? | Required for Draw |
| `reviewed_plan` | ReviewedActionPlanReference? | Required for Draw |
| `draw_state` | enum | `idle`, `queued`, `executing`, `succeeded`, `rejected`, `failed` |

Transitions:

```text
closed -> initializing -> ready
initializing -> degraded
ready -> degraded -> ready
ready -> closing -> closed
```

Changing the active Revit document clears `document_binding`, invalidates
`reviewed_plan` eligibility, and returns `draw_state` to `idle`.

## DocumentBinding

Identifies the Revit document against which preflight completed.

| Field | Type | Rules |
|---|---|---|
| `runtime_id` | integer | Process-local document identity |
| `path_name` | string | Informational; may be empty for unsaved documents |
| `title` | string | Informational |
| `validated_at_utc` | timestamp | Set after successful plan preflight |

The runtime ID is compared again inside `ExternalEvent.Execute`. Path/title are
never sufficient authority.

## LocalServiceInstance

Tracks one supervised local endpoint.

| Field | Type | Rules |
|---|---|---|
| `service` | enum | `pipeline_api`, `ollama_revit_sidecar` |
| `endpoint` | URI | Loopback by default |
| `state` | enum | `stopped`, `starting`, `ready`, `degraded`, `failed` |
| `ownership` | enum | `external`, `studio` |
| `process_id` | integer? | Present only when known |
| `compatibility` | object | Expected health/schema/model details |
| `detail` | string | Concise user-facing status |

Only `studio`-owned processes may be stopped by the add-in.

## ReviewedActionPlanReference

References an immutable reviewed copy of the current executable 014 plan.

| Field | Type | Rules |
|---|---|---|
| `job_id` | string | Must match API job ownership |
| `source_path` | absolute path | Must stay inside job output directory |
| `source_identity` | SHA-256 | Exact source bytes |
| `reviewed_path` | absolute path | Must stay inside job output directory |
| `reviewed_identity` | SHA-256 | Exact reviewed bytes |
| `preview_path` | absolute path | Regenerated from reviewed bytes |
| `unresolved_required_count` | integer | Must be zero for Draw |
| `coordinate_status` | string | Must pass current 014 preflight |

The reviewed file preserves the source `schema_version` and `artifact_type`.
Only approval states and explicitly allowed bounded properties may change.

## FallbackActionPlan

Represents the degraded `*_ai_revit_action_plan.json` produced when AI planning
is unavailable or invalid.

| Field | Type | Rules |
|---|---|---|
| `schema_version` | string | Matches current action-plan contract |
| `artifact_type` | string | Always `ai_revit_action_plan` |
| `planning_model` | string | Always `deterministic_fallback` |
| `planning_degraded_reason` | string | Concise stable reason |
| `source_review_path` | absolute path | Exact current review handoff input |
| `actions` | array | Strong wall/floor/ceiling may create; ambiguous or unsupported items review/ignore |
| `coordinate_status` | object | Preserved from review handoff |
| `needs_user_confirmation` | boolean | Always `true` |

This is a normal action-plan artifact for downstream topology and preview
generation, but it is marked degraded and never grants direct Draw eligibility
without the same review, confirmation, and Revit preflight gates.

## ReviewDecision

| Field | Type | Rules |
|---|---|---|
| `action_id` | string | Must exist in source plan |
| `decision` | enum | `approved`, `rejected`, `pending` |

Every visible main-review row maps to one `ReviewDecision`. Diagnostics do not.

## ChatRequest

| Field | Type | Rules |
|---|---|---|
| `request_id` | GUID | Correlation only |
| `job_id` | string | Required |
| `source_plan_identity` | SHA-256 | Prevents stale edits |
| `message` | string | Non-empty, bounded length |

Chat has no document binding and no native-host destination.

## ValidatedPlanPatch

| Field | Type | Rules |
|---|---|---|
| `schema_version` | string | `1.0` |
| `explanation` | string | User-facing |
| `operations` | array | Allowlisted operations only |

Allowed operations:

- `set_approval(action_id, state)`
- `set_wall_thickness(action_id, thickness_m)`
- `set_fallback_opening(action_id, enabled)`
- `set_family_match_mode(action_id, mode)`
- `force_review(action_id)`
- `ignore_action(action_id)`
- `persist_current_approvals`

Unknown action IDs, source IDs, paths, geometry replacement, transforms,
commands, scripts, and execution operations are invalid.

## DrawActionPlanRequest

| Field | Type | Rules |
|---|---|---|
| `schema_version` | string | `1.0` |
| `request_id` | GUID | Unique per click |
| `job_id` | string | Correlation and path lookup |
| `action_plan_path` | absolute path | Only executable payload authority |
| `received_origin` | URI | Must match current trusted origin |
| `document_binding` | DocumentBinding | Captured by native host, not web |
| `state` | enum | `received`, `queued`, `executing`, `succeeded`, `rejected`, `failed` |

The native host recomputes plan identity and eligibility. The queue capacity is
one; a queued or executing request rejects additional requests.

## HostNotification

| Field | Type | Rules |
|---|---|---|
| `schema_version` | string | `1.0` |
| `type` | enum | `host_ready`, `services_changed`, `draw_state_changed`, `document_changed`, `execution_result` |
| `request_id` | GUID? | Present for Draw-related notifications |
| `payload` | object | Type-specific and non-authoritative |

Notifications inform the UI; they do not replace persisted artifacts.

## Relationships

```text
StudioSession
  -> LocalServiceInstance (1..2)
  -> DocumentBinding (0..1)
  -> ReviewedActionPlanReference (0..1)
  -> DrawActionPlanRequest (0..1 pending)

PipelineJob
  -> source 014 plan
  -> ReviewDecision / ValidatedPlanPatch
  -> ReviewedActionPlanReference
  -> regenerated execution preview
  -> execution result
```
