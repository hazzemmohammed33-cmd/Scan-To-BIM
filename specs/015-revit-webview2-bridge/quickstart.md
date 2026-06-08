# Quickstart: Revit WebView2 Execution Bridge

## 1. Prerequisites

- Autodesk Revit 2024
- WebView2 Evergreen Runtime
- .NET SDK capable of building net48 and net10 projects
- Node/npm for the React UI
- `scan2bim` Python environment
- Local Ollama with the configured Revit planning model

Production must use packaged UI assets. Use localhost only for explicit
developer-mode testing.

## 2. Build The Web UI

```powershell
Push-Location .\ScanToBim.Studio.Ui
npm ci
npm run lint
npm test
npm run build
Pop-Location
```

Expected output:

```text
ScanToBim.Studio.Ui/dist/
```

The Revit add-in build/deploy must copy this folder to `StudioUi` beside the
add-in assembly.

## 3. Run Automated Validation

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj

dotnet test `
  .\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"

conda run -n scan2bim python -m pytest `
  .\tests\ml\test_ollama_revit_sidecar.py `
  .\tests\ml\test_revit_action_plan_fallback.py `
  .\tests\ml\test_revit_action_plan_review.py `
  .\tests\ml\test_revit_execution_preview.py

dotnet build `
  .\ScanToBIM-Studio\ScanToBIM-Studio.sln `
  -c Release `
  -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
```

## 4. Deploy

Close Revit, then run:

```powershell
powershell -ExecutionPolicy Bypass -File `
  .\ScanToBIM-Studio\deploy-revit-2024.ps1
```

Verify the deployed add-in directory contains:

- `ScanToBIMStudio.dll`
- WebView2 managed/native runtime files required by the package
- `StudioUi/index.html` and hashed assets
- deployed host settings

## 5. Modeless Host Smoke

1. Open a Revit 2024 document.
2. Click the integrated Scan-to-BIM Studio ribbon command.
3. Verify one modeless window opens within 5 seconds when services are ready.
4. Invoke the command again and verify the same window is focused.
5. Verify production navigation uses the packaged virtual origin.
6. Attempt external navigation and an unknown host message; both must be
   rejected without raising `ExternalEvent`.

## 6. Pipeline And Review Smoke

1. Drop or select a supported XYZ/TXT point cloud.
2. Start processing and observe queued/running/succeeded or a clear failure.
3. Verify the API job publishes review, AI action plan, normalized room-shell
   plan, and execution-preview artifacts in that order.
4. Verify preview counts for walls, floors, ceilings, doors, windows, columns,
   beams, generated family types, fallback openings, approvals, review-only
   items, and coordinates.
5. Verify every main review row has a decision control.
6. Verify non-actionable diagnostics appear only in collapsed developer
   details.
7. Save decisions and verify a reviewed plan plus regenerated preview are
   returned with a new exact identity.
8. Verify confirmation contains concise counts and no warning dump.

## 7. Chat Separation Smoke

1. Ask chat to approve an opening or adjust a supported wall thickness.
2. Verify the request goes to the local API and sidecar.
3. Verify an invalid action ID, path, transform, or operation is rejected.
4. Verify an accepted patch writes a reviewed plan and refreshed preview.
5. Enter "draw it" and verify no native host message or Revit execution occurs.

## 8. ExternalEvent Execution Smoke

1. With an eligible reviewed plan, click Draw.
2. Verify the UI receives `queued` then `executing`.
3. Verify the existing 014 executor creates approved native elements and writes
   `*_revit_execution_result.json`.
4. Verify created, skipped, deferred, and failed outcomes appear in the Studio.
5. Queue Draw, switch the active Revit document before callback execution, and
   verify rejection before transaction start.
6. Change the reviewed plan bytes after confirmation and verify identity
   rejection.
7. Double-click Draw and verify only one request is queued/executed.
8. Trigger a required failure and verify outer rollback; trigger an optional
   family failure and verify current 014 item deferral behavior.

## 9. Regression And Audit

Run the complete current 014 suites and compare the feature diff:

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj
conda run -n scan2bim python -m pytest .\tests\ml
git diff --name-status 014-room-shell-topology...HEAD
git diff 014-room-shell-topology...HEAD -- `
  PointCloudEngine PipelineRunner execution ml ScanToBIM-Studio PointCloudPipeline.Api ScanToBim.Studio.Ui
```

Confirm:

- no 010 segmentation/detection/classification implementation was restored
- 014 action-plan, coordinate, family, ledger, transaction, and result behavior
  remains authoritative
- legacy and WebView creation paths call the same shared executor
- generated files remain untracked under job folders or `.tmp/`

## 10. Documentation Evidence

Update `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md` with the final
host/process/API/ExternalEvent boundaries. Record automated counts and Revit
smoke evidence only after implementation; do not reuse historical 014 results
as proof of this feature.

## Current Contract Baseline

- 2026-06-08: `conda run -n scan2bim python -m pytest .\tests\ml\test_revit_action_plan_review.py .\tests\ml\test_revit_action_plan_fallback.py`
  passed 7 tests.
- 2026-06-08: `npm test -- App.test.tsx` in `ScanToBim.Studio.Ui` passed 6 tests.
- 2026-06-08: `dotnet test .\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj -c Release -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024" -p:BuildStudioUi=false`
  passed 60 tests.
- 2026-06-08: `dotnet build .\ScanToBIM-Studio\ScanToBIM-Studio.sln -c Release -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"`
  passed with packaged React UI output copied to `StudioUi/`.
- 2026-06-08: Packaged add-in inventory confirmed `ScanToBIMStudio.dll`,
  `Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.Wpf.dll`,
  `runtimes/win-x64/native/WebView2Loader.dll`, `StudioHostSettings.json`, and
  `StudioUi/index.html` in the Release output.
