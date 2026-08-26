# Scan-To-BIM / PointCloudPipeline

Scan-To-BIM is an end-to-end point-cloud processing and Revit reconstruction system. It turns `.xyz`, `.txt`, and `.e57` scan inputs into filtered geometry, segmented and classified BIM candidates, IFC output, reviewed action plans, and approved native Revit elements. The active solution includes a .NET 10 pipeline, ASP.NET Core API, React/Three.js studio, Python ML sidecars, and a Revit 2024 add-in.

## The problem

Raw point clouds are too dense and unstructured for direct BIM reconstruction. A practical workflow must reduce density, assess scan quality, recover geometric context, form coherent regions, classify BIM candidates, preserve review evidence, and create only approved elements in the authoring model.

## End-to-end workflow

```text
.xyz / .txt / .e57 input
        |
        v
density reduction and scan-quality preflight
        |
        v
normal estimation and optional DBSCAN filtering
        |
        v
region-growing segmentation and PCA features
        |
        v
geometric / RandLA semantic classification
        |
        v
BIM handoff + IFC + Revit review artifacts
        |
        v
review -> preview -> confirm -> native Revit creation
```

The same ordered pipeline can run through the CLI or the authenticated job API. Configuration covers registration, partitioning, layout rules, project coordinates, classification mode, output selection, Revit type aliases, and export thresholds.

## Pipeline and API capabilities

- Reads `.xyz`, `.txt`, and `.e57` point clouds.
- Applies voxel/density reduction, normal estimation, DBSCAN filtering, region growing, and PCA feature extraction.
- Supports deterministic geometric classification, RandLA inference, and fused classification workflows.
- Exposes authenticated upload, job, health, artifact, review-queue, and confirmation endpoints through ASP.NET Core.
- Produces filtered and segmented clouds, feature/classification CSV files, scan-quality JSON, BIM handoff JSON, `building.ifc`, AI review/action plans, previews, and execution results.
- Preserves source IDs, coordinate status, action identity, warnings, review decisions, and execution metadata across the handoff.

## Native Revit creation

The `ScanToBIM-Studio` add-in provides a guarded Revit authoring workflow:

```text
load action plan
      |
      v
validate identity, coordinates, levels, types, and executable actions
      |
      v
show read-only preview and request user confirmation
      |
      v
create approved native elements in Revit transactions
      |
      v
write audit metadata, execution ledger, and result JSON
```

The implementation creates approved native walls, floors, ceilings, hosted openings/families, columns, and beams. Review, ignore, rejected, or ambiguous actions remain non-executable.

Repository evidence:

- [`RevitElementCreationService.cs`](ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitElementCreationService.cs) calls the Autodesk Revit API to create native walls, floors, and ceilings.
- [`RevitActionPlanExecutionService.cs`](ScanToBIM-Studio/src/ScanToBIMStudio/ScanToBim/RevitActionPlanExecutionService.cs) coordinates approved shell actions, hosted openings/families, columns, beams, metadata, and deferred-action handling.
- [`CreateFromAiPlanCommand.cs`](ScanToBIM-Studio/src/ScanToBIMStudio/Commands/CreateFromAiPlanCommand.cs) enforces plan identity, preview, confirmation, duplicate protection, preflight checks, and transaction-safe execution.
- [`specs/013-ai-revit-reconstruction/quickstart.md`](specs/013-ai-revit-reconstruction/quickstart.md) records automated action-plan, preview, BIM-export, and Revit add-in test evidence.

The author has also exercised the add-in workflow inside Autodesk Revit. Native creation remains approval-based and fails before model mutation when plan, coordinate, level, type, or identity checks do not pass.

## Technology

- C# and .NET 10 (`net10.0`)
- ASP.NET Core minimal API
- Autodesk Revit 2024 API, .NET Framework 4.8, WPF, and WebView2
- React, TypeScript, Vite, and Three.js
- MathNet.Numerics, Uncodium.E57, and YamlDotNet
- Python/Conda sidecars for geometric review, RandLA classification, continuity resolution, and action-plan preparation
- xUnit, pytest, and Vitest

## Solution structure

| Path | Responsibility |
| --- | --- |
| [`PointCloudPipeline.slnx`](PointCloudPipeline.slnx) | Active .NET pipeline and API solution. |
| [`PipelineRunner`](PipelineRunner) | CLI entry point and ordered pipeline execution. |
| [`PointCloudEngine`](PointCloudEngine) | Point-cloud I/O, filtering, normals, segmentation, features, classification, BIM export, and orchestration. |
| [`PointCloudPipeline.Api`](PointCloudPipeline.Api) | Authenticated jobs, local processing, artifacts, review, and confirmation APIs. |
| [`ScanToBIM-Studio`](ScanToBIM-Studio) | Revit 2024 add-in with review, preview, confirmed native creation, audit metadata, and result reporting. |
| [`ScanToBim.Studio.Ui`](ScanToBim.Studio.Ui) | React/Three.js review interface shared by studio hosts. |
| [`ScanToBim.Studio.Desktop`](ScanToBim.Studio.Desktop) | Standalone WPF/WebView2 host for pipeline review. |
| [`ml`](ml) | RandLA and local-model sidecars, training, inference, and evaluation helpers. |
| [`execution`](execution) | Deterministic review, preview, continuity, and artifact-processing scripts. |
| [`tests`](tests) | .NET, Python, integration, pipeline, and evaluation tests. |
| [`config`](config) | Runtime thresholds, project context, layout, classification, and BIM export configuration. |

## Build and run

Install the .NET 10 SDK, then build the active pipeline solution:

```powershell
dotnet build .\PointCloudPipeline.slnx
```

Run the tracked sample through the CLI:

```powershell
dotnet run --project .\PipelineRunner -- .\room.xyz --output-dir .\artifacts\local-run
```

Start the API:

```powershell
dotnet run --project .\PointCloudPipeline.Api
```

Build the Revit add-in and run its tests:

```powershell
dotnet build .\ScanToBIM-Studio\ScanToBIM-Studio.sln -c Release
dotnet test .\ScanToBIM-Studio\src\ScanToBIMStudio.Tests\ScanToBIMStudio.Tests.csproj
```

Before running the Revit command, copy the add-in manifest to `%APPDATA%\Autodesk\Revit\Addins\2024\`, open a Revit project, load a reviewed action plan, inspect the preview, and confirm the approved native creation run.

## Execution guarantees and scope

- Native model changes require a validated action plan and explicit user confirmation.
- Creation runs inside guarded Revit transactions with preflight checks and structured failure reporting.
- Exact plan identity and an execution ledger prevent stale or unintended duplicate runs.
- Created elements carry source/action audit metadata and execution identity.
- Review, ignore, rejected, or ambiguous actions never create elements.
- Learned classification is optional; deterministic geometry and review artifacts remain available without it.
- API jobs use local filesystem artifacts and in-memory queue state for the workstation workflow.

## Author

Built by [Hazem Mohamed](https://github.com/hazzemmohammed33-cmd). Connect on [LinkedIn](https://www.linkedin.com/in/hazem-mohamed-aec/).
