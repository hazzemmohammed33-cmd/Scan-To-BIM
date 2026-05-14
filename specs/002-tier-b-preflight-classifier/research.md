# Research: Tier-B Preflight Classifier

## Decision: Treat invalid Z-band detection as a hard preflight failure

**Rationale**: The clarified spec makes preflight a quality gate. If two valid dominant height bands cannot be detected at least 2 meters apart, continuing would let guessed floor/ceiling bands drive classification and IFC output. A non-zero preflight exit gives operators a clear re-scan or data-quality action.

**Alternatives considered**:
- Fixed +/-0.10 m fallback bands: rejected by clarification because it can hide bad scan geometry.
- Continue without floor/ceiling labels: rejected because acceptance requires Floor and Ceiling classification on valid scans and clear failure on invalid preflight.

## Decision: Gate preflight to semantic handoff paths, not structural-only C# runs

**Rationale**: Existing consumers still use the runner to debug read/clean/normal/segmentation/PCA behavior and feature CSVs. Those flows do not need `preflight.json`, and requiring Python/SciPy for them is a runner-boundary regression. Preflight remains mandatory before semantic classification and future building-model export.

**Alternatives considered**:
- Unconditional preflight on every run: rejected because it breaks structural-only diagnostics and legacy C# workflows.
- Disable preflight by default even for classification: rejected because Tier-B classification requires Z-bands and quality gates.

## Decision: Define DOC as local voxel-subvolume occupancy

**Rationale**: The spec needs a volume-based completeness signal whose p50/p10 values are testable and not dependent on an XY-column vertical-span proxy. Computing occupancy fractions over explicit local 3D evaluation subvolumes of the voxelized reduced cloud keeps the existing JSON contract while aligning DOC with voxelized-cloud completeness.

**Alternatives considered**:
- XY-column occupied-z/span ratios: rejected because thin layers, tall sparse rooms, and missing vertical structure can skew the metric away from volume occupancy.
- One global occupied/possible voxel fraction only: rejected because the contract needs p50/p10 lower-bound metrics, which require local scores.

## Decision: Keep Z-histogram and scan-quality computation in Python

**Rationale**: The handoff names `ml/scan_quality_preflight.py`, and `ml/requirements.txt` already includes `numpy` and `scipy`. Python keeps histogram smoothing, peak detection, and JSON writing deterministic without adding more .NET numerical/signal-processing surface area.

**Alternatives considered**:
- Implement in C# with MathNet only: viable, but less direct for `scipy.signal.find_peaks` behavior and outside the requested file.
- Fold into the BIM-Net worker: rejected because preflight must be deterministic, offline, and independent from the learned sidecar.

## Decision: Persist the Stage 1 reduced cloud before preflight

**Rationale**: The spec requires preflight to run on the reduced cloud, not the raw scan. Persisting a reduced `.xyz` artifact immediately after density reduction creates a stable process boundary for the Python script and makes smoke-test failures reproducible.

**Alternatives considered**:
- Run preflight on raw input: rejected because acceptance and handoff specify post-Stage 1 voxel/downsample quality.
- Keep preflight in-process only: rejected because T2 explicitly requires `ml/scan_quality_preflight.py` as the deterministic preflight tool.

## Decision: Use project YAML files as tuning surfaces

**Rationale**: T2 explicitly requires `config/scan_quality_thresholds.yaml` and `config/tier_b_thresholds.yaml`. The C# project already has `YamlDotNet`, and existing runtime configuration uses YAML under `config/`.

**Alternatives considered**:
- CLI-only thresholds: rejected because Day 7 calibration needs durable checked-in defaults.
- Hard-coded thresholds: rejected because it blocks calibration without code changes.

## Decision: Compute new segment features in `PcaFeatureExtractor`

**Rationale**: The existing extractor already computes centroid, covariance, eigenvalues, and AABB extents. The new fields are naturally derived there: `CentroidZ` from mean Z, `NormalZ` from the smallest-eigenvalue eigenvector, `AreaM2` from planar spread, and `AABBAspectRatio` from bounding-box extents.

**Alternatives considered**:
- Compute features inside the classifier: rejected because downstream handoff artifacts also need the measurements.
- Add a separate geometry enrichment stage: rejected as unnecessary for the current extractor's available data.

## Decision: Add `HvacCandidate` to the C# label contract

**Rationale**: The spec and handoff require Tier-B to return `HvacCandidate`, but the current `SegmentLabel` enum includes `Pipe` and `Duct` without `HvacCandidate`. T2 needs the candidate label before later HVAC fitting turns candidates into pipe or duct fits.

**Alternatives considered**:
- Map HVAC candidates to `Duct` or `Pipe`: rejected because candidate classification is not the final parametric fit.
- Use `Clutter` plus metadata: rejected because downstream HVAC filtering expects a semantic candidate label.

## Decision: Verify with build and smoke tests rather than adding a formal test project in T2 planning

**Rationale**: The solution currently has no formal test project. Acceptance can be validated with deterministic generated `.xyz` fixtures, Python script exit codes, `preflight.json` inspection, `dotnet build`, and a runner/classifier smoke test.

**Alternatives considered**:
- Add a .NET unit test project now: deferred unless implementation risk requires it during task execution.
- Manual inspection only: rejected because preflight pass/fail and label coverage need repeatable command validation.
