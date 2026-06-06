# Contract: Revit Add-In Command Bridge

## Add-In Shape

Use both Revit API entry points:

```csharp
public class App : IExternalApplication
```

and:

```csharp
[Transaction(TransactionMode.Manual)]
public class CreateFromAiPlanCommand : IExternalCommand
```

## `App : IExternalApplication`

Responsibilities:

- create a `Scan to BIM` or project-specific ribbon tab/panel
- add buttons for loading/previewing/creating from an AI action plan
- optionally register a dockable review panel
- do not create or modify Revit elements during startup

## `LoadAiPlanCommand : IExternalCommand`

Responsibilities:

- let the user choose `*_ai_revit_action_plan.json`
- validate the JSON
- run or load `*_revit_execution_preview.json`
- show counts and warnings
- allow supported pre-execution corrections such as level change, type change,
  wall thickness change, review, or ignore
- save corrections into a new revised action plan before creation
- revalidate the revised plan before enabling creation
- require explicit confirmation before creation

No document write transaction is required unless the command stores UI-only state in Revit.

## `CreateFromAiPlanCommand : IExternalCommand`

Responsibilities:

- load an already validated action plan/preview
- require user confirmation
- open a Revit `Transaction`
- create native walls, floors, and ceilings only for confirmed create actions
- attach source metadata to each created element
- write `*_revit_execution_result.json`
- roll back or fail cleanly on invalid data

## Native Element Mapping

### `create_wall`

Use:

- projected centerline
- `revit.level`
- `revit.target_type`
- `height_m`
- `thickness_m`
- `base_offset_m`

Create:

- native Revit wall

### `create_floor`

Use:

- projected horizontal profile
- `revit.level`
- `revit.target_type`
- thickness/type defaults

Create:

- native Revit floor

### `create_ceiling`

Use:

- projected horizontal profile
- `revit.level`
- `revit.target_type`

Create:

- native Revit ceiling when supported by the active document/template; otherwise reject with a clear message.

## Metadata

Created elements must retain:

- source segment IDs
- source candidate IDs
- action IDs
- action type
- action confidence
- action reason
- run ID or source action-plan path

Preferred approach:

- shared/project parameters when configured
- fallback to built-in comments or an agreed metadata parameter only for demo

## Failure Handling

The command must fail before transaction when:

- no active document
- action plan invalid
- preview invalid or missing projected geometry
- user did not confirm
- required level/type cannot be resolved
- coordinate policy forbids local placement
- the user made corrections that have not been saved into the action plan

## Revised Action-Plan Rules

- Preserve source segment IDs, candidate IDs, and the original action audit link.
- Allow only level, target type, wall thickness, `review`, and `ignore`
  corrections in v1.
- Re-run schema, uniqueness, geometry, coordinate, and confirmation validation.
- Write a revised `*_ai_revit_action_plan.json` before creation.
- Never execute transient or unsaved UI state.

During transaction:

- unsupported individual create actions may be skipped and recorded
- critical failures should roll back the transaction and return `Result.Failed`

Execution result shape:

```json
{
  "schema_version": "1.0",
  "artifact_type": "revit_execution_result",
  "source_action_plan": "room_ai_revit_action_plan.json",
  "confirmed_by_user": true,
  "created_elements": [],
  "skipped_actions": [],
  "failed_actions": [],
  "warnings": []
}
```

## Manual Smoke Checklist

1. Load a valid saved action plan and verify create/review/ignore counts.
2. Save a supported level/type/thickness or review/ignore correction.
3. Reload the revised plan and verify source, candidate, and action IDs persist.
4. Cancel confirmation and verify no elements or result artifact are created.
5. Confirm creation and verify native elements plus source metadata.
6. Verify `*_revit_execution_result.json` includes `schema_version` and
   `artifact_type`.
