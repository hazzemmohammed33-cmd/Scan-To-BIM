# ScanToBIM Studio Revit Add-In

Standalone Revit 2024 add-in for loading validated AI action plans, previewing
their native element counts, and atomically creating walls, floors, and
ceilings with audit metadata.

## Build

```powershell
dotnet build ".\ScanToBIM-Studio\ScanToBIM-Studio.sln" -c Release
```

The default API reference is `C:\Program Files\Autodesk\Revit 2024`. Override
`RevitInstallPath` when building for another installed Revit API.

## Install

Close Revit, then run:

```powershell
.\ScanToBIM-Studio\deploy-revit-2024.ps1
```

The script refuses to deploy while Revit is running because Revit keeps the
loaded assembly locked until the process exits.

Manual installation:

Copy:

```text
ScanToBIM-Studio\src\ScanToBIMStudio\ScanToBIMStudio.addin
```

to:

```text
%APPDATA%\Autodesk\Revit\Addins\2024\
```

The manifest points to the Release assembly in this repository. Keep all files
in `src\ScanToBIMStudio\bin\Release\net48\` together.
