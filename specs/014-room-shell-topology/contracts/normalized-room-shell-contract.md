# Contract: Normalized Room Shell Plan

## Artifact

```text
*_normalized_room_shell_plan.json
```

Producer:

```text
python execution/room_shell_topology.py --action-plan <path>
```

Input:

```text
*_ai_revit_action_plan.json
```

## Envelope

```json
{
  "schema_version": "1.0",
  "artifact_type": "normalized_room_shell_plan",
  "source_action_plan": "office_1_ai_revit_action_plan.json",
  "source_action_plan_identity": "sha256-hex",
  "room_id": "office_1",
  "message_to_user": "Closed four-side room proposal requires review.",
  "needs_user_confirmation": true,
  "coordinate_status": {},
  "effective_tolerances": {},
  "dominant_surfaces": {},
  "footprint": {},
  "actions": [],
  "review_items": [],
  "warnings": []
}
```

## Effective Tolerances

Required metric values:

- `closure_m`
- `vertical_bound_m`
- `orthogonality_deg`
- `side_assignment_m`
- `minimum_wall_span_m`
- `opening_host_m`
- `opening_corner_clearance_m`
- `opening_overlap_m`

Precedence:

```text
CLI override > project context > checked-in built-in default
```

The artifact records all effective values.

## Wall Action

```json
{
  "action_id": "shell_wall_north",
  "action": "create_wall",
  "source_ids": ["segment_0001"],
  "confidence": 0.93,
  "reason": "normalized to dominant floor and ceiling",
  "parameters": {
    "candidate_id": "shell_wall_north",
    "category": "Wall",
    "rule_status": "normalized_shell_wall",
    "host_key": "wall:north",
    "provenance": "normalized",
    "required_for_closure": true,
    "approval": {
      "required": false,
      "state": "approved"
    },
    "observed_geometry": [],
    "revit": {
      "target_category": "Walls",
      "target_type": "Basic Wall",
      "level": "Level 1",
      "base_offset_m": 0.0
    },
    "geometry_for_revit": {
      "kind": "normalized_shell_wall",
      "centerline": [[0.0, 0.0, 0.0], [5.0, 0.0, 0.0]],
      "height_m": 3.0,
      "thickness_m": 0.2
    },
    "projection": {
      "mode": "use_normalized_wall_centerline"
    }
  }
}
```

An inferred wall uses `provenance: inferred`, `approval.required: true`, and
begins with `approval.state: pending`.

## Opening Action

```json
{
  "action_id": "opening_door_01",
  "action": "create_wall_opening",
  "source_ids": ["segment_door_01", "segment_wall_02"],
  "confidence": 0.86,
  "reason": "open door leaf projected to adjacent wall gap",
  "parameters": {
    "candidate_id": "opening_door_01",
    "category": "DoorOpening",
    "rule_status": "inferred_opening_candidate",
    "host_key": "wall:east",
    "provenance": "projected_open_leaf",
    "approval": {
      "required": true,
      "state": "pending"
    },
    "opening": {
      "kind": "door",
      "center_parameter": 0.42,
      "width_m": 0.9,
      "height_m": 2.1,
      "base_or_sill_m": 0.0,
      "corner_points": [[5.0, 1.2, 0.0], [5.0, 2.1, 2.1]]
    }
  }
}
```

## Hosted Family Action

```json
{
  "action_id": "family_door_01",
  "action": "place_hosted_family",
  "source_ids": ["segment_door_01"],
  "parameters": {
    "opening_action_id": "opening_door_01",
    "host_key": "wall:east",
    "family_category": "Doors",
    "requested_family": null,
    "requested_type": null,
    "execution_state": "review_required"
  }
}
```

Family actions never make an otherwise valid opening non-executable.

## Validation Rules

- The source action-plan identity must match the exact input bytes.
- One dominant compatible floor/ceiling pair is required.
- The footprint must be one closed orthogonal four-side loop.
- Exactly one shell wall maps to each side.
- Wall centerlines must meet at footprint corners within `closure_m`.
- Main shell walls must span the dominant floor/ceiling bounds.
- Every inferred wall/opening requires explicit per-item approval.
- A required inferred wall that is pending or rejected blocks the room.
- Every opening has one host key and valid contained rectangular geometry.
- Opening rectangles must not overlap or cross host corners.
- Hosted-family actions depend on approved openings but remain independently
  deferrable.
- Unknown action types or non-finite geometry reject the artifact.

## Failure Behavior

Envelope, source identity, or geometry failures exit non-zero and write no
trusted normalized artifact. Review-required but structurally valid cases write
the artifact with non-executable items and explicit reasons.

