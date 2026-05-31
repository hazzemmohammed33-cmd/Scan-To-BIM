# Feature Specification: RandLA Geometric Fusion

**Feature Branch**: `007-randla-geometric-fusion`  
**Created**: 2026-05-28  
**Status**: Draft  
**Input**: User description: "Run RandLA on the full scene, aggregate point-wise learned predictions onto existing geometric segments, and use deterministic geometry to validate, fall back, and preserve reviewable provenance for final segment labels."

## Clarifications

### Session 2026-05-28

- Q: Should the feature define the RandLA/geometric conflict authority now? -> A: Defer fusion authority until RandLA is run alone on multiple rooms and its strongest detectable categories are observed.
- Q: Is the RandLA TF1 runtime setup already specified? -> A: No; the feature must add reproducible RandLA TF1 environment setup, including pinned dependencies and a validation command, before RandLA-only observation is treated as ready.
- Q: Should RandLA classify isolated geometric segments directly? -> A: No; RandLA must run at scene level so it keeps room context, then its point predictions are aggregated onto existing geometric segments.
- Q: When RandLA and geometry disagree, which source can control the final label? -> A: RandLA can choose the final label when confidence and vote thresholds pass and deterministic geometry says the learned label is physically plausible.
- Q: Which points should segment-level RandLA voting use for final fusion? -> A: Aggregate RandLA evidence only on reduced-scene points with existing segment assignments.
- Q: What initial thresholds define enough learned evidence for a segment? -> A: Use moderate defaults: at least 50% segment coverage, 60% winning vote ratio, and 0.70 mean confidence.
- Q: Which rooms satisfy the two-room RandLA-only observation gate? -> A: Use `office_1` as the fixed baseline plus one configurable second representative room recorded in the observation artifact.
- Q: How should C# classifier and pipeline behavior be validated? -> A: Create a dedicated .NET test project under `tests/PointCloudPipeline.Tests`.
- Q: How should observation room identity and role be supplied? -> A: Require explicit `--room-id` and `--observation-role` CLI arguments.
- Q: Which .NET test framework should the dedicated test project use? -> A: Use xUnit for `tests/PointCloudPipeline.Tests`.

### Session 2026-05-29

- Q: Should RandLA furniture categories become final project labels now? -> A: Preserve raw RandLA furniture types in learned provenance, but keep final project labels as `Clutter` or `ReviewRequired` for now.
- Q: How should geometry-only window fragments behave when RandLA detects nearby window evidence but misses some pieces? -> A: A geometric `Window` fallback may remain `Window` when it is within the configured window-neighborhood distance of RandLA `window` evidence; isolated geometry-only windows become `Clutter` when RandLA window anchors exist.
- Q: What happens when accepted RandLA evidence says `window` but geometry classifies the segment as wall-like? -> A: Accepted RandLA `window` evidence takes priority over wall-like geometric labels (`Wall`, `WallCandidate`, `FinishSurface`, `FinishSurfaceCandidate`) when the window geometry plausibility gate passes.
- Q: Should geometric beam/column labels survive in integrated runs when RandLA does not classify the same segment as beam/column? -> A: No. In integrated RandLA runs, geometry-only `Beam` or `Column` labels are routed to `ReviewRequired` unless accepted RandLA evidence supports the same structural label.
- Q: How should thin fragments around RandLA windows be handled? -> A: Do not promote non-window fragments to `Window` by proximity alone. RandLA `Window` evidence is authoritative for window labels, geometry `Window` may remain only when near RandLA window evidence, and far geometry-only windows become `Clutter`.
- Q: Which RandLA inference path should the runtime worker use for sharp learned boundaries? -> A: The RGB TF1 worker path must reuse the official-style S3DIS preprocessing loop: 0.04m room subcloud, official spatial sampling/voting, and deterministic voxel-membership projection back to every worker scene point. The older raw multi-block bridge is diagnostic only and must not be the default production worker path.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Observe RandLA Scene Predictions (Priority: P1)

As a scan-to-BIM operator, I need to run RandLA on representative rooms and inspect its raw point-wise predictions before fusion, so I can identify which categories are trustworthy enough to use as segment evidence.

**Why this priority**: Segment fusion should be based on observed RandLA behavior, not on assumptions. The official-style S3DIS observation path provides a baseline for what the checkpoint can detect when preprocessing matches its expected data shape.

**Independent Test**: Run RandLA-only observation on `office_1` plus one configurable second representative room and inspect raw categories, confidence distributions, colored point outputs, and per-room summaries without applying geometric override or segment voting. The second room identity must be recorded in the observation artifact.

**Acceptance Scenarios**:

1. **Given** a representative room with valid RandLA-compatible input, **When** RandLA-only observation runs, **Then** the output shows raw RandLA category IDs/names, mapped project labels, per-category point counts, confidence summaries, and colored point-cloud output.
2. **Given** a room with S3DIS annotation files available for evaluation, **When** the official-style observation path runs, **Then** the output records prediction accuracy against annotations without using labels as model input features.
3. **Given** `office_1` and one configurable second representative room are observed, **When** the reviewer compares outputs, **Then** the reviewer can identify which categories appear stable, weak, missing, or commonly confused.

---

### User Story 2 - Vote RandLA Evidence Onto Geometric Segments (Priority: P2)

As a scan-to-BIM operator with a strong geometric segmenter, I need RandLA point predictions summarized per existing segment, so semantic labels can benefit from scene-level learning while preserving the segment boundaries already produced by geometry.

**Why this priority**: RandLA is a point-wise semantic model, not a segment classifier. Aggregating scene-level predictions onto existing segments is the safest way to combine learned semantics with the current geometric segmentation workflow.

**Independent Test**: Run a scene with point-wise RandLA predictions and geometric segment assignments; verify every segment receives a learned evidence summary containing coverage, winning class, vote ratio, mean confidence, competing classes, and checkpoint identity.

**Acceptance Scenarios**:

1. **Given** each reduced-scene point has a segment assignment and optional RandLA prediction, **When** segment aggregation runs, **Then** each segment receives a learned evidence summary based only on points belonging to that segment.
2. **Given** a segment has insufficient RandLA-covered points, **When** aggregation runs, **Then** the learned evidence is marked unavailable or below coverage threshold instead of producing a misleading label.
3. **Given** a segment contains mixed RandLA predictions, **When** aggregation runs, **Then** the artifact records the winning class, vote ratio, mean confidence, and top competing classes for review.

---

### User Story 3 - Produce Trusted Final Segment Labels (Priority: P3)

As a scan-to-BIM operator, I need one final classification result per segment that combines learned segment evidence with deterministic geometry checks, so I can move past imperfect rule-only detection without blindly trusting learned predictions.

**Why this priority**: Final labels must be usable for downstream BIM handoff even when RandLA evidence, geometric rules, or the segmenter itself are imperfect.

**Independent Test**: Run classification on a representative room where segmentation, geometric features, and RandLA point predictions are available; verify every segment receives a final label, confidence, decision outcome, and provenance summary.

**Acceptance Scenarios**:

1. **Given** RandLA segment evidence and geometry agree on a label, **When** final classification runs, **Then** the segment is marked as a high-trust fused classification.
2. **Given** RandLA proposes a label that passes confidence, vote, and geometry-plausibility thresholds, **When** final classification runs, **Then** the learned label may correct a weak geometric classification according to the configured fusion policy.
3. **Given** RandLA proposes a label that fails geometry validation, **When** final classification runs, **Then** deterministic geometry controls the final label or sends the segment to review according to the configured policy.
4. **Given** RandLA proposes a partial `board` region on a planar wall, **When** fusion runs, **Then** deterministic geometry may rectangularize or fill the board extent from nearby planar segment evidence while preserving RandLA as the semantic source.
5. **Given** RandLA boundaries bleed across adjacent beam, column, wall, or ceiling geometry, **When** fusion runs, **Then** existing geometric segment boundaries control final object extents rather than raw point-wise learned boundaries.
6. **Given** the geometric classifier finds a window fragment that RandLA misses, **When** RandLA `window` evidence exists on a nearby segment, **Then** the geometric window fragment may remain `Window`; otherwise isolated geometry-only windows are routed to `Clutter`.
7. **Given** RandLA classifies a wall-like geometric segment as `window`, **When** the learned vote passes thresholds and the segment is plausible window geometry, **Then** the final label is `Window` with RandLA provenance.
8. **Given** geometry classifies a segment as `Beam` or `Column` but RandLA does not provide accepted evidence for that structural label, **When** final fusion runs with learned predictions available, **Then** the segment is routed to `ReviewRequired` instead of becoming a final beam/column.
9. **Given** RandLA classifies a segment as `window` with strong coverage and confidence, **When** geometry does not classify that segment as a window, **Then** the final label is still `Window` and no unrelated nearby thin fragments are promoted by proximity alone.

---

### User Story 4 - Preserve Reviewable Provenance (Priority: P4)

As a pipeline reviewer, I need to understand why each final label was chosen, so I can inspect disagreements between RandLA evidence and geometric rules instead of treating the output as a black box.

**Why this priority**: The project is still research-heavy; provenance is necessary to debug false positives, tune thresholds, and defend downstream BIM decisions.

**Independent Test**: Inspect classification artifacts from a run containing agreement, accepted learned evidence, fallback, invalid learned evidence, and review-required cases; verify each segment records learned evidence, geometry evidence, final decision tier, fallback reason, and review status.

**Acceptance Scenarios**:

1. **Given** RandLA evidence is accepted for a segment, **When** artifacts are written, **Then** the artifact records the learned label, learned confidence, coverage, vote ratio, geometric validation result, and final label.
2. **Given** RandLA evidence is rejected for a segment, **When** artifacts are written, **Then** the artifact records the rejection reason and the deterministic fallback decision.
3. **Given** a segment requires manual review, **When** artifacts are written, **Then** the review subtype and supporting evidence are present.

---

### User Story 5 - Degrade Safely When RandLA Is Unavailable (Priority: P5)

As an operator running locally, I need the pipeline to keep producing deterministic classification results when learned inference is unavailable or invalid, so work can continue offline without misleading model output.

**Why this priority**: Offline-safe operation is a constitutional requirement and prevents learned inference from becoming a single point of failure.

**Independent Test**: Run classification with RandLA disabled, unreachable, or returning invalid evidence; verify the pipeline completes using geometric-rule classifications, records degraded operation, and does not emit learned provenance as if it were available.

**Acceptance Scenarios**:

1. **Given** learned inference is unavailable, **When** classification runs, **Then** final labels come from deterministic geometry and artifacts record the degraded fallback.
2. **Given** learned inference returns malformed, incomplete, or schema-incompatible evidence, **When** classification runs, **Then** the invalid learned evidence is rejected with clear diagnostics and deterministic fallback is used.

### Edge Cases

- RandLA predicts fewer or more points than the scene bundle contains.
- Some segment points have no learned prediction because of partial RandLA coverage or projection gaps.
- RandLA and geometry disagree for BIM-critical labels such as wall, slab/floor, ceiling, beam, column, door, or window.
- A segment is oversegmented furniture or clutter and receives mixed learned predictions.
- RandLA detects partial `board` evidence with gaps or holes on a rectangular wall-mounted region.
- RandLA predicts furniture categories such as table, chair, sofa, or bookcase that are useful semantically but are not yet final BIM project labels.
- Geometry marks a segment as review-required while RandLA assigns a confident architectural label.
- RGB, annotation files, or official S3DIS preprocessing inputs are unavailable.
- Runtime config, CLI examples, and documented defaults disagree about thresholds or label-routing behavior.
- Artifact writing is requested after degraded operation or partial learned evidence rejection.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST support RandLA-only scene observation without segment voting, geometric-rule override, or fusion.
- **FR-002**: RandLA-only observation MUST run on `office_1` plus one configurable second representative room before final fusion authority rules are selected, and both room identities MUST be recorded in observation artifacts.
- **FR-003**: RandLA-only observation artifacts MUST show raw RandLA category IDs/names, mapped project labels, point counts, confidence summaries, and visualizable colored output per room.
- **FR-004**: The system MUST document the RandLA category set used during observation and how each category maps into the project label vocabulary.
- **FR-005**: The system MUST provide reproducible local setup instructions for the RandLA TF1 observation runtime, including pinned dependencies, environment creation, and a validation command that proves the checkpoint can restore before inference is attempted.
- **FR-006**: The system MUST clearly separate RandLA TF1 observation runtime setup from the main pipeline sidecar runtime so operators do not accidentally install or downgrade packages in the wrong environment.
- **FR-007**: The system MUST run RandLA as scene-level point-wise inference for fusion input; it MUST NOT classify isolated geometric segments independently as the primary fusion path.
- **FR-008**: The system MUST aggregate RandLA point predictions onto existing geometric segments using reduced-scene points with existing canonical segment assignments.
- **FR-009**: Each segment-level learned evidence summary MUST include learned coverage ratio, winning raw class, mapped label, winning vote ratio, mean confidence, top competing classes, checkpoint identity, and evidence status.
- **FR-010**: Segment-level learned evidence MUST be marked below-threshold when coverage, winning vote ratio, or mean confidence does not meet the effective fusion policy.
- **FR-011**: The system MUST produce exactly one final classification record for every segment that reaches the fused classification stage.
- **FR-012**: The system MUST allow learned segment evidence to choose the final label only when confidence and vote thresholds pass and deterministic geometry marks the learned label physically plausible.
- **FR-013**: The initial learned-evidence acceptance thresholds MUST be configurable and default to at least 50% segment coverage, 60% winning vote ratio, and 0.70 mean confidence until observation data justifies a documented change.
- **FR-014**: The system MUST treat deterministic geometry as the fallback path whenever learned evidence is unavailable, invalid, incomplete, or below acceptance thresholds.
- **FR-015**: The system MUST prevent learned predictions from silently overriding geometry for BIM-critical labels when geometry validation rejects the learned label.
- **FR-016**: The system MUST record learned evidence, geometric evidence, final decision source, confidence, review status, and fallback or rejection reason for each segment.
- **FR-017**: The system MUST distinguish at least these final decision outcomes: learned-and-geometry-agree, learned-accepted-after-geometry-check, geometry-fallback, degraded-learned-unavailable, invalid-learned-evidence, below-learned-threshold, and review-required.
- **FR-018**: The system MUST emit classification artifacts that are reviewable without re-running inference.
- **FR-019**: The system MUST validate learned handoff evidence before using it for final labels.
- **FR-020**: The system MUST fail fast when required classification inputs or durable handoff schemas are missing or incompatible, except for explicitly specified degraded operation.
- **FR-021**: The system MUST preserve local offline operation with deterministic classifications when learned inference is unavailable.
- **FR-022**: The system MUST expose effective fusion thresholds and routing choices through runtime configuration and/or run artifacts so reviewers can determine which defaults controlled a run.
- **FR-023**: Any implementation that changes pipeline behavior, defaults, stages, artifacts, or handoff contracts MUST update the canonical architecture document in the same change.
- **FR-024**: C# classifier, fusion, artifact, and pipeline fallback behavior MUST be covered by a dedicated xUnit .NET test project under `tests/PointCloudPipeline.Tests`; build and smoke runs alone are not sufficient validation for this feature.
- **FR-025**: RandLA-only observation commands MUST accept explicit `--room-id` and `--observation-role` CLI arguments, and observation artifacts MUST preserve those values without relying on path inference.
- **FR-025a**: RandLA-only observation summaries MUST record whether the room source was `input_room`, `annotation_dir`, or `input_room_with_annotation_metrics`, so official S3DIS baselines are distinguishable from deployment-style merged room text observations.
- **FR-026**: The fusion policy MUST restore beam and column as deterministic geometric classifier labels so RandLA evidence for beam/column can be checked against explicit geometric support rather than treated as purely learned output.
- **FR-027**: The fusion policy MUST support a board completion path where confident raw RandLA `board` evidence can seed a rectangular wall-mounted region, and deterministic geometry may fill missing board extents before final review/export.
- **FR-028**: Raw RandLA furniture categories (`table`, `chair`, `sofa`, `bookcase`) MUST be preserved in learned evidence and artifacts, but final project labels MUST remain `Clutter` or `ReviewRequired` until the project explicitly adds furniture labels.
- **FR-029**: Raw RandLA point boundaries MUST NOT directly define final object extents for BIM-critical geometry; existing geometric segment boundaries and completion rules control extents after learned evidence is aggregated.
- **FR-030**: The runtime `custom_tf1_xyzrgb_bridge` worker MUST use official-style S3DIS preprocessing and projection for learned point predictions: 0.04m subcloud inference, official spatial sampling/voting, deterministic voxel-membership projection to avoid nearest-centroid cross-surface blur, and one prediction for every requested scene point before segment aggregation.
- **FR-031**: The older raw multi-block RandLA bridge MUST remain diagnostic-only unless explicitly requested; it MUST NOT be the default source for production worker boundaries.

### Key Entities

- **Scene-Level RandLA Prediction**: Point-wise learned output for a scene; includes raw class, confidence, point identity, label space, checkpoint identity, and preprocessing provenance.
- **Geometric Segment**: Existing segment produced by deterministic segmentation; includes a stable segment identity, point membership, geometric descriptors, and downstream BIM eligibility context.
- **Learned Segment Evidence**: RandLA-derived evidence aggregated from scene-level point predictions onto one geometric segment; includes coverage, winning class, vote ratio, confidence, competing classes, checkpoint identity, and rejection state.
- **Board Completion Evidence**: A deterministic geometry refinement seeded by raw RandLA `board` evidence; includes rectangular extent, wall/plane association, filled-gap reason, and review status.
- **Raw Furniture Evidence**: Raw RandLA categories for table, chair, sofa, and bookcase preserved as subtype/provenance while final project labels remain conservative.
- **Geometric Rule Evidence**: Deterministic classifier evidence for a segment; includes proposed label, confidence, rule outcome, contextual evidence, and review subtype when relevant.
- **Final Segment Classification**: The final per-segment decision consumed by downstream pipeline stages; includes label, confidence, decision source, review status, and evidence references.
- **Fusion Decision**: The resolved outcome that explains how learned and geometric evidence were compared and why the final label was selected.
- **RandLA Category Observation**: A room-level summary of raw RandLA categories, mapped project labels, counts, confidences, and reviewer notes about detection strengths or weaknesses.
- **RandLA Observation Runtime**: The local, reproducible environment used only for RandLA checkpoint restore and observation runs; includes dependency pins, setup steps, and validation status.
- **Degraded Operation Record**: Run-level and segment-level evidence that learned inference was unavailable or rejected and deterministic fallback controlled the output.
- **Fusion Policy**: The named set of thresholds and routing rules used to accept, reject, override, or review learned and geometric evidence.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of classified segments in a completed run have a final label, confidence, decision source, and provenance summary.
- **SC-002**: `office_1` and one configurable second representative room have RandLA-only observation summaries before fusion authority rules are finalized.
- **SC-003**: RandLA-only observation reports show all raw categories present in each room, their mapped project labels, and confidence summaries without geometric override.
- **SC-004**: 100% of segments with any learned prediction coverage have a learned evidence summary before final fusion decisions are made.
- **SC-005**: 100% of learned-evidence rejection cases include a machine-readable rejection reason in the emitted artifacts.
- **SC-006**: A run with learned inference unavailable completes classification using deterministic fallback and records degraded operation without producing unknown final labels.
- **SC-007**: A representative validation run includes at least one artifact that shows agreement, accepted learned evidence, deterministic fallback, below-threshold learned evidence, and review-required outcomes when those cases occur.
- **SC-008**: Runtime defaults, checked-in configuration, CLI examples, and canonical documentation agree on the effective fusion thresholds and routing behavior before implementation is considered complete.
- **SC-009**: The dedicated xUnit .NET test project under `tests/PointCloudPipeline.Tests` passes focused classifier, fusion, artifact, and fallback tests before implementation is considered complete.
- **SC-010**: RandLA-only observation summaries for both required rooms contain the exact `room_id` and `observation_role` values passed on the command line.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: Final segment fusion decisions must be owned by deterministic pipeline logic, with learned predictions treated as input evidence rather than manual decision-making.
- **Handoff contracts**: RandLA prediction input, point-to-segment aggregation evidence, final classification artifacts, and fusion-policy configuration require explicit durable contracts or schema updates before implementation depends on them.
- **Fail-fast gates**: Missing segment inputs, incompatible schemas, invalid learned evidence, impossible point identities, and impossible confidence or coverage values must stop misleading learned use; explicitly degraded learned-unavailable operation must continue with deterministic fallback.
- **Canonical docs impact**: Implementation will change label routing, artifacts, and classifier behavior, so `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated in the same change.
- **Local/offline behavior**: The feature must preserve a complete deterministic classification path when RandLA is unavailable, unreachable, or rejected.
- **Runtime defaults/source of truth**: Planning and implementation must reconcile code defaults, checked-in config, CLI examples, contract docs, and validation artifacts for fusion thresholds, routing decisions, sidecar availability, and artifact fields.

## Assumptions

- RandLA evidence may correct weak geometric classifications only after RandLA-only observations are reviewed and deterministic geometry plausibility checks pass.
- RandLA remains a point-wise scene semantic model; geometric segments remain the unit of final classification.
- Final fusion uses reduced-scene point identities already assigned to geometric segments, not a new full-resolution segment remapping.
- Runtime RandLA worker predictions must be generated by the official-style S3DIS preprocessing/projection path so point-level boundaries match the standalone observation path as closely as the worker scene density allows.
- Initial learned-evidence acceptance thresholds are moderate defaults and must remain runtime-visible so later room observations can justify tighter or looser values.
- The first integration target is the existing local room/office validation workflow, not a new cloud service or remote inference platform.
- Existing classification artifacts can be extended rather than replaced, provided backward compatibility or schema versioning is documented.
- Manual review remains acceptable for ambiguous openings, clutter-like objects, oversegmented furniture, or unsupported classes when neither learned nor geometric evidence is trustworthy.
- Furniture type recognition is useful for review and future object semantics, but this feature does not yet expand the final project label enum with furniture-specific labels.
- The feature focuses on scene-level learned evidence, segment aggregation, fusion policy, provenance, degraded operation, and validation; retraining or improving the RandLA model itself is outside this feature.
