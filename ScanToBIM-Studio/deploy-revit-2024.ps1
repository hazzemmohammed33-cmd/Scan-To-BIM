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
$installedManifest = Join-Path $installDirectory "ScanToBIMStudio.addin"

dotnet build $solution `
    -c Release `
    -p:RevitInstallPath="C:\Program Files\Autodesk\Revit 2024"
if ($LASTEXITCODE -ne 0)
{
    throw "Release build failed."
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
Copy-Item -LiteralPath $manifest -Destination $installedManifest -Force

$assembly = Join-Path $project "bin\Release\net48\ScanToBIMStudio.dll"
$hash = Get-FileHash -LiteralPath $assembly -Algorithm SHA256
Write-Host "Deployed: $installedManifest"
Write-Host "Assembly: $assembly"
Write-Host "SHA256: $($hash.Hash)"
