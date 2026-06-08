[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$revit = Get-Process -Name Revit -ErrorAction SilentlyContinue
if ($revit)
{
    throw "Close Revit before deploying ScanToBIM Studio. Revit locks the loaded DLL for the lifetime of the process."
}

$root = $PSScriptRoot
$solution = Join-Path $root "ScanToBIM-Studio.sln"
$project = Join-Path $root "src\ScanToBIMStudio"
$manifest = Join-Path $project "ScanToBIMStudio.addin"
$installDirectory = Join-Path $env:ProgramData "Autodesk\Revit\Addins\2024"
$deployedAddinDirectory = Join-Path $installDirectory "ScanToBIMStudio"
$installedManifest = Join-Path $installDirectory "ScanToBIMStudio.addin"
$outputDirectory = Join-Path $project "bin\Release\net48"
$assembly = Join-Path $outputDirectory "ScanToBIMStudio.dll"
$deployedAssembly = Join-Path $deployedAddinDirectory "ScanToBIMStudio.dll"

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

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
New-Item -ItemType Directory -Force -Path $deployedAddinDirectory | Out-Null

if (-not (Test-Path -LiteralPath $assembly))
{
    throw "Release assembly was not produced: $assembly"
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

$deployedHostSettings = Join-Path $deployedAddinDirectory "StudioHostSettings.json"
$hostSettingsJson = Get-Content -LiteralPath $deployedHostSettings -Raw | ConvertFrom-Json
$hostSettingsJson.StudioUi.Mode = "Packaged"
$hostSettingsJson.StudioUi.AllowDeveloperServer = $false
$hostSettingsJson.StudioUi.DeveloperServerUrl = "http://localhost:5173"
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
Write-Host "Supported: schema 1.1 geolocated room shells, hosted openings, columns, and beams."
