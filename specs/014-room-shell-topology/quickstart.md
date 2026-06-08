# Quickstart: Room Shell Topology

## 1. Generate A Normalized Plan

Start with paired validated artifacts and authoritative point-cloud metadata:

```powershell
$plan = "D:\path\to\office_1_ai_revit_action_plan.json"
$review = "D:\path\to\office_1_ai_revit_review.json"
conda run -n scan2bim python .\execution\room_shell_topology.py `
  --action-plan $plan `
  --review-handoff $review
```

Expected artifact:

```text
office_1_normalized_room_shell_plan.json
```

Inspect the new decisions:

```powershell
$shell = Get-Content .\office_1_normalized_room_shell_plan.json -Raw |
  ConvertFrom-Json
$shell.coordinate_status
$shell.actions | Group-Object action | Select-Object Count, Name
$shell.consolidations
```

Required output characteristics:

- four closed floor-to-ceiling shell walls
- canonical metadata-derived `local_to_project` matrix
- grouped door/window estimates plus rounded targets
- `create_column` and `create_beam` actions when supported evidence exists
- consolidation provenance for overlapping compatible actions
- inferred walls/openings pending per-item approval

## 2. Automated Validation

```powershell
conda run -n scan2bim python -m pytest `
  .\tests\ml\test_room_shell_topology.py `
  .\tests\ml\test_revit_execution_preview.py

dotnet test `
  .\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"

dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj

dotnet build `
  .\ScanToBIM-Studio\ScanToBIM-Studio.sln `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
```

The June 7, 2026 baseline before this correction recorded:

- `tests/ml`: 60 passed
- Revit add-in tests: 36 passed
- full .NET suite: 122 passed
- Revit 2024 Release build: 0 warnings, 0 errors
- hidden-wall benchmark: 10/10
- open-door host benchmark: 10/10

These are historical baseline values, not proof of the new transform,
structural, generated-type, consolidation, or optional-deferral behavior.
Record new counts only after implementation.

Implementation validation on June 8, 2026:

- complete `tests/ml` suite: `73 passed`
- Revit add-in tests: `51 passed`
- complete PointCloudPipeline .NET suite: `128 passed`
- Revit 2024 add-in Release project build using an isolated output directory:
  succeeded with `0` warnings and `0` errors
- normal Release solution output remained locked by the running Revit process
  (`Autodesk Revit`, PID `72816`); close Revit before deployment or rebuilding
  `bin\Release\net48\ScanToBIMStudio.dll`

Fixture and success-criterion results on June 8, 2026:

- SC-003 hidden-wall manifest: passed; inferred side remains explicitly
  inferred and the shell closes
- SC-005 open-door manifest: passed; grouped evidence selects the reviewed
  completed host wall
- SC-013 structural grouping: passed; three compatible column fragments emit
  one `create_column` action with complete source provenance
- SC-017 adjacent-room manifest: passed with `0.000 m` shared-boundary error,
  below the `0.050 m` threshold
- SC-019 overlapping compatible structural actions: passed; one canonical
  action is retained with superseded provenance
- SC-020 touching beams and different-host windows: passed; zero false merges

## 3. Required New Fixtures

Validate:

1. Three nearby vertically overlapping column segments emit one
   `create_column` action with all source IDs.
2. Column segments with less than 60% vertical overlap remain separate.
3. Collinear compatible beam fragments emit one union centerline.
4. A fragmented window estimate is rounded to 0.05 m and realizes through an
   existing, reused generated, duplicated, or raw fallback result.
5. Repeated equal targets across rooms create at most one generated type.
6. Subtransaction failure for one optional item leaves no type/instance residue
   and does not remove the required shell.
7. Overlapping compatible actions consolidate once; touching or incompatible
   actions do not merge.
8. Two adjacent rooms using shared metadata align within 50 mm without manual
   placement.
9. Missing transform metadata blocks non-demo execution.

## 4. Deploy Revit 2024 Add-In

Close Revit, then:

```powershell
powershell -ExecutionPolicy Bypass -File `
  .\ScanToBIM-Studio\deploy-revit-2024.ps1
```

Reopen Revit 2024 after deployment.

## 5. Interactive Review

1. Load a schema `1.1` normalized plan.
2. Verify every main-table row has an enabled decision.
3. Expand diagnostics only when needed; they must not appear as disabled rows.
4. Approve or reject inferred walls and openings independently.
5. Verify the confirmation contains concise counts for all categories, type
   creation/reuse, fallback, consolidation, review, and coordinate status.
6. Verify detailed warning lists are absent from the confirmation.

## 6. Interactive Creation

Verify:

- floor, four complete host walls, and ceiling are correctly geolocated
- door/window sizes come from verified Revit family types, not raw fragments
- missing suitable types are duplicated/resized and named `ScanToBIM_*`
- a matching generated type is reused on the next room/rerun
- approved raw opening fallback occurs only after family attempts fail
- columns and beams are native `FamilyInstance` elements
- overlapping compatible actions create one native element
- all merged source and superseded action IDs are preserved
- one optional failure is reported deferred while the shell commits
- required transform/metadata/ledger failure rolls back the whole room

## 7. Multi-Room Coordinate Check

Run two adjacent room artifacts sourced from the same scan/project metadata.
Inspect both normalized matrices and projected shared boundaries. Create both
in the same Revit document and verify shared-boundary alignment is within
`0.05 m`. No manual translation, rotation, or origin entry is allowed.

## 8. Evidence To Capture

- actionable topology review and collapsed diagnostics
- concise final confirmation
- window using an existing or generated native type
- native column and beam properties
- adjacent rooms in correct shared coordinates
- execution result showing consolidation and optional deferral
- metadata showing source IDs, superseded IDs, transform identity, and type
  realization

## 9. Generated Artifact Policy

Keep smoke artifacts and screenshots in the selected run folder or `.tmp/`.
Do not stage Revit binaries, temporary artifacts, credentials, or unrelated
worktree changes.
