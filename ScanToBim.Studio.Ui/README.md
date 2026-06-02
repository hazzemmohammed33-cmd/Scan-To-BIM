# Scan-to-BIM Studio UI

React/TypeScript View layer for the Scan-to-BIM Studio desktop application.

The product shell is `../ScanToBim.Studio.Desktop`, a WPF/WebView2 desktop host that loads this UI from the Vite production build. `npm run dev` is still available for fast UI development only.

## Desktop Run

Start the backend API first for real processing jobs:

```powershell
dotnet run --project PointCloudPipeline.Api\PointCloudPipeline.Api.csproj
```

From the repo root:

```powershell
dotnet run --project ScanToBim.Studio.Desktop\ScanToBim.Studio.Desktop.csproj
```

The desktop build runs `npm run build`, copies `dist` into the WPF output as `StudioUi`, and opens it inside WebView2.

## UI Development

```powershell
npm install
npm run dev
```

## Architecture Boundary

- `src/pages`: Views.
- `src/viewModels`: React ViewModels for screen state, commands, navigation, and provider calls.
- `src/services`: provider composition point for future backend adapters.
- `src/api`: local pipeline API client for health, upload job creation, job polling, and artifact downloads.
- `src/domain`: shared models/contracts.
- `src/pointcloud`: local XYZ preview parsing/loading.

The viewer reads `.xyz` files locally and displays up to 250,000 preview points. When the API is
available at `http://localhost:5055`, processing uploads the selected/demo XYZ file to
`/v1/jobs/upload`, polls `/v1/jobs/{id}`, and loads available `segmented_xyz` and
`semantic_candidates.xyz` artifacts. Project/room management, export, and the Revit Bridge panel
remain mock UI until backend endpoints exist for those workflows.

## Verify

```powershell
npm run test
npm run lint
npm run build
dotnet build ..\ScanToBim.Studio.Desktop\ScanToBim.Studio.Desktop.csproj
```
