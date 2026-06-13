# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run Commands

### C# Solution (PointCloudPipeline.slnx — .NET 10)

```powershell
# Build entire solution
dotnet build PointCloudPipeline.slnx

# Run the pipeline CLI on an XYZ file
dotnet run --project PipelineRunner -- --input path\to\scan.xyz

# Run the ASP.NET Core API (listens on http://localhost:5055)
dotnet run --project PointCloudPipeline.Api

# Build and run tests
dotnet test tests\PointCloudPipeline.Tests

# Run a single test class
dotnet test tests\PointCloudPipeline.Tests --filter "ClassName=MyTestClass"
```

### React/Vite Studio UI (ScanToBim.Studio.Ui — TypeScript, React 19, Three.js)

```powershell
cd ScanToBim.Studio.Ui
npm install        # first time
npm run dev        # dev server (http://localhost:5173)
npm run build      # production build (output: dist/)
npm run lint       # ESLint
npm run test       # vitest unit tests
```

### Revit Add-In (ScanToBIM-Studio — .NET 4.8 + WPF)

```powershell
# Build the Revit add-in (auto-runs npm build and copies dist/ to StudioUi/)
dotnet build ScanToBIM-Studio\ScanToBIM-Studio.sln -c Release

# Skip the UI build step (faster iteration when UI hasn't changed)
dotnet build ScanToBIM-Studio\ScanToBIM-Studio.sln -c Release -p:BuildStudioUi=false
```

Copy `ScanToBIMStudio.addin` to `%APPDATA%\Autodesk\Revit\Addins\<version>\` so Revit loads the DLL on startup.

### Python ML Sidecar

```powershell
# Activate virtual environment
.venv\Scripts\activate

# Start the RandLA worker (exposes GET /health and POST /predict_randla on :8765)
python ml\bimnet_worker.py
```

---

## Architecture

This is a **Scan-to-BIM** system that converts LiDAR point cloud scans (`.xyz`, `.e57`) into Revit BIM elements. The canonical architecture doc is `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.

### Component Map

```
ScanToBim.Studio.Ui/       React/Vite SPA — inspection UI, Three.js point cloud viewer
ScanToBim.Studio.Desktop/  Standalone WPF host (net10.0-windows) — embeds UI via WebView2
ScanToBIM-Studio/          Revit add-in (net48/WPF) — embeds UI via WebView2, drives Revit API
PointCloudPipeline.Api/    ASP.NET Core API (net10.0) — receives uploads, runs pipeline async
PointCloudEngine/          Class library — all geometry processing and ML integration
PipelineRunner/            CLI entry point — runs pipeline stages against a local XYZ file
TestDataGenerator/         Utility for generating fixture scan data
tests/                     xUnit test suite covering PointCloudEngine + API
ml/                        Python — RandLA-Net inference worker, training scripts, benchmarks
external/RandLA-Net        Git submodule — upstream RandLA-Net reference
```

### C# Pipeline Stage Sequence

`PipelineRunner` and `PointCloudPipeline.Api` both execute the same stage sequence via `PointCloudEngine.Pipeline.PipelineExecutor`:

1. `ReadPointCloudStage` — reads `.xyz` or `.e57` input
2. `DensityReductionStage` — voxel/hybrid downsampling → `*_filtered.xyz`, `*_reduced.xyz`
3. `ScanQualityPreflightStage` — optional; runs when classification is requested
4. `NormalEstimationStage` — per-point normals via KD-tree
5. `DbscanNoiseRemovalStage` — optional noise filter
6. `RegionGrowingStage` — geometric segmentation → `SegmentCluster[]` with point-to-segment map
7. `PcaFeatureExtractionStage` — deterministic descriptors for Tier-B classification
8. `SegmentClassificationStage` — three modes: `integration` (RandLA + geometry fusion), `geometry` (deterministic only), `model` (RandLA only)
9. `BimExportStage` — writes `*_bim_handoff.json`, `*_building.ifc`, `*_ai_revit_review.json`

`PipelineContext` carries state between stages. `PipelineConfig` is built from CLI args or API job options.

### API Job Flow

The API (`PointCloudPipeline.Api`) accepts scan uploads via multipart form, queues them in `InMemoryJobQueue`, and `PipelineJobProcessor` (a hosted service) runs them. Outputs land under `.tmp/<AreaName>/<RoomName>/IntegratedMode/`. The React UI polls the API for job status and artifact URLs.

API endpoints run on `http://localhost:5055`. Authentication is API-key based (`ApiKeyAuthenticationHandler`). CORS is restricted to `localhost:5173–5199` and `https://scan-to-bim-studio.local`.

### Revit Add-In Bridge

`ScanToBIMStudio` (net48) embeds the React SPA in a WebView2 control. JavaScript in the UI posts JSON messages; `StudioHostMessageRouter` routes them to a `DrawActionPlanRequestQueue`. `DrawActionPlanExternalEventHandler` processes queued plans on Revit's main thread via Revit's `ExternalEvent` API. The Revit element creation services (`RevitElementCreationService`, `RevitStructuralFamilyService`, etc.) consume `*_ai_revit_review.json` artifacts produced by the pipeline.

### ML / RandLA Worker

The Python worker (`ml/bimnet_worker.py`) exposes `POST /predict_randla` on `:8765`. It consumes a scene bundle (`scene.xyz` + `scene.metadata.json` + optional `scene.rgb.csv`) and returns per-point class predictions. The C# `SegmentClassificationStage` calls this endpoint and merges point-level predictions back onto geometry `SegmentCluster` instances using vote thresholds.

Refresh the Git submodule with `git submodule update --init --recursive` to get the upstream RandLA-Net reference at `external/RandLA-Net`.

---

## AI / Agent Orchestration

This project uses a 3-layer architecture for AI-assisted work:

- **`directives/`** — natural-language SOPs that define goals, inputs, scripts to run, and edge cases
- **`execution/`** — deterministic Python scripts; check here before writing new scripts
- **`specs/`** — feature specs and plans generated by the `/speckit-*` skills

Always check `execution/` for an existing script before writing a new one. When scripts fail, fix them, test again, then update the directive with what you learned (API limits, edge cases, etc.).

---

## Key Conventions

- **`.tmp/` is disposable** — all intermediate pipeline outputs go here; never commit it
- **`plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`** is the canonical architecture doc — update it whenever pipeline stages, defaults, CLI flags, or artifact schemas change
- **`plans/legacy/`** — historical notes only; do not treat as active guidance
- **MCP tools** for GitHub and Revit integration require setup; see `MCP_SETUP.md`
- The solution targets **net10.0** for all non-Revit projects; the Revit add-in targets **net48** (Revit's required runtime)
- The UI is an **npm workspace** in `ScanToBim.Studio.Ui/`; the Revit build MSBuild target runs `npm run build` automatically before copying `dist/` into the add-in output

<!-- SPECKIT START -->
Current Spec Kit plan: `specs/015-revit-webview2-bridge/plan.md`
<!-- SPECKIT END -->

<!-- gitnexus:start -->
# GitNexus — Code Intelligence

This project is indexed by GitNexus as **PointCloudPipeline** (9872 symbols, 21281 relationships, 300 execution flows). Use the GitNexus MCP tools to understand code, assess impact, and navigate safely.

> Index stale? Run `node .gitnexus/run.cjs analyze` from the project root — it auto-selects an available runner. No `.gitnexus/run.cjs` yet? `npx gitnexus analyze` (npm 11 crash → `npm i -g gitnexus`; #1939).

## Always Do

- **MUST run impact analysis before editing any symbol.** Before modifying a function, class, or method, run `impact({target: "symbolName", direction: "upstream"})` and report the blast radius (direct callers, affected processes, risk level) to the user.
- **MUST run `detect_changes()` before committing** to verify your changes only affect expected symbols and execution flows. For regression review, compare against the default branch: `detect_changes({scope: "compare", base_ref: "Dev-Nour"})`.
- **MUST warn the user** if impact analysis returns HIGH or CRITICAL risk before proceeding with edits.
- When exploring unfamiliar code, use `query({query: "concept"})` to find execution flows instead of grepping. It returns process-grouped results ranked by relevance.
- When you need full context on a specific symbol — callers, callees, which execution flows it participates in — use `context({name: "symbolName"})`.

## Never Do

- NEVER edit a function, class, or method without first running `impact` on it.
- NEVER ignore HIGH or CRITICAL risk warnings from impact analysis.
- NEVER rename symbols with find-and-replace — use `rename` which understands the call graph.
- NEVER commit changes without running `detect_changes()` to check affected scope.

## Resources

| Resource | Use for |
|----------|---------|
| `gitnexus://repo/PointCloudPipeline/context` | Codebase overview, check index freshness |
| `gitnexus://repo/PointCloudPipeline/clusters` | All functional areas |
| `gitnexus://repo/PointCloudPipeline/processes` | All execution flows |
| `gitnexus://repo/PointCloudPipeline/process/{name}` | Step-by-step execution trace |

## CLI

| Task | Read this skill file |
|------|---------------------|
| Understand architecture / "How does X work?" | `.claude/skills/gitnexus/gitnexus-exploring/SKILL.md` |
| Blast radius / "What breaks if I change X?" | `.claude/skills/gitnexus/gitnexus-impact-analysis/SKILL.md` |
| Trace bugs / "Why is X failing?" | `.claude/skills/gitnexus/gitnexus-debugging/SKILL.md` |
| Rename / extract / split / refactor | `.claude/skills/gitnexus/gitnexus-refactoring/SKILL.md` |
| Tools, resources, schema reference | `.claude/skills/gitnexus/gitnexus-guide/SKILL.md` |
| Index, status, clean, wiki CLI commands | `.claude/skills/gitnexus/gitnexus-cli/SKILL.md` |

<!-- gitnexus:end -->
