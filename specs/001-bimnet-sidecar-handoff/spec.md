# Feature Specification: Hybrid Scan-to-BIM Engineering Handoff Review

**Feature Branch**: `001-bimnet-sidecar-handoff`  
**Created**: 2026-05-12  
**Status**: Draft  
**Input**: User description: "T1 - Python environment, BIM-Net++ sidecar, and auto-launch from C#"

## Clarifications

### Session 2026-05-12

- Q: When the configured BIM-Net endpoint is not local and is unreachable, should the runner auto-launch a local sidecar or degrade to Tier-B? -> A: Auto-launch only for localhost/127.0.0.1 endpoints; non-local endpoints are only polled and degrade to Tier-B if unreachable.
- Q: Should the sidecar health endpoint report OK before the BIM-Net++ model is loaded? -> A: Health returns OK only after weights are found, checksum validation passes when available, and the model is loaded.
- Q: What precedence should runtime options use when both CLI flags and runtime config are present? -> A: CLI flags override runtime config file values; runtime config overrides built-in defaults.
- Q: What network interface should the auto-launched sidecar bind to? -> A: Auto-launched sidecar listens only on localhost/127.0.0.1.
- Q: Does T1 include C# Tier-A classifier adapter wiring and caller-side voxelization? -> A: No; T1 validates BIM-Net++ sidecar readiness, prediction API, and PipelineRunner auto-launch only. C# ISegmentClassifier HTTP adapter wiring and caller-side segment-to-voxel conversion are out of scope and should be planned as a later ticket.

### Session 2026-05-13

- Q: Should sidecar availability be a runtime configuration input or an observed pipeline state? -> A: Sidecar availability is observed runtime state recorded by the runner on `PipelineContext`; runtime configuration exposes only operator-provided inputs.
- Q: How should the unavailable `ifcopenshell==0.7.0` handoff pin be handled for the tested sidecar runtime? -> A: Keep `ml/requirements.txt` as the original handoff dependency pin file and add `ml/requirements-sidecar.txt` for the tested BIM-Net++ sidecar runtime, excluding IfcOpenShell because `bimnet_worker.py` does not import it and `ifcopenshell==0.7.0` is unavailable for the current Windows Python 3.11 setup.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Run BIM-Net++ Classification Sidecar (Priority: P1)

As a pipeline operator, I need the BIM-Net++ classifier service to start reliably and answer readiness and classification requests so the future Tier-A structural classification integration surface can be validated.

**Why this priority**: The sidecar is the new ML boundary for the hybrid scan-to-BIM flow; without a working service, later Tier-A adapter work has no stable contract to integrate with.

**Independent Test**: Start the classifier service for the configured environment and verify readiness plus a synthetic classification request without running the full pipeline.

**Acceptance Scenarios**:

1. **Given** the configured classifier environment and model artifact are available, **When** the service starts and loads the model successfully, **Then** a health check returns an OK status.
2. **Given** a synthetic empty 96 x 96 x 96 binary voxel grid and a segment identifier, **When** the classifier receives a prediction request, **Then** it returns the same segment identifier with label and confidence collections.
3. **Given** accelerated hardware is unavailable, **When** the service starts, **Then** it still runs using the available compute device and remains usable for validation.

---

### User Story 2 - Auto-Launch Sidecar Before Pipeline Execution (Priority: P2)

As a pipeline operator, I need the pipeline runner to check for the classifier service and start it automatically when it is not already running so the standard pipeline command can validate BIM-Net sidecar availability without manual setup.

**Why this priority**: Auto-launch removes an operational footgun and makes the handoff reproducible from the normal pipeline entry point.

**Independent Test**: Run the pipeline entry command while the classifier service is stopped and confirm the runner starts the service, waits for readiness, and continues execution.

**Acceptance Scenarios**:

1. **Given** no classifier service is running on the configured endpoint, **When** the pipeline runner starts, **Then** it attempts to launch the configured environment and service before pipeline stages execute.
2. **Given** the launched service becomes healthy within the startup window, **When** readiness polling succeeds, **Then** the runner records the BIM-Net sidecar as available for later Tier-A integration.
3. **Given** the service is already healthy, **When** the pipeline runner starts, **Then** it does not launch a duplicate service.
4. **Given** the configured classifier endpoint is non-local and unreachable, **When** the pipeline runner starts, **Then** it polls the endpoint but does not launch a local sidecar.
5. **Given** the pipeline runner auto-launches the classifier service, **When** the service starts, **Then** it listens only on a loopback interface.

---

### User Story 3 - Continue With Tier-B When Sidecar Is Unavailable (Priority: P3)

As a pipeline operator, I need pipeline runs to degrade gracefully when the classifier service cannot be reached so scan processing can continue instead of crashing.

**Why this priority**: The project must preserve deterministic Tier-B behavior even when the ML sidecar or its environment is unavailable.

**Independent Test**: Configure the classifier endpoint to an unreachable URL and run the pipeline command, then verify the run continues with a warning and the BIM-Net sidecar marked unavailable.

**Acceptance Scenarios**:

1. **Given** the configured classifier endpoint is unreachable, **When** the pipeline runner cannot confirm readiness within the startup window, **Then** it records sidecar availability as false and continues.
2. **Given** sidecar availability is false, **When** classification stages execute, **Then** the pipeline uses Tier-B behavior only and logs a clear warning.
3. **Given** an export mode requests an unsupported Phase-2 path, **When** the runner reaches export, **Then** it reports the Phase-2 stub and continues with supported export behavior.
4. **Given** the same runtime option is provided in both command-line flags and runtime configuration, **When** the pipeline runner resolves settings, **Then** the command-line value is used.

---

### User Story 4 - Preserve Model Artifact Traceability (Priority: P4)

As an engineering reviewer, I need the model artifact to have a recorded checksum and license note so the handoff can verify artifact integrity and usage constraints.

**Why this priority**: The classifier cannot be reviewed responsibly without traceability for the external model weights and their license constraints.

**Independent Test**: Inspect the model artifact metadata and documentation to confirm the checksum and non-commercial license notice are present.

**Acceptance Scenarios**:

1. **Given** the expected model artifact is present, **When** checksum metadata is inspected, **Then** the recorded digest matches the artifact.
2. **Given** an engineer reviews the ML setup documentation, **When** they inspect licensing notes, **Then** the non-commercial usage constraint is visible.
3. **Given** source control status is inspected, **When** model artifacts are present locally, **Then** the weights directory is excluded from commits.

### Edge Cases

- The classifier model artifact is missing or fails validation at service startup.
- The configured environment manager is unavailable or the named environment does not exist.
- The sidecar process starts but never becomes healthy within 30 seconds.
- The configured prediction endpoint differs from the health endpoint host or port.
- The configured classifier endpoint is non-local and unreachable.
- A sidecar launch command attempts to bind the service to a non-loopback interface.
- A prediction request supplies a voxel grid with dimensions other than 96 x 96 x 96.
- A caller expects C# segment-to-voxel conversion or an ISegmentClassifier HTTP adapter to be available in T1.
- Export mode requests Revit-only or combined export while only IFC behavior is currently supported.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST preserve `ml/requirements.txt` as the original handoff dependency pin file, including IFC-processing dependency pins, and MUST define a separate reproducible `ml/requirements-sidecar.txt` for the tested classifier sidecar runtime.
- **FR-002**: The system MUST maintain model artifact integrity metadata for the BIM-Net++ weights and exclude local model weight files from source control.
- **FR-003**: The system MUST document the BIM-Net++ non-commercial licensing constraint in the ML setup documentation.
- **FR-004**: The classifier sidecar MUST expose a readiness check that returns an OK status only after model weights are found, checksum validation passes when metadata is available, and the model is loaded.
- **FR-005**: The classifier sidecar MUST accept prediction requests containing one segment identifier and one 96 x 96 x 96 binary voxel grid normalized by the caller.
- **FR-006**: The classifier sidecar MUST return prediction responses containing the segment identifier, zero or more integer labels, and matching confidence values.
- **FR-007**: The classifier sidecar MUST load the BIM-Net++ model once during service startup and reuse it for prediction requests.
- **FR-008**: The pipeline runner MUST check sidecar readiness before pipeline stages execute, using a 2-second readiness timeout for the initial check.
- **FR-009**: If a local sidecar endpoint is not already ready, the pipeline runner MUST attempt to launch it using the configured runtime environment name and sidecar port.
- **FR-010**: After launching the sidecar, the pipeline runner MUST poll readiness every 2 seconds for up to 30 seconds.
- **FR-011**: If readiness is still unavailable after the startup window, the pipeline runner MUST log a Tier-B-only warning, mark sidecar availability false, and continue pipeline execution.
- **FR-012**: For non-local classifier endpoints, the pipeline runner MUST poll readiness but MUST NOT auto-launch a local sidecar if the endpoint is unreachable.
- **FR-013**: The pipeline runtime configuration MUST expose the classifier endpoint, runtime environment name, Tier-A confidence threshold, and export mode; observed sidecar availability MUST be recorded separately by the runner on pipeline runtime state.
- **FR-014**: The pipeline runner MUST resolve runtime settings in this precedence order: command-line flags, then runtime configuration file values, then built-in defaults.
- **FR-015**: Auto-launched classifier sidecars MUST listen only on localhost or 127.0.0.1.
- **FR-016**: The pipeline MUST treat IFC export as the active supported export mode and report Revit or combined export modes as Phase-2 stubs for this feature.
- **FR-017**: The feature MUST leave C# ISegmentClassifier HTTP adapter wiring and caller-side segment-to-voxel conversion out of scope for T1.
- **FR-018**: The tested sidecar runtime dependency file MUST include only dependencies required to run and validate `ml/bimnet_worker.py`; it MUST exclude IfcOpenShell unless the sidecar imports it in a later ticket.

### Key Entities

- **Classifier Runtime Configuration**: Operator-configurable values controlling the classifier endpoint, runtime environment name, sidecar port, Tier-A confidence threshold, and export mode.
- **Sidecar Availability State**: Observed runtime state recorded by the runner after health checks, launch attempts, and fallback decisions.
- **Prediction Request**: A segment identifier paired with a 96 x 96 x 96 binary voxel grid normalized to the segment bounding box by the caller.
- **Prediction Response**: A segment identifier with predicted label identifiers and confidence values.
- **Model Artifact Metadata**: The BIM-Net++ weights file checksum and license documentation needed for review and traceability.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A reviewer can start the classifier service and receive an OK readiness response within 30 seconds on a correctly configured workstation after the model artifact is found and loaded.
- **SC-002**: A synthetic empty 96 x 96 x 96 voxel prediction request returns a structurally valid prediction response containing the submitted segment identifier, a label collection, and a confidence collection.
- **SC-003**: With no classifier service initially running, the standard pipeline runner command starts the service and reaches readiness before pipeline stages begin on a correctly configured workstation.
- **SC-004**: With the classifier endpoint configured to an unreachable URL, the pipeline runner completes startup without crashing and records a Tier-B-only warning.
- **SC-005**: The recorded checksum for the BIM-Net++ weights matches the local artifact exactly during review.
- **SC-006**: Export mode handling remains backward-compatible by keeping IFC as the default and clearly reporting unsupported Phase-2 export modes.
- **SC-007**: When a runtime setting is provided in both command-line input and the configuration file, the command-line value is the effective setting.
- **SC-008**: Auto-launched classifier sidecars are not reachable from non-loopback network interfaces.
- **SC-009**: Reviewers can confirm T1 does not require C# sidecar classification adapter wiring or caller-side voxel generation to pass acceptance.
- **SC-010**: A reviewer can create the tested sidecar environment from `ml/requirements-sidecar.txt` on the current Windows Python 3.11 setup without being blocked by the unavailable `ifcopenshell==0.7.0` handoff pin.

## Assumptions

- The active feature scope is limited to T1 of the engineering handoff: runtime setup, sidecar API behavior, runner auto-launch, runtime configuration, and export-mode parsing.
- C# ISegmentClassifier HTTP adapter wiring and caller-side segment-to-voxel conversion are deferred to a later ticket.
- The BIM-Net++ weights file is provided outside source control before checksum recording is performed.
- The sidecar readiness signal represents model readiness, not only web-service liveness.
- The prediction request grid is normalized to the segment bounding box before it reaches the classifier sidecar.
- The configured default sidecar endpoint uses the same host and port for health and prediction unless overridden by runtime settings.
- Auto-launch is limited to local classifier endpoints on localhost or 127.0.0.1.
- Auto-launched classifier sidecars bind only to loopback interfaces because this feature does not add sidecar authentication.
- Runtime command-line flags have higher precedence than runtime configuration file values, and both have higher precedence than built-in defaults.
- Tier-B classification already exists and remains the fallback path when Tier-A sidecar classification is unavailable.
- Revit export behavior is intentionally deferred to Phase 2 and should not be implemented as part of this feature.
- `ml/requirements.txt` remains a handoff/reference pin file; `ml/requirements-sidecar.txt` is the executable environment file for T1 sidecar readiness and prediction validation.
