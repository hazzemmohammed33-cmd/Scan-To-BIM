# Deprecated File Retirement Plan

**Audit date:** 2026-06-13  
**Repository:** `PointCloudPipeline`  
**GitNexus index:** 10,002 nodes, 21,498 relationships, 300 execution flows  
**Intent:** retire obsolete source, broken tooling, generated outputs, and stale
repository state without changing active pipeline behavior.

## Safety Rules

1. Do not combine runtime contract migration with bulk artifact deletion.
2. Create a signed archival tag before the first deletion PR.
3. Require a clean baseline and the validation gates in this document for every
   retirement PR.
4. Run GitNexus `impact` before editing each function, class, or method.
5. Run GitNexus `detect_changes({scope: "compare", base_ref: "Dev-Nour"})`
   before every retirement commit.
6. Preserve compatibility aliases for one release before deleting old CLI,
   YAML, API, or artifact contract names.
7. Do not remove historical specifications merely because their implementation
   has been superseded. They are audit evidence unless explicitly archived by
   policy.

## Audit Summary

The repository currently tracks approximately 776 paths. The largest cleanup
opportunity is not executable code:

| Category | Tracked files | Approx. size | Disposition |
|---|---:|---:|---|
| Generated/benchmark outputs | 47 | 335.84 MB | Untrack; regenerate under `.tmp/` |
| Test datasets | 46 | 130.46 MB | Move to external data storage or Git LFS |
| Model checkpoints | 8 | 123.00 MB | Move to release asset/model cache or Git LFS |
| IDE/cache/private state | 11 | 0.46 MB | Untrack immediately |
| Historical plans | 10 | 0.08 MB | Keep until archive policy is approved |
| Archived code | 12 | 0.04 MB | Safe deletion candidates after tag |

About 589 MB can leave normal Git history/worktrees without touching active
runtime behavior. Rewriting existing Git history is a separate, optional
operation and must not be mixed with file retirement.

## Current Active Boundaries

These are active and must not be retired as cleanup:

- `PipelineRunner`
- `PointCloudEngine`
- `PointCloudPipeline.Api`
- `ScanToBIM-Studio`
- `ScanToBim.Studio.Ui`
- `ScanToBim.Studio.Desktop`
- `execution/`
- active RandLA files under `ml/`
- `external/RandLA-Net`
- current tests, contracts, and checked-in configuration

`ScanToBim.Studio.Desktop` is active, is included in the solution, and received
recent changes. The Revit `CreateFromAiPlanCommand` is also active: its legacy
branch has a low but real blast radius through `ExecuteLoadedSession`.

## Candidate Matrix

### Wave 1: Repository Hygiene, No Runtime Behavior Change

| Candidate | Evidence | Risk | Action |
|---|---|---|---|
| `.vs/` tracked files | Already ignored; machine-private state | Low | `git rm --cached`; keep ignored |
| `PointCloudPipeline.slnx.user` | Already ignored; user-specific | Low | Untrack |
| `__pycache__/extract_segments.cpython-313.pyc` | Generated Python bytecode | Low | Untrack |
| `PipelineRunner/room_filtered.xyz`, `room_normals.xyz`, `room_segmented.xyz` | Generated pipeline artifacts; already matched by ignore rules | Low | Untrack |
| TensorBoard event logs under `ml/artifacts/` | Generated logs; already ignored by pattern | Low | Untrack |
| Other `ml/artifacts/**` experiment outputs | Reproducible outputs, 335+ MB total category | Low to Medium | Move required golden samples into small test fixtures; untrack the rest |
| `.vscode/launch.json`, `.vscode/tasks.json` | Point to removed root `BimGenerator` project and broken Rhino workflow | Low | Replace with active CLI/API/Studio launch tasks, then delete obsolete tasks |
| `gitignore.txt` | Duplicate, unreferenced ignore file | Low | Delete after confirming `.gitignore` contains required rules |
| `New folder.code-workspace` | Unreferenced, non-descriptive workspace file | Low | Delete or replace with a deliberately named workspace |
| `log_train_S3DISArea_1.txt` | Empty generated log | Low | Delete and ignore training logs |

### Wave 2: Orphaned Gitlinks and External Assets

| Candidate | Evidence | Risk | Action |
|---|---|---|---|
| `tmp/randla_official_reference/RandLA-Net` | Same commit as `external/RandLA-Net`; no `.gitmodules` entry; persistent dirty gitlink | Medium | Make `external/RandLA-Net` the sole reference, update docs/tests, then remove the duplicate gitlink |
| `.tools/revit-mcp` | Gitlink with no `.gitmodules` mapping; remote points back to this repository | Medium | Decide whether it is a real external dependency. Convert to a declared submodule/package or remove it |
| `RandLA Checkpoints/` | 123 MB binary checkpoint data in normal Git | Medium | Publish checksums and acquisition script; move binaries to model cache, release assets, or LFS |
| `Test Data Stanford for RandLA/` | 130 MB dataset/results; licensing and reproducibility concerns | Medium | Keep a tiny redistributable smoke fixture; move full dataset outside Git or to approved LFS storage |

Do not remove the duplicate RandLA gitlink until every reference in `ml/README.md`,
Specs 007-009, Specs 015, and the canonical architecture points to
`external/RandLA-Net` or clearly labels the old path as historical.

### Wave 3: Archived and Unused Source

Create an archival tag first, then remove as one isolated code retirement PR:

| Candidate | GitNexus/text evidence | Risk | Required gate |
|---|---|---|---|
| `Legacy/BimGenerator/` | Excluded from solution; mock-data Rhino proof of concept | Low | Solution build and no active path references |
| `Legacy/extract_segments.py` | Archived bbox heuristic; no active caller | Low | Python import scan and artifact contract tests |
| `PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs` | No active textual caller; archived namespace | Low | Engine build and segmentation/classification tests |
| `PointCloudEngine/Legacy/Models/DetectedPlane.cs` | Only paired with archived RANSAC | Low | Same PR as RANSAC type |
| `PointCloudEngine/Legacy/README.md`, `Legacy/README.md` | Restoration notes become obsolete after tag | Low | Fold rationale into canonical history section before deletion |
| `PointCloudEngine/Fitting/PLACEHOLDER.md` | Only points to archived RANSAC file | Low | Delete with archived engine code |
| `PlaceholderSegmentClassifier.cs` | GitNexus: 0 callers, 0 affected flows, LOW | Low | Engine build plus classification tests |
| `BimNetSegmentClassifier.cs` | GitNexus: 0 callers, 0 affected flows, LOW | Low | Confirm no reflection/config factory usage |
| `BimNetBlockSemanticClassifier.cs` | GitNexus: 0 callers, 0 affected flows, LOW | Low | Confirm dense path is disabled and no API construction path exists |

The SDK-style `PointCloudEngine.csproj` compiles files recursively, so deleting
the engine legacy files changes the compiled assembly even though runtime calls
are absent. Keep this as a code PR with full .NET validation, not a documentation
cleanup.

### Wave 4: BIM-Net Compatibility Migration

Do not directly delete all files containing `BimNet`. The active RandLA runtime
still carries legacy names and dense semantic types.

GitNexus risk:

- `PipelineConfig`: **CRITICAL**, 24 direct dependents, 86 impacted symbols,
  12 execution flows, 10 modules.
- `DenseBimNetConfig`: **HIGH**, 22 impacted symbols.
- `SemanticPredictionMerger`: **HIGH**, 20 direct imports and 22 impacted
  symbols.

Migration sequence:

1. Add neutral/RandLA names beside legacy names:
   `LearnedModelEndpoint`, `DenseSemanticConfig`, neutral source/provenance
   strings, and RandLA-specific CLI/YAML keys.
2. Keep old keys such as `bimnet_endpoint` and `dense_bimnet_*` as read-only
   aliases that emit deprecation warnings.
3. Update CLI summary, YAML defaults, API job mapping, tests, and canonical
   architecture to use new names.
4. Rename dense helpers only after behavior is characterized:
   `BimNetLabelMapper`, `DenseBimNetConfig`, dense source strings, and related
   artifact fields.
5. Run one release with aliases and verify no old-key usage in CI smoke logs.
6. Remove aliases and the archived Python BIM-Net bundle:
   `ml/bimnet_worker.py`, `ml/bimnet_model.py`,
   `ml/bimnet_infer_xyz.py`, and BIM-Net-only requirement/checksum material.

Important hidden dependency: `PipelineRunner` currently uses
`ml/bimnet_worker.py` as one marker while discovering the repository root.
Replace that marker with stable files such as the solution plus
`config/pipeline_runtime.yaml` before deleting the Python worker.

### Wave 5: Documentation Consolidation

Keep:

- all current feature specs and contracts until a formal retention policy exists
- `plans/legacy/` and `plans/executed/` during the code/data retirement waves
- canonical architecture and current-state documents
- research/report deliverables under Spec 011

Retire or consolidate after runtime cleanup:

| Candidate | Reason | Action |
|---|---|---|
| `agent.md` | Older fourth instruction copy; canonical files have diverged | Delete after confirming no tool loads it |
| `PROJECT_ANALYSIS` | Stale: says no API and no active ML integration | Move any still-useful facts into canonical docs, then delete |
| `feasibility_analysis.md` | Historical architecture recommends retired RANSAC/Rhino/PCL direction | Archive under `plans/legacy/` or delete after tag |
| `comment_responses.md` | Historical decisions mixed with now-obsolete guidance | Extract durable decisions into canonical docs, then archive |
| `plans/engineering_handoff_hybrid_scan_to_bim.md` | Still describes BIM-Net as active in several sections | Correct and retain for provenance, or explicitly move to legacy |
| `plans/Documentation_Inventory_and_Research_Traceability.md` | Contains stale “current plan” and duplicate-checkout references | Refresh after cleanup |

Do not delete `AGENTS.md`, `CLAUDE.md`, or `GEMINI.md`. Instead, add a sync
check because their hashes currently differ despite claiming to be mirrors.
The same applies to duplicated Spec Kit skill bundles: generated copies should
be managed by their generator/sync process, not manually removed.

## Pull Request Sequence

1. **PR 1 - Baseline and guardrails**
   - Add a retirement manifest with owner, evidence, replacement, rollback, and
     removal release for every candidate.
   - Add CI checks for tracked ignored files, broken gitlinks, files over an
     agreed size, and stale `.vscode` paths.
   - Record baseline smoke artifact hashes/counts.

2. **PR 2 - Tracked junk and IDE repair**
   - Untrack caches, generated outputs, private solution state, and empty logs.
   - Replace broken Rhino VS Code tasks with active targets.
   - No runtime source edits.

3. **PR 3 - External asset policy**
   - Keep one declared RandLA submodule.
   - Resolve `.tools/revit-mcp`.
   - Move checkpoints and full datasets to approved external/LFS storage.
   - Add fetch/verification scripts and checksums.

4. **PR 4 - Low-risk dead source**
   - Remove archived RANSAC/Rhino/extract scripts and unused placeholder/BIM-Net
     classifier classes.
   - Preserve rationale in the canonical architecture/history section.

5. **PR 5 - Compatibility naming**
   - Introduce neutral/RandLA config and artifact names.
   - Preserve old names as warning aliases.
   - This is the highest-risk PR and must be narrowly scoped.

6. **PR 6 - BIM-Net final removal**
   - Remove aliases only after a release/usage observation window.
   - Remove Python BIM-Net files and BIM-Net-only dependencies.

7. **PR 7 - Documentation retirement**
   - Remove or archive stale root reports.
   - Refresh documentation inventory and canonical architecture.

8. **Optional maintenance window - Git history shrink**
   - Use `git filter-repo` only after all collaborators freeze pushes, backups
     and tags are verified, and force-push coordination is approved.
   - This is not required to make future clones clean.

## Validation Gates

Every code retirement PR must pass:

```powershell
dotnet test tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj
npm test -- --run
dotnet build PointCloudPipeline.slnx
```

Python tests require `pytest` to be installed in the selected environment:

```powershell
python -m pytest tests\evaluation tests\ml -q
```

Additional required checks:

- CLI geometry-only smoke run.
- CLI integrated/RandLA smoke run with expected fallback behavior.
- API job submission, polling, artifact listing, and download.
- Studio production build and UI tests.
- Revit add-in build plus legacy action-plan and normalized room-shell tests.
- Compare artifact names, schema versions, point/segment counts, and
  classification distributions against the baseline.
- `git status --ignored` shows no generated output staged.
- `git submodule status` succeeds with no unmapped gitlinks.
- GitNexus `detect_changes` reports only intended flows.

Current audit baseline:

- Studio UI: 47 tests passed.
- Isolated .NET test invocation completed successfully.
- Normal solution build/test was blocked by a running
  `PointCloudPipeline.Api` process locking `PointCloudEngine.dll`; the service
  should be stopped only during a planned validation window.
- Python tests could not run because `pytest` is not installed in either the
  default Python environment or `.venv`.

## Rollback Strategy

- Tag before deletion: `archive/pre-deprecation-cleanup-YYYYMMDD`.
- One category per PR so `git revert` restores it cleanly.
- For externalized data, verify download plus SHA-256 before removing the
  checked-in copy.
- Keep compatibility aliases for a full observation window.
- Do not rewrite history until all normal retirement PRs are merged and stable.

## Completion Criteria

The retirement program is complete when:

- no tracked file is also ignored unless explicitly documented;
- all gitlinks have valid `.gitmodules` mappings or are removed;
- generated artifacts and full datasets are outside normal Git tracking;
- no active code or config uses BIM-Net names for RandLA behavior;
- archived source has zero runtime consumers and is removed after a tag;
- current docs identify one source of truth per subsystem;
- all validation gates pass from a clean clone.
