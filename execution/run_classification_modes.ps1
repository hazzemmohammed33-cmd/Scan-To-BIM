param(
    [Parameter(Mandatory = $true)]
    [string]$InputRoot,

    [Parameter(Mandatory = $true)]
    [string]$OutputRoot,

    [string]$ProjectPath = ".\PipelineRunner\PipelineRunner.csproj",
    [string]$InputFormat = "txt",
    [string]$SearchPattern = "*.txt",
    [string]$PythonExe = "python",
    [string]$ScanQualityThresholds = ".\config\scan_quality_thresholds_evaluation.yaml",
    [string]$RandLaEndpoint = "http://127.0.0.1:8002/predict_randla",
    [int]$RandLaRequestTimeoutSeconds = 180,
    [int]$RandLaMaxPointsPerPass = 120000,
    [double]$RandLaMinCoverage = 0.50,
    [double]$RandLaMinVote = 0.65,
    [double]$RandLaMinConfidence = 0.60,
    [string]$CheckpointArea = "",
    [string]$ProjectContext = ".\config\project_context.json",
    [ValidateSet("ifc", "revit", "both")]
    [string]$ExportMode = "revit",
    [float]$VoxelSize = 0.02,
    [int]$NormalK = 14,
    [int]$SegmentK = 18,
    [double]$SegmentAngle = 2.0,
    [int]$SegmentMinSize = 30,
    [double]$CurvatureThreshold = 0.03,
    [bool]$SegmentPlaneBoundary = $true,
    [double]$SegmentPlaneOffsetThreshold = 0.03,
    [switch]$KeepExistingRandLaWorker,
    [switch]$DryRun,
    [switch]$ContinueOnError,
    [switch]$Force,
    [switch]$StopOnError
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Resolve-RepoRoot {
    $current = (Get-Location).Path
    while ($null -ne $current) {
        if (Test-Path (Join-Path $current "PipelineRunner\PipelineRunner.csproj")) {
            return $current
        }

        $parent = Split-Path -Parent $current
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $current) {
            break
        }

        $current = $parent
    }

    throw "Could not resolve repository root from current directory."
}

function Get-RoomFiles {
    param([string]$Root, [string]$Pattern)

    Get-ChildItem -Path $Root -Recurse -File -Filter $Pattern |
        Where-Object {
            $_.FullName -notmatch "\\Annotations\\" -and
            $_.Directory.Name -notmatch "^Annotations$" -and
            $_.BaseName -eq $_.Directory.Name
        } |
        Sort-Object FullName
}

function Get-AreaName {
    param([System.IO.FileInfo]$RoomFile, [string]$Root)

    $rootPath = [System.IO.Path]::GetFullPath($Root).TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    $roomDir = [System.IO.Path]::GetFullPath($RoomFile.Directory.FullName).TrimEnd([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    $relativeDir = if ($roomDir.StartsWith($rootPath, [System.StringComparison]::OrdinalIgnoreCase)) {
        $roomDir.Substring($rootPath.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    } else {
        ""
    }

    if ([string]::IsNullOrWhiteSpace($relativeDir) -and $RoomFile.Directory.Name -eq $RoomFile.BaseName) {
        return Split-Path -Leaf (Split-Path -Parent $rootPath)
    }

    $parts = @($relativeDir.Split([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    if ($parts.Count -le 1) {
        return (Split-Path -Leaf $rootPath)
    }

    return $parts[0]
}

function Get-CheckpointArea {
    param([System.IO.FileInfo]$RoomFile)

    if (-not [string]::IsNullOrWhiteSpace($CheckpointArea)) {
        return $CheckpointArea
    }

    return Split-Path -Leaf $RoomFile.Directory.Parent.FullName
}

function Convert-ArtifactNamePart {
    param([string]$Value)

    $withoutRoomWord = $Value -replace "(?i)room_", "" -replace "(?i)room", ""
    return ($withoutRoomWord -replace "[^A-Za-z0-9]", "").ToLowerInvariant()
}

function Get-ModeArtifactName {
    param(
        [string]$AreaName,
        [string]$RoomName,
        [string]$Mode
    )

    $areaPart = Convert-ArtifactNamePart -Value $AreaName
    $roomPart = Convert-ArtifactNamePart -Value $RoomName
    return "${areaPart}-${roomPart}-${Mode}Mode.xyz"
}

function Get-ExistingModeArtifact {
    param(
        [System.IO.FileInfo]$RoomFile,
        [string]$AreaName,
        [string]$RoomName,
        [string]$Mode,
        [string]$ModeFolder
    )

    $baseName = [System.IO.Path]::GetFileNameWithoutExtension($RoomFile.Name)
    $candidates = @(
        (Join-Path $ModeFolder (Get-ModeArtifactName -AreaName $AreaName -RoomName $RoomName -Mode $Mode)),
        (Join-Path $ModeFolder "${baseName}_semantic_labels.xyz"),
        (Join-Path $ModeFolder "${baseName}_model_semantic_labels.xyz")
    )

    if ($Mode -eq "geometry") {
        $candidates += @(
            (Join-Path $ModeFolder "${baseName}_segmented.xyz"),
            (Join-Path $ModeFolder "view.xyz")
        )
    }

    foreach ($candidate in $candidates) {
        $item = Get-Item -LiteralPath $candidate -ErrorAction SilentlyContinue
        if ($null -ne $item -and $item.Length -gt 0) {
            if ($Mode -eq "integration") {
                $classificationCsv = Join-Path $ModeFolder "${baseName}_segment_classifications.csv"
                if (-not (Test-Path -LiteralPath $classificationCsv -PathType Leaf)) {
                    Write-Host "Integration artifact is missing classification provenance and will be regenerated: $candidate"
                    continue
                }

                $degradedRows = @(Import-Csv -LiteralPath $classificationCsv | Where-Object {
                    $_.fallback_reason -like "learned inference unavailable:*" -or
                    $_.learned_evidence_status -eq "unavailable"
                })
                if ($degradedRows.Count -gt 0) {
                    Write-Host "Integration artifact used unavailable learned evidence and will be regenerated: $candidate"
                    continue
                }
            }

            return $item.FullName
        }
    }

    return $null
}

function Invoke-ModeRun {
    param(
        [System.IO.FileInfo]$RoomFile,
        [string]$AreaName,
        [string]$RoomName,
        [string]$Mode,
        [string]$ModeFolder,
        [string]$Endpoint,
        [string]$ResolvedCheckpointArea
    )

    $arguments = @(
        "run",
        "--project", $script:ResolvedProjectPath,
        "--",
        $RoomFile.FullName,
        $VoxelSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--input-format", $InputFormat,
        "--output-dir", $ModeFolder,
        "--classification-mode", $Mode,
        "--python-exe", $script:ResolvedPythonExe,
        "--scan-quality-thresholds", $ScanQualityThresholds,
        "--export-mode", $ExportMode,
        "--project-context", $ProjectContext,
        "--normal-k", $NormalK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--segment-k", $SegmentK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--segment-angle", $SegmentAngle.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--segment-min-size", $SegmentMinSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--curvature-threshold", $CurvatureThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture),
        "--segment-plane-boundary", $SegmentPlaneBoundary.ToString().ToLowerInvariant(),
        "--segment-plane-offset-threshold", $SegmentPlaneOffsetThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture)
    )

    if ($Mode -ne "geometry") {
        $arguments += @(
            "--randla-endpoint", $Endpoint,
            "--randla-checkpoint-area", $ResolvedCheckpointArea,
            "--randla-request-timeout", $RandLaRequestTimeoutSeconds.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-max-points-per-pass", $RandLaMaxPointsPerPass.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-coverage", $RandLaMinCoverage.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-vote", $RandLaMinVote.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-confidence", $RandLaMinConfidence.ToString([System.Globalization.CultureInfo]::InvariantCulture)
        )
    }

    $pasteable = "dotnet " + (($arguments | ForEach-Object {
        if ($_ -match "\s") { '"' + $_.Replace('"', '\"') + '"' } else { $_ }
    }) -join " ")

    if ($DryRun) {
        Write-Host "[dry-run] $pasteable"
        return [PSCustomObject]@{
            ExitCode = 0
            ViewPath = Join-Path $ModeFolder (Get-ModeArtifactName -AreaName $AreaName -RoomName $RoomName -Mode $Mode)
        }
    }

    Write-Host "Running $Mode for $($RoomFile.Directory.Name): $ModeFolder"
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = "dotnet"
    $startInfo.UseShellExecute = $false
    $startInfo.Arguments = ($arguments | ForEach-Object {
        if ($_ -match "\s") { '"' + $_.Replace('"', '\"') + '"' } else { $_ }
    }) -join " "

    $process = [System.Diagnostics.Process]::Start($startInfo)
    $process.WaitForExit()
    $exitCode = $process.ExitCode
    if ($exitCode -ne 0) {
        Write-Warning "$Mode run failed for $($RoomFile.FullName) with exit code $exitCode"
        return [PSCustomObject]@{
            ExitCode = $exitCode
            ViewPath = Join-Path $ModeFolder (Get-ModeArtifactName -AreaName $AreaName -RoomName $RoomName -Mode $Mode)
        }
    }

    $baseName = [System.IO.Path]::GetFileNameWithoutExtension($RoomFile.Name)
    $preferred = if ($Mode -eq "model") {
        Join-Path $ModeFolder "${baseName}_model_semantic_labels.xyz"
    } else {
        Join-Path $ModeFolder "${baseName}_semantic_labels.xyz"
    }

    $viewPath = Join-Path $ModeFolder (Get-ModeArtifactName -AreaName $AreaName -RoomName $RoomName -Mode $Mode)
    foreach ($stalePath in @(
        (Join-Path $ModeFolder "view.xyz"),
        $viewPath
    )) {
        if (Test-Path $stalePath) {
            Remove-Item -LiteralPath $stalePath -Force
        }
    }

    if (Test-Path $preferred) {
        Move-Item -LiteralPath $preferred -Destination $viewPath -Force
    } elseif ($Mode -eq "geometry") {
        $fallback = Join-Path $ModeFolder "${baseName}_segmented.xyz"
        if (Test-Path $fallback) {
            Move-Item -LiteralPath $fallback -Destination $viewPath -Force
        }
    }

    foreach ($duplicatePath in @(
        (Join-Path $ModeFolder "${baseName}_semantic_labels.xyz"),
        (Join-Path $ModeFolder "${baseName}_model_semantic_labels.xyz"),
        (Join-Path $ModeFolder "view.xyz")
    )) {
        if ($duplicatePath -ne $viewPath -and (Test-Path $duplicatePath)) {
            Remove-Item -LiteralPath $duplicatePath -Force
        }
    }

    return [PSCustomObject]@{
        ExitCode = 0
        ViewPath = $viewPath
    }
}

function Stop-ProcessesOnPort {
    param([int]$Port)

    if ($Port -le 0) {
        return
    }

    $connections = @(Get-NetTCPConnection -LocalPort $Port -ErrorAction SilentlyContinue |
        Where-Object { $_.State -in @("Listen", "Established", "CloseWait", "TimeWait") })
    if ($connections.Count -eq 0) {
        Write-Host "No existing TCP listeners/connections found on port $Port."
        return
    }

    $processIds = @($connections |
        Select-Object -ExpandProperty OwningProcess -Unique |
        Where-Object { $_ -gt 0 -and $_ -ne $PID })

    foreach ($processId in $processIds) {
        try {
            $process = Get-Process -Id $processId -ErrorAction Stop
            Write-Host "Stopping existing process on port ${Port}: $($process.ProcessName) [$processId]"
            Stop-Process -Id $processId -Force -ErrorAction Stop
        } catch {
            Write-Warning "Could not stop process $processId on port ${Port}: $($_.Exception.Message)"
        }
    }

    Start-Sleep -Seconds 2
}

function Write-ExistingWorkerDiagnostics {
    param([int]$Port)

    $listener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($null -eq $listener) {
        Write-Warning "No existing RandLA worker is listening on port $Port."
        return
    }

    $process = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
    if ($null -eq $process) {
        Write-Warning "Could not inspect the existing RandLA worker process on port $Port."
        return
    }

    $age = (Get-Date) - $process.StartTime
    Write-Host "Existing RandLA worker: $($process.ProcessName) [$($process.Id)], age=$([Math]::Round($age.TotalHours, 1))h"
    if ($age.TotalHours -ge 12) {
        Write-Warning "The retained RandLA worker is older than 12 hours. Long-lived workers have shown degraded inference latency; omit -KeepExistingRandLaWorker to restart it."
    }
}

function Get-EndpointPort {
    param([string]$Endpoint)

    try {
        $uri = [System.Uri]$Endpoint
        if ($uri.Port -gt 0) {
            return $uri.Port
        }
    } catch {
        throw "RandLaEndpoint must be an absolute URI. Received: $Endpoint"
    }

    throw "Could not resolve port from RandLaEndpoint: $Endpoint"
}

function Test-PreflightPython {
    param([string]$Candidate)

    if ([string]::IsNullOrWhiteSpace($Candidate)) {
        return $false
    }

    try {
        $probe = & $Candidate -c "import sys, numpy, scipy; print(sys.executable)" 2>$null
        return $LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace(($probe | Select-Object -First 1))
    } catch {
        return $false
    }
}

function Get-PythonLauncherCandidates {
    $paths = New-Object System.Collections.Generic.List[string]
    try {
        $output = & py -0p 2>$null
        foreach ($line in $output) {
            if ($line -match "([A-Za-z]:\\.+python\.exe)$") {
                $paths.Add($matches[1])
            }
        }
    } catch {
    }

    return $paths
}

function Resolve-PreflightPython {
    param([string]$RequestedPythonExe)

    $candidates = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($RequestedPythonExe)) {
        $candidates.Add($RequestedPythonExe)
    }

    $repoVenv = Join-Path $repoRoot ".venv\Scripts\python.exe"
    if (Test-Path $repoVenv) {
        $candidates.Add($repoVenv)
    }

    $pythonCommand = Get-Command python -ErrorAction SilentlyContinue
    if ($null -ne $pythonCommand) {
        $candidates.Add($pythonCommand.Source)
    }

    foreach ($launcherCandidate in Get-PythonLauncherCandidates) {
        $candidates.Add($launcherCandidate)
    }

    $seen = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($candidate in $candidates) {
        if ([string]::IsNullOrWhiteSpace($candidate) -or -not $seen.Add($candidate)) {
            continue
        }

        if (Test-PreflightPython -Candidate $candidate) {
            return $candidate
        }

        Write-Warning "Python candidate cannot import numpy/scipy for preflight and will be skipped: $candidate"
    }

    throw "No usable Python interpreter found for scan-quality preflight. Install numpy and scipy in a Python 3.11/3.13 environment, or pass -PythonExe with an absolute python.exe path that can import numpy and scipy."
}

$repoRoot = Resolve-RepoRoot
Set-Location $repoRoot

$script:ResolvedProjectPath = if ([System.IO.Path]::IsPathRooted($ProjectPath)) {
    [System.IO.Path]::GetFullPath($ProjectPath)
} else {
    [System.IO.Path]::GetFullPath((Join-Path $repoRoot $ProjectPath))
}

if (-not (Test-Path $script:ResolvedProjectPath)) {
    throw "ProjectPath not found: $script:ResolvedProjectPath"
}

$resolvedInputRoot = [System.IO.Path]::GetFullPath($InputRoot)
$resolvedOutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)
$script:ResolvedPythonExe = Resolve-PreflightPython -RequestedPythonExe $PythonExe
if (-not (Test-Path $resolvedInputRoot)) {
    throw "InputRoot not found: $resolvedInputRoot"
}

$rooms = @(Get-RoomFiles -Root $resolvedInputRoot -Pattern $SearchPattern)
if ($rooms.Count -eq 0) {
    throw "No room files found under $resolvedInputRoot matching $SearchPattern. Expected each room file base name to match its folder name."
}

Write-Host "Input root: $resolvedInputRoot"
Write-Host "Output root: $resolvedOutputRoot"
Write-Host "Rooms: $($rooms.Count)"
Write-Host "Dry run: $($DryRun.IsPresent)"
Write-Host "Force rerun existing artifacts: $($Force.IsPresent)"
Write-Host "Stop on first error: $($StopOnError.IsPresent)"
Write-Host "RandLA endpoint: $RandLaEndpoint"
Write-Host "RandLA request timeout: ${RandLaRequestTimeoutSeconds}s"
Write-Host "RandLA max points per pass: $RandLaMaxPointsPerPass"
Write-Host "RandLA acceptance: coverage=$RandLaMinCoverage, vote=$RandLaMinVote, confidence=$RandLaMinConfidence"
Write-Host "Preflight Python: $script:ResolvedPythonExe"
Write-Host "Export mode: $ExportMode"
Write-Host "Segment plane boundary: $SegmentPlaneBoundary"
Write-Host "Segment plane offset threshold: $($SegmentPlaneOffsetThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture))"

if (-not $DryRun -and -not $KeepExistingRandLaWorker) {
    $randLaPort = Get-EndpointPort -Endpoint $RandLaEndpoint
    Stop-ProcessesOnPort -Port $randLaPort
    Write-Host "RandLA worker will be started/validated by the first learned PipelineRunner mode on port $randLaPort."
} elseif ($KeepExistingRandLaWorker) {
    Write-Host "Keeping any existing RandLA worker because -KeepExistingRandLaWorker was supplied."
    $randLaPort = Get-EndpointPort -Endpoint $RandLaEndpoint
    Write-ExistingWorkerDiagnostics -Port $randLaPort
}

$summary = New-Object System.Collections.Generic.List[object]
$modes = @(
    @{ Name = "integration"; Folder = "integration run" },
    @{ Name = "model"; Folder = "model run" },
    @{ Name = "geometry"; Folder = "geometrical run" }
)

foreach ($room in $rooms) {
    $areaName = Get-AreaName -RoomFile $room -Root $resolvedInputRoot
    $resolvedCheckpointArea = Get-CheckpointArea -RoomFile $room
    $roomName = $room.Directory.Name
    $roomRoot = Join-Path (Join-Path $resolvedOutputRoot $areaName) $roomName
    $roomFailed = $false

    foreach ($mode in $modes) {
        $modeFolder = Join-Path $roomRoot $mode.Folder
        New-Item -ItemType Directory -Force -Path $modeFolder | Out-Null

        $existingArtifact = Get-ExistingModeArtifact -RoomFile $room -AreaName $areaName -RoomName $roomName -Mode $mode.Name -ModeFolder $modeFolder
        if (-not $Force -and -not [string]::IsNullOrWhiteSpace($existingArtifact)) {
            Write-Host "Skipping $($mode.Name) for ${roomName}: existing artifact $existingArtifact"
            $summary.Add([PSCustomObject]@{
                area = $areaName
                room = $roomName
                mode = $mode.Name
                output_dir = $modeFolder
                view_xyz = $existingArtifact
                exit_code = 0
                status = "skipped_existing_artifact"
            })
            continue
        }

        $result = Invoke-ModeRun -RoomFile $room -AreaName $areaName -RoomName $roomName -Mode $mode.Name -ModeFolder $modeFolder -Endpoint $RandLaEndpoint -ResolvedCheckpointArea $resolvedCheckpointArea
        $status = if ($DryRun) {
            "dry_run"
        } elseif ($result.ExitCode -eq 0) {
            "completed"
        } else {
            "failed"
        }
        $summary.Add([PSCustomObject]@{
            area = $areaName
            room = $roomName
            mode = $mode.Name
            output_dir = $modeFolder
            view_xyz = $result.ViewPath
            exit_code = $result.ExitCode
            status = $status
        })

        if ($result.ExitCode -ne 0) {
            $roomFailed = $true
            if ($StopOnError) {
                Write-Warning "Stopping after $($mode.Name) failed for ${roomName} because -StopOnError was supplied."
                break
            }

            if (-not $ContinueOnError) {
                Write-Warning "Skipping remaining modes for ${roomName}; continuing with the next room. Use -ContinueOnError to try remaining modes in the same room."
                break
            }
        }
    }

    if ($roomFailed -and $StopOnError) {
        break
    }

    if ($roomFailed) {
        foreach ($remainingMode in $modes) {
            $remainingModeFolder = Join-Path $roomRoot $remainingMode.Folder
            $alreadyRecorded = @($summary | Where-Object {
                $_.area -eq $areaName -and $_.room -eq $roomName -and $_.mode -eq $remainingMode.Name
            }).Count -gt 0
            if ($alreadyRecorded) {
                continue
            }

            $summary.Add([PSCustomObject]@{
                area = $areaName
                room = $roomName
                mode = $remainingMode.Name
                output_dir = $remainingModeFolder
                view_xyz = Join-Path $remainingModeFolder (Get-ModeArtifactName -AreaName $areaName -RoomName $roomName -Mode $remainingMode.Name)
                exit_code = $null
                status = "skipped_after_room_failure"
            })
        }
    }
}

New-Item -ItemType Directory -Force -Path $resolvedOutputRoot | Out-Null
$summaryPath = Join-Path $resolvedOutputRoot "classification_modes_summary.json"
$summary | ConvertTo-Json -Depth 4 | Set-Content -Path $summaryPath -Encoding UTF8
Write-Host "Summary: $summaryPath"
