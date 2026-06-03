# Contract: Area Runner

## Purpose

Define expectations for sequential room execution so batch validation does not drift from single-room validation.

## Inputs

- `AreaPath`: area directory containing room folders
- `OutputRoot`: root folder for generated room outputs
- `ProjectPath`: repository root or project path
- `VoxelSize`: defaults to the 008 validation profile value `0.02`
- `ClassificationMode`: single-mode runners may choose `integration`, `geometry`, or `model`
- RandLA endpoint, coverage, vote, confidence, timeout, and related settings
- `DryRun`: prints commands without running rooms
- failure policy such as skip the failed room, continue within the failed room, or stop on failure
- `Force`: rerun modes even when existing mode artifacts are present

## Command Generation

Each generated room command must:

- point to the room's `<room_id>.txt`
- write to an isolated per-room output directory
- include segment classification enabled
- include corrected learned-runtime settings
- be copy-paste safe in PowerShell as either one line or a complete valid continuation block

## Three-Mode Batch Runner

`execution/run_classification_modes.ps1` runs every discovered room in all three review modes:

- `integration run`: `--classification-mode integration`
- `model run`: `--classification-mode model`
- `geometrical run`: `--classification-mode geometry`

The script default learned endpoint is `http://127.0.0.1:8002/predict_randla`
so model-only output follows the pipeline-mediated 006-compatible validation
workflow unless a caller intentionally overrides `-RandLaEndpoint`.
Before real execution, the script must stop existing TCP listeners/connections
on the configured learned endpoint port so stale workers are not reused. Passing
`-KeepExistingRandLaWorker` is the explicit opt-out for intentional reuse.

For an input root containing S3DIS-style room folders, output must be isolated as:

```text
<OutputRoot>/<Area>/<Room>/integration run/
<OutputRoot>/<Area>/<Room>/model run/
<OutputRoot>/<Area>/<Room>/geometrical run/
```

Each successful mode folder must contain one primary viewable XYZ artifact named `<area>-<room>-<mode>Mode.xyz`, such as `area1-conference2-integrationMode.xyz`. The source semantic-label XYZ is moved into that name rather than copied, so the mode folder does not keep both `*_semantic_labels.xyz` and a duplicate primary view file.

On rerun, the script must skip a mode when its mode folder already contains a non-empty primary view XYZ or legacy semantic XYZ output. Passing `-Force` intentionally regenerates those existing artifacts.

By default, a failed mode is treated as a room-level failure: the script records the failed mode, marks unattempted modes in that room as skipped, and continues with the next room. `-ContinueOnError` attempts the remaining modes in the same room after a mode failure. `-StopOnError` stops the whole batch after the first failed mode.

## Summary Output

The summary must record:

- room ID
- input path
- output path
- classification mode
- view XYZ path when produced
- dry-run status
- effective runtime settings
- learned status when executed
- fallback/degraded reason when applicable
- exit code when executed

## Dry-Run Validation

The 008 planning validation requires an area-runner dry-run. Full all-room execution is not required before task generation.
