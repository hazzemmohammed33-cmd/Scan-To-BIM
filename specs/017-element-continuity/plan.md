# Implementation Plan: Element Continuity Draw Queue

**Branch**: `017-element-continuity` | **Date**: 2026-06-16 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/017-element-continuity/spec.md`

## Summary

Add a reviewed draw queue so users can review room outputs one by one, queue
them without drawing, then resolve continuity across the queued set and draw one
canonical project-level result. The queue manifest records exact reviewed source
identities and coordinate metadata. The continuity resolver consumes the queue,
produces a `continuity_resolved_plan` with canonical actions and superseded
provenance, and the Revit/Studio creation flow executes canonical actions only.

## Technical Context

**Language/Version**: Python 3.11; C#/.NET Framework 4.8 Revit add-in and .NET test projects  
**Primary Dependencies**: Python standard library/pytest; Autodesk Revit 2024 API; WPF; WebView2; `System.Text.Json`; existing Revit review services  
**Storage**: Versioned local JSON artifacts: draw queue manifest, normalized room-shell plans, continuity-resolved plan, preview/result artifacts  
**Testing**: pytest for artifact resolver/queue behavior; xUnit through `dotnet test`; deterministic adjacent-room fixtures; preview/build smoke checks  
**Target Platform**: Windows workstation, Autodesk Revit 2024, local/offline pipeline  
**Project Type**: Mixed Python artifact-normalization stage plus C# Revit desktop add-in and API review workflow  
**Performance Goals**: Queue validation and continuity resolution for up to 200 proposed candidates completes in under 10 seconds after project-coordinate normalization is available  
**Constraints**: No cloud dependency; no learned-model authority for geometry merges; no destructive post-creation Revit element merging in v1; queued sources require valid shared project coordinates  
**Scale/Scope**: Multi-room reviewed draw queue; v1 categories are walls, floors, ceilings, columns, and beams; hosted openings are remapped only as dependents of canonical walls

## Constitution Check

*GATE: Passed before research and re-checked after design.*

- **Deterministic execution boundaries**: Queue validation and continuity
  grouping live in deterministic Python/C# code, not manual agent steps. Inputs:
  reviewed normalized room-shell plans plus project context. Outputs: draw queue
  manifest, continuity-resolved plan, preview/result artifacts. Errors: stale
  source identity, unsafe coordinates, invalid tolerance profile, malformed
  queue/continuity schema, ambiguous merge group, unresolved hosted remap.
- **Versioned handoff contracts**: The queue manifest and continuity-resolved
  plan use documented schema fields in
  `contracts/continuity-resolved-plan-contract.md`, including source identities,
  effective tolerances, canonical actions, superseded actions, continuity
  groups, hosted remaps, summary counts, diagnostics, and warnings.
- **Fail-fast quality gates**: Stale queue entries, missing/deleted source
  files, demo-only or inconsistent transforms, duplicate canonical IDs, invalid
  finite geometry, contradictory groups, and unresolved required approvals block
  automatic queue drawing before native creation.
- **Canonical documentation**: This change updates
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with the draw queue,
  continuity artifact, supported categories, defaults, fail-fast behavior, and
  review/draw handoff.
- **Local/offline-safe operation**: Queueing and continuity run from local JSON
  artifacts and Revit project context. No cloud service, paid token path, or
  learned sidecar is required. Generated queue and smoke artifacts remain under
  `.tmp/` or job output folders.
- **Runtime source-of-truth defaults**: Continuity tolerances are reconciled
  across `config/project_context.json`, `PointCloudEngine/Bim/RevitProjectContext.cs`,
  Python defaults, CLI/runtime overrides, contract docs, quickstart examples,
  and smoke output with precedence `CLI > project context > built-in`.
- **Analysis gate**: GitNexus impact analysis was rerun on 2026-06-16. The new
  Python queue resolver file is not yet indexed, so `build_continuity_plan`
  returned `Target not found`. `build_preview` returned LOW risk with 1 direct
  caller. Existing C# contracts remain sensitive: `AiRevitActionPlan` returned
  HIGH risk with 9 direct dependents and 3 affected processes, and
  `RevitActionPlanValidator` returned HIGH risk with 10 direct dependents and 3
  affected processes through load/draw/create flows. Queue implementation should
  keep C# changes small and covered by Studio tests. Re-run GitNexus
  `detect_changes()` before commit.

## Project Structure

### Documentation

```text
specs/017-element-continuity/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   `-- continuity-resolved-plan-contract.md
|-- checklists/
|   `-- requirements.md
`-- tasks.md

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

### Source Code

```text
config/
`-- project_context.json

PointCloudEngine/
`-- Bim/RevitProjectContext.cs

execution/
|-- element_continuity.py
|-- revit_execution_preview.py
`-- room_shell_topology.py

PointCloudPipeline.Api/
`-- RevitReview/
    |-- RevitReviewService.cs
    `-- RevitReviewModels.cs

ScanToBIM-Studio/src/
|-- ScanToBIMStudio/
|   |-- Commands/
|   |   |-- LoadAiPlanCommand.cs
|   |   `-- CreateFromAiPlanCommand.cs
|   |-- ScanToBim/
|   |   |-- AiRevitActionPlanModels.cs
|   |   |-- RevitActionPlanValidator.cs
|   |   |-- RevitExecutionPreflightService.cs
|   |   |-- RevitElementCreationService.cs
|   |   `-- RevitExecutionResultWriter.cs
|   |-- Services/
|   `-- Views/
`-- ScanToBIMStudio.Tests/

tests/
|-- ml/
|   |-- element_continuity_fixtures.py
|   |-- test_element_continuity.py
|   `-- test_revit_execution_preview.py
`-- evaluation/fixtures/element_continuity/
```

**Structure Decision**: Extend the existing artifact-based room-shell and Revit
handoff path. Add a reviewed draw queue contract around existing reviewed
normalized room plans, keep continuity resolution deterministic in Python, and
teach the Revit/Studio consumers to validate and execute canonical queue output.
Do not add a destructive Revit merge command in v1.

## Design And Delivery

### Phase 0: Research

1. Decide queue-first workflow and reject post-draw destructive normalization
   for v1.
2. Define queue manifest identity, stale-source validation, and review-state
   requirements.
3. Define category-specific continuity rules and evidence-strength axis
   selection.
4. Define tolerance ownership, defaults, precedence, and artifact reporting.
5. Define hosted dependency remap behavior after wall continuity.

Output: [research.md](./research.md)

### Phase 1: Contracts And Models

1. Add a draw queue manifest contract for reviewed room entries.
2. Add `continuity_resolved_plan` schema `1.0`.
3. Add models for queue entries, continuity candidates, groups, canonical
   actions, superseded actions, tolerance profile, non-merge reasons, and host
   remaps.
4. Specify fail-fast behavior for stale sources, coordinates, tolerances,
   grouping, ambiguity, and hosted dependencies.
5. Specify preview/result reporting for queue counts, merged counts, canonical
   IDs, superseded IDs, merged source IDs, rooms involved, and non-merge reasons.

Outputs: [data-model.md](./data-model.md), [contracts](./contracts/),
[quickstart.md](./quickstart.md)

### Phase 2: Implementation Tracks

1. **Queue UX/API track**: add `Add to Draw Queue`, queue inspection, stale
   source validation, and queue persistence for reviewed normalized rooms.
2. **Contract/default track**: add queue and continuity contracts, tolerance
   defaults, config loading, fixture builders, and artifact identity fields.
3. **Continuity stage track**: implement stable grouping, category-specific
   compatibility checks, canonical geometry generation, merge rationale, and
   non-merge diagnostics in `execution/element_continuity.py`.
4. **Preview/Revit track**: accept continuity-resolved queue output anywhere
   normalized room-shell plans are accepted, validate canonical/superseded
   action state, and execute only canonical actions.
5. **Hosted dependency track**: remap hosted openings/families to canonical wall
   hosts, or mark them review-only when the host is no longer unique.
6. **Validation/docs track**: add queue, stale-source, positive/negative
   continuity fixtures, performance smoke, and canonical architecture updates.

## Dependency Order

1. Queue manifest contract, source identity validation, and test fixtures.
2. Queue UI/API workflow for reviewed normalized rooms.
3. Python continuity grouping and canonicalization over queued sources.
4. Preview validation for continuity artifacts.
5. Revit action model/preflight/execution support for canonical-only creation.
6. Hosted dependency remapping.
7. Regression tests, smoke fixtures, canonical docs, and final review.

## Post-Design Constitution Check

- Deterministic ownership is assigned to local queue validation, Python
  continuity resolution, and existing C# validation/execution consumers.
- Cross-stage fields are versioned and documented in contracts and data model.
- Automatic queue drawing fails fast on stale sources, unsafe coordinates,
  invalid defaults, and ambiguous or contradictory grouping.
- Runtime defaults have named owners and must be reported in output artifacts.
- No cloud service, learned-sidecar requirement, or new external dependency is
  introduced.
- Canonical architecture updates are required by the implementation task list.

## Complexity Tracking

No constitution violation is required. The queue extends the existing reviewed
artifact handoff instead of introducing a new storage service or destructive
Revit post-processing command.
