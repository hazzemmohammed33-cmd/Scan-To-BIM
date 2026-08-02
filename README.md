# Scan-To-BIM / PointCloudPipeline

Scan-To-BIM is a .NET 10 point-cloud processing codebase that turns scan inputs into progressively enriched geometry, analysis data, and downstream BIM-review artifacts. The active solution includes a command-line pipeline, a web API, reusable processing modules, two studio projects, and a test-data generator.

> The implemented boundary is **BIM/IFC/Revit-review handoff**. Revit authoring is identified by the runner as a later phase; this repository does not establish fully automatic Revit model authoring or a verified production deployment.

## The problem

Raw point clouds are too dense and unstructured for direct BIM review. A useful workflow must reduce density, assess scan quality, recover geometric context, form coherent regions, extract features, and package evidence for downstream decisions. This repository composes those operations as explicit pipeline stages and exposes job-based access through an ASP.NET Core API.

## Verified pipeline capabilities

The command-line runner composes the following stages, with optional stages controlled by configuration:

```text
.xyz / .txt / .e57 input
        |
        v
density reduction
        |
        +-> optional scan-quality preflight
        v
normal estimation
        |
        +-> optional DBSCAN noise removal
        v
region-growing segmentation
        |
        v
PCA feature preparation
        |
        +-> optional semantic classification
        v
BIM / IFC / Revit-review handoff artifacts
```

The core library contains modules for point-cloud I/O, density and spatial filters, normal estimation, segmentation, feature extraction, classification, BIM export, and pipeline orchestration. Runner configuration also covers registration, partitioning, layout rules, output selection, classifier endpoints, and export thresholds.

## API boundary

`PointCloudPipeline.Api` is an ASP.NET Core minimal API with:

- liveness, readiness, and local-service health endpoints;
- API-key authentication and authorization for job endpoints;
- local-origin CORS handling and fixed-window rate limiting;
- uploads for `.xyz`, `.txt`, and `.e57` files up to 512 MiB;
- an in-memory job queue and repository with a hosted processor;
- job status, artifact, scan-storage, review-queue, and review-confirmation endpoints;
- queued E57 preview conversion rather than raw E57 text responses.

Job state is in memory and artifacts are stored under a configured local jobs root. The service-health response probes optional local services at `127.0.0.1:8765` and `127.0.0.1:11434`; their presence in the code does not mean those services or their models are bundled or operational.

## Supported artifact families

The current API and pipeline code recognize artifacts including:

- filtered, normal-enriched, and segmented point clouds;
- segment features and classifications in CSV form;
- scan-quality preflight JSON;
- BIM handoff output and `building.ifc`;
- AI-assisted Revit-review and action-plan documents;
- execution-preview and execution-result documents.

These are handoff and review outputs. They should not be read as evidence of automatic native-Revit element creation.

## Technology

- C# and .NET 10 (`net10.0`)
- ASP.NET Core minimal API
- MathNet.Numerics 5.0.0
- Uncodium.E57 2.5.0
- YamlDotNet 16.3.0
- Optional Python/Conda sidecar integration for learned classification paths

## Solution structure

| Path | Responsibility |
| --- | --- |
| [`PointCloudPipeline.slnx`](PointCloudPipeline.slnx) | Active solution composition. |
| [`PipelineRunner`](PipelineRunner) | CLI entry point and ordered pipeline execution. |
| [`PointCloudEngine`](PointCloudEngine) | Reusable I/O, filtering, normals, segmentation, features, classification, BIM export, and pipeline modules. |
| [`PointCloudPipeline.Api`](PointCloudPipeline.Api) | Authenticated job API, local job processing, artifacts, and Revit-review handoff. |
| [`ScanToBIM-Studio`](ScanToBIM-Studio) | Studio project included in the active solution. |
| [`ScanToBim.Studio.Desktop`](ScanToBim.Studio.Desktop) | Desktop studio project included in the active solution. |
| [`TestDataGenerator`](TestDataGenerator) | Test-data generator included in the active solution. |
| [`config`](config) | Runtime thresholds, layout, BIM export, and project-context configuration. |

The solution proves these project boundaries and build composition. It does not, by itself, establish runtime completeness for either studio application.

## Build and run starting points

Install the .NET 10 SDK, then build the active solution from the repository root:

```powershell
dotnet build .\PointCloudPipeline.slnx
```

The runner resolves the tracked root `room.xyz` as its default input, so the baseline pipeline can be started with:

```powershell
dotnet run --project .\PipelineRunner
```

An explicit input path may be supplied as the first positional argument. For example, this runs the tracked sample and writes outputs to a local folder:

```powershell
dotnet run --project .\PipelineRunner -- .\room.xyz --output-dir .\artifacts\local-run
```

Learned classification is optional and disabled by default. Enabling it requires the corresponding local Python/Conda environment, model checkpoints, endpoints, and runtime configuration; those dependencies were not validated as part of this README audit.

To start the API locally:

```powershell
dotnet run --project .\PointCloudPipeline.Api
```

Before using the API beyond local development, configure `ApiSecurity:ApiKey` and the `ApiJobs` paths/options through standard ASP.NET Core configuration. The repository default contains a development key and an empty jobs-root setting; it is not an operational deployment configuration.

## Current status and limitations

- The audit supporting this README did not execute the pipeline, API, studio applications, model sidecars, or generated IFC output.
- Revit authoring remains a later phase; the current contract ends at BIM/IFC/Revit-review handoff.
- The API uses local filesystem paths and in-memory job state, so process restarts do not provide durable job persistence.
- The current tree includes large point-cloud and ML-related material, but the audit did not establish a complete large-file inventory.
- The existing `.gitignore` protects IDE state, build output, generated pipeline artifacts, local configuration, virtual environments, frontend output, and most model weights.
- No GitHub release asset or verified deployment is documented.

## Roadmap and proof still needed

- Document the tracked `room.xyz` sample's provenance, non-sensitive status, and reproducible configuration.
- Publish before/after point-cloud visuals and an example BIM/IFC handoff bundle.
- Add an authenticated API request/response walkthrough and durable job-storage design.
- Record the runnable boundaries and current behavior of both studio projects.
- Measure runtime and memory use against disclosed hardware and input sizes.
- Document model/checkpoint acquisition, operational secrets, local service dependencies, and deployment hardening.
- Re-run an authenticated full-tree size inventory before considering any additional cleanup.

## Author

Built by [Hazem Mohamed](https://github.com/hazzemmohammed33-cmd). Connect on [LinkedIn](https://www.linkedin.com/in/hazem-mohamed-aec/).
