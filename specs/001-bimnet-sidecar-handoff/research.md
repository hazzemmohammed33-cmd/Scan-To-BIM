# Research: Hybrid Scan-to-BIM Engineering Handoff Review

## Decision: Treat `GET /health` as model readiness

**Rationale**: The C# runner polls `/health` before enabling Tier-A. If `/health` only reports process liveness, the runner can send prediction requests to a sidecar that cannot infer. The clarified spec requires OK only after weights are present, checksum validation passes when metadata exists, and model load succeeds.

**Alternatives considered**:
- Keep `/health` as liveness and use `/ready` for readiness: rejected because the runner contract and acceptance criteria use `/health`.
- Return OK with an `inference_ready` field: rejected because the runner needs a simple success/failure readiness gate.

## Decision: Restrict auto-launch to loopback endpoints

**Rationale**: The feature does not add sidecar authentication. Auto-launching only for `localhost`/loopback endpoints avoids accidentally starting a local service for a remote endpoint and keeps the sidecar off external interfaces.

**Alternatives considered**:
- Always auto-launch when health is unreachable: rejected because dead remote endpoints should degrade to Tier-B.
- Make bind host configurable in T1: rejected because it adds security decisions outside this ticket.

## Decision: Resolve runtime options as CLI, then YAML, then defaults

**Rationale**: Operators and tests need command-line values to override checked-in defaults. The existing `config/pipeline_runtime.yaml` is the durable default surface for the runner, and built-in values are the final fallback.

**Alternatives considered**:
- YAML overrides CLI: rejected because it makes acceptance tests and ad hoc runs harder to control.
- CLI only: rejected because the spec requires runtime configuration file support.

## Decision: Use a structured YAML parser in .NET

**Rationale**: The repository already has `config/pipeline_runtime.yaml`. A small structured parser such as YamlDotNet keeps config handling deterministic and avoids line-based parsing of nested YAML.

**Alternatives considered**:
- Manual parsing: rejected as fragile and harder to extend safely.
- JSON config instead of YAML: rejected because the existing contract and user story specify YAML.

## Decision: Track checksums, ignore binary weights

**Rationale**: The model binary is large/licensed and must stay out of Git, while `SHA256SUMS` is the reviewable artifact integrity record. `.gitignore` should ignore `ml/weights/*` but explicitly allow `SHA256SUMS` and `.gitkeep`.

**Alternatives considered**:
- Ignore only the `.pth` file: works narrowly but does not protect future weight artifacts.
- Ignore the entire directory: rejected because it would hide checksum metadata.

## Decision: Verify with smoke tests instead of adding a test project in T1

**Rationale**: The solution currently has no formal unit test project. T1 acceptance is primarily operational, so verification should include build, sidecar HTTP checks, runner auto-launch, dead endpoint fallback, and checksum comparison.

**Alternatives considered**:
- Add a .NET test project now: deferred to task planning unless implementation risk requires it.
