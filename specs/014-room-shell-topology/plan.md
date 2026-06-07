# Implementation Plan: Room Shell Topology

**Branch**: `014-room-shell-topology` | **Date**: 2026-06-07 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/014-room-shell-topology/spec.md`

## Summary

Add a deterministic room-shell normalization step between the hydrated AI/Revit
action plan and native Revit execution. For one selected orthogonal four-sided
room, the step selects the dominant floor/ceiling pair, normalizes boundary-wall
vertical extents, snaps and extends wall centerlines to a closed footprint,
proposes evidence-backed missing walls, and derives rectangular door/window
opening candidates on completed host walls.

The normalized artifact remains non-executable until each inferred wall and
opening has an explicit per-item approval. A modal WPF review window replaces
the current count-only confirmation dialog for topology plans. The Revit command
then creates floor, complete walls, approved rectangular openings, optional
available hosted families, and ceiling in one atomic transaction. A valid
approved opening remains executable when no suitable family is loaded; only the
family placement is deferred.

## Technical Context

**Language/Version**: Python 3.11 deterministic topology tool; C# `net48` Revit 2024 add-in; existing C# `net10.0` pipeline contracts remain upstream  
**Primary Dependencies**: Python standard library; `System.Text.Json` 8.0.5; WPF; Autodesk Revit 2024 API; xUnit 2.9.2; pytest  
**Storage**: Versioned local JSON action-plan and topology artifacts; in-memory review state; Revit Extensible Storage and `DataStorage`; generated smoke artifacts under `.tmp/`  
**Testing**: pytest contract/geometry tests; xUnit validator, preview, approval, and non-Revit orchestration tests; add-in build against Revit 2024; interactive Office_1 Revit smoke  
**Target Platform**: Local Windows workstation with Autodesk Revit 2024, .NET SDK, PowerShell, and Conda `scan2bim`  
**Project Type**: Mixed deterministic pipeline tool plus in-process Revit desktop add-in  
**Performance Goals**: Produce the normalized single-room topology preview in under 10 seconds; render and validate a review model without blocking Revit beyond the existing single-room command flow  
**Constraints**: Offline/local; one selected room; orthogonal four-sided v1 footprint; metric JSON coordinates converted only at the Revit boundary; no AI-authored executable geometry; per-item approval for inferred walls/openings; room-level execution blocking; one atomic Revit transaction  
**Scale/Scope**: Tens of source segments and fewer than 20 topology actions for one room; walls, one floor, one ceiling, rectangular wall openings, and optional already-loaded hosted door/window symbols

## Constitution Check

*GATE: Passed before Phase 0 and re-checked after Phase 1.*

- **Deterministic execution boundaries**: PASS. New
  `execution/room_shell_topology.py` owns footprint selection, normalization,
  inference, opening projection, validation, and artifact writing. The Revit
  add-in owns approval validation and all Revit API calls. AI remains
  decision/explanation-only.
- **Versioned handoff contracts**: PASS with contract changes. The normalized
  topology artifact uses `schema_version: 1.0` and
  `artifact_type: normalized_room_shell_plan`. The action, approval, provenance,
  host relationship, opening geometry, and execution-order fields are specified
  under `contracts/`.
- **Fail-fast quality gates**: PASS. Missing dominant surfaces, ambiguous or
  non-orthogonal footprints, invalid closure, duplicate shell sides, unsupported
  opening geometry, unresolved hosts, absent per-item approvals, stale files,
  and Revit reference failures block execution before commit.
- **Canonical documentation**: REQUIRED. Implementation must update
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` with the normalization
  stage, artifact contract, approval state, and Revit execution order.
- **Local/offline-safe operation**: PASS. The topology tool and review UI use
  local files and deterministic code. No cloud service, paid token, or new
  runtime package is introduced.
- **Runtime source-of-truth defaults**: PASS with implementation tasks.
  Closure, orthogonality, vertical-bound, opening-size, and host-association
  tolerances must be explicit artifact inputs or checked-in project context.
  CLI overrides take precedence over context; no hidden Revit fallback may
  change geometry.
- **Analysis gate**: No unresolved HIGH or CRITICAL finding is known. A later
  `/speckit-analyze` pass must resolve any such finding before implementation.

No constitution exception is required.

## Project Structure

### Documentation

```text
specs/014-room-shell-topology/
|-- spec.md
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- normalized-room-shell-contract.md
|   `-- revit-topology-review-contract.md
`-- tasks.md
```

### Source Code

```text
execution/
`-- room_shell_topology.py

tests/ml/
`-- test_room_shell_topology.py

ScanToBIM-Studio/src/ScanToBIMStudio/
|-- Commands/
|   |-- LoadAiPlanCommand.cs
|   `-- CreateFromAiPlanCommand.cs
|-- ScanToBim/
|   |-- AiRevitActionPlanModels.cs
|   |-- RoomShellApprovalService.cs
|   |-- RevitActionPlanValidator.cs
|   |-- RevitExecutionPreflightService.cs
|   |-- RevitElementCreationService.cs
|   |-- RevitOpeningCreationService.cs
|   |-- RevitHostedFamilyService.cs
|   |-- RevitPlanPreviewService.cs
|   `-- ScanToBimSession.cs
`-- Views/
    |-- TopologyReviewWindow.xaml
    `-- TopologyReviewWindow.xaml.cs

ScanToBIM-Studio/src/ScanToBIMStudio.Tests/
|-- RoomShellApprovalServiceTests.cs
|-- RevitActionPlanValidatorTests.cs
|-- RevitOpeningGeometryTests.cs
|-- RevitExecutionPreflightServiceTests.cs
`-- RevitPlanPreviewServiceTests.cs

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Keep normalization in the existing deterministic
`execution/` layer because it must run and be tested without Revit. Extend the
existing `ScanToBIM-Studio` command bridge rather than introducing another
project. Use a modal WPF window inside `IExternalCommand`; no modeless UI or
`ExternalEvent` is needed because review completes before the command performs
Revit API work on Revit's main thread.

## Phase 0: Research Outputs

[research.md](./research.md) records these decisions:

- normalize after deterministic hydration and before native Revit execution
- emit a separate versioned normalized-room-shell artifact
- derive a four-sided footprint from floor/ceiling overlap plus wall support
- preserve observed geometry separately from executable normalized geometry
- model wall/opening inference as approval-gated actions
- use a modal WPF review window for independent approval decisions
- create rectangular wall openings with Revit 2024 `NewOpening`
- treat hosted family placement as a separate optional dependent action
- block execution at room scope when a required inferred wall is unapproved
- preserve the existing atomic transaction, metadata, ledger, and stale-plan checks

## Phase 1: Design Outputs

- [data-model.md](./data-model.md) defines shell evidence, footprint, shell wall,
  opening candidate, approval, hosted-family candidate, normalized plan, and
  state transitions.
- [contracts/normalized-room-shell-contract.md](./contracts/normalized-room-shell-contract.md)
  defines the deterministic JSON artifact and validation rules.
- [contracts/revit-topology-review-contract.md](./contracts/revit-topology-review-contract.md)
  defines modal review, per-item approval, room-level blocking, Revit creation
  order, opening/family behavior, and result reporting.
- [quickstart.md](./quickstart.md) defines automated validation and the Office_1
  interactive smoke.
- `AGENTS.md` points to this plan as the active Spec Kit plan.

## Implementation Strategy

### Track A: Deterministic Shell Normalization

1. Load and validate `*_ai_revit_action_plan.json`.
2. Select one dominant compatible floor/ceiling pair and derive the shared
   orthogonal footprint.
3. Classify wall fragments against at most one footprint side.
4. Preserve observed extents, then produce executable centerlines spanning
   corner-to-corner and floor-to-ceiling.
5. Propose unsupported boundary sides only with explicit floor, ceiling, and
   adjacent-side evidence.
6. Reject ambiguous, non-orthogonal, crossing, duplicate, or unclosed shells.
7. Write `*_normalized_room_shell_plan.json`.

### Track B: Opening And Host Resolution

1. Associate door/window evidence with one completed shell wall.
2. Infer open-door opening position from host-wall gap, floor contact, and door
   evidence rather than the displaced leaf centroid.
3. Represent each rectangular opening independently from its host wall.
4. Require positive dimensions, containment inside the host span, valid sill or
   base, non-overlap, and corner clearance.
5. Mark ambiguous host or geometry cases review-only.
6. Keep hosted-family candidates dependent on approved openings but separate
   from opening execution.

### Track C: Review And Approval

1. Load both legacy action plans and normalized topology plans, with topology
   behavior enabled only for the new artifact.
2. Present observed, normalized, extended, and inferred provenance in a modal
   WPF review window.
3. Require an explicit approve/reject state for every inferred wall and opening.
4. Persist approvals only in the in-memory loaded session; do not mutate the
   trusted source artifact.
5. Build an immutable approved execution snapshot and hash that exact snapshot
   for duplicate/stale execution checks.
6. Block only the target room when a required inferred wall is rejected or
   unapproved.

### Track D: Atomic Revit Execution

1. Preflight all levels, system types, host references, opening geometry, and
   optional family symbols.
2. Create floor, complete shell walls, approved rectangular wall openings,
   available approved hosted families, and ceiling in dependency order.
3. If a suitable family is unavailable, create the approved opening and record
   family placement as deferred review.
4. Attach structured metadata and Comments to every created wall, floor,
   ceiling, opening, and hosted family.
5. Record the approved execution snapshot in the document ledger.
6. Roll back the full transaction on required creation, metadata, or ledger
   failure.

### Track E: Verification And Documentation

1. Add pytest coverage for normalization, closure, inference, host association,
   opening validation, approvals in the artifact, and deterministic output.
2. Add xUnit coverage for model parsing, approval rules, room blocking, preview
   counts, preflight, and opening/family separation.
3. Build and test against Revit 2024.
4. Run Office_1 through normalization and verify four closed floor-to-ceiling
   walls plus approved openings.
5. Perform interactive Revit creation, rollback, metadata, duplicate, and
   missing-family smoke checks.
6. Update the canonical architecture and record smoke evidence.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| None | N/A | N/A |

## Post-Design Constitution Check

- **Deterministic execution boundaries**: PASS. Geometry generation is isolated
  in a repeatable Python tool; Revit services consume validated geometry only.
- **Versioned handoff contracts**: PASS. Both normalized-plan and review/command
  contracts define versioning, lifecycle, validation, and compatibility.
- **Fail-fast quality gates**: PASS. Invalid geometry and absent approvals are
  non-executable before any Revit transaction.
- **Canonical documentation**: PASS when the implementation task updates the
  master architecture in the same change.
- **Local/offline-safe operation**: PASS. No new external service is required.
- **Runtime source-of-truth defaults**: PASS when implementation exposes
  topology tolerances through project context/CLI precedence and records their
  effective values in the normalized artifact.
