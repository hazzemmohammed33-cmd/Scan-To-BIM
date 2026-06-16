# Quickstart: Element Continuity Draw Queue

## Goal

Validate the intended user workflow:

1. Review each room normally.
2. Add reviewed rooms to a draw queue.
3. Resolve continuity across the queued rooms.
4. Preview and draw the canonical resolved result once.

## Prerequisites

- Windows workstation with the repository dependencies already used by the
  pipeline.
- Python test environment configured for existing `tests/ml` tests.
- At least two reviewed normalized room-shell plans in the same project
  coordinate frame.

## Studio Workflow

1. Load and review a normalized room-shell plan.
2. Select `Add to Draw Queue` in the review dialog after all required review
   decisions are complete.
3. Repeat for every adjacent room that should be drawn together.
4. Open the queue view and confirm that every entry is `eligible`.
5. Select `Resolve and Draw Queue`.
6. Review the continuity preview and confirm native creation.

The first milestone must not draw each room immediately when it is added to the
queue.

## CLI Fixture Workflow

1. Generate or load reviewed normalized plans:

   ```powershell
   python execution/room_shell_topology.py `
     --action-plan .tmp/room_a_ai_revit_action_plan.json `
     --review-handoff .tmp/room_a_ai_revit_review.json `
     --output .tmp/room_a_normalized_room_shell_plan_reviewed.json

   python execution/room_shell_topology.py `
     --action-plan .tmp/room_b_ai_revit_action_plan.json `
     --review-handoff .tmp/room_b_ai_revit_review.json `
     --output .tmp/room_b_normalized_room_shell_plan_reviewed.json
   ```

2. Create or update a queue manifest:

   ```powershell
   python execution/element_continuity.py `
     --create-queue .tmp/project_continuity_draw_queue.json `
     --normalized-plan .tmp/room_a_normalized_room_shell_plan_reviewed.json `
     --normalized-plan .tmp/room_b_normalized_room_shell_plan_reviewed.json `
     --project-context config/project_context.json
   ```

3. Resolve continuity:

   ```powershell
   python execution/element_continuity.py `
     --queue .tmp/project_continuity_draw_queue.json `
     --project-context config/project_context.json `
     --tolerance column_footprint_gap_m=0.10 `
     --output .tmp/project_continuity_resolved_plan.json
   ```

4. Validate preview without opening Revit:

   ```powershell
   python execution/revit_execution_preview.py `
     --plan .tmp/project_continuity_resolved_plan.json `
     --output .tmp/project_revit_execution_preview.json
   ```

5. In Revit Studio, load the resulting
   `.tmp/project_continuity_resolved_plan.json` through the JSON file filter and
   select `Create Approved`. Native creation uses `canonical_actions[]` from
   the continuity artifact.

## Expected Positive Cases

- The queue accepts multiple reviewed room plans and stores exact source
  identities.
- Two adjacent-room column fragments become exactly one canonical column action.
- Two shifted but compatible beams become exactly one canonical beam action with
  `axis_selection=centered` when neither source has stronger evidence.
- Adjacent floor and ceiling candidates at equivalent elevations become
  continuous canonical slab actions.
- Slightly shifted compatible wall continuations become one canonical wall and
  preserve all source IDs.
- Hosted openings on superseded walls remap to one canonical wall host.

## Expected Negative Cases

- A changed source file makes the queue entry stale and blocks drawing.
- Nearby candidates of different categories do not merge.
- Close beams at different elevations do not merge.
- Split-level floor or ceiling slabs do not merge.
- Two walls that only meet at a corner do not merge.
- A chain where A matches B and B matches C but A conflicts with C becomes
  review-required instead of one invalid canonical group.
- Missing, demo-only, inconsistent, or invalid transforms block automatic
  queued continuity.

## Validation Commands

```powershell
python -m pytest tests/ml/test_element_continuity.py
python -m pytest tests/ml/test_revit_execution_preview.py
dotnet test ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj --no-restore /p:BuildStudioUi=false
```

## Current Validation Notes

- `python -B` AST parsing passed on 2026-06-16 for `execution/element_continuity.py`, `execution/revit_execution_preview.py`, and the related queue/preview tests.
- Queue CLI smoke validation passed on 2026-06-16: `--create-queue` wrote `continuity_draw_queue`, `--queue` wrote `continuity_resolved_plan`, and the resolved artifact reported `queued_room_count`.
- Python smoke validation passed on 2026-06-16: two queued adjacent column fragments produced one canonical column and preview reported one `continuity_resolved_plan` column.
- Python smoke validation passed on 2026-06-16 for beam, slab, and wall continuity: shifted beams produced one centered canonical beam, adjacent floor/ceiling slabs produced continuous canonical profiles, and shifted wall continuations produced one canonical wall with hosted opening remap metadata.
- `python -m py_compile ...` hit a Windows `__pycache__` access-denied write issue after queue changes, so `python -B` syntax/import and smoke checks were used instead.
- `python -m pytest ...` could not run on 2026-06-16 because `pytest` is not installed in the active Python environment.
- `dotnet test ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj --no-restore /p:BuildStudioUi=false` passed on 2026-06-16 after adding review-dialog queue persistence coverage: 72 passed, 0 failed.

## Review Checklist

- `continuity_draw_queue.entries[]` contains only reviewed normalized room plans.
- Queue validation blocks stale, missing, incomplete, or unsafe entries.
- `canonical_actions[]` contains only executable canonical actions.
- `superseded_actions[]` maps each absorbed source action to one canonical ID.
- `continuity_groups[]` records compatibility checks and merge rationale.
- `non_merge_reasons[]` explains every nearby considered pair that did not
  merge.
- Effective continuity tolerances appear in the artifact and match project
  context or runtime overrides.
- Native creation uses canonical actions only; superseded actions are audit
  records.
