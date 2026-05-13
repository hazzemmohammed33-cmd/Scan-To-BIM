# Data Model: Hybrid Scan-to-BIM Engineering Handoff Review

## Classifier Runtime Configuration

Represents effective sidecar and export options after resolving built-in defaults, `config/pipeline_runtime.yaml`, and CLI flags.

**Fields**
- `bimNetEndpoint`: absolute URI for `POST /predict_bimnet`; default `http://localhost:8000/predict_bimnet`
- `healthEndpoint`: derived from `bimNetEndpoint` by replacing the path with `/health`
- `condaEnvName`: Conda environment used for auto-launch; default `scan2bim`
- `sidecarPort`: port used for auto-launch; default `8000` or endpoint port
- `healthPollIntervalSeconds`: poll interval; default `2`
- `healthPollTimeoutSeconds`: startup window; default `30`
- `tierAConfidenceThreshold`: configured threshold reserved for later Tier-A adapter integration; default `0.75`
- `exportMode`: `ifc`, `revit`, or `both`; default `ifc`

**Validation**
- Endpoint must be absolute HTTP/HTTPS URI.
- Confidence threshold must be in `[0, 1]`.
- Poll interval and timeout must be positive.
- Auto-launch is allowed only when endpoint host is loopback.

## Sidecar Availability State

Observed runtime state set by the C# runner before pipeline execution. This is not a config input.

**Fields**
- `sidecarAvailable`: boolean runtime state on the pipeline context

**States**
- `Available`: `/health` returned success before the startup window ended.
- `Unavailable`: health polling failed or launch was skipped/failed; pipeline continues Tier-B-only.

**Transitions**
- Default `Unavailable`.
- Existing healthy sidecar transitions to `Available`.
- Local endpoint launch followed by healthy poll transitions to `Available`.
- Non-local unreachable endpoint remains `Unavailable` without auto-launch.

## Prediction Request

Payload sent to the BIM-Net++ sidecar for sidecar API validation. In T1, requests are sent by manual/smoke tests, not by a C# classifier adapter.

**Fields**
- `segment_id`: integer segment identifier from the caller
- `voxel_grid`: 96 x 96 x 96 nested boolean grid normalized to the segment AABB by the caller

**Validation**
- All three grid dimensions must equal `96`.
- Values must be booleans.

## Prediction Response

Payload returned by the BIM-Net++ sidecar.

**Fields**
- `segment_id`: same integer received in the request
- `labels`: integer label collection
- `confidences`: float confidence collection

**Validation**
- `labels` and `confidences` must have matching lengths.
- Confidence values should be in `[0, 1]`.

## Model Artifact Metadata

Integrity and licensing metadata for local BIM-Net++ weights.

**Fields**
- `weightsPath`: `ml/weights/bim_net_plus_plus_weights.pth`
- `checksumFile`: `ml/weights/SHA256SUMS`
- `sha256`: expected digest for the weights file
- `licenseNote`: non-commercial/research-only notice in `ml/README.md`

**Validation**
- If `SHA256SUMS` contains an entry for the weights file, the computed digest must match before `/health` returns OK.
- The weights binary remains ignored by Git; checksum metadata remains tracked.

## Sidecar Dependency Set

Dependency files used by reviewers and operators to distinguish original handoff pins from the tested sidecar runtime.

**Fields**
- `handoffRequirementsPath`: `ml/requirements.txt`
- `sidecarRequirementsPath`: `ml/requirements-sidecar.txt`
- `excludedFromSidecarRuntime`: dependency names intentionally omitted from the sidecar runtime because `ml/bimnet_worker.py` does not import them

**Validation**
- `ml/requirements.txt` preserves the original handoff pins, including `ifcopenshell==0.7.0`.
- `ml/requirements-sidecar.txt` contains the packages needed for `ml/bimnet_worker.py` readiness and prediction validation.
- The sidecar runtime file excludes IfcOpenShell until a later ticket introduces an IFC-importing sidecar path.

## Deferred Integration Model

These entities are explicitly out of scope for T1 and belong to a later ticket:

- C# BIM-Net HTTP classifier adapter implementing `ISegmentClassifier`
- Caller-side segment-to-voxel conversion and AABB normalization
- Mapping sidecar integer labels into `SegmentLabel`
