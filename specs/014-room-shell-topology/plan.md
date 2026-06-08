# Implementation Plan: Room Shell Topology

**Branch**: `014-room-shell-topology` | **Date**: 2026-06-07 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/014-room-shell-topology/spec.md`

## Summary

Extend the deterministic room-shell bridge and Revit 2024 add-in so scan
fragments become one geolocated, consolidated native model. Python will derive
the canonical metadata transform, group door/window/column/beam evidence,
estimate and round target dimensions, consolidate overlapping compatible
actions, and emit versioned actions. The add-in will reuse or duplicate and
resize compatible loaded family types, place native hosted/structural
`FamilyInstance` elements, isolate optional failures with subtransactions, and
keep required shell, metadata, and ledger work atomic. Review will contain only
actionable rows and a concise count summary.

## Technical Context

**Language/Version**: Python 3.11; C#/.NET 8 test projects and Revit 2024 add-in target
**Primary Dependencies**: Python standard library/pytest; Autodesk Revit 2024 API; WPF; `System.Text.Json`; existing PointCloudEngine BIM handoff classes
**Storage**: Versioned local JSON artifacts plus Revit Extensible Storage and document `DataStorage` execution ledger
**Testing**: pytest; xUnit through `dotnet test`; Revit 2024 compile; deterministic fixture and interactive Revit smoke validation
**Target Platform**: Windows workstation, Autodesk Revit 2024, local/offline pipeline
**Project Type**: Mixed Python pipeline stage plus C# Revit desktop add-in
**Performance Goals**: Normalized preview under 10 seconds per room; deterministic type lookup and consolidation linear or `O(n log n)` for normal single-room candidate counts
**Constraints**: No cloud dependency; Revit API calls remain on the supported main thread; metric artifacts convert to internal feet only at projection; no destructive post-creation merging; no manual transform input in normal operation
**Scale/Scope**: One selected room per artifact, multiple independently processed rooms in one shared project frame; walls, floors, ceilings, doors, windows, rectangular columns, and rectangular beams

## Constitution Check

*GATE: Passed before research and re-checked after design.*

- **Deterministic execution boundaries**: `PointCloudEngine` owns coordinate
  metadata handoff, `execution/room_shell_topology.py` owns transform
  normalization/grouping/consolidation/action generation,
  `execution/revit_execution_preview.py` owns offline validation, and
  `ScanToBIM-Studio` owns Revit catalog/type/placement/transaction behavior.
  Inputs, outputs, rejection reasons, and validation commands are documented in
  the contracts and quickstart.
- **Versioned handoff contracts**: The normalized room-shell artifact advances
  to schema `1.1`; coordinate, realization, consolidation, structural action,
  approval, and result fields are specified in `contracts/`. Existing legacy
  action-plan handling remains compatible.
- **Fail-fast quality gates**: Invalid source identities, non-finite or
  non-invertible transforms, unresolved required shell geometry, stale
  snapshots, required metadata failures, and ledger failures block or roll back
  the room. Optional native family failures produce item-scoped deferrals only
  after all permitted realization attempts fail.
- **Canonical documentation**: Update
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with metadata-derived
  coordinates, structural actions, generated family types, consolidation,
  review behavior, and item-scoped failure policy.
- **Local/offline-safe operation**: All normalization and Revit execution use
  checked-in code and local artifacts. Missing learned/AI services do not
  fabricate plans. Generated previews and smoke outputs remain under run
  folders or `.tmp/`.
- **Runtime source-of-truth defaults**: Add grouping, rounding, matching,
  verification, and overlap defaults to `config/project_context.json`,
  `PointCloudEngine/Bim/RevitProjectContext.cs`, Python CLI/config loading, the
  normalized artifact, contracts, and smoke reports with precedence
  `CLI > project context > built-in`.
- **Analysis gate**: No unresolved HIGH or CRITICAL design finding remains.
  Family parameters are verified after `Document.Regenerate`; optional work is
  enclosed in `SubTransaction`; touching geometry alone cannot consolidate.

## Project Structure

### Documentation

```text
specs/014-room-shell-topology/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- normalized-room-shell-contract.md
|   `-- revit-topology-review-contract.md
`-- tasks.md

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

### Source Code

```text
config/
`-- project_context.json

PointCloudEngine/
|-- Bim/RevitProjectContext.cs
|-- IO/AiRevitReviewArtifactWriter.cs
`-- Models/ProjectLocalTransform.cs

execution/
|-- room_shell_topology.py
|-- revit_execution_preview.py
`-- run_room_to_revit.ps1

tests/
|-- ml/room_shell_topology_fixtures.py
|-- ml/test_room_shell_topology.py
|-- ml/test_revit_execution_preview.py
`-- evaluation/fixtures/room_shell/

ScanToBIM-Studio/src/
|-- ScanToBIMStudio/ScanToBim/
|   |-- AiRevitActionPlanModels.cs
|   |-- RevitActionPlanValidator.cs
|   |-- RevitExecutionPreflightService.cs
|   |-- RevitElementCreationService.cs
|   |-- RevitHostedFamilyService.cs
|   |-- RevitProjectionService.cs
|   |-- RevitPlanPreviewService.cs
|   |-- RevitExecutionResultWriter.cs
|   |-- RevitSourceMetadataService.cs
|   `-- RoomShellApprovalService.cs
|-- ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs
|-- ScanToBIMStudio/Views/
|   |-- TopologyReviewViewModel.cs
|   `-- TopologyReviewWindow.xaml
`-- ScanToBIMStudio.Tests/
```

**Structure Decision**: Extend the existing deterministic Python stage and
Revit add-in services. Do not introduce a new service, database, or geometry
framework. Shared Revit type realization may be extracted from
`RevitHostedFamilyService.cs` into a category-neutral service when doors,
windows, columns, and beams require the same duplicate/resize/verify lifecycle.

## Design And Delivery

### Phase 0: Research

1. Define grouped-evidence sizing, rounding, generated type naming, and
   reuse-before-duplicate behavior.
2. Define canonical 4x4 metadata transform validation and ownership.
3. Define category-specific column/beam grouping and general pre-creation
   consolidation.
4. Define required atomic work versus optional item-scoped subtransactions.
5. Confirm Revit 2024 placement APIs and family type mutation constraints.

Output: [research.md](./research.md)

### Phase 1: Contracts And Models

1. Advance the normalized artifact contract to `1.1`, preserving `1.0` reads
   where fields have safe defaults.
2. Add `local_to_project`, structural candidates, type realization,
   consolidation provenance, and optional deferral models.
3. Add `create_column` and `create_beam` action validation and dependency order.
4. Specify review-table filtering and concise confirmation/result reporting.
5. Reconcile all effective numeric defaults across runtime owners and docs.

Outputs: [data-model.md](./data-model.md), [contracts](./contracts/),
[quickstart.md](./quickstart.md)

### Phase 2: Implementation Tracks

1. **Coordinate track**: extract authoritative point-cloud metadata, normalize
   to a finite invertible 4x4 matrix, stamp it into project context and
   artifacts, and use one projection implementation in preview and Revit.
2. **Topology track**: preserve existing floor-to-ceiling shell behavior,
   improve grouped opening estimates, emit column/beam candidates, and
   consolidate overlapping compatible actions before review/execution.
3. **Family track**: enumerate compatible symbols, read nominal parameters,
   round targets, reuse generated types, duplicate nearest compatible types,
   set writable dimensions, regenerate, verify within 5 mm, and place.
4. **Execution track**: keep one required room transaction; wrap each optional
   realization in a subtransaction and record a deterministic deferral on
   rollback; write metadata and ledger only for committed elements.
5. **Review track**: show only items with decisions in the main table, place
   diagnostics in collapsed details, and replace warning dumps with concise
   counts.
6. **Validation track**: add Python contract/geometry tests, C# model/preflight/
   transaction-result tests, multi-room coordinate fixtures, structural
   grouping fixtures, overlap false-merge fixtures, build, deploy, and
   interactive Revit smoke checks.

## Dependency Order

1. Contract models, defaults, and fixture builders.
2. Metadata transform and action consolidation primitives.
3. Door/window family realization and fallback behavior.
4. Column/beam grouping and native placement.
5. Optional subtransaction orchestration and result/metadata reporting.
6. Review UI simplification and final confirmation counts.
7. Full regression, canonical documentation, deployment, and interactive smoke.

## Post-Design Constitution Check

- All cross-language fields are versioned and documented.
- Runtime defaults have named owners and artifact reporting.
- Required misleading-output failures remain fail-fast.
- Optional family failures are explicit deferrals, not silent omissions.
- No new dependency or online service is introduced.
- The canonical architecture update is part of the implementation task list.
- Generated files remain disposable and untracked.

## Complexity Tracking

No constitution violation is required. The mixed Python/C# boundary and Revit
subtransactions already exist within the repository's approved architecture.
