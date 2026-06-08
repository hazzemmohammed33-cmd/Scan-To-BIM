# Scan-to-BIM Studio Desktop

WPF/WebView2 desktop host for `ScanToBim.Studio.Ui`.

## Run

Start the backend API first when you want real processing jobs:

```powershell
dotnet run --project PointCloudPipeline.Api\PointCloudPipeline.Api.csproj
```

The desktop UI targets `http://localhost:5055` by default and sends `X-Api-Key: dev-local-key`.

From the repo root:

```powershell
dotnet run --project ScanToBim.Studio.Desktop\ScanToBim.Studio.Desktop.csproj
```

The project builds the React UI first, copies the Vite `dist` folder into the desktop output as `StudioUi`, and loads `StudioUi/index.html` through WebView2.
The title bar help button opens `StudioUi/help/index.html` in the default browser.

To run the built executable manually:

```powershell
dotnet build ScanToBim.Studio.Desktop\ScanToBim.Studio.Desktop.csproj
.\ScanToBim.Studio.Desktop\bin\Debug\net10.0-windows\ScanToBim.Studio.Desktop.exe
```

In Visual Studio, set `ScanToBim.Studio.Desktop` as the startup project and run it.

## MVVM Shape

- `MainWindow.xaml`: View.
- `ViewModels/MainWindowViewModel.cs`: desktop shell state and window commands.
- `Services/StudioUiLocator.cs`: locates the packaged UI build.
- `Services/WpfWindowController.cs`: minimize, maximize/restore, and close behavior.
- `StudioUi/help/index.html`: packaged user manual opened from the title bar help button.
- The React UI keeps screen-level ViewModels under `ScanToBim.Studio.Ui/src/viewModels`.

Backend integration remains behind the UI provider boundary. The current integration connects
processing to the existing job API only. Project/room management, export, and Revit creation remain
UI/mock boundaries until backend endpoints exist for those workflows.
