# ScanToBIM Studio Revit Add-In

Standalone Revit 2024 add-in for loading validated AI action plans or normalized
room-shell plans, reviewing inferred topology, and atomically creating floors,
closed floor-to-ceiling walls, approved openings/hosted families, and ceilings
plus grouped native columns and beams with audit metadata.

## Build

```powershell
dotnet build ".\ScanToBIM-Studio\ScanToBIM-Studio.sln" -c Release
```

The default API reference is `C:\Program Files\Autodesk\Revit 2024`. Override
`RevitInstallPath` when building for another installed Revit API.

## Install

Close Revit, then run:

```powershell
.\ScanToBIM-Studio\deploy-revit-2024.ps1
```

The script refuses to deploy while Revit is running because Revit keeps the
loaded assembly locked until the process exits. It also publishes the Pipeline
API into the deployed add-in's `Backend` folder and configures the packaged
Studio to start that API automatically on `http://127.0.0.1:5055`. If a prior
Pipeline API instance is running from this repository's publish output or the
installed `Backend` folder, the script stops it before replacing files; Studio
starts the refreshed instance the next time it opens.

After deployment, reopen Revit 2024. The installed manifest points directly to:

```text
C:\ProgramData\Autodesk\Revit\Addins\2024\ScanToBIMStudio\ScanToBIMStudio.dll
```

The deployed Pipeline API executable is:

```text
C:\ProgramData\Autodesk\Revit\Addins\2024\ScanToBIMStudio\Backend\PointCloudPipeline.Api.exe
```

Cleaning or rebuilding `Debug` does not update these files. Use the deployment
script, which performs a `Release` build/API publish and prints the deployed
assembly hash.

For source-tree troubleshooting, the Pipeline API can be started without the
AI services:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\start-studio-services.ps1 -NoOllama -NoSidecar
```

Manual installation:

Copy:

```text
ScanToBIM-Studio\src\ScanToBIMStudio\ScanToBIMStudio.addin
```

to:

```text
%APPDATA%\Autodesk\Revit\Addins\2024\
```

The manifest points to the Release assembly in this repository. Keep all files
in `src\ScanToBIMStudio\bin\Release\net48\` together.

## Supported Plans

- `*_ai_revit_action_plan.json`: legacy read-only preview and shell creation.
- `*_normalized_room_shell_plan.json`: topology review, four-wall closure,
  shared floor/ceiling footprint, metadata-derived project placement,
  consolidated actions, approved openings, reusable/generated hosted family
  types, and optional native columns/beams.

Normalized plans preserve metric JSON geometry. Revit unit conversion and
level-relative offsets are applied only inside the add-in.

`execution\run_room_to_revit.ps1` now generates the compact review handoff,
AI action plan, normalized room-shell plan, and a preview of that normalized
plan. Load the printed `*_normalized_room_shell_plan.json` path in Revit.
The Ollama sidecar is a persistent local service. Normal runs reuse an existing
AI action plan when the model-relevant handoff content and configured model are
unchanged. Pass `-Force` only when every artifact, including the AI decisions,
must be regenerated.

## Native Category Coverage

| Category | Current behavior |
|---|---|
| Walls | Closed, normalized native Revit walls |
| Floors | Native Revit floor using the shared footprint |
| Ceilings | Native Revit ceiling using the shared footprint |
| Doors/Windows | Related host-wall evidence is grouped and rounded, then matched to an existing or reusable generated type. The nearest resizable type is duplicated when needed. Candidate approval authorizes one grouped-evidence raw opening fallback after family attempts fail |
| Columns/Beams | Columns prefer architectural `M_Rectangular Column` content. Related fragments are grouped and consolidated. Thin beam soffit evidence proposes a review-gated 300 mm depth, then native families use the existing/reuse/duplicate type policy |

Schema 1.1 elements write `ScanToBimElementAuditV4`. V2 and V3 remain readable
for older runs. Optional door, window, column, and beam attempts use Revit
subtransactions; a failed optional item is deferred without deleting a valid
required room shell.

Creating an execution identity already present in the document opens a redraw
confirmation. Confirming creates another copy; cancelling leaves the document
unchanged.
