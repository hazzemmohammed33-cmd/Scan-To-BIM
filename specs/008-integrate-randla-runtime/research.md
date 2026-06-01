# Research: Integrate Corrected RandLA Runtime

## Decision: Use corrected 006 branch state including `8e7d228` as the migration baseline

**Rationale**: The user selected this explicitly during clarification. It includes the known corrected runtime/default behavior and keeps the migration auditable.

**Alternatives considered**:

- Port only `8e7d228`: too narrow; risks missing prerequisite 006 state.
- Manually inspect all 006/007 differences during planning before choosing: safer for unknown branches, but slower and less aligned with the user-selected source.

## Decision: Compare and port selected behavior instead of broad-merging 006

**Rationale**: 007 contains geometric fusion work that must remain authoritative. A broad merge could reintroduce stale assumptions, retired BIM-Net wording, or old runtime behavior.

**Alternatives considered**:

- Merge 006 into 008: higher conflict and regression risk.
- Cherry-pick all late 006 commits: still too broad without separating behavior from documentation and generated artifacts.

## Decision: Reduced-scene semantic output remains the primary review artifact

**Rationale**: The user observed that full-room projection makes visual results blurrier. The reduced-scene output best represents the actual segment-level classification being reviewed.

**Alternatives considered**:

- Project by default to full-room output: visually smoother coverage but can smear labels across surfaces.
- Remove projection support entirely: too aggressive; projection remains useful as an optional diagnostic or presentation artifact.

## Decision: Full coverage is a learned prediction contract, not a license to override geometry

**Rationale**: Corrected runtime behavior should improve learned evidence availability. It should not change the 007 authority model where geometric segments, plausibility gates, and fallback rules choose final labels.

**Alternatives considered**:

- Let full-coverage model output directly color the scene: faster to visualize but bypasses fusion contracts.
- Lower coverage thresholds to avoid fallback: hides invalid learned behavior and makes provenance misleading.

## Decision: Area runner validation is dry-run first

**Rationale**: The goal is to ensure command generation and default propagation are correct before spending time on full Area_1 execution. Dry-run catches the PowerShell continuation/default problems the user has been hitting.

**Alternatives considered**:

- Run all Area_1 rooms immediately: expensive and noisy before defaults are reconciled.
- Skip batch validation: misses the reason the branch was checked out.

## Decision: Nested RandLA checkout is diagnose/document-only

**Rationale**: The user selected non-destructive handling. The nested checkout likely contains reference/runtime files that should not be cleaned or deinitialized automatically.

**Alternatives considered**:

- Clean generated child files automatically: could delete useful reference artifacts.
- Remove/deinitialize nested checkout: too destructive without an explicit request.

## Migration Inventory: 006-to-008 Runtime Port

**Baseline verification**: `git show --stat --oneline 8e7d228` confirms local history contains `8e7d228 Fix RandLA coverage and reduced-scene review defaults`.

**Inventory command**: `git diff --name-status 007-randla-geometric-fusion..006-randla-net-review -- PipelineRunner PointCloudEngine config ml specs/006-randla-net-review plans`

**Decision**: Port selectively. The branch diff includes many older deletes/additions unrelated to the corrected runtime path, so implementation must not broad-merge 006 into 008.

### Port As Behavior

- `PipelineRunner/Program.cs`: worker auto-launch/runtime environment propagation and effective setting reporting.
- `PointCloudEngine/Pipeline/PipelineConfig.cs`: coverage target, max block, vote/confidence/timeout validation, and config precedence behavior.
- `PointCloudEngine/Classification/RandLaScenePrediction.cs`: learned response validation for complete requested-point coverage and safe confidence/identity handling.
- `PointCloudEngine/Classification/RandLaSceneClassifier.cs`: prediction-route compatibility and malformed response handling.
- `PointCloudEngine/Classification/RandLaSegmentAggregator.cs`: raw-class-first evidence, coverage/rejection status, and conservative segment aggregation.
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`: learned unavailable versus learned rejected provenance without bypassing 007 geometry gates.
- `ml/randla_multiblock_room_infer.py`: corrected full-coverage/multi-block defaults and request-window behavior.
- `config/pipeline_runtime.yaml`: checked-in defaults for the 008 validation profile.
- `execution/run_area_integration.ps1`: single-room and area-runner default consistency.

### 006 Runtime Compatibility Correction

After visual comparison against the final 006 run, the first validation gate is
explicit 006 runtime parity before later official-style or geometry-fusion
experiments. The active 008 worker path must therefore call
`ml.randla_multiblock_room_infer`, not `ml.randla_official_s3dis_observe`, and
the multi-block runner must use distance-sorted query blocks by default
(`--query-order distance`). The primary reviewer artifact name is restored to
`*_semantic_labels.xyz` for this compatibility path.

### Port As Documentation

- `ml/README.md`: corrected runtime commands, reduced-scene primary review guidance, optional projection guidance, and nested checkout diagnosis.
- `specs/008-integrate-randla-runtime/quickstart.md`: final verified validation commands and artifact expectations.
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`: canonical runtime/default/artifact behavior.

### Already Covered By 007

- Geometry plausibility, board/window/door fusion policy, beam/column routing, furniture provenance, and final segment-boundary authority remain owned by the current 007 path.

### Do Not Port

- Retired BIM-Net files or wording.
- Generated `ml/artifacts/` TensorBoard/event output.
- Broad deletes from the 006-vs-007 diff that would remove current 007 geometric fusion code.
- Any nested checkout files under `tmp/randla_official_reference/RandLA-Net`.
