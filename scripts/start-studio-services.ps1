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

    if (-not $Restart) {
        return
    }

    $processInfo = Get-ListeningProcess -Port $Port
    if (-not $processInfo) {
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

$ollamaExe = $null
if (-not $NoOllama) {
    $ollamaPaths = @(
        "$env:LOCALAPPDATA\Programs\Ollama\ollama.exe",
        "$env:ProgramFiles\Ollama\ollama.exe",
        "ollama"  # Try PATH as fallback
    )
    foreach ($path in $ollamaPaths) {
        if (Test-Path -LiteralPath $path -PathType Leaf -ErrorAction SilentlyContinue) {
            $ollamaExe = $path
            break
        }

        $ollamaCommand = Get-Command $path -ErrorAction SilentlyContinue
        if ($ollamaCommand) {
            $ollamaExe = $ollamaCommand.Source
            break
        }
    }

    if (-not $ollamaExe) {
        Write-Warning "Ollama not found. AI chat/planning will be unavailable, but the Pipeline API can still run."
        Write-Warning "Install Ollama from https://ollama.com when AI planning is required."
        $NoOllama = $true
    }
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

    $existingApiReady = $false
    if (-not $Restart) {
        try {
            $health = Invoke-RestMethod -Uri "http://127.0.0.1:5055/health/ready" -Method Get -TimeoutSec 2
            $existingApiReady = $health.status -eq "ready"
        } catch {
            $existingApiReady = $false
        }
    }

    if ($existingApiReady) {
        Write-Host "Pipeline API already running and ready on port 5055"
    } else {
        Stop-RepoListenerForRestart -Port 5055 -ServiceName "Pipeline API"
        $apiProcessInfo = Get-ListeningProcess -Port 5055
        if ($apiProcessInfo) {
            throw "Port 5055 is already occupied but the Pipeline API health check failed: $($apiProcessInfo.CommandLine)"
        } else {
            Write-Host "Starting Pipeline API..."
            $apiProject = Join-Path $root "PointCloudPipeline.Api\PointCloudPipeline.Api.csproj"
            $apiProjectDirectory = Split-Path -Parent $apiProject
            $publishedApiExecutable = Join-Path $apiProjectDirectory "bin\Release\net10.0\publish\PointCloudPipeline.Api.exe"
            $apiStartInfo = New-Object System.Diagnostics.ProcessStartInfo
            if (Test-Path -LiteralPath $publishedApiExecutable -PathType Leaf) {
                $apiStartInfo.FileName = $publishedApiExecutable
                $apiStartInfo.Arguments = "--contentRoot `"$(Split-Path -Parent $publishedApiExecutable)`" --urls http://127.0.0.1:5055"
            } else {
                $dotnetExe = Get-Command "dotnet" -ErrorAction SilentlyContinue
                if (-not $dotnetExe) {
                    throw "dotnet not found and no published Pipeline API executable is available."
                }

                $apiStartInfo.FileName = "dotnet"
                $apiStartInfo.Arguments = "run --project `"$apiProject`" --no-launch-profile -- --contentRoot `"$apiProjectDirectory`" --urls http://127.0.0.1:5055"
            }
            $apiStartInfo.WorkingDirectory = $root
            $apiStartInfo.CreateNoWindow = $true
            $apiStartInfo.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
            $apiStartInfo.UseShellExecute = $false
            $apiStartInfo.Environment["ApiJobs__PythonExecutable"] = if (Test-Path -LiteralPath $venvPythonPath -PathType Leaf) {
                $venvPythonPath
            } else {
                "python"
            }
            $apiStartInfo.Environment["ApiJobs__ScriptsRootDirectory"] = $root
            $apiProcess = [System.Diagnostics.Process]::Start($apiStartInfo)

            # Wait for API to become available
            $timeout = (Get-Date).AddSeconds(30)
            $apiReady = $false
            while ((Get-Date) -lt $timeout) {
                if ($apiProcess.HasExited) {
                    throw "Pipeline API exited with code $($apiProcess.ExitCode) before becoming ready."
                }

                try {
                    $health = Invoke-RestMethod -Uri "http://127.0.0.1:5055/health/ready" -Method Get -TimeoutSec 2
                    if ($health.status -ne "ready") {
                        throw "Unexpected health status: $($health.status)"
                    }
                    Write-Host "Pipeline API is running on port 5055"
                    $apiReady = $true
                    break
                } catch {
                    Start-Sleep -Milliseconds 500
                }
            }

            if (-not $apiReady) {
                throw "Pipeline API did not become ready on port 5055 within 30 seconds."
            }
        }
    }
}

Write-Host "`nRequested services are ready:"
if (-not $NoOllama) {
    Write-Host "  - Ollama: http://127.0.0.1:11434 (AI model service)"
}
if (-not $NoSidecar) {
    Write-Host "  - Sidecar: http://127.0.0.1:8765 (AI chat and planning bridge)"
}
if (-not $NoApi) {
    Write-Host "  - Pipeline API: http://127.0.0.1:5055 (Job processing API)"
}
Write-Host "`nYou can now open Revit and launch ScanToBIM Studio."
