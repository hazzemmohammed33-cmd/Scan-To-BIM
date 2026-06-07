# Quickstart: Context-Aware AI Revit Reconstruction

## 1. Produce Compact Revit AI Handoff

Run the integrated pipeline or mode runner until the room folder contains:

```text
*_ai_revit_review.json
```

Example existing handoff:

```text
D:\ITI\PCO project\PointCloudPipeline\.tmp\mode_runs\conferenceRoom_1\conferenceRoom_1\integration run\conferenceRoom_1_ai_revit_review.json
```

## 2. Start Ollama

```powershell
ollama --version
ollama pull qwen3:8b
Invoke-RestMethod http://127.0.0.1:11434/api/version
```

## 3. Start The AI Revit Bridge

From the repository root:

```powershell
conda run -n scan2bim python -m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765
```

Health:

```powershell
Invoke-RestMethod http://127.0.0.1:8765/health
```

Expected readiness requires:

```text
status = ok
sidecar_live = true
ollama_reachable = true
configured_model = qwen3:8b
model_available = true
```

Docs:

```text
http://127.0.0.1:8765/docs
```

The root URL may return a small sidecar link object or FastAPI not-found behavior depending on version. Use `/health` and `/docs` for validation.

## 4. Save An Action Plan Beside The Handoff

The local model is required for this step. If Ollama or the sidecar is not
reachable, `/ai/plan-file` must fail visibly and must not save a trusted
model-free action plan.

```powershell
$handoffPath = "D:\ITI\PCO project\PointCloudPipeline\.tmp\mode_runs\conferenceRoom_1\conferenceRoom_1\integration run\conferenceRoom_1_ai_revit_review.json"
$body = @{ input_path = $handoffPath } | ConvertTo-Json
Invoke-RestMethod http://127.0.0.1:8765/ai/plan-file -Method Post -ContentType "application/json" -Body $body
```

Expected output:

```text
*_ai_revit_action_plan.json
```

For the current `conferenceRoom_1` smoke input, expected action counts are:

```text
4 create_wall
1 create_floor
1 create_ceiling
review/ignore counts depend on the valid local-model decisions
```

## 5. Inspect The Action Plan

```powershell
$planPath = "D:\ITI\PCO project\PointCloudPipeline\.tmp\mode_runs\conferenceRoom_1\conferenceRoom_1\integration run\conferenceRoom_1_ai_revit_action_plan.json"
$plan = Get-Content -LiteralPath $planPath -Raw | ConvertFrom-Json
$plan.actions | Group-Object action | Select-Object Count,Name | Sort-Object Name | Format-Table -AutoSize
```

Check create actions include:

```text
schema_version
artifact_type
parameters.revit
parameters.geometry_for_revit
parameters.projection
```

The local model response itself should be decision-only. The sidecar, not Qwen,
hydrates `parameters.revit`, `parameters.geometry_for_revit`, and
`parameters.projection` from the compact review handoff.

Optional timing check for the v1 review flow:

```powershell
$timer = [System.Diagnostics.Stopwatch]::StartNew()
# Run the /ai/plan-file command above, then inspect action counts.
$timer.Stop()
$timer.Elapsed
if ($timer.Elapsed.TotalMinutes -ge 5) { throw "Planning exceeded 5 minutes" }
```

For a single-room demo, the handoff-to-reviewed-action-plan flow should remain
under 5 minutes.

## 6. Generate A Dry-Run Preview

Run:

```powershell
$timer = [System.Diagnostics.Stopwatch]::StartNew()
conda run -n scan2bim python .\execution\revit_execution_preview.py `
  --action-plan $planPath
$timer.Stop()
if ($timer.Elapsed.TotalSeconds -ge 10) { throw "Preview exceeded 10 seconds" }
```

This writes:

```text
*_revit_execution_preview.json
```

Preview must show:

```text
would create walls/floors/ceilings
review/ignore counts
projected geometry
warnings
rejections
```

No Revit document should be modified during preview.

The command exits before writing when the action-plan envelope is invalid.
Individual invalid actions are recorded in `rejections`.

## 7. Revit Add-In Flow

The add-in workspace implements:

```text
App : IExternalApplication
  creates ribbon / dockable panel

LoadAiPlanCommand : IExternalCommand
  loads and validates the action plan
  computes its SHA-256 execution identity
  shows read-only counts, coordinate status, and warnings

CreateFromAiPlanCommand : IExternalCommand
  blocks duplicate execution
  validates and confirms
  atomically creates native elements
  writes Extensible Storage, Comments, and the document execution ledger
```

Execution sequence:

```text
open Revit
click Scan to BIM / Load AI Plan
select *_ai_revit_action_plan.json
review validated create/review/ignore counts
confirm
create native walls/floors/ceilings
write *_revit_execution_result.json
```

The first native milestone permits only confirm or cancel. WebView2, point-cloud
upload, pipeline launch, chat, and action-plan editing are deferred.

Build and test outside Revit:

```powershell
dotnet build "D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio\ScanToBIM-Studio.sln"
dotnet test "D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj"
```

### Office_1 Interactive Smoke

Expected preview:

```text
3 walls
1 floor
1 ceiling
2 review groups
1 ignored action
0 rejected actions
1 advisory merge warning
```

Checklist:

1. Load the saved Office_1 action plan.
2. Verify the read-only preview counts and warning.
3. Cancel and verify no elements or successful execution-ledger record exist.
4. Reload, confirm, and verify 5 native elements are committed.
5. Inspect Extensible Storage for source IDs, candidate ID, action ID/type,
   confidence, reason, plan path, and execution identity.
6. Inspect Comments for the readable audit summary.
7. Verify `*_revit_execution_result.json` reports `committed`.
8. Load a disposable copy, modify its bytes before confirmation, and verify the
   immediate pre-transaction identity recheck blocks execution.
9. Run the same unchanged plan again and verify duplicate execution is blocked.
10. Inject a required Comments-write failure after at least one element creation
    attempt and verify the full run rolls back, no successful ledger record
    remains, and `failed_actions[]` records `action_id`, `code`, and `reason`.
11. Capture screenshots of the preview, created shell, and element properties.

Manual Revit smoke status on June 7, 2026: pending an interactive Revit session.
Do not treat native creation, rollback, metadata, or duplicate blocking as
manually verified until this checklist is completed.

Automated add-in status on June 7, 2026:

```text
dotnet test D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio\ScanToBIM-Studio.sln -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
Passed: 14, Failed: 0

dotnet test tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter BimExportStageTests
Passed: 7, Failed: 0

conda run -n scan2bim python -m pytest tests\ml\test_ollama_revit_sidecar.py
Passed: 12, Failed: 0

conda run -n scan2bim python -m pytest tests\ml\test_revit_execution_preview.py
Passed: 11, Failed: 0
```

Office_1 automated smoke evidence on June 7, 2026:

```text
review candidates: 18
candidate source IDs / levels / types / geometry: 18 / 18 / 18 / 18
executable creates with level / type / geometry / projection / source IDs: 5 / 5 / 5 / 5 / 5
coordinate system: local_survey_origin
local-to-project transform: identity
local placement allowed for demo: true

/ai/plan-file elapsed: 14.494 seconds
actions: 3 create_wall, 1 create_floor, 1 create_ceiling,
         1 review, 1 ignore, 1 merge_wall_fragments warning

preview elapsed: 1.255 seconds
preview: 3 walls, 1 floor, 1 ceiling, 2 review groups,
         1 ignored action, 0 rejected actions, 1 advisory merge warning
```

The automated implementation is complete. The remaining evidence is the
interactive Revit smoke and screenshots in tasks T035 and T036; no Revit MCP or
desktop-control tool was available in the implementation session.

## 8. Validation Commands

```powershell
conda run -n scan2bim python -m py_compile .\ml\ollama_revit_sidecar.py .\execution\revit_execution_preview.py
conda run -n scan2bim python -m pytest .\tests\ml\test_ollama_revit_sidecar.py .\tests\ml\test_revit_execution_preview.py
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter BimExportStageTests
```

Manual sidecar smoke:

```powershell
Invoke-RestMethod http://127.0.0.1:8765/health
```

Required-model failure smoke:

```powershell
# Stop Ollama or point OLLAMA_URL to an unused loopback port, then call /ai/plan-file.
# Expected: not-ready/model-unavailable error and no trusted
# *_ai_revit_action_plan.json. The existing *_ai_revit_review.json remains the
# deterministic fallback deliverable.
```
