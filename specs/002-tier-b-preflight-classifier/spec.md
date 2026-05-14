# Feature Specification: Tier-B Preflight Classifier

**Feature Branch**: `002-tier-b-preflight-classifier`  
**Created**: 2026-05-13  
**Status**: Draft  
**Input**: User description: "T2 — VOX2BIM+ Z-histogram preflight and Tier-B rule-based classifier"

## Clarifications

### Session 2026-05-14

- Q: How should the pipeline behave when floor and ceiling Z-bands cannot be detected confidently or are less than 2 meters apart? -> A: Fail preflight with a non-zero exit before model output.
- Q: What exact point cloud should preflight consume? -> A: Preflight consumes a persisted reduced-cloud `.xyz` artifact emitted immediately after Stage 1 density reduction and before normals, segmentation, classification, or model export.
- Q: What counts as downstream availability for the new segment measurements in T2? -> A: The new measurements must be available in `SegmentFeatures`, feature CSV output, and any T2 handoff artifact that serializes segment features; later exporters must carry them forward when introduced.
- Q: When should the Python preflight stage run? -> A: Run preflight only when downstream semantic classification or building-model export requires `preflight.json`; C# structural-only runs must remain usable without Python/SciPy.
- Q: Should degenerate Z-histogram detection synthesize fallback floor/ceiling bands? -> A: No. Degenerate or too-close Z-band detection remains a hard preflight failure before building-model output; documentation must not describe fallback bands.
- Q: How is DOC defined for T2 scan quality? -> A: DOC p50/p10 are occupancy scores over explicit local 3D evaluation subvolumes of the voxelized reduced cloud, not XY-column vertical-span ratios.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Gate Low-Quality Scans Before Export (Priority: P1)

As a pipeline operator, I need each reduced scan to be checked for usable density, completeness, and floor/ceiling separation before any building model deliverable is produced, so that bad scans fail early with a clear reason instead of producing misleading output.

**Why this priority**: This protects downstream engineering review from invalid or sparse source data and enforces the scan quality acceptance gate described in the handoff.

**Independent Test**: Run the preflight check on one normal room scan and one deliberately sparse scan; the normal scan produces a quality report, while the sparse scan fails before model export.

**Acceptance Scenarios**:

1. **Given** a reduced room scan with sufficient density and completeness, **When** the preflight check runs, **Then** it records floor and ceiling height bands at least 2 meters apart and marks both quality gates as passing.
2. **Given** a reduced scan whose lower-density regions fall below the minimum point-density threshold, **When** the preflight check runs, **Then** it exits unsuccessfully with a clear quality failure message and no building model is emitted.
3. **Given** a reduced scan whose completeness falls below the minimum completeness threshold, **When** the preflight check runs, **Then** it exits unsuccessfully with a clear quality failure message and no building model is emitted.
4. **Given** Stage 1 density reduction has completed, **When** the preflight check runs, **Then** it reads the persisted reduced-cloud `.xyz` artifact from that stage rather than the raw input scan.
5. **Given** the runner is executing only structural C# stages without semantic classification or building-model export, **When** the pipeline runs, **Then** Python preflight is skipped and missing Python/SciPy does not fail the run.

---

### User Story 2 - Classify Core Building Elements Without the Learned Sidecar (Priority: P1)

As an engineer reviewing a scan-to-BIM handoff, I need the pipeline to classify floor, ceiling, wall, HVAC-candidate, and clutter segments even when the learned classifier is unavailable, so that the project remains shippable offline.

**Why this priority**: Tier-B is the always-on fallback path. It must produce complete labels and keep the hybrid pipeline usable when the sidecar is offline or uncertain.

**Independent Test**: Run classification on a synthetic indoor scan with known floor, ceiling, and wall segments while the learned sidecar is unavailable; the output contains at least one floor, one ceiling, one wall, and no unlabeled segments.

**Acceptance Scenarios**:

1. **Given** valid floor and ceiling height bands from preflight, **When** planar horizontal segments appear within those bands and meet minimum size criteria, **Then** they are classified as Floor or Ceiling according to their band.
2. **Given** tall planar vertical segments, **When** Tier-B classification runs, **Then** those segments are classified as Wall.
3. **Given** elongated or duct-like segments, **When** Tier-B classification runs, **Then** those segments are classified as HvacCandidate.
4. **Given** any segment that does not satisfy higher-priority rules, **When** Tier-B classification runs, **Then** it is classified as Clutter rather than left unknown.

---

### User Story 3 - Tune Tier-B Rules From Configuration (Priority: P2)

As a calibration engineer, I need scan-quality and Tier-B classification thresholds to be explicit tuning surfaces, so that Day 7 calibration can adjust behavior without changing source logic.

**Why this priority**: The handoff anticipates threshold calibration after initial test scans; values must be discoverable and safely adjustable.

**Independent Test**: Change the documented threshold values in configuration, rerun the same representative scan, and verify that preflight pass/fail decisions and Tier-B labels reflect the updated thresholds.

**Acceptance Scenarios**:

1. **Given** default scan-quality thresholds, **When** preflight runs, **Then** the quality report states whether point density and completeness pass those thresholds.
2. **Given** default Tier-B thresholds, **When** rule-based classification runs, **Then** floor, ceiling, wall, HVAC-candidate, and clutter decisions use those configured values.
3. **Given** a threshold file with adjusted values, **When** the pipeline reruns, **Then** the adjusted values are used consistently without requiring code edits.

---

### User Story 4 - Enrich Segment Measurements for Review and Classification (Priority: P2)

As a downstream consumer of segment data, I need each segment to include centroid height, plane-normal orientation, projected area, and bounding-box aspect ratio, so that rule-based classification and later handoff artifacts are based on traceable geometry measurements.

**Why this priority**: The Tier-B rules depend on geometry attributes that are not yet present in the segment feature set, and downstream review benefits from seeing those measurements.

**Independent Test**: Extract features for representative horizontal, vertical, elongated, and compact segments; each segment includes the new geometry measurements with values consistent with its shape.

**Acceptance Scenarios**:

1. **Given** a horizontal planar segment, **When** features are extracted, **Then** the segment includes centroid height, a high vertical normal component, projected area, and a finite aspect ratio.
2. **Given** a vertical wall-like segment, **When** features are extracted, **Then** the segment includes a low vertical normal component, height-extents sufficient for wall classification, and a finite aspect ratio.
3. **Given** a degenerate or very small segment, **When** features are extracted, **Then** the measurements remain finite and classification can still assign a fallback label.

### Edge Cases

- Sparse scans or incomplete scans fail before any building model is emitted.
- Deliberately incomplete scans with completeness below the configured p10 threshold fail preflight with a non-zero exit before model output.
- Degenerate Z-histograms with fewer than two valid dominant height bands fail preflight with a non-zero exit before model output.
- Floor and ceiling candidates closer than 2 meters fail preflight with a non-zero exit before model output.
- Structural-only C# runs that do not request classification or building-model export skip preflight and do not require Python dependencies.
- Segments with zero or near-zero geometric extent still receive safe finite measurements and a final label.
- Missing or malformed threshold configuration prevents ambiguous classification and reports the configuration problem clearly.
- The learned sidecar being offline does not prevent Tier-B classification from assigning one of the supported labels.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST run a scan-quality preflight on the reduced point cloud before semantic classification and before any building-model export that consumes scan-quality gates.
- **FR-001b**: The system MUST NOT require Python preflight for structural-only C# runs where semantic classification and building-model export are disabled.
- **FR-001a**: The system MUST persist the Stage 1 reduced cloud as a `.xyz` artifact before invoking preflight, and preflight MUST consume that reduced artifact rather than the raw input scan.
- **FR-002**: The preflight result MUST identify floor and ceiling height bands derived from the scan's vertical point distribution.
- **FR-003**: The preflight result MUST reject floor and ceiling bands unless the selected dominant bands are at least 2 meters apart.
- **FR-003a**: If the preflight cannot confidently identify two valid dominant height bands at least 2 meters apart, the pipeline MUST stop before emitting building-model output and report the Z-band detection failure.
- **FR-004**: The preflight result MUST include point-density metrics and DOC completeness metrics for lower-bound and median scan quality assessment.
- **FR-004a**: DOC p50 and DOC p10 MUST be computed from occupancy scores over explicit local 3D evaluation subvolumes of the voxelized reduced cloud, preserving the existing JSON field names.
- **FR-005**: The preflight result MUST expose independent pass/fail decisions for point-density and completeness thresholds.
- **FR-006**: If either scan-quality pass/fail decision fails, the pipeline MUST stop before emitting building-model output and report the failed quality gate.
- **FR-007**: Scan-quality threshold values MUST be configurable from a project-owned threshold file with documented defaults.
- **FR-008**: The Tier-B classifier MUST consume the preflight floor and ceiling bands as inputs for height-aware classification.
- **FR-009**: The Tier-B classifier MUST assign exactly one supported label to every segment it evaluates: Floor, Ceiling, Wall, HvacCandidate, or Clutter.
- **FR-010**: The Tier-B classifier MUST apply the decision cascade in priority order so that floor and ceiling decisions take precedence over wall, HVAC-candidate, and clutter decisions.
- **FR-011**: Tier-B classification thresholds MUST be configurable from a project-owned threshold file with documented defaults.
- **FR-012**: Segment feature extraction MUST provide centroid height, vertical plane-normal component, projected segment area, and bounding-box aspect ratio for every segment.
- **FR-013**: New segment measurements MUST be available to both classification and downstream handoff artifacts.
- **FR-014**: The pipeline MUST remain usable when the learned classification sidecar is offline by relying on the Tier-B classifier.
- **FR-015**: The feature MUST preserve the existing segment label vocabulary and avoid introducing unknown or out-of-contract labels.

### Key Entities *(include if feature involves data)*

- **Preflight Report**: A scan-quality artifact containing schema version, floor and ceiling Z-bands, point-density metrics, local-subvolume DOC metrics, and pass/fail decisions.
- **Z-Band**: A low/high height interval representing a detected floor or ceiling band used by height-aware classification.
- **Scan Quality Thresholds**: Configurable minimum acceptable values for lower-bound point density and local-subvolume DOC.
- **Tier-B Thresholds**: Configurable rule values for minimum floor and ceiling area, wall height, normal orientation, planarity, linearity, sphericity, and aspect ratio decisions.
- **Segment Features**: Per-segment geometric measurements used for classification and downstream handoff, including existing PCA descriptors and new centroid, normal, area, and aspect-ratio values.
- **Segment Label**: The final semantic category assigned to each segment by Tier-B classification.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A representative valid room scan produces a preflight report with floor and ceiling bands separated by at least 2 meters.
- **SC-002**: A deliberately sparse scan below the configured lower-bound density threshold is rejected before model export 100% of the time.
- **SC-003**: A deliberately incomplete scan below the configured lower-bound local-subvolume DOC threshold is rejected before model export 100% of the time.
- **SC-004**: A synthetic indoor scan containing floor, ceiling, and wall geometry produces at least one Floor, one Ceiling, and one Wall label.
- **SC-005**: Tier-B classification leaves 0 segments with unknown or unsupported labels.
- **SC-006**: Default threshold configuration is sufficient to run the representative room and synthetic scan tests without manual edits.
- **SC-007**: Every classified segment includes finite centroid height, normal orientation, projected area, and aspect-ratio measurements.
- **SC-008**: Existing project tests continue to pass after the new preflight and Tier-B classification behavior is added.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: `ml/scan_quality_preflight.py` owns scan-quality checks and Z-band derivation; `RuleBasedSegmentClassifier` owns deterministic Tier-B segment labels.
- **Handoff contracts**: `preflight.json`, `config/scan_quality_thresholds.yaml`, `config/tier_b_thresholds.yaml`, and `SegmentFeatures` are affected contracts and must be documented in this feature's contracts and the canonical master architecture.
- **Fail-fast gates**: Invalid Z-band detection, failed density/completeness thresholds, malformed threshold config, and malformed preflight input stop before building-model output.
- **Canonical docs impact**: This feature changes pipeline stages, config, artifacts, and defaults, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated during implementation.
- **Local/offline behavior**: Tier-B remains deterministic and local; the learned sidecar may be offline without preventing classification.

## Assumptions

- The current feature scope targets single-room or single-level indoor scans where a floor and ceiling are expected to be detectable.
- The reduced cloud produced after Stage 1 is the source of truth for preflight quality checks.
- Structural-only C# pipeline use remains a supported diagnostic workflow even though the scan-to-BIM handoff path requires preflight.
- The learned sidecar may be unavailable, unreachable, or low-confidence during normal operation, so Tier-B must be independently complete.
- The supported Tier-B labels are Floor, Ceiling, Wall, HvacCandidate, and Clutter.
- Default scan-quality thresholds are point-density p10 at least 1000 points per cubic meter and completeness p10 at least 0.5.
- Default Tier-B rule values follow the current engineering handoff unless later calibration updates them.
- Threshold files are part of the project configuration and are intended for calibration, not per-run user prompts.
