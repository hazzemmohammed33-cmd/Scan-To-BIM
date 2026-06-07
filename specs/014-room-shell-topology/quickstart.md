# Quickstart: Room Shell Topology

## 1. Prerequisites

Start from a validated action plan:

```text
*_ai_revit_action_plan.json
```

For Office_1, retain the existing file as before/after evidence.

## 2. Generate The Normalized Plan

```powershell
$plan = "D:\path\to\office_1_ai_revit_action_plan.json"
conda run -n scan2bim python .\execution\room_shell_topology.py `
  --action-plan $plan
```

Expected output:

```text
office_1_normalized_room_shell_plan.json
```

Inspect:

```powershell
$shell = Get-Content .\office_1_normalized_room_shell_plan.json -Raw |
  ConvertFrom-Json
$shell.footprint
$shell.actions | Group-Object action | Select-Object Count, Name
```

Required Office_1 proposal:

- four shell wall sides
- walls share one floor-to-ceiling span
- missing/occluded boundary marked inferred
- shortened wall extended to its corners
- door/window evidence represented as host-wall opening candidates
- inferred walls and openings begin pending per-item approval

## 3. Automated Validation

```powershell
conda run -n scan2bim python -m pytest `
  .\tests\ml\test_room_shell_topology.py

dotnet test `
  .\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"

dotnet build `
  .\ScanToBIM-Studio\ScanToBIM-Studio.sln `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
```

## 4. Deploy Revit 2024 Add-In

Close Revit, then:

```powershell
powershell -ExecutionPolicy Bypass -File `
  .\ScanToBIM-Studio\deploy-revit-2024.ps1
```

Reopen Revit 2024 after deployment so it loads the new DLL.

## 5. Interactive Review

1. Open the disposable Revit test project.
2. Load `*_normalized_room_shell_plan.json`.
3. Verify observed, normalized, extended, and inferred items are distinct.
4. Approve or reject every inferred wall and opening independently.
5. Verify rejecting a required inferred wall disables confirmation for that
   room and creates nothing.
6. Approve the required inferred wall and selected openings.
7. Confirm the executable counts and deferred family items.

## 6. Interactive Creation

Verify:

- floor is created
- four complete walls meet floor and ceiling
- wall endpoints close at all corners
- approved rectangular openings cut their host walls
- unavailable families are reported deferred while openings remain
- ceiling is created after shell-dependent work
- metadata identifies source IDs, provenance, host key, approval, and snapshot
- execution result reports `closed_host_ready`

## 7. Rollback And Duplicate Checks

1. Force an approved opening failure and verify zero elements from the run
   remain.
2. Force metadata failure after wall/opening creation starts and verify full
   rollback.
3. Change the normalized-plan file while confirmation is open and verify stale
   execution is blocked.
4. Execute the same approved snapshot again and verify the ledger blocks it.
5. Change an approval decision and verify the new snapshot has a different
   identity.

## 8. Success Evidence

Capture:

- topology review window
- closed four-wall Revit shell
- approved door/window openings
- deferred family warning when applicable
- element properties/metadata
- committed execution result
- before/after Office_1 comparison

