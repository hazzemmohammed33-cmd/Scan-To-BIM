# Research: Hybrid Scan-to-BIM Engineering Handoff Review

## Decision: Treat `GET /health` as model readiness

**Rationale**: The C# runner polls `/health` before marking the sidecar available. If `/health` only reports process liveness, the runner can record an unusable sidecar as ready. The clarified spec requires OK only after weights are present, checksum validation passes when metadata exists, and model load succeeds.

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

## Decision: Record sidecar availability as observed runtime state

**Rationale**: Availability is discovered by health checks and launch attempts at runtime, so it belongs on pipeline execution state, not in YAML or CLI inputs. Runtime configuration should only contain operator-provided settings such as endpoint, environment, poll timing, threshold, and export mode.

**Alternatives considered**:
- Put `SidecarAvailable` in runtime configuration: rejected because config values are inputs, while availability is an observed outcome.
- Derive availability only from endpoint existence: rejected because model readiness depends on health response, checksum validation, and model load.

## Decision: Use `YamlDotNet` for .NET YAML parsing

**Rationale**: The repository already has `config/pipeline_runtime.yaml`. `YamlDotNet` is the conventional .NET YAML parser and keeps config handling deterministic without hand-rolled nested YAML parsing.

**Alternatives considered**:
- Manual parsing: rejected as fragile and harder to extend safely.
- JSON config instead of YAML: rejected because the existing contract and user story specify YAML.

## Decision: Track checksums, ignore binary weights

**Rationale**: The model binary is large/licensed and must stay out of Git, while `SHA256SUMS` is the reviewable artifact integrity record. `.gitignore` should ignore `ml/weights/*` but explicitly allow `SHA256SUMS` and `.gitkeep`.

**Alternatives considered**:
- Ignore only the `.pth` file: works narrowly but does not protect future weight artifacts.
- Ignore the entire directory: rejected because it would hide checksum metadata.

## Decision: Split handoff pins from the tested sidecar runtime

**Rationale**: The original handoff asked to pin `ifcopenshell==0.7.0`, but that exact package is not available from pip or conda-forge for the current Windows Python 3.11 setup. The BIM-Net++ sidecar does not import IfcOpenShell, so sidecar validation should not be blocked by an unrelated IFC dependency. Keep `ml/requirements.txt` as the handoff/reference pin file and add `ml/requirements-sidecar.txt` as the executable runtime file for `ml/bimnet_worker.py`.

**Alternatives considered**:
- Change `ifcopenshell==0.7.0` to `ifcopenshell==0.7.10`: rejected because it mutates the original handoff pin instead of preserving traceability.
- Remove IfcOpenShell from `ml/requirements.txt`: rejected because it hides the original dependency request.
- Keep only `ml/requirements.txt`: rejected because the documented environment would remain non-reproducible for sidecar validation on this workstation.

## Decision: Keep C# adapter and voxelizer out of T1

**Rationale**: The original T1 acceptance criteria validate the Python sidecar, model artifact traceability, and `PipelineRunner` auto-launch/fallback behavior. Wiring `ISegmentClassifier` to HTTP inference and creating caller-side segment voxelization would add a larger data-flow ticket and new classifier behavior beyond this scope.

**Alternatives considered**:
- Implement the C# HTTP adapter in T1: rejected because it changes the feature from infrastructure handoff to full Tier-A inference integration.
- Implement caller-side voxelization in T1: rejected because grid normalization and segment-to-voxel conversion need their own design and validation.

## Decision: Verify with smoke tests instead of adding a test project in T1

**Rationale**: The solution currently has no formal unit test project. T1 acceptance is primarily operational, so verification should include build, sidecar HTTP checks, runner auto-launch, dead endpoint fallback, loopback bind validation, and checksum comparison.

**Alternatives considered**:
- Add a .NET test project now: deferred to task planning unless implementation risk requires it.
