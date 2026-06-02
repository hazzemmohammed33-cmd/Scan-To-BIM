# Contract: Runtime Defaults And Source Of Truth

## Required Validation Profile

The 008 migration validation profile uses:

- pipeline voxel size: `0.02`
- learned coverage target: `100%` / `1.0`
- RandLA winning vote ratio: `0.70`
- reduced-scene semantic output: primary review artifact
- full-room projection: optional diagnostic artifact
- classification mode default: `integration` when segment classification is requested without `--classification-mode`

## Classification Modes

`PipelineRunner` accepts `--classification-mode integration|geometry|model`.

- `integration`: current RandLA + geometric fusion path. Learned evidence may win only after coverage, vote, confidence, mapping, and geometry plausibility gates pass; rejected evidence falls back to Tier-B.
- `geometry`: deterministic segmentation plus Tier-B geometric classification only. RandLA worker health checks and auto-launch must be skipped.
- `model`: pipeline-mediated 006-compatible RandLA-only inspection. The run must fail if compatible learned evidence is unavailable, must use the same reduced-scene bundle handoff as the 006 validation workflow, and must write a point-level `*_model_semantic_labels.xyz` artifact. The documented validation endpoint for this mode is `http://127.0.0.1:8002/predict_randla` unless a run explicitly records a different comparison endpoint.

Batch scripts that invoke learned modes must clear stale listeners/connections
on the configured endpoint port before real execution unless the caller
explicitly requests reuse.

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
- `execution/run_classification_modes.ps1`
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
