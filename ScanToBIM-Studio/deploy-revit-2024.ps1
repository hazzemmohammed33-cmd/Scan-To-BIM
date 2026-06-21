[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$revit = Get-Process -Name Revit -ErrorAction SilentlyContinue
if ($revit)
{
    throw "Close Revit before deploying ScanToBIM Studio. Revit locks the loaded DLL for the lifetime of the process."
}

$root = $PSScriptRoot
$repoRoot = Split-Path -Parent $root
$solution = Join-Path $root "ScanToBIM-Studio.sln"
$project = Join-Path $root "src\ScanToBIMStudio"
$manifest = Join-Path $project "ScanToBIMStudio.addin"
$apiProject = Join-Path $repoRoot "PointCloudPipeline.Api\PointCloudPipeline.Api.csproj"
$apiPublishDirectory = Join-Path $repoRoot "PointCloudPipeline.Api\bin\Release\net10.0\publish"
$venvPythonPath = Join-Path $repoRoot ".venv\Scripts\python.exe"
$installDirectory = Join-Path $env:ProgramData "Autodesk\Revit\Addins\2024"
$deployedAddinDirectory = Join-Path $installDirectory "ScanToBIMStudio"
$deployedBackendDirectory = Join-Path $deployedAddinDirectory "Backend"
$installedManifest = Join-Path $installDirectory "ScanToBIMStudio.addin"
$outputDirectory = Join-Path $project "bin\Release\net48"
$assembly = Join-Path $outputDirectory "ScanToBIMStudio.dll"
$deployedAssembly = Join-Path $deployedAddinDirectory "ScanToBIMStudio.dll"
$publishedApiExecutable = Join-Path $apiPublishDirectory "PointCloudPipeline.Api.exe"
$deployedApiExecutable = Join-Path $deployedBackendDirectory "PointCloudPipeline.Api.exe"

$managedApiExecutables = @(
    [System.IO.Path]::GetFullPath($publishedApiExecutable),
    [System.IO.Path]::GetFullPath($deployedApiExecutable)
)
$runningApiProcesses = Get-CimInstance Win32_Process `
    -Filter "Name = 'PointCloudPipeline.Api.exe'" `
    -ErrorAction SilentlyContinue
foreach ($apiProcess in $runningApiProcesses)
{
    if ([string]::IsNullOrWhiteSpace($apiProcess.ExecutablePath))
    {
        continue
    }

    $runningExecutable = [System.IO.Path]::GetFullPath($apiProcess.ExecutablePath)
    if ($managedApiExecutables -notcontains $runningExecutable)
    {
        continue
    }

    Write-Host "Stopping deployed Pipeline API process $($apiProcess.ProcessId): $runningExecutable"
    Stop-Process -Id $apiProcess.ProcessId -Force -ErrorAction Stop

    $stopDeadline = [DateTime]::UtcNow.AddSeconds(10)
    while ((Get-Process -Id $apiProcess.ProcessId -ErrorAction SilentlyContinue) -and
           [DateTime]::UtcNow -lt $stopDeadline)
    {
        Start-Sleep -Milliseconds 200
    }
    if (Get-Process -Id $apiProcess.ProcessId -ErrorAction SilentlyContinue)
    {
        throw "Pipeline API process $($apiProcess.ProcessId) did not stop; deployment cannot replace its files."
    }
}

dotnet clean $solution `
    -c Release `
    -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024" `
    -p:BuildStudioUi=false
if ($LASTEXITCODE -ne 0)
{
    throw "Release clean failed."
}
dotnet build $solution `
    -c Release `
    -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
if ($LASTEXITCODE -ne 0)
{
    throw "Release build failed."
}

dotnet publish $apiProject `
    -c Release `
    -o $apiPublishDirectory `
    --nologo
if ($LASTEXITCODE -ne 0)
{
    throw "Pipeline API publish failed."
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
New-Item -ItemType Directory -Force -Path $deployedAddinDirectory | Out-Null
New-Item -ItemType Directory -Force -Path $deployedBackendDirectory | Out-Null

if (-not (Test-Path -LiteralPath $assembly))
{
    throw "Release assembly was not produced: $assembly"
}
if (-not (Test-Path -LiteralPath $publishedApiExecutable))
{
    throw "Published Pipeline API executable was not produced: $publishedApiExecutable"
}
$studioUiIndex = Join-Path $outputDirectory "StudioUi\index.html"
if (-not (Test-Path -LiteralPath $studioUiIndex))
{
    throw "Packaged Studio UI was not produced: $studioUiIndex"
}
$hostSettings = Join-Path $outputDirectory "StudioHostSettings.json"
if (-not (Test-Path -LiteralPath $hostSettings))
{
    throw "Studio host settings were not produced: $hostSettings"
}

Copy-Item -Path (Join-Path $outputDirectory "*") -Destination $deployedAddinDirectory -Recurse -Force
Copy-Item -Path (Join-Path $apiPublishDirectory "*") -Destination $deployedBackendDirectory -Recurse -Force

$deployedApiSettings = Join-Path $deployedBackendDirectory "appsettings.json"
if (-not (Test-Path -LiteralPath $deployedApiSettings))
{
    throw "Published Pipeline API settings were not deployed: $deployedApiSettings"
}
$apiSettingsJson = Get-Content -LiteralPath $deployedApiSettings -Raw | ConvertFrom-Json
$apiSettingsJson.ApiJobs.JobsRootDirectory = Join-Path $repoRoot ".tmp"
$apiSettingsJson.ApiJobs.PythonExecutable = if (Test-Path -LiteralPath $venvPythonPath -PathType Leaf) {
    $venvPythonPath
} else {
    "python"
}
$apiSettingsJson.ApiJobs.ScriptsRootDirectory = $repoRoot
$apiSettingsJson.ApiJobs.ProjectContextPath = Join-Path $repoRoot "config\project_context.json"
$apiSettingsJson | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $deployedApiSettings -Encoding UTF8

$deployedHostSettings = Join-Path $deployedAddinDirectory "StudioHostSettings.json"
$hostSettingsJson = Get-Content -LiteralPath $deployedHostSettings -Raw | ConvertFrom-Json
$hostSettingsJson.StudioUi.Mode = "Packaged"
$hostSettingsJson.StudioUi.AllowDeveloperServer = $false
$hostSettingsJson.StudioUi.DeveloperServerUrl = "http://localhost:5173"
$pipelineApiSettings = $hostSettingsJson.Services.PipelineApi
$pipelineApiSettings.Endpoint = "http://127.0.0.1:5055"
$pipelineApiSettings | Add-Member -NotePropertyName "AutoStart" -NotePropertyValue $true -Force
$pipelineApiSettings | Add-Member -NotePropertyName "ExecutablePath" -NotePropertyValue $deployedApiExecutable -Force
$pipelineApiSettings | Add-Member -NotePropertyName "Arguments" -NotePropertyValue "--contentRoot `"$deployedBackendDirectory`" --urls http://127.0.0.1:5055" -Force
$pipelineApiSettings | Add-Member -NotePropertyName "WorkingDirectory" -NotePropertyValue $repoRoot -Force
$hostSettingsJson | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $deployedHostSettings -Encoding UTF8

$manifestXml = [xml](Get-Content -LiteralPath $manifest -Raw)
$assemblyNode = $manifestXml.SelectSingleNode('/RevitAddIns/AddIn/Assembly')
if (-not $assemblyNode)
{
    throw "Unable to locate Assembly node in manifest: $manifest"
}
$assemblyNode.InnerText = $deployedAssembly
$manifestXml.Save($installedManifest)

$hash = Get-FileHash -LiteralPath $deployedAssembly -Algorithm SHA256
$built = Get-Item -LiteralPath $deployedAssembly
Write-Host "Deployed: $installedManifest"
Write-Host "Add-in directory: $deployedAddinDirectory"
Write-Host "Assembly: $deployedAssembly"
Write-Host "Built UTC: $($built.LastWriteTimeUtc.ToString('O'))"
Write-Host "SHA256: $($hash.Hash)"
Write-Host "Studio UI: $(Join-Path $deployedAddinDirectory 'StudioUi\index.html')"
Write-Host "Host settings: $(Join-Path $deployedAddinDirectory 'StudioHostSettings.json')"
Write-Host "Pipeline API: $deployedApiExecutable"
Write-Host "Pipeline API auto-start endpoint: http://127.0.0.1:5055"
Write-Host "The Pipeline API will restart automatically when ScanToBIM Studio opens."
Write-Host "Supported: schema 1.1 geolocated room shells, hosted openings, columns, and beams."
