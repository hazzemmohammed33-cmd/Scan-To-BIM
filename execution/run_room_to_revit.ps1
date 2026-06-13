param(
    [Parameter(Mandatory = $true)]
    [string]$InputFile,

    [string]$OutputRoot = ".\.tmp\mode_runs",
    [string]$OutputDirectory = "",
    [string]$RandLaEndpoint = "http://127.0.0.1:8002/predict_randla",
    [string]$OllamaModel = "qwen3:8b",
    [int]$AiSidecarPort = 8765,
    [double]$VoxelSize = 0.02,
    [int]$NormalK = 14,
    [int]$SegmentK = 18,
    [double]$SegmentAngle = 2.0,
    [int]$SegmentMinSize = 30,
    [double]$CurvatureThreshold = 0.03,
    [bool]$SegmentPlaneBoundary = $true,
    [double]$SegmentPlaneOffsetThreshold = 0.03,
    [double]$RandLaMinVote = 0.65,
    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Wait-HttpReady {
    param(
        [string]$Uri,
        [int]$TimeoutSeconds = 60
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        try {
            return Invoke-RestMethod -Uri $Uri -TimeoutSec 5
        }
        catch {
            Start-Sleep -Seconds 2
        }
    } while ((Get-Date) -lt $deadline)

    throw "Timed out waiting for $Uri"
}

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repoRoot

$resolvedInput = (Resolve-Path -LiteralPath $InputFile).Path
$roomName = [IO.Path]::GetFileNameWithoutExtension($resolvedInput)
$areaName = Split-Path -Leaf (Split-Path -Parent (Split-Path -Parent $resolvedInput))
$resolvedOutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$outputDirectory = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path (Join-Path $resolvedOutputRoot $areaName) $roomName
} else {
    [IO.Path]::GetFullPath($OutputDirectory)
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $outputDirectory = Join-Path $outputDirectory "integration run"
}
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$handoffPath = Join-Path $outputDirectory "${roomName}_ai_revit_review.json"
$planPath = Join-Path $outputDirectory "${roomName}_ai_revit_action_plan.json"
$normalizedPlanPath = Join-Path $outputDirectory "${roomName}_normalized_room_shell_plan.json"
$previewPath = Join-Path $outputDirectory "${roomName}_revit_execution_preview.json"
$projectContextPath = Join-Path $repoRoot "config\project_context.json"
$scan2BimPython = "C:\Users\Nour\miniconda3\envs\scan2bim\python.exe"
$ollamaExe = Join-Path $env:LOCALAPPDATA "Programs\Ollama\ollama.exe"

if (-not (Test-Path -LiteralPath $scan2BimPython -PathType Leaf)) {
    throw "scan2bim Python was not found: $scan2BimPython"
}
if (-not (Test-Path -LiteralPath $ollamaExe -PathType Leaf)) {
    throw "Ollama was not found: $ollamaExe"
}

if ($Force) {
    foreach ($generatedPath in @(
        $handoffPath,
        $planPath,
        $normalizedPlanPath,
        $previewPath
    )) {
        if (Test-Path -LiteralPath $generatedPath) {
            Remove-Item -LiteralPath $generatedPath -Force
        }
    }
}

Write-Host ""
Write-Host "1/5 Running integrated point-cloud pipeline for $roomName..."
$env:RANDLA_BACKEND = "custom_tf1_xyzrgb_bridge"
$env:RANDLA_TF1_CONDA_EXE = "conda"
$env:RANDLA_TF1_ENV_NAME = "randla-tf1"
$env:RANDLA_MULTIBLOCK_PROFILE = "balanced"
$env:RANDLA_CHECKPOINT_ROOT = Join-Path $repoRoot "Trained Model\RandLA-Net"
$env:RANDLA_CHECKPOINT_AREA = $areaName

$pipelineArguments = @(
    "run",
    "--project", ".\PipelineRunner\PipelineRunner.csproj",
    "--",
    $resolvedInput,
    $VoxelSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--input-format", "txt",
    "--output-dir", $outputDirectory,
    "--classification-mode", "integration",
    "--python-exe", $scan2BimPython,
    "--scan-quality-thresholds", ".\config\scan_quality_thresholds_evaluation.yaml",
    "--randla-endpoint", $RandLaEndpoint,
    "--randla-checkpoint-area", $areaName,
    "--export-mode", "revit",
    "--project-context", ".\config\project_context.json",
    "--normal-k", $NormalK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--segment-k", $SegmentK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--segment-angle", $SegmentAngle.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--segment-min-size", $SegmentMinSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--curvature-threshold", $CurvatureThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--segment-plane-boundary", $SegmentPlaneBoundary.ToString().ToLowerInvariant(),
    "--segment-plane-offset-threshold", $SegmentPlaneOffsetThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture),
    "--randla-min-vote", $RandLaMinVote.ToString([System.Globalization.CultureInfo]::InvariantCulture)
)

& dotnet @pipelineArguments
if ($LASTEXITCODE -ne 0) {
    throw "Integrated pipeline failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $handoffPath -PathType Leaf)) {
    throw "Pipeline completed without the expected AI Revit handoff: $handoffPath"
}

Write-Host ""
Write-Host "2/5 Ensuring Ollama and $OllamaModel are ready..."
try {
    Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/version" -TimeoutSec 5 | Out-Null
}
catch {
    Start-Process -FilePath $ollamaExe -ArgumentList "serve" -WindowStyle Hidden
    Wait-HttpReady -Uri "http://127.0.0.1:11434/api/version" -TimeoutSeconds 60 | Out-Null
}

$ollamaTags = Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/tags" -TimeoutSec 10
if ($OllamaModel -notin @($ollamaTags.models | ForEach-Object { $_.name })) {
    & $ollamaExe pull $OllamaModel
    if ($LASTEXITCODE -ne 0) {
        throw "Could not pull Ollama model $OllamaModel."
    }
}

Write-Host ""
Write-Host "3/5 Starting/checking the AI Revit sidecar and resolving the action plan..."
$sidecarBase = "http://127.0.0.1:$AiSidecarPort"
try {
    $sidecarHealth = Invoke-RestMethod -Uri "$sidecarBase/health" -TimeoutSec 5
}
catch {
    $sidecarArguments = @(
        "-m", "uvicorn",
        "ml.ollama_revit_sidecar:app",
        "--host", "127.0.0.1",
        "--port", $AiSidecarPort.ToString()
    )
    Start-Process `
        -FilePath $scan2BimPython `
        -ArgumentList $sidecarArguments `
        -WorkingDirectory $repoRoot `
        -WindowStyle Hidden
    $sidecarHealth = Wait-HttpReady -Uri "$sidecarBase/health" -TimeoutSeconds 60
}

if ($sidecarHealth.status -ne "ok") {
    throw "AI Revit sidecar is not planning-ready: $($sidecarHealth.detail)"
}

$planningTimer = [Diagnostics.Stopwatch]::StartNew()
$body = @{
    input_path = $handoffPath
    output_path = $planPath
    force = $Force.IsPresent
} | ConvertTo-Json
$planningResponse = Invoke-RestMethod `
    -Uri "$sidecarBase/ai/plan-file" `
    -Method Post `
    -ContentType "application/json" `
    -Body $body
$planningTimer.Stop()
if ($planningResponse.cache_hit) {
    Write-Host "Reused cached AI action plan; Ollama generation was skipped."
}
else {
    Write-Host "Generated a new AI action plan with Ollama."
}

Write-Host ""
Write-Host "4/5 Normalizing the room shell..."
$normalizationTimer = [Diagnostics.Stopwatch]::StartNew()
& $scan2BimPython `
    ".\execution\room_shell_topology.py" `
    "--action-plan", $planPath `
    "--review-handoff", $handoffPath `
    "--project-context", $projectContextPath `
    "--output", $normalizedPlanPath
if ($LASTEXITCODE -ne 0) {
    throw "Room-shell normalization failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $normalizedPlanPath -PathType Leaf)) {
    throw "Room-shell normalization completed without the expected artifact: $normalizedPlanPath"
}
$normalizationTimer.Stop()

Write-Host ""
Write-Host "5/5 Generating normalized deterministic Revit execution preview..."
$previewTimer = [Diagnostics.Stopwatch]::StartNew()
& $scan2BimPython `
    ".\execution\revit_execution_preview.py" `
    "--action-plan", $normalizedPlanPath `
    "--output", $previewPath
if ($LASTEXITCODE -ne 0) {
    throw "Revit execution preview failed with exit code $LASTEXITCODE."
}
$previewTimer.Stop()

$plan = Get-Content -LiteralPath $normalizedPlanPath -Raw | ConvertFrom-Json
$preview = Get-Content -LiteralPath $previewPath -Raw | ConvertFrom-Json
$actionCounts = $plan.actions |
    Group-Object action |
    Sort-Object Name |
    ForEach-Object { "$($_.Name)=$($_.Count)" }

Write-Host ""
Write-Host "Completed."
Write-Host "AI planning: $([Math]::Round($planningTimer.Elapsed.TotalSeconds, 2)) seconds"
Write-Host "Room-shell normalization: $([Math]::Round($normalizationTimer.Elapsed.TotalSeconds, 2)) seconds"
Write-Host "Revit preview: $([Math]::Round($previewTimer.Elapsed.TotalSeconds, 2)) seconds"
Write-Host "Normalized actions: $($actionCounts -join ', ')"
Write-Host "Topology review items: $($plan.review_items.Count)"
Write-Host "Preview rejections: $($preview.counts.rejected)"
Write-Host ""
Write-Host "Handoff: $handoffPath"
Write-Host "Action plan: $planPath"
Write-Host "Normalized room shell: $normalizedPlanPath"
Write-Host "Normalized Revit preview: $previewPath"
Write-Host ""
Write-Host "Load the normalized room shell with Revit's 'Load and Review' command:"
Write-Host $normalizedPlanPath
