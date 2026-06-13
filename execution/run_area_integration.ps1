param(
    [string]$AreaPath = "D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1",
    [string]$OutputRoot = "D:\ITI\PCO project\PointCloudPipeline\.tmp\integration test script area 1",
    [string]$ProjectPath = ".\PipelineRunner\PipelineRunner.csproj",
    [string]$ScanQualityThresholds = ".\config\scan_quality_thresholds_evaluation.yaml",
    [string]$RandLaEndpoint = "http://127.0.0.1:8000/predict_randla",
    [string]$CheckpointArea = "Area_1",
    [string]$LabelSpace = "s3dis13",
    [double]$VoxelSize = 0.02,
    [int]$NormalK = 14,
    [int]$SegmentK = 18,
    [double]$SegmentAngle = 2.0,
    [int]$SegmentMinSize = 30,
    [double]$CurvatureThreshold = 0.03,
    [double]$RandLaMinCoverage = 0.50,
    [double]$RandLaMinVote = 0.65,
    [double]$RandLaMinConfidence = 0.60,
    [bool]$SegmentPlaneBoundary = $true,
    [double]$SegmentPlaneOffsetThreshold = 0.03,
    [int]$RandLaRequestTimeoutSeconds = 180,
    [int]$RandLaMaxPointsPerPass = 120000,
    [switch]$StopOnFailure,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Convert-ToSafeName {
    param([Parameter(Mandatory = $true)][string]$Name)

    $invalid = [System.IO.Path]::GetInvalidFileNameChars()
    $safe = -join ($Name.ToCharArray() | ForEach-Object {
        if ($invalid -contains $_) { "_" } else { $_ }
    })
    return $safe -replace "\s+", "_"
}

function Get-RoomInputFile {
    param([Parameter(Mandatory = $true)][System.IO.DirectoryInfo]$RoomDirectory)

    $expected = Join-Path $RoomDirectory.FullName "$($RoomDirectory.Name).txt"
    if (Test-Path -LiteralPath $expected -PathType Leaf) {
        return $expected
    }

    $txtFiles = Get-ChildItem -LiteralPath $RoomDirectory.FullName -File -Filter "*.txt" |
        Where-Object { $_.DirectoryName -eq $RoomDirectory.FullName } |
        Sort-Object Name

    if ($txtFiles.Count -eq 1) {
        return $txtFiles[0].FullName
    }

    return $null
}

$resolvedAreaPath = (Resolve-Path -LiteralPath $AreaPath).Path
$resolvedProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
if ((Get-Item -LiteralPath $resolvedProjectPath) -is [System.IO.DirectoryInfo]) {
    $resolvedProjectPath = Join-Path $resolvedProjectPath "PipelineRunner\PipelineRunner.csproj"
}
if (-not (Test-Path -LiteralPath $resolvedProjectPath -PathType Leaf)) {
    throw "ProjectPath must resolve to PipelineRunner.csproj or repository root containing PipelineRunner\PipelineRunner.csproj. Resolved: '$resolvedProjectPath'"
}
$resolvedScanQualityThresholds = (Resolve-Path -LiteralPath $ScanQualityThresholds).Path
New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null
$resolvedOutputRoot = (Resolve-Path -LiteralPath $OutputRoot).Path

$rooms = Get-ChildItem -LiteralPath $resolvedAreaPath -Directory |
    Sort-Object Name |
    ForEach-Object {
        $inputFile = Get-RoomInputFile -RoomDirectory $_
        [pscustomobject]@{
            Name = $_.Name
            Path = $_.FullName
            InputFile = $inputFile
        }
    }

if ($rooms.Count -eq 0) {
    throw "No room directories found under '$resolvedAreaPath'."
}

$summary = New-Object System.Collections.Generic.List[object]
$runStarted = Get-Date

Write-Host "Area path: $resolvedAreaPath"
Write-Host "Output root: $resolvedOutputRoot"
Write-Host "Rooms discovered: $($rooms.Count)"
Write-Host "Dry run: $($DryRun.IsPresent)"
Write-Host "Runtime profile: voxel=$VoxelSize, randla_min_vote=$RandLaMinVote, randla_endpoint=$RandLaEndpoint, timeout=$RandLaRequestTimeoutSeconds, max_points=$RandLaMaxPointsPerPass"
Write-Host ""

foreach ($room in $rooms) {
    $roomOutputName = "$(Split-Path -Leaf $resolvedAreaPath)_$(Convert-ToSafeName $room.Name)"
    $roomOutput = Join-Path $resolvedOutputRoot $roomOutputName
    New-Item -ItemType Directory -Force -Path $roomOutput | Out-Null

    $logPath = Join-Path $roomOutput "pipeline_run.log"
    $started = Get-Date
    $status = "success"
    $exitCode = 0
    $durationSeconds = 0.0

    if ([string]::IsNullOrWhiteSpace($room.InputFile)) {
        $status = "missing_input"
        $exitCode = -1
        "Missing room input file for $($room.Name). Expected '$($room.Name).txt' or exactly one .txt file." |
            Set-Content -LiteralPath $logPath
        Write-Warning "Skipping $($room.Name): missing room .txt input."
    }
    else {
        $arguments = @(
            "run",
            "--project",
            $resolvedProjectPath,
            "--",
            $room.InputFile,
            $VoxelSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--input-format",
            "txt",
            "--output-dir",
            $roomOutput,
            "--scan-quality-thresholds",
            $resolvedScanQualityThresholds,
            "--run-segment-classification",
            "--parallel-pca",
            "--write-feature-csv",
            "--normal-k",
            $NormalK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--segment-k",
            $SegmentK.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--segment-angle",
            $SegmentAngle.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--segment-min-size",
            $SegmentMinSize.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--curvature-threshold",
            $CurvatureThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--segment-plane-boundary",
            $SegmentPlaneBoundary.ToString().ToLowerInvariant(),
            "--segment-plane-offset-threshold",
            $SegmentPlaneOffsetThreshold.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-endpoint",
            $RandLaEndpoint,
            "--randla-checkpoint-area",
            $CheckpointArea,
            "--randla-label-space",
            $LabelSpace,
            "--randla-request-timeout",
            $RandLaRequestTimeoutSeconds.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-max-points-per-pass",
            $RandLaMaxPointsPerPass.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-coverage",
            $RandLaMinCoverage.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-vote",
            $RandLaMinVote.ToString([System.Globalization.CultureInfo]::InvariantCulture),
            "--randla-min-confidence",
            $RandLaMinConfidence.ToString([System.Globalization.CultureInfo]::InvariantCulture)
        )

        $commandPreview = "dotnet " + (($arguments | ForEach-Object {
            if ($_ -match "\s") { '"' + $_ + '"' } else { $_ }
        }) -join " ")

        Write-Host "[$($room.Name)] -> $roomOutput"
        Write-Host $commandPreview

        if ($DryRun) {
            $status = "dry_run"
            $commandPreview | Set-Content -LiteralPath $logPath
        }
        else {
            $commandPreview | Set-Content -LiteralPath $logPath
            try {
                $previousErrorActionPreference = $ErrorActionPreference
                $ErrorActionPreference = "Continue"
                $nativeOutput = & dotnet @arguments 2>&1
                $exitCode = if ($null -eq $LASTEXITCODE) { -1 } else { $LASTEXITCODE }
                $ErrorActionPreference = $previousErrorActionPreference
                $nativeOutput | Tee-Object -FilePath $logPath -Append
                if ($exitCode -ne 0) {
                    $status = "failed"
                }
            }
            catch {
                $ErrorActionPreference = "Stop"
                $status = "script_error"
                $exitCode = if ($LASTEXITCODE -ne $null) { $LASTEXITCODE } else { -1 }
                $_ | Out-String | Tee-Object -FilePath $logPath -Append
            }
        }
    }

    $durationSeconds = [Math]::Round(((Get-Date) - $started).TotalSeconds, 3)
    $summary.Add([pscustomobject]@{
        room = $room.Name
        input_file = $room.InputFile
        output_dir = $roomOutput
        log_path = $logPath
        status = $status
        exit_code = $exitCode
        duration_seconds = $durationSeconds
        voxel_size = $VoxelSize
        randla_endpoint = $RandLaEndpoint
        randla_min_coverage = $RandLaMinCoverage
        randla_min_vote = $RandLaMinVote
        randla_min_confidence = $RandLaMinConfidence
        randla_request_timeout_seconds = $RandLaRequestTimeoutSeconds
        randla_max_points_per_pass = $RandLaMaxPointsPerPass
        fallback_or_degraded_reason = if ($status -eq "dry_run") { "not_executed" } elseif ($status -eq "success") { "" } else { $status }
    })

    if ($status -eq "failed" -and $StopOnFailure) {
        break
    }

    Write-Host ""
}

$summaryPath = Join-Path $resolvedOutputRoot "area_integration_summary.csv"
$summary | Export-Csv -LiteralPath $summaryPath -NoTypeInformation

$runDurationSeconds = [Math]::Round(((Get-Date) - $runStarted).TotalSeconds, 3)
Write-Host "Summary: $summaryPath"
Write-Host "Total duration seconds: $runDurationSeconds"

$failures = @($summary | Where-Object { $_.status -eq "failed" -or $_.status -eq "missing_input" })
if ($failures.Count -gt 0) {
    Write-Warning "$($failures.Count) room(s) did not complete successfully. See summary CSV and per-room logs."
    if ($StopOnFailure) {
        exit 1
    }
}
