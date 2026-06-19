[CmdletBinding()]
param(
    [switch]$NoOllama,
    [switch]$NoSidecar,
    [switch]$NoApi,
    [switch]$Restart,
    [string]$Model = "gemma4:12b-it-qat",
    [string]$FallbackModel = "qwen3:8b"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$venvPythonPath = Join-Path $root ".venv\Scripts\python.exe"

function Get-ListeningProcess {
    param([int]$Port)

    $connection = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if (-not $connection) {
        return $null
    }
    return Get-CimInstance Win32_Process -Filter "ProcessId=$($connection.OwningProcess)"
}

function Test-RepoOwnedProcess {
    param($ProcessInfo)

    return $ProcessInfo -and
        $ProcessInfo.CommandLine -and
        $ProcessInfo.CommandLine.IndexOf($root, [StringComparison]::OrdinalIgnoreCase) -ge 0
}

function Stop-RepoListenerForRestart {
    param(
        [int]$Port,
        [string]$ServiceName
    )

    $processInfo = Get-ListeningProcess -Port $Port
    if (-not $processInfo) {
        return
    }
    if (-not $Restart) {
        return
    }
    if (-not (Test-RepoOwnedProcess -ProcessInfo $processInfo)) {
        throw "$ServiceName port $Port is owned by a process outside this repository: $($processInfo.CommandLine)"
    }

    Write-Host "Stopping repo-owned $ServiceName process $($processInfo.ProcessId)..."
    Stop-Process -Id $processInfo.ProcessId -Force
    Start-Sleep -Milliseconds 500
}

function Assert-PythonRuntime {
    if (-not (Test-Path -LiteralPath $venvPythonPath -PathType Leaf)) {
        throw "Python 3.11 virtual environment is missing at $venvPythonPath. Recreate it with: py -3.11 -m venv .venv"
    }

    $version = & $venvPythonPath -c "import sys; print('.'.join(map(str, sys.version_info[:3])))"
    if ($LASTEXITCODE -ne 0 -or -not $version.StartsWith("3.11.")) {
        throw "The sidecar requires Python 3.11; $venvPythonPath reports '$version'."
    }

    & $venvPythonPath -c "import numpy, fastapi, httpx, pydantic; print(numpy.__version__)" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "The Python 3.11 environment failed its NumPy/FastAPI/httpx/Pydantic import check. Run: .\.venv\Scripts\python.exe -m pip install -r ml\requirements-sidecar.txt"
    }
}

# Find Ollama executable
$ollamaPaths = @(
    "$env:LOCALAPPDATA\Programs\Ollama\ollama.exe",
    "$env:ProgramFiles\Ollama\ollama.exe",
    "ollama"  # Try PATH as fallback
)
$ollamaExe = $null
foreach ($path in $ollamaPaths) {
    if (Test-Path $path) {
        $ollamaExe = $path
        break
    } elseif (Get-Command $path -ErrorAction SilentlyContinue) {
        $ollamaExe = $path
        break
    }
}

if (-not $ollamaExe -and -not $NoOllama) {
    Write-Warning "Ollama not found. Install from https://ollama.com"
    Write-Warning "Expected location: $env:LOCALAPPDATA\Programs\Ollama\ollama.exe"
    exit 1
}

# Start Ollama if not disabled and not already running
if (-not $NoOllama) {
    Write-Host "Checking Ollama service..."
    $ollamaRunning = Get-Process -Name "ollama" -ErrorAction SilentlyContinue
    if (-not $ollamaRunning) {
        Write-Host "Starting Ollama..."
        $startedOllama = Start-Process -FilePath $ollamaExe -ArgumentList "serve" -WindowStyle Hidden -PassThru
        Start-Sleep -Seconds 2
    }
    
    # Check if Ollama is responding
    try {
        $null = Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/version" -Method Get -TimeoutSec 5
        Write-Host "Ollama is running on port 11434"
        
        # Pull the required model
        Write-Host "Ensuring model '$Model' is available..."
        & $ollamaExe pull $Model 2>&1 | Out-Null
        if ($FallbackModel -and $FallbackModel -ne $Model) {
            Write-Host "Ensuring fallback model '$FallbackModel' is available..."
            & $ollamaExe pull $FallbackModel 2>&1 | Out-Null
        }
    } catch {
        Write-Warning "Ollama may not be running or model unavailable: $_"
    }
}

# Start Revit Sidecar (ollama_revit_sidecar) if not disabled
if (-not $NoSidecar) {
    Write-Host "Checking Revit Sidecar..."

    Assert-PythonRuntime
    Stop-RepoListenerForRestart -Port 8765 -ServiceName "Revit Sidecar"
    $sidecarProcessInfo = Get-ListeningProcess -Port 8765
    $sidecarPath = Join-Path $root "ml\ollama_revit_sidecar.py"
    $expectedFingerprint = (Get-FileHash -LiteralPath $sidecarPath -Algorithm SHA256).Hash.ToLowerInvariant()

    if ($sidecarProcessInfo) {
        $health = Invoke-RestMethod -Uri "http://127.0.0.1:8765/health" -Method Get -TimeoutSec 2
        if ($health.configured_model -ne $Model -or
            $health.fallback_model -ne $FallbackModel -or
            $health.source_fingerprint -ne $expectedFingerprint -or
            -not ([string]$health.python_version).StartsWith("3.11.")) {
            throw "Existing sidecar does not match model/source/Python expectations. Run this script with -Restart."
        }
        Write-Host "Sidecar already running with verified model and source fingerprint."
    } else {
        Write-Host "Starting Revit Sidecar..."

        if (-not (Test-Path $sidecarPath)) {
            throw "Sidecar script not found at: $sidecarPath"
        }

        Write-Host "Using verified Python 3.11 environment to run sidecar..."
        $sidecarStartInfo = New-Object System.Diagnostics.ProcessStartInfo
        $sidecarStartInfo.FileName = $venvPythonPath
        $sidecarAppDirectory = Join-Path $root "ml"
        $sidecarStartInfo.Arguments = "-m uvicorn --app-dir `"$sidecarAppDirectory`" ollama_revit_sidecar:app --host 127.0.0.1 --port 8765"
        $sidecarStartInfo.WorkingDirectory = $root
        $sidecarStartInfo.CreateNoWindow = $true
        $sidecarStartInfo.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
        $sidecarStartInfo.UseShellExecute = $false
        $sidecarStartInfo.Environment["OLLAMA_REVIT_MODEL"] = $Model
        $sidecarStartInfo.Environment["OLLAMA_REVIT_FALLBACK_MODEL"] = $FallbackModel
        $sidecarProcess = [System.Diagnostics.Process]::Start($sidecarStartInfo)

        $timeout = (Get-Date).AddSeconds(15)
        $sidecarFound = $false
        while ((Get-Date) -lt $timeout) {
            try {
                $health = Invoke-RestMethod -Uri "http://127.0.0.1:8765/health" -Method Get -TimeoutSec 2
                if ($health.configured_model -ne $Model) {
                    throw "Sidecar selected '$($health.configured_model)' instead of '$Model'."
                }
                if ($health.fallback_model -ne $FallbackModel) {
                    throw "Sidecar selected fallback '$($health.fallback_model)' instead of '$FallbackModel'."
                }
                if ($health.source_fingerprint -ne $expectedFingerprint) {
                    throw "Sidecar source fingerprint does not match $sidecarPath."
                }
                Write-Host "Sidecar verified on port 8765 - Primary: $($health.configured_model), Fallback: $($health.fallback_model)"
                $sidecarFound = $true
                break
            } catch {
                if ($sidecarProcess.HasExited) {
                    throw "Sidecar exited with code $($sidecarProcess.ExitCode)."
                }
                Start-Sleep -Milliseconds 500
            }
        }
        if (-not $sidecarFound) {
            throw "Sidecar did not become ready with the expected model and source fingerprint."
        }
    }
}

# Start Pipeline API if not disabled
if (-not $NoApi) {
    Write-Host "Checking Pipeline API..."

    Assert-PythonRuntime
    Stop-RepoListenerForRestart -Port 5055 -ServiceName "Pipeline API"
    $apiProcessInfo = Get-ListeningProcess -Port 5055
    if ($apiProcessInfo) {
        if (-not (Test-RepoOwnedProcess -ProcessInfo $apiProcessInfo)) {
            throw "Pipeline API port 5055 is owned by a process outside this repository: $($apiProcessInfo.CommandLine)"
        }
        Write-Host "Pipeline API already running on port 5055"
    } else {
        $dotnetExe = Get-Command "dotnet" -ErrorAction SilentlyContinue
        if (-not $dotnetExe) {
            Write-Warning "dotnet not found. Install .NET SDK."
            return
        }
        
        Write-Host "Starting Pipeline API..."
        $apiProject = Join-Path $root "PointCloudPipeline.Api"
        $apiStartInfo = New-Object System.Diagnostics.ProcessStartInfo
        $apiStartInfo.FileName = "dotnet"
        $apiStartInfo.Arguments = "run --project `"$apiProject`""
        $apiStartInfo.WorkingDirectory = $root
        $apiStartInfo.CreateNoWindow = $true
        $apiStartInfo.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
        $apiStartInfo.UseShellExecute = $false
        $apiStartInfo.Environment["ApiJobs__PythonExecutable"] = $venvPythonPath
        [System.Diagnostics.Process]::Start($apiStartInfo) | Out-Null
        
        # Wait for API to become available
        $timeout = (Get-Date).AddSeconds(10)
        while ((Get-Date) -lt $timeout) {
            try {
                $health = Invoke-RestMethod -Uri "http://localhost:5055/health/ready" -Method Get -TimeoutSec 2
                Write-Host "Pipeline API is running on port 5055"
                break
            } catch {
                Start-Sleep -Milliseconds 500
            }
        }
    }
}

Write-Host "`nAll services ready:"
Write-Host "  - Ollama: http://127.0.0.1:11434 (AI model service)"
Write-Host "  - Sidecar: http://127.0.0.1:8765 (AI chat and planning bridge)"
Write-Host "  - Pipeline API: http://localhost:5055 (Job processing API)"
Write-Host "`nYou can now open Revit and launch ScanToBIM Studio."
