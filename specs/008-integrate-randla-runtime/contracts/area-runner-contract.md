# Contract: Area Runner

## Purpose

Define expectations for sequential room execution so batch validation does not drift from single-room validation.

## Inputs

- `AreaPath`: area directory containing room folders
- `OutputRoot`: root folder for generated room outputs
- `ProjectPath`: repository root or project path
- `VoxelSize`: defaults to the 008 validation profile value `0.02`
- RandLA endpoint, coverage, vote, confidence, timeout, and related settings
- `DryRun`: prints commands without running rooms
- failure policy such as continue or stop on failure

## Command Generation

Each generated room command must:

- point to the room's `<room_id>.txt`
- write to an isolated per-room output directory
- include segment classification enabled
- include corrected learned-runtime settings
- be copy-paste safe in PowerShell as either one line or a complete valid continuation block

## Summary Output

The summary must record:

- room ID
- input path
- output path
- dry-run status
- effective runtime settings
- learned status when executed
- fallback/degraded reason when applicable
- exit code when executed

## Dry-Run Validation

The 008 planning validation requires an area-runner dry-run. Full all-room execution is not required before task generation.
