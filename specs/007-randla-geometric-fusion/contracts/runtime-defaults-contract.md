# Contract: Runtime Defaults and Source of Truth

## Purpose

Define how default-affecting fusion values are owned, overridden, documented, and validated.

## Default Values

Initial learned-evidence defaults:

| Setting | Default |
|---------|---------|
| `randla_min_coverage_ratio` | `0.50` |
| `randla_min_winning_vote_ratio` | `0.60` |
| `randla_min_mean_confidence` | `0.70` |
| `randla_request_timeout_seconds` | `180` |

## Precedence

Runtime values must follow this precedence:

1. CLI flags
2. checked-in or local runtime config
3. built-in code defaults

## Sources That Must Agree

Implementation is not complete until these sources agree or explicitly document an intentional override:

- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `config/pipeline_runtime.yaml`
- pipeline CLI help and examples
- focused xUnit test expectations under `tests/PointCloudPipeline.Tests`
- `specs/007-randla-geometric-fusion/quickstart.md`
- `specs/007-randla-geometric-fusion/contracts/*.md`
- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- at least one generated run artifact or log showing effective thresholds

## Validation Rules

- Thresholds must be finite floats in `[0, 1]`.
- CLI parsing must reject invalid threshold values.
- Request timeout must be a positive integer number of seconds.
- xUnit tests must cover built-in defaults, config override precedence, CLI override precedence, and invalid threshold rejection.
- Runtime logs or artifacts must expose effective values for each run.
- If examples intentionally override defaults, the example must state why and what artifact impact is expected.

## Failure Semantics

- Invalid threshold config: fail fast before classification.
- Missing effective-threshold reporting: implementation is incomplete.
- Conflicting docs/config/code values without rationale: implementation is incomplete.
