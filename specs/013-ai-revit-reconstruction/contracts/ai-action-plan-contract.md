# Contract: AI Revit Action Plan

## Artifact

Default file:

```text
*_ai_revit_action_plan.json
```

Produced by:

```text
POST /ai/plan-file
POST /ai/plan-from-compact
```

Input source:

```text
*_ai_revit_review.json
```

## Planning Readiness

`GET /health` is a planning-readiness gate, not process liveness only.

Example ready response:

```json
{
  "status": "ok",
  "sidecar_live": true,
  "ollama_reachable": true,
  "configured_model": "qwen3:8b",
  "model_available": true
}
```

If Ollama is unreachable or the configured model is unavailable, return a
not-ready response and reject action-plan generation before writing output.

## Local AI Decision Shape

The local model returns decision-only JSON. This response is validated by the
Python sidecar and is not the final Revit execution artifact.

```json
{
  "message_to_user": "Prepared Revit decisions for strong walls, floor, ceiling, and review items.",
  "needs_user_confirmation": true,
  "actions": [
    {
      "action": "create_wall",
      "source_ids": ["segment_000001"],
      "confidence": 0.95,
      "reason": "strong full-height wall candidate"
    }
  ]
}
```

The local model must not output:

- `parameters`
- `revit`
- `geometry_for_revit`
- `projection`
- centerlines
- profile bounds
- arbitrary nested execution payloads

## Required Shape

The Python sidecar writes the final trusted artifact after validating local AI
decisions and hydrating deterministic parameters from `*_ai_revit_review.json`.

```json
{
  "schema_version": "1.0",
  "artifact_type": "ai_revit_action_plan",
  "message_to_user": "Prepared Revit action plan: 4 wall create, 1 floor create, 1 ceiling create. Confirm before drawing.",
  "needs_user_confirmation": true,
  "actions": [
    {
      "action": "create_wall",
      "source_ids": ["segment_000001"],
      "confidence": 0.95,
      "reason": "strong_wall_candidate: deterministic create candidate",
      "parameters": {
        "category": "Wall",
        "rule_status": "strong_wall_candidate",
        "revit": {
          "target_category": "Walls",
          "target_type": "Basic Wall",
          "level": "Level 1",
          "base_offset_m": 0.0,
          "ask_before_drawing": true
        },
        "geometry_for_revit": {
          "kind": "wall_centerline_from_box",
          "centerline": [[0, 0, 0], [5, 0, 0]],
          "height_m": 3.0,
          "thickness_m": 0.2
        },
        "projection": {
          "mode": "project_centerline_to_wall_base_plane",
          "status": "ready_for_revit_execution_projection"
        }
      }
    }
  ]
}
```

## Allowed Actions

- `create_wall`
- `create_floor`
- `create_ceiling`
- `merge_wall_fragments`
- `ignore`
- `review`

## Deterministic Strong-Candidate Policy

The bridge must preserve these mappings:

- `strong_wall_candidate` -> `create_wall`
- `strong_floor_candidate` -> `create_floor`
- `strong_ceiling_candidate` -> `create_ceiling`

Model-generated review/ignore actions may be retained for non-strong candidates, but they must not remove strong create actions.
Model-generated create recommendations for non-strong candidates are
downgraded to `review`; only deterministic strong-candidate mappings may produce
v1 create actions.

Strong-candidate preservation happens in the Python sidecar after the local
model returns a valid decision response. It is not a model-free production path.

## Hydration Rules

- The Python sidecar is the authoritative serializer for `*_ai_revit_action_plan.json`.
- Create-action `parameters.revit`, `parameters.geometry_for_revit`, and `parameters.projection` must be copied/derived from matching compact review candidates.
- Review and ignore actions must not contain create geometry.
- Model-authored nested execution fields must be ignored or rejected.
- Hydration must fail if a create action references no matching candidate.

## Validation Rules

- `schema_version` must be present for saved action-plan artifacts.
- `artifact_type` must be `ai_revit_action_plan`.
- `needs_user_confirmation` must be `true`.
- Every `source_id` must exist in the compact review handoff.
- A source ID may appear in only one final action.
- Create actions must include `revit`, `geometry_for_revit`, and `projection`.
- Review/ignore actions must not create Revit geometry.
- Unknown actions, malformed parameters, non-finite coordinates, unknown source IDs, unavailable model, empty model output, truncated model output, and decision-schema failures are rejected.

## Failure Behavior

If Ollama is unavailable or returns empty, truncated, malformed, or
decision-schema-invalid JSON:

- do not trust or save the malformed model text as an action plan
- do not fabricate or save a model-free trusted action plan
- return a visible model-unavailable or model-invalid error to the caller
- keep the compact `*_ai_revit_review.json` available for debugging when it already exists
- treat the compact review handoff as the deterministic shippable fallback
  deliverable; do not describe it as an interactive action plan

If the compact handoff itself is unavailable or invalid:

- keep `*_ai_revit_review.json`
- do not fabricate a trusted action plan
- return a visible error/warning to the caller

## Integrated Pipeline Planning Dependency

The integrated pipeline must always be able to stop after writing the compact
review handoff. Revit action-plan generation and user communication require the
local Ollama bridge.

Required configuration decisions for implementation:

- compact review handoff export remains independent from model availability
- action-plan generation must pass planning readiness, including Ollama
  connectivity and configured-model availability, before saving a trusted plan
- endpoint must be loopback, for example `http://127.0.0.1:8765/ai/plan-file`
- failures must record a visible warning and leave `*_ai_revit_review.json`
  intact
- successful responses must write a separate `*_ai_revit_action_plan.json`
  artifact with `schema_version` and `artifact_type`
- unavailable or malformed model responses must not be represented as trusted
  model-generated action plans
