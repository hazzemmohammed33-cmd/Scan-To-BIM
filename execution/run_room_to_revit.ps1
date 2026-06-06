param(
    [Parameter(Mandatory = $true)]
    [string]$InputFile,

    [string]$OutputRoot = ".\.tmp\mode_runs",
    [string]$RandLaEndpoint = "http://127.0.0.1:8002/predict_randla",
    [string]$OllamaModel = "qwen3:8b",
    [int]$AiSidecarPort = 8765,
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
$outputDirectory = Join-Path (Join-Path $resolvedOutputRoot $areaName) $roomName
$outputDirectory = Join-Path $outputDirectory "integration run"
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$handoffPath = Join-Path $outputDirectory "${roomName}_ai_revit_review.json"
$planPath = Join-Path $outputDirectory "${roomName}_ai_revit_action_plan.json"
$previewPath = Join-Path $outputDirectory "${roomName}_revit_execution_preview.json"
$scan2BimPython = "C:\Users\Nour\miniconda3\envs\scan2bim\python.exe"
$ollamaExe = Join-Path $env:LOCALAPPDATA "Programs\Ollama\ollama.exe"

if (-not (Test-Path -LiteralPath $scan2BimPython -PathType Leaf)) {
    throw "scan2bim Python was not found: $scan2BimPython"
}
if (-not (Test-Path -LiteralPath $ollamaExe -PathType Leaf)) {
    throw "Ollama was not found: $ollamaExe"
}

if ($Force) {
    foreach ($generatedPath in @($handoffPath, $planPath, $previewPath)) {
        if (Test-Path -LiteralPath $generatedPath) {
            Remove-Item -LiteralPath $generatedPath -Force
        }
    }
}

Write-Host ""
Write-Host "1/4 Running integrated point-cloud pipeline for $roomName..."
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
    "0.02",
    "--input-format", "txt",
    "--output-dir", $outputDirectory,
    "--classification-mode", "integration",
    "--python-exe", $scan2BimPython,
    "--scan-quality-thresholds", ".\config\scan_quality_thresholds_evaluation.yaml",
    "--randla-endpoint", $RandLaEndpoint,
    "--randla-checkpoint-area", $areaName,
    "--export-mode", "revit",
    "--project-context", ".\config\project_context.json",
    "--segment-plane-boundary", "true",
    "--segment-plane-offset-threshold", "0.05"
)

& dotnet @pipelineArguments
if ($LASTEXITCODE -ne 0) {
    throw "Integrated pipeline failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $handoffPath -PathType Leaf)) {
    throw "Pipeline completed without the expected AI Revit handoff: $handoffPath"
}

Write-Host ""
Write-Host "2/4 Ensuring Ollama and $OllamaModel are ready..."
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
Write-Host "3/4 Starting/checking the AI Revit sidecar and generating the action plan..."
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
} | ConvertTo-Json
Invoke-RestMethod `
    -Uri "$sidecarBase/ai/plan-file" `
    -Method Post `
    -ContentType "application/json" `
    -Body $body | Out-Null
$planningTimer.Stop()

Write-Host ""
Write-Host "4/4 Generating deterministic Revit execution preview..."
$previewTimer = [Diagnostics.Stopwatch]::StartNew()
& $scan2BimPython `
    ".\execution\revit_execution_preview.py" `
    "--action-plan", $planPath `
    "--output", $previewPath
if ($LASTEXITCODE -ne 0) {
    throw "Revit execution preview failed with exit code $LASTEXITCODE."
}
$previewTimer.Stop()

$plan = Get-Content -LiteralPath $planPath -Raw | ConvertFrom-Json
$preview = Get-Content -LiteralPath $previewPath -Raw | ConvertFrom-Json
$actionCounts = $plan.actions |
    Group-Object action |
    Sort-Object Name |
    ForEach-Object { "$($_.Name)=$($_.Count)" }

Write-Host ""
Write-Host "Completed."
Write-Host "AI planning: $([Math]::Round($planningTimer.Elapsed.TotalSeconds, 2)) seconds"
Write-Host "Revit preview: $([Math]::Round($previewTimer.Elapsed.TotalSeconds, 2)) seconds"
Write-Host "Actions: $($actionCounts -join ', ')"
Write-Host "Preview rejections: $($preview.counts.rejected)"
Write-Host ""
Write-Host "Handoff: $handoffPath"
Write-Host "Action plan: $planPath"
Write-Host "Revit preview: $previewPath"
Write-Host ""
Write-Host "Load the action plan with the Revit add-in's 'Load AI Plan' command."
