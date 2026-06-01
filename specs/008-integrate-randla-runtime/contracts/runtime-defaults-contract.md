# Contract: Runtime Defaults And Source Of Truth

## Required Validation Profile

The 008 migration validation profile uses:

- pipeline voxel size: `0.02`
- learned coverage target: `100%` / `1.0`
- RandLA winning vote ratio: `0.70`
- reduced-scene semantic output: primary review artifact
- full-room projection: optional diagnostic artifact

## Precedence

Runtime values resolve in this order:

1. CLI arguments
2. checked-in runtime config
3. built-in defaults

Area-runner script parameters must produce the same effective values as the single-room command unless a room-specific override is explicitly recorded.

## Required Reconciliation Points

Implementation must reconcile these locations:

- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `config/pipeline_runtime.yaml`
- `PipelineRunner/Program.cs`
- `execution/run_area_integration.ps1`
- `specs/008-integrate-randla-runtime/quickstart.md`
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- emitted run summary artifacts
- relevant xUnit tests

## Validation Rules

- Ratio values must be finite and in `[0, 1]`.
- Voxel size must be positive.
- Command examples must not rely on broken PowerShell continuation.
- Run summaries must show effective values, not just configured inputs.
- A documented override must say why it differs from the validation profile and what artifact impact is expected.
