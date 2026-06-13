[CmdletBinding()]
param(
    [switch]$NoOllama,
    [switch]$NoSidecar,
    [switch]$NoApi,
    [string]$Model = "qwen3:8b"
)

$ErrorActionPreference = "Stop"
$root = "D:\ITI\PCO project\PointCloudPipeline"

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
        & $ollamaExe serve 2>&1 | Out-Null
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
    } catch {
        Write-Warning "Ollama may not be running or model unavailable: $_"
    }
}

# Start Revit Sidecar (ollama_revit_sidecar) if not disabled
if (-not $NoSidecar) {
    Write-Host "Checking Revit Sidecar..."
    
    # Check if sidecar port is already in use
    $sidecarPortInUse = Get-NetTCPConnection -LocalPort 8765 -ErrorAction SilentlyContinue | Where-Object { $_.State -eq "Listen" }
    if ($sidecarPortInUse) {
        Write-Host "Sidecar already running on port 8765"
    } else {
        Write-Host "Starting Revit Sidecar..."
        
        $venvPythonPath = Join-Path $root ".venv\Scripts\python.exe"
        if (Test-Path $venvPythonPath) {
            $pythonExe = [PSCustomObject]@{ Source = $venvPythonPath }
        } else {
            $pythonExe = Get-Command "python" -ErrorAction SilentlyContinue
        }
        $sidecarPath = Join-Path $root "ml\ollama_revit_sidecar.py"
        
        if (-not (Test-Path $sidecarPath)) {
            Write-Warning "Sidecar script not found at: $sidecarPath"
            return
        }
        
        if ($pythonExe) {
            Write-Host "Using Python to run sidecar with uvicorn..."
            $sidecarStartInfo = New-Object System.Diagnostics.ProcessStartInfo
            $sidecarStartInfo.FileName = $pythonExe.Source
            $sidecarStartInfo.Arguments = "-m uvicorn ollama_revit_sidecar:app --host 127.0.0.1 --port 8765"
            $sidecarStartInfo.WorkingDirectory = Join-Path $root "ml"
            $sidecarStartInfo.CreateNoWindow = $false
            $sidecarStartInfo.UseShellExecute = $false
            $sidecarProcess = [System.Diagnostics.Process]::Start($sidecarStartInfo)
            
            # Wait for sidecar to become available (up to 15 seconds)
            $timeout = (Get-Date).AddSeconds(15)
            $sidecarFound = $false
            while ((Get-Date) -lt $timeout) {
                try {
                    $health = Invoke-RestMethod -Uri "http://127.0.0.1:8765/health" -Method Get -TimeoutSec 2
                    Write-Host "Sidecar is running on port 8765 - Model: $($health.configured_model)"
                    $sidecarFound = $true
                    break
                } catch {
                    if ($sidecarProcess.HasExited) {
                        Write-Warning "Sidecar exited with code: $($sidecarProcess.ExitCode)"
                        break
                    }
                    Start-Sleep -Milliseconds 500
                }
            }
            if (-not $sidecarFound -and -not $sidecarProcess.HasExited) {
                Write-Warning "Sidecar may not be responding yet. Check console for errors."
            }
        } else {
            Write-Warning "Python not found in PATH. Install Python to use sidecar."
        }
    }
}

# Start Pipeline API if not disabled
if (-not $NoApi) {
    Write-Host "Checking Pipeline API..."
    
    # Check if API port is already in use
    $apiPortInUse = Get-NetTCPConnection -LocalPort 5055 -ErrorAction SilentlyContinue | Where-Object { $_.State -eq "Listen" }
    if ($apiPortInUse) {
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
        $apiStartInfo.UseShellExecute = $false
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