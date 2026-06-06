# Contract: Revit Execution Preview

## Artifact

Default file:

```text
*_revit_execution_preview.json
```

Purpose:

- validate an AI action plan
- project create geometry
- show what would be created before Revit transactions
- preserve review/ignore/rejection decisions

## Required Shape

```json
{
  "schema_version": "1.0",
  "artifact_type": "revit_execution_preview",
  "source_action_plan": "conferenceRoom_1_ai_revit_action_plan.json",
  "needs_user_confirmation": true,
  "counts": {
    "would_create_wall": 4,
    "would_create_floor": 1,
    "would_create_ceiling": 1,
    "review": 1,
    "ignore": 1,
    "rejected": 0
  },
  "projected_actions": [],
  "review_actions": [],
  "ignored_actions": [],
  "rejections": [],
  "warnings": []
}
```

## Projection Rules

### Walls

Input:

- `geometry_for_revit.kind = wall_centerline_from_box`
- `centerline`
- `height_m`
- `thickness_m`
- `revit.level`
- `revit.base_offset_m`

Projection:

- force both centerline points onto the wall/base plane
- preserve wall length direction
- preserve configured thickness
- preserve height from candidate unless user edits later

Output projected geometry:

```json
{
  "kind": "projected_wall_centerline",
  "centerline": [[0, 0, 0], [5, 0, 0]],
  "height_m": 3.0,
  "thickness_m": 0.2
}
```

### Floors And Ceilings

Input:

- `geometry_for_revit.kind = floor_profile_from_box` or `ceiling_profile_from_box`
- `profile_bounds`
- `elevation_m`
- `thickness_m`

Projection:

- create rectangular profile from profile bounds
- flatten all profile vertices to one horizontal elevation
- preserve original bounds separately for audit

Output projected geometry:

```json
{
  "kind": "projected_horizontal_profile",
  "elevation_m": 0.0,
  "profile": [[0, 0, 0], [5, 0, 0], [5, 4, 0], [0, 4, 0]]
}
```

## Rejection Rules

Reject preview for an action when:

- `needs_user_confirmation` is false
- action is unknown
- source ID is unknown or duplicated
- create action lacks required Revit metadata
- create action lacks projection policy
- coordinate is NaN or infinity
- wall centerline has fewer than two points
- floor/ceiling profile bounds are missing or degenerate
- local placement is not allowed while transform remains pending
- a create action carries a tiny, disabled, below-threshold, or unsupported
  `rule_status`
- inferred geometry is present while `inferred_geometry_allowed` is false

`review` and `ignore` actions are preserved without projection. A
`merge_wall_fragments` action is preserved with a `merge_warning_only_v1`
warning and is not executable in v1.

Example rejected action:

```json
{
  "action_id": "action_0007",
  "code": "rule_status_not_executable"
}
```

## Success Criteria

- No Revit document is modified.
- Every create action has projected geometry.
- Review and ignore actions are preserved separately.
- Original source IDs and original geometry remain traceable.
