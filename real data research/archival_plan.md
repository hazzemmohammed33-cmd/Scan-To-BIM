# Archival & Transition Plan — PointCloudPipeline

> **Role:** Senior C# Refactoring Planner & Repository Cleanup Architect  
> **Date:** 2026-04-15  
> **Status:** PLAN ONLY — no code changes made yet  
> **Governing Docs:** `structural element detection pipeline edits.md`, `architecture_evaluation.md`, `PROJECT_ANALYSIS.md`

---

## Part 1 — Current-State Confirmation

### 1.1 Where Stage 5 Lives

**Stage 5 is RANSAC plane fitting. It is fully active in the current execution path.**

| Location | Detail |
|----------|--------|
| `PipelineRunner/Program.cs` Lines 121–128 | Active call site. `PointCloudEngine.Fitting.RansacPlaneFitter.FitAllClustersWithStats(clusters, ...)` is invoked directly in `Main()`. The result is assigned to `var detectedPlanes`. |
| `PointCloudEngine/Fitting/RansacPlaneFitter.cs` | Implementation — 236 lines. Contains `FitPlane()`, `FitAllClusters()`, `FitAllClustersWithStats()`. Writes directly to `Console.WriteLine`. |
| `PointCloudEngine/Models/DetectedPlane.cs` | Output model — 65 lines. Contains plane coefficients (A, B, C, D), `Inliers`, `Confidence`, `Label`, `ClusterIndex`, and `Classify()`. |

**Dependency chain for Stage 5:**

```
Program.cs:123  →  RansacPlaneFitter.FitAllClustersWithStats()
                →  RansacPlaneFitter.FitAllClusters()
                →  RansacPlaneFitter.FitPlane()
                →  new DetectedPlane { ... }
                →  plane.Classify()       ← classifies as "Wall" / "Floor"
```

> [!IMPORTANT]
> `detectedPlanes` (assigned at Program.cs:123) is **declared but never used after assignment**. Stage 5 produces output that feeds nothing — Stage 6 was never implemented. This means Stage 5 can be removed from `Program.cs` with zero risk of breaking downstream code.

---

### 1.2 Where Stage 6 Lives

**Stage 6 does not exist as implemented code. It exists only as a placeholder comment.**

| Location | Detail |
|----------|--------|
| `PipelineRunner/Program.cs` Lines 130–131 | Comment only: `// Later stages will be added here: // [Stage 6] Output Structure (JSON)` |
| `BimGenerator/` project | The intended recipient of Stage 6's JSON output, but the connection was never built. BimGenerator uses `MockDataFactory.GetMockData()` hardcoded data. No JSON reader exists. |
| `extract_segments.py` | A parallel Python script that reads `room_segmented.xyz` (Stage 4 output), classifies segments with bounding-box heuristics, and emits a Revit JSON payload. This is an alternative manual Stage 6 running outside the C# pipeline. |

Stage 6 archival surface:
1. Remove the placeholder comment from `Program.cs`
2. Archive `extract_segments.py` (assumes the old classification path)
3. Archive `BimGenerator/` (the old intended output consumer)

---

### 1.3 Where RANSAC Is Wired Into the Active Flow

**RANSAC has exactly ONE active wiring point.**

```
PipelineRunner/Program.cs:121-128
    PointCloudEngine.Fitting.RansacPlaneFitter.FitAllClustersWithStats(
          clusters,
          distanceThreshold: 0.05f,
          maxIterations: 200,
          minConfidence: 0.3f)
```

**RANSAC references across the entire solution:**

| File | Type | Nature |
|------|------|--------|
| `PipelineRunner/Program.cs:121–128` | C# | **Active execution call** |
| `PointCloudEngine/Fitting/RansacPlaneFitter.cs` | C# | Implementation |
| `PointCloudEngine/Models/DetectedPlane.cs` | C# | Output model |
| `real data research/PROJECT_ANALYSIS.md` | Markdown | Described as active Stage 5 |
| `real data research/architecture_evaluation.md` | Markdown | Called "archived/sunsetted" in research context, still active in code |

**No other `.cs` file in the solution references `RansacPlaneFitter` or `DetectedPlane`.** `BimGenerator` and `TestDataGenerator` reference neither. The only active call is in `Program.cs`.

---

### 1.4 Where BimGenerator Is Connected

**BimGenerator is in the solution file but is architecturally disconnected from the pipeline.**

| Connection Type | Status |
|----------------|--------|
| `PointCloudPipeline.slnx` Line 2 | BimGenerator IS listed: `<Project Path="BimGenerator/BimGenerator.csproj" />` |
| `PipelineRunner/PipelineRunner.csproj` | Does NOT reference BimGenerator. Zero `<ProjectReference>` to it. |
| `PointCloudEngine/PointCloudEngine.csproj` | Does NOT reference BimGenerator. |
| `BimGenerator/BimGenerator.csproj` | References only `RhinoCommon` NuGet. No reference to `PointCloudEngine`. |
| Data flow | BimGenerator reads from `MockDataFactory.GetMockData()` only. No connection to pipeline output exists. |

**BimGenerator files:**

| File | Content | Archival Need |
|------|---------|---------------|
| `BimGeneratorPlugin.cs` | Rhino plugin entry point — runs `HelloBimPlane` command | Archive |
| `BimGeneratorCommand.cs` | Creates a plane on WorldXY — Week 1 proof of concept | Archive |
| `GenerateTestGeometryCommand.cs` | BRep geometry from `MockDataFactory` — Week 2 work | Archive |
| `GeometryBuilder.cs` | Utility: plane from coefficients, boundary curve, solid wall extrusion | Archive |
| `MockDataFactory.cs` | Hardcoded wall/floor/ceiling data — not connected to pipeline output | Archive |
| `Dev3_Week1_Notes.md` | Setup notes for team member | Archive alongside code |

> [!NOTE]
> `MockDataFactory.SegmentedPlaneData` mirrors the structure of `DetectedPlane` but is a completely separate class in a different namespace. There is no shared type between the two. Archiving both eliminates this entire parallel data contract.

---

### 1.5 Files That Must Change for Archival

| Component | Files That Must Change |
|-----------|----------------------|
| Stage 5 (RANSAC execution) | `PipelineRunner/Program.cs` — remove lines 121–128 |
| Stage 6 placeholder | `PipelineRunner/Program.cs` — remove lines 130–131 |
| RANSAC implementation | `PointCloudEngine/Fitting/RansacPlaneFitter.cs` — move to `Legacy/` |
| RANSAC output model | `PointCloudEngine/Models/DetectedPlane.cs` — move to `Legacy/` |
| BimGenerator project | `BimGenerator/` entire directory — move to `Legacy/` |
| Solution file | `PointCloudPipeline.slnx` — remove BimGenerator `<Project>` entry |
| Python pipeline bridge | `extract_segments.py` — move to `Legacy/` |
| Intermediate output files | `room_filtered.xyz`, `room_normals.xyz`, `room_segmented.xyz` in `/PipelineRunner/` — add to `.gitignore` |

---

## Part 2 — Archival Strategy Per Component

### 2.1 Stage 5 — RANSAC Execution Call

**Strategy: Delete the call site from `Program.cs`. Move the implementation to `PointCloudEngine/Legacy/Fitting/`.**

| Question | Answer |
|----------|--------|
| Move, exclude, or delete? | **Delete the call site from `Program.cs`**. Implementation moves to `Legacy/Fitting/`. |
| Reversibility | `Legacy/Fitting/RansacPlaneFitter.cs` stays in repo. Git history preserves the original call site. |
| Preventing future confusion | Replace the comment at lines 130–131 with: `// [Stage 5 RESERVED] PCA Feature Extraction + Random Forest — see structural element detection pipeline edits.md §2` |
| Naming | Rename `Fitting/` to `Legacy/Fitting/` under engine's `Legacy/` subdirectory. File keeps its original name. |
| Documentation | Add `Legacy/README.md` explaining all Legacy content is reference-only, not executed. |

---

### 2.2 Stage 6 — JSON / BIM Output Placeholder

**Strategy: Remove the placeholder comment. Archive `extract_segments.py`.**

| Question | Answer |
|----------|--------|
| Move, exclude, or delete? | **Delete** the comment lines from `Program.cs`. There is no code to move. |
| Reversibility | Git history preserves the comment. Future Stage 6 direction (JSON → Revit via MCP) is documented in `phase_7_training_workflow.md`. |
| Preventing future confusion | Insert in its place: `// [Stage 5 RESERVED] Next active stage: PCA feature extraction + Random Forest classification` / `// See: structural element detection pipeline edits.md §2` |

---

### 2.3 RANSAC — Implementation Files

**Strategy: Move both files to `PointCloudEngine/Legacy/`. Update namespaces. Add legacy doc comments.**

| Question | Answer |
|----------|--------|
| Move, exclude, or delete? | **Move to `PointCloudEngine/Legacy/Fitting/` and `PointCloudEngine/Legacy/Models/`**. Do NOT `<Exclude>` from `.csproj` — they should remain compiled so rot is detectable. |
| Namespace change | `PointCloudEngine.Fitting` → `PointCloudEngine.Legacy.Fitting`; `PointCloudEngine.Models` → `PointCloudEngine.Legacy.Models` |
| Reversibility | Move back + update namespace + add call in `Program.cs`. All steps traceable via git. |
| Preventing future confusion | Directory prefix `Legacy/` is the primary signal. Add XML doc: `/// <legacy>Preserved for reference. Not called by active pipeline. See Legacy/README.md.</legacy>` |
| `.csproj` change | None required — SDK-style projects use globbing; moved files are auto-discovered. |

> [!NOTE]
> No reason to create a separate `Legacy` C# project. A `Legacy/` subdirectory inside `PointCloudEngine` with updated namespaces is cleaner and requires zero additional build configuration.

---

### 2.4 BimGenerator — Rhino Plugin Project

**Strategy: Remove from solution. Move directory to `Legacy/BimGenerator/`. Preserve all source files.**

| Question | Answer |
|----------|--------|
| Move, exclude, or delete? | **Remove from `PointCloudPipeline.slnx`**. Move `BimGenerator/` directory to `Legacy/BimGenerator/`. |
| Why not just exclude? | Leaving it in the solution forces RhinoCommon NuGet resolution and `net10.0-windows` targeting. On machines without Rhino, the solution build fails. Removing is lowest-friction. |
| Reversibility | Re-add `<Project Path="Legacy/BimGenerator/BimGenerator.csproj" />` to `.slnx`. Move directory back. |
| Preventing future confusion | Add to `Legacy/BimGenerator/Dev3_Week1_Notes.md` header: `> ARCHIVED: This project is not part of the active pipeline. It is preserved as a Rhino plugin proof of concept from Dev3 Week 1-2.` |
| Documentation | Remove BimGenerator from active architecture diagram in `PROJECT_ANALYSIS.md`. Add note: "BimGenerator archived; future BIM output will use JSON→Revit path via MCP server." |

---

### 2.5 extract_segments.py — Python Classification Bridge

**Strategy: Move to `Legacy/extract_segments.py`.**

| Question | Answer |
|----------|--------|
| Move, exclude, or delete? | **Move to `Legacy/extract_segments.py`**. |
| Why archive? | It assumes the old bounding-box heuristic classification path (superseded by PCA+RF stack per pipeline edits doc). It is not part of the Region→PCA→RF direction. |
| Reversibility | Move back to root. Its Stage 4 output dependency (`room_segmented.xyz`) still exists. |
| Preventing future confusion | Future Python ML workspace lives in `ml/`. The naming convention (`Legacy/` vs `ml/`) makes the separation self-evident. |

> [!NOTE]
> Confirmed by code inspection: `extract_segments.py` reads Stage 4 output (`room_segmented.xyz`), NOT Stage 5 RANSAC output. Its archival rationale is that it duplicates classification logic with the wrong approach (bounding-box heuristics vs. PCA+RF), not that it depends on RANSAC.

---

## Part 3 — Target Active Pipeline After Archival

### 3.1 Active Execution Flow

```
Stage 1: XyzFileHandler.ReadXyz()
         → PointCloud (List<Point3D>)
         I/O: reads room.xyz

Stage 2: VoxelGridFilter.ApplyWithStats()
         → PointCloud (downsampled)
         I/O: writes room_filtered.xyz (if WriteIntermediateFiles = true)
         [Future: HybridDownsampleStage — two-pass Voxel Grid + Min-Distance]

Stage 3: NormalEstimator.EstimateWithStats()
         → List<PointWithNormal>
         I/O: writes room_normals.xyz (if WriteIntermediateFiles = true)
         (KD-Tree built here — later shared with Stage 4 via PipelineContext)

Stage 4: RegionGrowingSegmenter.SegmentWithStats()
         → List<List<PointWithNormal>>  (clusters)
         I/O: writes room_segmented.xyz
         (KD-Tree rebuilt here — known tech debt, Phase 2 fix)

[Stage 5 RESERVED]
         → PCA Feature Extraction per segment (Linearity, Planarity, Sphericity)
         → Random Forest Classification (Wall, Floor, Pipe, Clutter)
         → NOT YET IMPLEMENTED
         → see: structural element detection pipeline edits.md §2
         → future home: ml/ directory + PointCloudEngine/Features/

[No active Stage 6]
[No active BIM output]
```

### 3.2 Active Project Structure After Archival

```
PointCloudPipeline/
├── PointCloudPipeline.slnx          ← BimGenerator REMOVED from project list
│
├── PointCloudEngine/                ← ENGINE (active — 4 stages)
│   ├── Filters/
│   │   └── VoxelGridFilter.cs
│   ├── IO/
│   │   └── XyzFileHandler.cs
│   ├── Models/
│   │   ├── PointCloud.cs            ← Point3D + BoundingBox + PointCloud
│   │   └── PointWithNormal.cs
│   ├── Normals/
│   │   ├── KdTree.cs
│   │   └── NormalEstimator.cs
│   ├── Segmentation/
│   │   └── RegionGrowingSegmenter.cs
│   └── Legacy/                      ← NEW — archived engine code
│       ├── README.md                ← NEW — explains legacy contents
│       ├── Fitting/
│       │   └── RansacPlaneFitter.cs ← MOVED (namespace updated)
│       └── Models/
│           └── DetectedPlane.cs     ← MOVED (namespace updated)
│
├── PipelineRunner/                  ← RUNNER (active, trimmed)
│   └── Program.cs                  ← Stages 1-4 only; Stage 5 reservation comment
│
├── TestDataGenerator/              ← unchanged (active utility)
│
├── Legacy/                         ← NEW — top-level archived items
│   ├── README.md                   ← NEW — explains all archived items
│   ├── extract_segments.py         ← MOVED from root
│   └── BimGenerator/              ← MOVED from BimGenerator/
│       ├── BimGenerator.csproj
│       ├── BimGeneratorPlugin.cs
│       ├── BimGeneratorCommand.cs
│       ├── GenerateTestGeometryCommand.cs
│       ├── GeometryBuilder.cs
│       ├── MockDataFactory.cs
│       └── Dev3_Week1_Notes.md     ← updated with ARCHIVED header
│
└── real data research/             ← unchanged
```

### 3.3 Solution File After Archival

```xml
<Solution>
  <!-- BimGenerator removed — archived to Legacy/BimGenerator/ -->
  <Project Path="PipelineRunner/PipelineRunner.csproj" />
  <Project Path="PointCloudEngine/PointCloudEngine.csproj" />
  <Project Path="TestDataGenerator/TestDataGenerator.csproj" />
</Solution>
```

### 3.4 Program.cs Conceptual Shape After Archival

```csharp
// ── STAGE 1: Read input file ──
PointCloud cloud = XyzFileHandler.ReadXyz(inputFile);

// ── STAGE 2: Downsampling ──
PointCloud filtered = VoxelGridFilter.ApplyWithStats(cloud, voxelSize);
XyzFileHandler.WriteXyz(outputFile, filtered);

// ── STAGE 3: Normal Estimation ──
var pointsWithNormals = NormalEstimator.EstimateWithStats(filtered, k: 20);

// ── STAGE 4: Region Growing Segmentation ──
var clusters = RegionGrowingSegmenter.SegmentWithStats(pointsWithNormals);
// → writes room_segmented.xyz for CloudCompare inspection

// ── [STAGE 5 RESERVED] PCA Feature Extraction + Random Forest Classification ──
// Next active stage direction: Region → PCA eigenvalue features → RF classifier
// See: real data research/structural element detection pipeline edits.md §2 (Region-PCA-RF Stack)
// Implementation: pending Phase 3 of refactoring plan (IClassifier + PcaFeatureExtractor)
```

---

## Part 4 — Phased Transition Plan

### Phase A — Remove Active Stage 5 Call Site

**Goal:** Disconnect RANSAC from live execution in `Program.cs`. Zero file moves. Zero algorithm changes. Build stays green throughout.

**Files affected:** `PipelineRunner/Program.cs` only.

| Lines | Current | Action |
|-------|---------|--------|
| 121 | `// ── STAGE 5: RANSAC Plane Fitting ──` | Delete |
| 122 | `Console.WriteLine("[Stage 5] Fitting planes to clusters (RANSAC)...");` | Delete |
| 123–127 | `var detectedPlanes = PointCloudEngine.Fitting.RansacPlaneFitter.FitAllClustersWithStats(clusters, ...)` | Delete |
| 128 | Closing `Console.WriteLine();` | Delete |
| 130–131 | `// Later stages will be added here: // [Stage 6] Output Structure (JSON)` | Replace with Stage 5 reservation comment block |

**Risk level:** 🟢 **Minimal.**  
`detectedPlanes` was declared and never used after assignment. Removing it eliminates a dead-end variable. No downstream breakage is possible.

**Review checkpoint:**
- [ ] `dotnet build` passes — no compile errors
- [ ] `dotnet run` — Stages 1–4 output is identical to pre-archival run
- [ ] `room_segmented.xyz` still written correctly
- [ ] No compiler warning about unused variable `detectedPlanes`
- [ ] Git commit: `archival: remove Stage 5 RANSAC call from active pipeline`

---

### Phase C — Remove BimGenerator from Solution

**Goal:** Remove BimGenerator's entry from `PointCloudPipeline.slnx` so it no longer participates in solution builds. Move the directory to `Legacy/BimGenerator/`.

**Files affected:**

| File | Change |
|------|--------|
| `PointCloudPipeline.slnx` | Remove: `<Project Path="BimGenerator/BimGenerator.csproj" />` |
| `BimGenerator/` directory | `git mv BimGenerator Legacy/BimGenerator` |
| `extract_segments.py` | `git mv extract_segments.py Legacy/extract_segments.py` |
| `Legacy/README.md` | Create — document all archived items |
| `Legacy/BimGenerator/Dev3_Week1_Notes.md` | Add ARCHIVED header at top of file |

**Risk level:** 🟢 **Minimal.**  
BimGenerator has **zero** `<ProjectReference>` connections to or from any active project. Removing from `.slnx` is a pure build configuration change.

**Review checkpoint:**
- [ ] `dotnet build PointCloudPipeline.slnx` builds exactly **3 projects** (Engine, Runner, TestDataGenerator)
- [ ] Visual Studio / VS Code Solution Explorer no longer shows BimGenerator
- [ ] `Legacy/BimGenerator/` exists with all 5 `.cs` files + notes file intact
- [ ] `Legacy/extract_segments.py` exists
- [ ] `Legacy/README.md` created
- [ ] Git commit: `archival: remove BimGenerator from solution, move to Legacy/`

---

### Phase B — Move RANSAC Files to Legacy

**Goal:** Physically relocate `RansacPlaneFitter.cs` and `DetectedPlane.cs` to `PointCloudEngine/Legacy/`. Update their namespaces. Add legacy markers.

**Files affected:**

| File | Action |
|------|--------|
| `PointCloudEngine/Fitting/RansacPlaneFitter.cs` | `git mv` → `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` |
| `PointCloudEngine/Models/DetectedPlane.cs` | `git mv` → `PointCloudEngine/Legacy/Models/DetectedPlane.cs` |
| Both files | Update namespace declarations |
| Both files | Add `[Obsolete("Legacy — not called by active pipeline. See Legacy/README.md.")]` attribute |
| Both files | Add XML doc legacy note to class |
| `PointCloudEngine/Legacy/README.md` | Create — explain legacy contents |
| `PointCloudEngine/Fitting/` | Directory now empty — can rename to future `Classification/` home, or leave empty with a placeholder note |

**Risk level:** 🟡 **Low.**  
Namespace change must be done carefully. Since Phase A removed the only call site, and grep confirmed zero other references to `DetectedPlane` or `RansacPlaneFitter` in any other file, the namespace rename has no downstream breakage risk.

**Review checkpoint:**
- [ ] `dotnet build` passes — no compile errors with updated namespaces
- [ ] `PointCloudEngine/Legacy/README.md` created
- [ ] Both files have `[Obsolete]` attribute and legacy XML doc
- [ ] If `PointCloudEngine/Fitting/` is empty: decide — rename to `Classification/` (future home of `PcaFeatureExtractor.cs`) or add a `// Reserved for PcaFeatureExtractor.cs` placeholder file
- [ ] Git commit: `archival: move RansacPlaneFitter and DetectedPlane to Legacy namespace`

---

### Phase D — Documentation and Final Markers

**Goal:** Align documentation with the archived state. Make the active pipeline direction obvious.

| File | Change |
|------|--------|
| `real data research/PROJECT_ANALYSIS.md` | Update architecture diagram: remove BimGenerator from active flow; add note "BimGenerator archived — see Legacy/" |
| `PipelineRunner/Program.cs` | Verify Stage 5 reservation comment is clear and links to `structural element detection pipeline edits.md §2` |
| `.gitignore` | Add entries: `PipelineRunner/room_filtered.xyz`, `PipelineRunner/room_normals.xyz`, `PipelineRunner/room_segmented.xyz` (generated output files that should not be committed) |

**Risk level:** 🟢 **Zero.** Documentation and `.gitignore` changes only.

**Review checkpoint:**
- [ ] Any team member reading `Program.cs` can identify: (a) 4 active stages, (b) where next stage goes, (c) link to governing research document
- [ ] `PROJECT_ANALYSIS.md` no longer describes Stage 5 or BimGenerator as active
- [ ] `.gitignore` prevents future commits of generated `.xyz` intermediate files
- [ ] Git commit: `archival: update documentation and gitignore for archived components`

---

### Phase Summary and Recommended Order

```
Phase A  →  Phase C  →  Phase B  →  Phase D
```

*Remove the call site first → then remove the project config → then do file moves → then update docs. Ensures the build is always in a working state at each commit boundary.*

| Phase | Description | Files Changed | Risk |
|-------|-------------|---------------|------|
| **A** | Remove Stage 5 RANSAC call from `Program.cs` | 1 file | 🟢 Minimal |
| **C** | Remove BimGenerator from solution + move to `Legacy/` | 3 files + dir move | 🟢 Minimal |
| **B** | Move RANSAC + DetectedPlane to `PointCloudEngine/Legacy/` | 4 files + namespaces | 🟡 Low |
| **D** | Update documentation, `.gitignore` | 2–3 files | 🟢 Zero |

---

## Part 5 — Research Direction Mapping

### 5.1 Alignment to `structural element detection pipeline edits.md`

| Research Section | Archival Action | Outcome |
|-----------------|----------------|---------|
| **Enhancement 1.1 — Hybrid Density Reduction** | Stage 2 (`VoxelGridFilter`) kept active unchanged. Future two-pass hybrid replaces it in-place at Stage 2 position. | Archival is neutral — Stage 2 is unaffected. |
| **Enhancement 2 — Region-PCA-RF Stack** | Stage 4 (Region Growing) kept active. **RANSAC archived.** Stage 5 slot reserved for PCA + RF. | Direct implementation of superseding RANSAC with the correct algorithm path. |
| **"Current Pipeline: relies on RANSAC"** | Archiving RANSAC is the concrete act of retiring this description. | Research documents and code are aligned after archival. |
| **"PCA: Linearity / Planarity / Sphericity + Random Forest"** | The future `PcaFeatureExtractor.cs` will live in `PointCloudEngine/Features/` (or `Classification/`). `IClassifier` interface (Phase 3 of refactoring plan) is the socket. | This plan creates the *space*; Phases 3–4 of the refactoring plan create the *implementation*. |

### 5.2 The Old Path vs. The New Active Path

```
OLD ACTIVE PATH (being archived):
  Read → Downsample → Normals → Region Growing
                                  → RANSAC Plane Fit → DetectedPlane.Classify()
                                  → [Stage 6 placeholder — never built]
                                  ↳ BimGenerator (mock data only, not connected)
                                  ↳ extract_segments.py (parallel manual branch)

NEW ACTIVE PATH (after archival):
  Read → Downsample → Normals → Region Growing
                                  → [Stage 5 RESERVED: PCA Feature Extraction]
                                  → [Stage 5b RESERVED: Random Forest Classify]
                                  → [Future Stage 6: JSON → Revit via MCP server]
```

### 5.3 BimGenerator Is Not Part of Near-Term Direction

`phase_7_training_workflow.md` places Revit/BIM integration at **Milestone M5.4** — the final milestone of the production pipeline phase. The current sprint is Tier 2 ML baseline (Milestone M2). Archiving BimGenerator correctly reflects that BIM output is a long-term, not near-term, concern.

---

## Part 6 — Risks and Review Points

### 6.1 Hidden Dependencies on DetectedPlane — CONFIRMED SAFE

Grep across all `.cs` files returned exactly 3 files referencing `DetectedPlane`:
- `PointCloudEngine/Models/DetectedPlane.cs` (definition itself)
- `PointCloudEngine/Fitting/RansacPlaneFitter.cs` (uses it internally)
- `PipelineRunner/Program.cs:123` (the only external call site — removed in Phase A)

`BimGenerator` and `TestDataGenerator` have **zero references** to `DetectedPlane`. After Phase A, only the two files being moved to `Legacy/` contain references. Namespace rename is fully safe.

---

### 6.2 Output Files Assuming RANSAC Output — CONFIRMED NON-ISSUE

`extract_segments.py` reads `room_segmented.xyz` — written after **Stage 4** (Region Growing at Program.cs:98–119), NOT after Stage 5 (RANSAC). Its archival is based on its outdated bounding-box classification logic, not on a dependency on RANSAC output. Stage 4 output is unaffected.

**Secondary issue identified:** `room_segmented.xyz`, `room_filtered.xyz`, and `room_normals.xyz` are currently committed inside `PipelineRunner/`. These are generated artifacts that should be in `.gitignore` (addressed in Phase D).

---

### 6.3 Solution References to BimGenerator — CONFIRMED ISOLATED

`PipelineRunner.csproj` has one `<ProjectReference>` — to `PointCloudEngine` only.  
`PointCloudEngine.csproj` has zero `<ProjectReference>` entries.  
`BimGenerator.csproj` references only `RhinoCommon` NuGet — no reference to `PointCloudEngine`.  

Removing BimGenerator from `.slnx` leaves the remaining three projects fully intact. No cascade effect.

---

### 6.4 Documentation Describing Stage 5/6 as Active — MEDIUM RISK

Files currently misrepresenting Stage 5 as active:

| File | Issue | Fix Phase |
|------|-------|-----------|
| `PipelineRunner/Program.cs` | Active Stage 5 call | Phase A (code removal) |
| `real data research/PROJECT_ANALYSIS.md` | Architecture diagram shows RANSAC as active | Phase D (doc update) |
| `real data research/architecture_evaluation.md` | Flags confusion but doesn't resolve it | Phase D (note "resolved as of archival PR") |

Files already correctly describing RANSAC as superseded (no change needed):
- `structural element detection pipeline edits.md` — already states PCA+RF replaces RANSAC
- `architecture_evaluation.md` §3 Shortcoming 10 — already flags this confusion

---

### 6.5 Potential Breakage in PipelineRunner — CONFIRMED NONE

After Phase A removes lines 121–128:
- `clusters` (Stage 4 output) is still declared and used for writing `room_segmented.xyz` (lines 98–119) ✅
- Stage 1–4 output chain is unbroken ✅
- No `using PointCloudEngine.Fitting` directive exists — Stage 5 was called with the full inline namespace, so no `using` cleanup needed ✅
- `using PointCloudEngine.Normals` is required by Stage 3 (`NormalEstimator`) — stays ✅

---

### 6.6 KD-Tree Namespace Unaffected by This Plan

`KdTree.cs` currently lives in `PointCloudEngine.Normals` namespace. `RegionGrowingSegmenter.cs` uses it via `using PointCloudEngine.Normals`. This is **completely unaffected** by this archival plan. The Phase 2 KD-Tree refactor (move to `SpatialIndex/`) remains a separate, later step.

---

### 6.7 RegionGrowingSegmenter Comment Acknowledges KD-Tree Rebuild

`RegionGrowingSegmenter.cs` lines 44–46 contain:
```csharp
// kdtree is rebuilt bc it cant be passed from stage 3 to this stage
// this is done to keep each stage independent of the other (decoupling)
```

This comments on a known limitation, not a design intention. It is the most visible remaining technical debt in the active pipeline after archival. It is a Phase 2 item of the refactoring plan — not in scope here.

---

## Part 7 — Complete Implementation Checklist

### Pre-Archival Baseline
- [ ] Create git branch: `git checkout -b archival/stage5-bim-ransac`
- [ ] `dotnet build PointCloudPipeline.slnx` passes as baseline
- [ ] `dotnet run --project PipelineRunner` produces expected 4-stage output as baseline

### Phase A — Remove Stage 5 Call
- [ ] Delete `Program.cs` lines 121–128 (Stage 5 RANSAC call block)
- [ ] Delete `Program.cs` lines 130–131 (Stage 6 placeholder comment)
- [ ] Insert Stage 5 reservation comment block at the same position
- [ ] `dotnet build` passes
- [ ] `dotnet run` Stages 1–4 output unchanged
- [ ] `git commit -m "archival: remove Stage 5 RANSAC call from active pipeline"`

### Phase C — Remove BimGenerator from Solution
- [ ] Edit `PointCloudPipeline.slnx`: remove BimGenerator `<Project>` line
- [ ] `git mv BimGenerator Legacy/BimGenerator`
- [ ] `git mv extract_segments.py Legacy/extract_segments.py`
- [ ] Create `Legacy/README.md`
- [ ] Add ARCHIVED header to `Legacy/BimGenerator/Dev3_Week1_Notes.md`
- [ ] `dotnet build PointCloudPipeline.slnx` builds exactly 3 projects
- [ ] `git commit -m "archival: remove BimGenerator from solution, move to Legacy/"`

### Phase B — Move RANSAC Files
- [ ] `git mv PointCloudEngine/Fitting/RansacPlaneFitter.cs PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs`
- [ ] `git mv PointCloudEngine/Models/DetectedPlane.cs PointCloudEngine/Legacy/Models/DetectedPlane.cs`
- [ ] Update `namespace PointCloudEngine.Fitting` → `namespace PointCloudEngine.Legacy.Fitting` in `RansacPlaneFitter.cs`
- [ ] Update `namespace PointCloudEngine.Models` → `namespace PointCloudEngine.Legacy.Models` in `DetectedPlane.cs`
- [ ] Add `[Obsolete]` attribute to both classes
- [ ] Add XML doc legacy note to both classes
- [ ] Create `PointCloudEngine/Legacy/README.md`
- [ ] Decide on empty `PointCloudEngine/Fitting/` directory: rename to `Classification/` or add placeholder note
- [ ] `dotnet build` passes
- [ ] `git commit -m "archival: move RansacPlaneFitter and DetectedPlane to Legacy namespace"`

### Phase D — Documentation and gitignore
- [ ] Update `real data research/PROJECT_ANALYSIS.md` architecture section
- [ ] Add to `.gitignore`: `**/room_filtered.xyz`, `**/room_normals.xyz`, `**/room_segmented.xyz`
- [ ] `git commit -m "archival: update docs and gitignore for archived components"`

### Final Review Gate
- [ ] Any team member opening the solution sees exactly 3 active projects
- [ ] `Program.cs` shows 4 active stages + 1 clearly marked reserved slot
- [ ] `Legacy/README.md` explains all archived components (BimGenerator, extract_segments.py)
- [ ] `PointCloudEngine/Legacy/README.md` explains RANSAC and DetectedPlane archival
- [ ] `dotnet build` and `dotnet run` are clean and produce correct output
- [ ] Open a PR for team review before merging to the shared branch

> [!IMPORTANT]
> Always use `git mv` (not OS file-system move + delete) for all relocations. This preserves the full git history on every moved file, which is essential for reversibility and for tracing when and why each component was archived.
