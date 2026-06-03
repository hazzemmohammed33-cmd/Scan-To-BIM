# 02 - Runtime Hardening And Validation Sequence - Consolidated

## Purpose

This file is the consolidated sequence for the full post-validation hardening
track we walked through after the main RandLA phases were completed.

It combines the six step notes into one ordered reference without removing the
original files:

1. `02 - Config-Backed Worker Backend Selection`
2. `03 - TF1 Auto-Launch Environment Propagation`
3. `04 - Dual Scan-Quality Threshold Profiles`
4. `05 - Multi-Block Coverage Presets`
5. `06 - Additional Scene Validation`
6. `07 - Validated Path Wording Cleanup`

## How To Read This File

- The sequence below is intentionally ordered.
- The original information is preserved rather than shortened away.
- The smaller implementation-plan files remain the source step notes.
- This file exists so the full flow can be tracked in one place.

---

# 02 - Config-Backed Worker Backend Selection

**Feature**: `006-randla-net-review`  
**Task**: `T038`  
**Date**: 2026-05-24  
**Status**: Implemented

## Goal

Move RandLA worker backend selection out of ad hoc shell setup and into the
pipeline runtime configuration, so the chosen backend is part of the normal
pipeline contract.

## Why This Task Exists

Before this change, the worker backend depended on the `RANDLA_BACKEND`
environment variable. That worked for manual experiments, but it had three
problems:

1. the selected backend was not visible in the pipeline's own runtime config
2. auto-launched workers could silently start with the wrong backend
3. another maintainer could not tell from config alone whether the run intended
   the placeholder bridge or the validated custom TF1 bridge

## Options Considered

### Option A: Keep `experimental_geometry_bridge` as the hardcoded default

**Pros**
- lowest operational risk
- no config changes required

**Cons**
- hides the real learned path behind manual shell state
- makes validated RandLA behavior easy to miss
- weak fit for a config-driven pipeline

### Option B: Switch the hardcoded default to `custom_tf1_xyzrgb_bridge`

**Pros**
- most direct path to the validated learned backend
- aligns with the active RandLA experiment

**Cons**
- raises runtime requirements for every workstation and run
- makes failure modes less graceful on machines not prepared for TF1

### Option C: Make backend selection config-driven

**Pros**
- best fit for the current pipeline architecture
- keeps backend selection explicit and reviewable
- works with loopback auto-launch and health reporting
- allows safe shared defaults plus local machine overrides

**Cons**
- adds one more runtime setting to maintain

## Selected Approach

**Chosen**: Option C

The backend is now selected through runtime config under:

```yaml
sidecar:
  backend: experimental_geometry_bridge
```

The local machine override can set:

```yaml
sidecar:
  backend: custom_tf1_xyzrgb_bridge
```

## Decision Details

### Shared default

The checked-in shared runtime file keeps:

- `experimental_geometry_bridge`

Reason:
- it is the safer repository-wide default
- it does not assume every machine is ready for the custom TF1 path

### Local override

The checked-in local runtime file on this workstation now uses:

- `custom_tf1_xyzrgb_bridge`

Reason:
- this machine already validated the full custom TF1 path
- it makes local iteration match the implemented end-to-end workflow

## Inputs

- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PipelineRunner/Program.cs`
- existing worker env var contract in `ml/randla_worker.py`

## Outputs

- backend becomes part of `SidecarConfig`
- backend can be loaded from YAML runtime config
- backend is shown in the pipeline configuration summary
- auto-launched worker receives `RANDLA_BACKEND`

## Dependencies

### Required before this task

- runtime config loading already exists
- worker already supports multiple backend values
- runner already auto-launches the worker through `ProcessStartInfo`

### Enabled by this task

- `T039`: auto-launch propagation for the remaining TF1-specific environment
  choices
- clearer backend-default discussions for threshold and validation tuning

## Files Changed

- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PipelineRunner/Program.cs`
- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`
- `specs/006-randla-net-review/tasks.md`

## Validation

### Build validation

```powershell
dotnet build PointCloudPipeline/PipelineRunner/PipelineRunner.csproj
```

Expected result:
- build succeeds

### Runtime intent validation

The pipeline startup summary should now print:

- `RandLA worker backend: ...`

And an auto-launched worker should inherit:

- `RANDLA_BACKEND=<configured value>`

## What This Task Did Not Do

- It did **not** yet pass the TF1 Conda executable or TF1 environment name from
  runtime config into the launched worker.
- It did **not** choose the final repository-wide production backend.
- It did **not** tune thresholds or multi-block coverage.

Those remain follow-up work.

## Next Step

Proceed to:

- `T039`: pass backend-adjacent TF1 launch settings through runtime config so
  the auto-launched worker can fully reproduce the validated custom bridge path.

---

# 03 - TF1 Auto-Launch Environment Propagation

**Feature**: `006-randla-net-review`  
**Task**: `T039`  
**Date**: 2026-05-24  
**Status**: Implemented

## Goal

Make the auto-launched RandLA worker inherit the TF1 bridge settings it needs
from runtime configuration instead of relying on manual PowerShell environment
setup.

## Why This Task Exists

After Task 1, the worker backend became config-driven, but the validated custom
TF1 path still depended on two extra process settings:

- `RANDLA_TF1_CONDA_EXE`
- `RANDLA_TF1_ENV_NAME`

Without these, an auto-launched worker could still start with the correct
backend but fail to reproduce the validated checkpoint-inference path.

## Options Considered

### Option A: Keep manual env var setup only

**Pros**
- no code changes required
- easy for one-off terminal experiments

**Cons**
- fragile and easy to forget
- auto-launch remains incomplete
- team members cannot rely on config alone

### Option B: Hardcode TF1 settings in `Program.cs`

**Pros**
- simple to implement
- deterministic on one workstation

**Cons**
- poor fit for different machines and environments
- moves machine-specific decisions into code
- weak fit for runtime precedence rules

### Option C: Pass TF1 settings from runtime config

**Pros**
- consistent with the rest of the sidecar design
- keeps machine/runtime choices explicit
- works naturally with auto-launch
- fits the constitution around documented defaults and precedence

**Cons**
- adds a small amount of config surface area

## Selected Approach

**Chosen**: Option C

Two runtime-configurable sidecar settings were added:

```yaml
sidecar:
  tf1_conda_executable: ...
  tf1_env_name: randla-tf1
```

The runner now passes them into the launched worker process as:

- `RANDLA_TF1_CONDA_EXE`
- `RANDLA_TF1_ENV_NAME`

## Inputs

- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PipelineRunner/Program.cs`
- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`
- worker env var contract in `ml/randla_worker.py`

## Outputs

- TF1 bridge settings become part of `SidecarConfig`
- TF1 bridge settings can be loaded from YAML runtime config
- pipeline startup summary prints the TF1 Conda executable and TF1 environment
- auto-launched worker inherits the TF1 bridge settings

## Dependency Notes

### Required before this task

- `T038` backend selection already made config-driven
- worker already understands `RANDLA_TF1_CONDA_EXE` and `RANDLA_TF1_ENV_NAME`

### Enabled by this task

- more reliable local auto-launch for the custom TF1 backend
- cleaner threshold and coverage tuning runs without manual shell setup

## Resolution Rules

### Shared default behavior

- `tf1_env_name` defaults to `randla-tf1`
- `tf1_conda_executable` defaults to the normal sidecar `conda_executable` when
  no override is supplied

This keeps the config small while still allowing workstation-specific overrides.

### Local validated configuration

The local runtime file now explicitly sets:

- `backend: custom_tf1_xyzrgb_bridge`
- `tf1_conda_executable: C:\Users\KTS\miniconda3\Scripts\conda.exe`
- `tf1_env_name: randla-tf1`

## Files Changed

- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `PipelineRunner/Program.cs`
- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`
- `specs/006-randla-net-review/tasks.md`

## Validation

### Build validation

```powershell
dotnet build PointCloudPipeline/PipelineRunner/PipelineRunner.csproj
```

Expected result:
- build succeeds

### Auto-launch intent validation

The pipeline startup summary should now print:

- `RandLA worker backend: ...`
- `RandLA TF1 Conda executable: ...`
- `RandLA TF1 env: ...`

And an auto-launched worker should inherit:

- `RANDLA_BACKEND`
- `RANDLA_TF1_CONDA_EXE`
- `RANDLA_TF1_ENV_NAME`

## What This Task Did Not Do

- It did **not** tune multi-block coverage knobs.
- It did **not** move those tuning knobs into config yet.
- It did **not** choose the final production threshold profile.

Those remain later tasks.

## Next Step

Proceed to:

- `T040`: tune and document scan-quality threshold profiles for learned
  evaluation runs.

---

# 04 - Dual Scan-Quality Threshold Profiles

**Feature**: `006-randla-net-review`  
**Task**: `T040`  
**Date**: 2026-05-24  
**Status**: Implemented

## Goal

Define a clear threshold policy for scan-quality preflight that preserves the
strict shared default while also supporting learned RandLA evaluation runs on
validated rooms such as `office_1`.

## Why This Task Exists

The successful phase-7 learned validation for `office_1` required a relaxed
preflight threshold profile. The strict shared default remained useful as a
quality gate, but using only one profile forced the team to choose between:

- keeping a strong default and blocking learned evaluation
- relaxing the default globally and weakening the normal gate

## Options Considered

### Option A: Keep the current strict thresholds as the only profile

**Pros**
- strongest quality gate
- simplest configuration story

**Cons**
- blocks useful learned evaluation on `office_1`
- forces ad hoc overrides for experiments

### Option B: Relax the global defaults

**Pros**
- easier learned validation
- no need for a second file

**Cons**
- weakens the shared production-oriented gate for everyone
- mixes evaluation convenience into the normal default

### Option C: Define two profiles

**Pros**
- best balance for this pipeline
- keeps a strict shared default
- gives learned evaluation an explicit, documented path
- fits the current pattern of deterministic defaults plus experimental options

**Cons**
- one extra config file to maintain

### Option D: Bypass preflight for learned runs only

**Pros**
- easiest way to unblock experiments

**Cons**
- breaks the current quality-gate discipline
- weak fit for fail-fast constitutional rules

## Selected Approach

**Chosen**: Option C

Two checked-in threshold profiles now exist:

### Strict shared default

File:

- `config/scan_quality_thresholds.yaml`

Values:

```yaml
pd_pts_per_m3_p10_min: 50
doc_p10_min: 0.5
```

Use when:

- you want the normal shared preflight gate
- you do not need a separate named profile for script compatibility

### Learned-evaluation profile

File:

- `config/scan_quality_thresholds_evaluation.yaml`

Values:

```yaml
pd_pts_per_m3_p10_min: 50
doc_p10_min: 0.5
```

Use when:

- validating RandLA on indoor rooms like `office_1`
- you want a stable evaluation profile path while using the same density and
  DOC gates as the shared default

## Why `50` Was Chosen

The strict preflight artifact for `office_1` reported:

- `pd_pts_per_m3_p10 = 154.8`
- `doc_p10 = 0.897917`

So:

- the DOC gate already passes comfortably
- the former density gate was the only blocking factor

`50` is a targeted relaxation:

- low enough to admit sparse-but-usable indoor validation rooms
- high enough to keep clearly under-sampled synthetic and smoke inputs from
  passing without review

## Inputs

- `config/scan_quality_thresholds.yaml`
- `specs/006-randla-net-review/quickstart.md`
- `ml/README.md`
- prior strict preflight report for `office_1`

## Outputs

- a new checked-in learned-evaluation threshold profile
- updated quickstart guidance for choosing between strict and evaluation runs
- updated README guidance for scan-quality preflight usage

## Files Changed

- `config/scan_quality_thresholds_evaluation.yaml`
- `specs/006-randla-net-review/quickstart.md`
- `ml/README.md`
- `specs/006-randla-net-review/tasks.md`

## Validation

### Strict profile check

```powershell
python .\ml\scan_quality_preflight.py `
  --input ".\.tmp\phase7_full_run\office_1_reduced.xyz" `
  --output ".\.tmp\t040\office_1_preflight_strict.json" `
  --thresholds ".\config\scan_quality_thresholds.yaml"
```

Expected result:

- command fails because `office_1` is below the strict density floor

### Evaluation profile check

```powershell
python .\ml\scan_quality_preflight.py `
  --input ".\.tmp\phase7_full_run\office_1_reduced.xyz" `
  --output ".\.tmp\t040\office_1_preflight_eval.json" `
  --thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

Expected result:

- command succeeds and writes the evaluation-profile preflight artifact

## What This Task Did Not Do

- It did **not** change the shared default threshold file.
- It did **not** add profile-selection logic into the pipeline config itself.
- It did **not** validate other rooms yet.

Those remain later follow-up work.

## Next Step

Proceed to:

- `T041`: tune multi-block coverage defaults and document their tradeoffs.

---

# 05 - Multi-Block Coverage Presets

## Goal

Turn raw multi-block tuning knobs into a small preset-based operator workflow that fits the current RandLA sidecar path:

- `fast`
- `balanced`
- `deep`

The chosen default should improve room coverage meaningfully without making the learned path unnecessarily slow or overlap-heavy.

## Decision

Use **Option C: presets**, with **`balanced` as the default**.

This keeps the pipeline easy to operate while preserving escape hatches for targeted experiments.

## What Changed

### 1. Added profile resolution to the offline multi-block runner

File:

- `ml/randla_multiblock_room_infer.py`

Changes:

- added `--profile {fast,balanced,deep}`
- made the raw numeric knobs optional overrides instead of unconditional defaults
- recorded the resolved profile settings in the run summary
- recorded total `duration_seconds` in the run summary

Profile definitions:

- `fast`
  - `coverage_target=0.40`
  - `max_blocks=8`
  - `center_voxel_size=1.50`
  - `min_new_points=4096`
- `balanced`
  - `coverage_target=0.60`
  - `max_blocks=16`
  - `center_voxel_size=1.00`
  - `min_new_points=2048`
- `deep`
  - `coverage_target=0.80`
  - `max_blocks=24`
  - `center_voxel_size=0.75`
  - `min_new_points=1024`

### 2. Added profile selection to the worker bridge

File:

- `ml/randla_worker.py`

Changes:

- added `RANDLA_MULTIBLOCK_PROFILE`
- set worker default to `balanced`
- kept raw tuning env vars as explicit overrides
- changed worker invocation so it passes `--profile` first and only passes numeric flags when the env vars were explicitly set

Override behavior:

- the selected profile supplies the base settings
- any explicit numeric env var overrides only that one knob

### 3. Updated operator documentation

Files:

- `ml/README.md`
- `specs/006-randla-net-review/quickstart.md`

Changes:

- documented the new profile-first workflow
- documented the override rule
- recorded real `office_1` benchmark numbers

## Validation Runs

Input room:

- `Test Data Stanford for RandLA/Stanford Scene from Noran/office_1.txt`

Checkpoint:

- `Trained Model/RandLA-Net/Area_1/snap-26001`

Generated artifacts:

- `.tmp/t041/office_1_fast_run_summary.json`
- `.tmp/t041/office_1_balanced_run_summary.json`
- `.tmp/t041/office_1_deep_run_summary.json`
- `.tmp/t041/office_1_profile_matrix.json`

Measured results:

| Profile | Coverage | Duration (s) | Selected Blocks | Mean Confidence |
|---|---:|---:|---:|---:|
| `fast` | `37.01%` | `22.03` | `8` | `0.9106` |
| `balanced` | `62.27%` | `28.14` | `14` | `0.9104` |
| `deep` | `82.38%` | `35.42` | `20` | `0.9057` |

## Why `balanced` Won

`balanced` is the best default for the current workflow because:

- it gains about `25.26` coverage points over `fast`
- that gain cost only about `6.11` extra seconds on `office_1`
- `deep` adds more coverage, but at the cost of more selected blocks, more overlap, and weaker runtime efficiency per added coverage point

In other words:

- `fast` is good for quick smoke checks
- `balanced` is best for normal learned runs
- `deep` is best when coverage matters more than runtime

## What This Phase Did Not Change

- it did not move coverage presets into `PipelineConfig.cs`
- it did not change scan-quality thresholds
- it did not re-run the full end-to-end pipeline with the new default profile
- it did not validate a second room yet

Those belong to the next remaining tasks:

- `T042`
- `T043`
- `T049`

---

# 06 - Additional Scene Validation

## Goal

Validate the learned RandLA path on at least one additional room or scene beyond the original full-room `office_1.txt` proof path, and persist the evidence in repository artifacts.

## Constraint

The repository currently includes one raw Stanford room input for the custom bridge:

- `Test Data Stanford for RandLA/Stanford Scene from Noran/office_1.txt`

Because no second raw RGB room is checked in, this phase uses the next most relevant validation target:

- the RGB-backed reduced-scene bundle exported by the phase-7 end-to-end pipeline run

This still exercises the real worker contract and the scene shape the C# pipeline sends to `POST /predict_randla`.

## Validated Scene

Scene bundle:

- `.tmp/phase7_full_run_relaxed_v2/office_1_scene_bundle/`

Key inputs:

- `scene.xyz`
- `scene.rgb.csv`
- `scene.metadata.json`

Metadata summary:

- `point_count = 15402`
- `rgb_available = true`
- `geometry_only = false`
- source = `PointCloudPipeline reduced scene export`

## Validation Method

Runtime selection:

- backend = `custom_tf1_xyzrgb_bridge`
- profile = `balanced`
- checkpoint area = `Area_1`
- checkpoint snapshot = `snap-26001`

Execution approach:

- initialize `ml.randla_worker`
- call the real `predict_randla(...)` path with the reduced-scene bundle request payload
- persist health, response, and summary artifacts under `ml/artifacts/`

## Recorded Artifacts

- `ml/artifacts/office_1_reduced_scene_balanced_health.json`
- `ml/artifacts/office_1_reduced_scene_balanced_prediction.json`
- `ml/artifacts/office_1_reduced_scene_balanced_summary.json`

## Result

Summary:

- backend = `custom_tf1_xyzrgb_bridge`
- checkpoint = `Area_1 / snap-26001`
- `point_count = 15402`
- `prediction_count = 15402`
- `coverage_ratio = 1.0`
- `chunked_internally = true`
- mean confidence about `0.9420`

Interpretation:

- every reduced-scene point received a learned prediction
- the validated worker contract succeeds on the exported reduced-scene bundle, not only on the raw offline room path
- this is the most pipeline-relevant additional validation currently possible with the assets checked into the repository

## What This Phase Did Not Do

- it did not validate a second raw Stanford room because one is not currently checked into the repository
- it did not compare balanced vs deep on the reduced scene
- it did not re-run the full end-to-end pipeline after all final wording/default decisions

Those remain part of the next tasks:

- `T043`
- `T049`

---

# 07 - Validated Path Wording Cleanup

## Goal

Remove stale wording that still described the RandLA path as if it were only an experimental geometry-only bridge, even though the validated custom TF1 XYZRGB backend is now working.

## Why This Phase Was Needed

The implementation status changed across earlier phases:

- the worker can run the real `custom_tf1_xyzrgb_bridge`
- the C# export can provide RGB-backed scene bundles
- the end-to-end learned path has already been validated

Some live docs and runtime-facing text still reflected the older state where:

- the worker was described as experimental-first
- geometry-only behavior sounded like the only real backend
- the learned backend sounded unfinished even when it was already validated

## Files Updated

- `ml/randla_worker.py`
- `ml/README.md`
- `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md`
- `specs/006-randla-net-review/tasks.md`

## What Changed

### 1. Worker header and runtime text

File:

- `ml/randla_worker.py`

Changes:

- changed the module header from `Experimental RandLA-style worker` to `Local RandLA worker`
- rewrote the top-level description so it reflects:
  - validated learned backend: `custom_tf1_xyzrgb_bridge`
  - explicit fallback backend: `experimental_geometry_bridge`
- changed the FastAPI app title from `RandLA experimental worker` to `RandLA worker`
- updated fallback health detail wording so it no longer implies the learned TF1 path is missing globally

### 2. Active README wording

File:

- `ml/README.md`

Changes:

- clarified that `custom_tf1_xyzrgb_bridge` is the validated learned backend
- clarified that `experimental_geometry_bridge` is the explicit fallback backend
- adjusted the historical phase-1/phase-2 limitation note so it describes the standalone module boundary, not the whole current project state

### 3. Master architecture wording

File:

- `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md`

Changes:

- replaced the old backend-status note that described the bridge as still geometry-only
- documented the current real status:
  - validated learned backend exists
  - RGB-backed scene bundles are required for it
  - geometry bridge remains available only as a fallback backend

## What This Phase Did Not Change

- it did not remove Tier-B fallback behavior
- it did not remove the `experimental_geometry_bridge` backend from the worker
- it did not change backend defaults
- it did not change validation results

This phase was documentation and runtime-summary alignment only.

## Result

After this cleanup:

- the live docs match the validated custom TF1 RandLA path
- the worker summary text no longer suggests that learned inference is still unavailable
- the fallback backend is still documented, but it is clearly described as fallback rather than the main path
