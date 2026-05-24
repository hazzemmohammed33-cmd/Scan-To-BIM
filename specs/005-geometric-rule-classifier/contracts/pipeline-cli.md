# Contract: Pipeline CLI and Configuration

## Producer

`PipelineRunner/Program.cs` with `PointCloudEngine/Pipeline/PipelineConfig.cs`.

## Inputs

Required:

- positional `input`: E57 preferred, `.xyz` and XYZ-compatible `.txt` fallback/internal.
- positional `voxelSize`: reduction size in meters.

Existing options retained:

- `--output-dir`
- `--density-mode`
- `--sor`, `--sor-mean-k`, `--sor-std-mult`
- `--dbscan`, `--dbscan-eps`, `--dbscan-min-points`
- `--run-segment-classification`
- `--export-mode`
- `--python-exe`
- `--scan-quality-thresholds`
- `--tier-b-thresholds`
- `--segment-color-boundary [true|false]`
- `--segment-color-threshold <rgb-distance>`

Planned options:

- `--input-format auto|e57|xyz`
- `--partition-size-points <int>`
- `--conditional-filter <path>`
- `--layout-rules <path>`
- `--bim-export-config <path>`
- `--registration-mode skip|multi-scan`
- `--source-scan-id <id>`
- `--project-transform <path>`

## Precedence

1. CLI arguments.
2. Checked-in YAML config under `config/`.
3. Built-in defaults.

## Required Behavior

- Unknown flags fail fast with non-zero exit.
- Invalid ranges fail before processing.
- Region growing defaults to RGB-aware boundary gating with `--segment-color-boundary true` and `--segment-color-threshold 45.0`, so color-distinct coplanar surfaces can split before PCA feature extraction.
- E57 input emits ingest metadata and method ID `io.e57_input`.
- Runs above 50M raw points require partitioned or bounded-memory processing.
- Single-scan runs record registration as skipped unless `multi-scan` inputs are supplied.
- Final IFC/Revit export excludes low-confidence and `review_required` candidates.

## Outputs

- Structured console summary.
- Durable artifacts documented in the other contracts.
- Non-zero exit for invalid input/config/schema/final-export promotion errors.
