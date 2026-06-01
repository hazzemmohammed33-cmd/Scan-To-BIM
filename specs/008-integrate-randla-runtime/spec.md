# Feature Specification: Integrate Corrected RandLA Runtime

**Feature Branch**: `008-integrate-randla-runtime`  
**Created**: 2026-06-01  
**Status**: Draft  
**Input**: User description: "Bring the corrected RandLA model runtime changes from branch 006 into the 007 geometric fusion path without messing up the geometric arbitration path; rewrite how the model works here and integrate it the same way with the geometrical path."

## Clarifications

### Session 2026-06-01

- Q: Which 006 source should be treated as the migration baseline? -> A: Use the corrected 006 branch state including commit `8e7d228`.
- Q: What validation scope should prove the migrated runtime works? -> A: Validate `office_1`, `office_5`, and an area-runner dry-run.
- Q: How should the persistent nested RandLA checkout state be handled? -> A: Diagnose and document only; do not automatically clean or delete nested checkout files.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Port The Corrected Runtime Path (Priority: P1)

As a pipeline maintainer, I need the working RandLA runtime behavior from the corrected 006 branch to become the active learned inference path on this branch, so 007 fusion receives complete and aligned point-wise model evidence instead of partial, blurry, or fallback-heavy predictions.

**Why this priority**: The geometric fusion path can only be judged fairly when the learned side uses the corrected runtime defaults, full-scene coverage behavior, and reduced-scene point identity contract that were validated in 006.

**Independent Test**: Run RandLA-enabled classification on `office_1` and `office_5` and verify the learned worker returns one prediction for every requested reduced-scene point, records the effective coverage settings, and does not fall back to Tier-B unless the worker is unavailable or invalid.

**Acceptance Scenarios**:

1. **Given** a room can be exported as a reduced-scene bundle with RGB, **When** RandLA inference runs, **Then** every requested reduced-scene point receives a learned prediction aligned to the original reduced-scene point order.
2. **Given** the corrected 006 runtime defaults are expected, **When** the runner starts or connects to the RandLA worker, **Then** the effective runtime settings report full coverage targeting, 0.02 pipeline voxel size, and the configured vote/confidence thresholds.
3. **Given** the worker is healthy and schema-compatible, **When** fusion starts, **Then** the pipeline uses learned evidence rather than silently routing the run to Tier-B fallback.

---

### User Story 2 - Preserve 007 Geometric Fusion Authority (Priority: P2)

As a scan-to-BIM operator, I need the corrected model runtime to feed the existing 007 geometric fusion policy without bypassing segment boundaries, plausibility gates, or conservative fallback behavior, so better model coverage does not create unreviewable object extents.

**Why this priority**: The model is point-wise; the final pipeline remains segment-based. Runtime correction must improve evidence quality while preserving the deterministic geometry path.

**Independent Test**: Run fusion on a room with learned predictions and verify final labels are still chosen through the existing segment aggregation, geometric plausibility, threshold, fallback, and provenance policy.

**Acceptance Scenarios**:

1. **Given** RandLA produces point-wise predictions, **When** segment evidence is built, **Then** only reduced-scene points with existing segment assignments contribute to each segment's learned evidence.
2. **Given** learned evidence proposes a BIM-critical label, **When** geometry plausibility rejects it, **Then** final labeling follows the 007 fallback or review policy.
3. **Given** learned evidence is accepted, **When** artifacts are written, **Then** final segment labels preserve the 007 decision outcome and provenance fields.

---

### User Story 3 - Make Runs Repeatable Across Single Rooms And Area Batches (Priority: P3)

As a maintainer validating model behavior, I need the same corrected runtime settings to work for one-room commands and sequential all-room scripts, so office-level debugging and area-level validation do not drift.

**Why this priority**: The branch was checked out partly to reuse the script that runs rooms one after another; that script must not carry stale defaults that make results incomparable.

**Independent Test**: Run an area-runner dry-run and confirm each room command uses the corrected learned-runtime settings and writes outputs to isolated per-room folders.

**Acceptance Scenarios**:

1. **Given** an area contains multiple room folders, **When** the sequential runner prepares commands, **Then** each room command includes the corrected voxel, coverage, vote, confidence, endpoint, and output path settings.
2. **Given** one room fails learned inference, **When** the batch continues according to the selected failure policy, **Then** the summary records the room-level learned status and fallback/degraded reason.
3. **Given** a user copies the printed command, **When** it is pasted into PowerShell as one complete command or valid backtick continuation, **Then** it runs without parsing option lines as standalone expressions.

---

### User Story 4 - Explain The Persistent Dirty Runtime Checkout (Priority: P4)

As a developer using Git, I need the nested RandLA reference checkout state to be diagnosed and documented, so repeated staging and committing does not keep showing the same file as changed.

**Why this priority**: A dirty gitlink-like path can make the branch feel unsafe even when the main repository has no ordinary file changes.

**Independent Test**: Inspect git status in porcelain mode and verify the workflow can distinguish ordinary changed files from a nested repository or submodule-style dirty state.

**Acceptance Scenarios**:

1. **Given** `tmp/randla_official_reference/RandLA-Net` appears changed, **When** git status is inspected, **Then** the diagnosis identifies whether it is a gitlink/nested-repo state, untracked child content, modified child content, or a real parent-repo file edit.
2. **Given** the path is a nested checkout, **When** the workflow explains the persistent change, **Then** it diagnoses and documents the cause without automatically cleaning, deleting, or deinitializing nested checkout files.

### Edge Cases

- The 006 branch contains more than one relevant commit and the migration source must remain auditable.
- The model worker is healthy at `/health` but does not expose a compatible prediction route.
- The worker returns predictions for fewer points, extra points, duplicate point indices, or non-finite confidences.
- The corrected full-coverage settings increase runtime enough to hit timeout limits.
- Projection to full-room output makes results visually blurrier than reduced-scene semantic output.
- Sequential area runs inherit stale defaults from script parameters, config files, or copied examples.
- The nested RandLA reference checkout contains generated files that should stay untracked.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The feature MUST use the corrected 006 branch state including commit `8e7d228` as the auditable migration baseline.
- **FR-002**: The active 008/007 learned inference path MUST use the corrected RandLA runtime behavior from 006 as the source of truth for model request coverage, point identity, and reduced-scene evidence generation.
- **FR-003**: The pipeline MUST preserve the 007 rule that RandLA runs as scene-level point-wise inference and is aggregated onto existing geometric segments; it MUST NOT classify isolated segments independently as the primary path.
- **FR-004**: The learned worker response MUST provide one schema-compatible prediction for every requested reduced-scene point before learned evidence is considered available for fusion.
- **FR-005**: If learned prediction coverage is incomplete, malformed, or schema-incompatible, the system MUST reject learned evidence explicitly and record degraded or fallback provenance.
- **FR-006**: The effective runtime defaults for the migrated path MUST include pipeline voxel size `0.02`, learned coverage target `100%`, and winning vote ratio `0.70` unless explicitly overridden for a documented experiment.
- **FR-007**: Runtime defaults, checked-in configuration, single-room commands, area-runner commands, quickstart examples, and emitted run summaries MUST agree on the effective voxel, coverage, vote, confidence, timeout, and endpoint values.
- **FR-008**: The migrated runtime MUST keep projection to full-room output optional; reduced-scene semantic output MUST remain the primary review artifact when projection degrades visual sharpness.
- **FR-009**: The fusion path MUST retain 007 segment aggregation, geometry plausibility gates, fallback routing, and provenance outcomes after the runtime migration.
- **FR-010**: Sequential all-room execution MUST use the same effective learned-runtime settings as the single-room command unless a room-specific override is explicitly recorded.
- **FR-011**: The system MUST emit enough run metadata for reviewers to verify whether a result used corrected RandLA evidence, deterministic fallback, or degraded learned-unavailable operation.
- **FR-012**: The workflow MUST diagnose `tmp/randla_official_reference/RandLA-Net` as a nested checkout/gitlink-style path when applicable, document the cause, and MUST NOT automatically clean, delete, deinitialize, or stage nested checkout artifacts as part of this feature.
- **FR-013**: Validation MUST include `office_1`, `office_5`, and an area-runner dry-run before the migration is considered ready for planning completion.
- **FR-014**: Any change to pipeline behavior, defaults, CLI flags, scripts, artifacts, or project layout MUST update `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md` in the same implementation change.

### Key Entities

- **Corrected RandLA Runtime Source**: The auditable 006 commit or branch state that contains the validated learned inference changes to migrate.
- **Reduced-Scene Semantic Output**: The primary visual review artifact produced directly from reduced-scene segment classifications without full-room nearest-neighbor projection.
- **Full-Coverage Learned Prediction Set**: A worker response containing one validated prediction for every requested reduced-scene point.
- **Effective Runtime Settings**: The final resolved voxel, coverage, vote, confidence, timeout, endpoint, backend, and projection choices after applying defaults, config, CLI, and script parameters.
- **Area Batch Run Summary**: Per-room validation output from sequential execution that records command settings, learned status, fallback status, output paths, and failures.
- **Nested RandLA Checkout State**: Git status information for the embedded RandLA reference checkout that explains why the parent repo reports a persistent modified gitlink-like path.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A single-room RandLA-enabled run reports one accepted or explicitly rejected learned prediction status for 100% of requested reduced-scene points.
- **SC-002**: At least one representative office run completes without unintended Tier-B fallback when the RandLA worker is healthy and compatible.
- **SC-003**: `office_1` and `office_5` emitted run summaries show voxel `0.02`, coverage target `100%`, vote ratio `0.70`, and the effective endpoint/timeout used for each run.
- **SC-004**: 100% of final segment classification records preserve a final label, decision source, fallback/rejection reason when applicable, and learned provenance when learned evidence is available.
- **SC-005**: Single-room command examples and the area-runner command generation resolve to the same learned-runtime defaults.
- **SC-006**: The migration leaves no ordinary unstaged parent-repo changes except intentionally edited files and the known nested RandLA checkout state, which is diagnosed and documented without automatic cleanup.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: C# remains responsible for final segment aggregation, geometry plausibility, fallback, provenance, and artifact writing; Python remains a bounded learned-evidence producer behind explicit contracts.
- **Handoff contracts**: Worker prediction responses, reduced-scene semantic artifacts, run summaries, and area batch summaries must document schema, point identity, runtime defaults, and degraded-operation states.
- **Fail-fast gates**: Missing prediction points, duplicate point identities, incompatible routes, non-finite confidences, impossible threshold values, and stale/default drift must reject learned evidence or stop misleading output.
- **Canonical docs impact**: This feature changes runtime defaults, scripts, artifacts, and learned-model behavior, so `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md` must be updated during implementation.
- **Local/offline behavior**: The deterministic fallback path remains usable when RandLA is unavailable; no cloud services or paid external inference are introduced.
- **Runtime defaults/source of truth**: Code defaults, checked-in config, CLI flags, area-runner script parameters, quickstart examples, and emitted run metadata must be reconciled before implementation is complete.

## Assumptions

- The migration source is the corrected 006 branch state that includes commit `8e7d228`.
- BIM-Net is retired and is not part of the learned-model path for this feature.
- Reduced-scene semantic output is the review source of truth; full-room projection remains optional and diagnostic.
- The target runtime remains local Windows with the existing C# pipeline, Python RandLA worker, and checked-out RandLA reference assets.
- This feature ports and reconciles runtime behavior; it does not retrain RandLA or expand the final project label vocabulary.
