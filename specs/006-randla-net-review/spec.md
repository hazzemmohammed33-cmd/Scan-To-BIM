# Feature Specification: RandLA-Net Review, Custom Bridge, and Pipeline Integration

**Feature Branch**: `006-randla-net-review`  
**Created**: 2026-05-19  
**Last Updated**: 2026-05-24  
**Status**: Implemented, Hardening In Progress  
**Input**: User description: "Review the RandLA-Net paper notes and integrate them carefully with our current pipeline inside 006-randla-net-review."

## Clarifications

### Session 2026-05-19

- Q: What should `006` describe now? -> A: A concrete implementation path for RandLA-Net inside the current pipeline, not another review-only package.
- Q: What happens to BIM-Net? -> A: BIM-Net is no longer the active learned-model path for this feature; RandLA-Net becomes the new experimental sidecar path while Tier-B stays as fallback.
- Q: What pipeline parts stay? -> A: Density reduction, preflight, normals, region growing, PCA, and Tier-B stay in place; RandLA-Net adds scene-level semantics on top of them.

### Session 2026-05-24

- Q: What must `006` document now? -> A: It must document the completed RandLA implementation, the validated end-to-end workflow, and the remaining productionization tasks in one spec package.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Run RandLA-Net On The Reduced Scene (Priority: P1)

As a pipeline engineer, I need the learned-model path to send the reduced scene to RandLA-Net in its natural point-cloud form so we can evaluate scene-level semantics without forcing the model into BIM-Net's per-segment voxel contract.

**Why this priority**: The paper and repo notes show that RandLA-Net is a point-wise semantic segmentation model over large point clouds. If we keep the old `96 x 96 x 96` segment request shape, we repeat the same architectural mismatch that already weakened the BIM-Net trial.

**Independent Test**: Run the pipeline with segment classification enabled and verify that the reduced scene is exported once, RandLA inference happens once per scene bundle, and the returned prediction set is aligned to reduced-cloud point order rather than to per-segment voxel grids.

**Acceptance Scenarios**:

1. **Given** a reduced scene exists after density reduction and preflight, **When** learned inference starts, **Then** the pipeline exports a scene bundle that preserves reduced-cloud point order and can be consumed directly by the RandLA worker.
2. **Given** the reduced scene is larger than the worker's single-pass point budget, **When** inference runs, **Then** the worker still produces one merged prediction set for the whole scene without changing the deterministic point identity seen by C#.
3. **Given** the learned path is active, **When** the pipeline runs, **Then** the old per-segment voxel request is not used as the active inference path.

---

### User Story 2 - Convert RandLA Point Labels Into Final Segment Labels (Priority: P1)

As a pipeline engineer, I need RandLA per-point predictions to be reattached deterministically to our existing region-growing segments so the rest of the pipeline still receives final segment labels in the current vocabulary.

**Why this priority**: RandLA-Net returns point labels, but our downstream handoff, QA artifacts, and deterministic fallback logic operate on `SegmentCluster` outputs. We need a stable bridge between the two.

**Independent Test**: Run the pipeline on a classified scene and verify that final segment labels are produced by combining RandLA point evidence with the existing point-to-segment assignment and Tier-B fallback rules.

**Acceptance Scenarios**:

1. **Given** RandLA returns point-wise predictions for the reduced scene, **When** the pipeline applies the stored point-to-segment assignments from region growing, **Then** each segment receives a deterministic semantic vote from the points that belong to it.
2. **Given** a segment has weak coverage, conflicting votes, non-finite confidence values, or unmappable RandLA classes, **When** final classification is chosen, **Then** the pipeline falls back to Tier-B for that segment.
3. **Given** final classification artifacts are written, **When** another developer inspects them, **Then** they can tell whether each segment came from accepted RandLA evidence or Tier-B fallback.

---

### User Story 3 - Make The RandLA Experiment Operable And Reviewable (Priority: P2)

As a maintainer, I need the runtime configuration, contracts, quickstart flow, and review notes to describe RandLA-Net accurately so the team can run, validate, and discuss the experiment using the real pipeline seams.

**Why this priority**: The integration is not only a code change. The paper review, current pipeline behavior, sidecar contract, and validation path all need to tell the same story or the experiment will stay confusing.

**Independent Test**: Follow the quickstart from a clean terminal session and verify that the documented startup flow, health checks, runtime summary, and review artifacts all describe RandLA-Net as the active learned-model path.

**Acceptance Scenarios**:

1. **Given** the operator starts the local sidecar, **When** the pipeline performs health checks and prints runtime settings, **Then** the output names the RandLA worker, its point-budget behavior, and the active checkpoint bundle.
2. **Given** RGB sidecar data is unavailable for a run, **When** the worker proceeds in geometry-only mode, **Then** logs and artifacts clearly record that downgrade instead of pretending color was used.
3. **Given** another developer reads the spec package and quickstart, **When** they review `006-randla-net-review`, **Then** they can trace how the paper's scene-level point semantics fit into our preflight, segmentation, aggregation, and fallback pipeline.

---

### User Story 4 - Harden The Validated Path For Repeatable Team Use (Priority: P3)

As a maintainer, I need the now-working RandLA path to be documented with its remaining hardening tasks so the next work stays focused on default backend selection, threshold tuning, multi-room validation, and documentation consistency instead of rediscovering old decisions.

**Why this priority**: The main phases are complete, but the path still depends on explicit backend settings, chosen threshold profiles, and limited validation on `office_1`. Without a documented hardening track, future work will scatter again.

**Independent Test**: Read the refreshed `006` plan and task list and verify that it identifies completed phases, code touchpoints, validation artifacts, unresolved tuning tracks, and the recommended next execution order.

**Acceptance Scenarios**:

1. **Given** the team returns to this branch later, **When** they open `spec.md`, `plan.md`, and `tasks.md`, **Then** they can see what was implemented, what was validated, and what is still pending without relying on chat history.
2. **Given** a future maintainer needs to continue the RandLA work, **When** they inspect the task list, **Then** they can see which work items are historical completions and which are the next productionization tasks.
3. **Given** the validated path still has tuning decisions left, **When** the documentation is reviewed, **Then** the remaining work is framed as explicit follow-up tasks rather than hidden assumptions.

---

### Edge Cases

- What happens when the input scene contains only `scene.xyz` and no RGB sidecar file exists?
- What happens when the scene is too large for one worker pass and must be internally chunked or windowed?
- What happens when the configured RandLA checkpoint directory is missing one of the required TensorFlow checkpoint files (`.meta`, `.index`, `.data-*`, or `checkpoint`)?
- What happens when RandLA returns predictions for only part of the reduced scene?
- What happens when the operator selects the wrong area-specific checkpoint bundle for the current room domain?
- What happens when RandLA returns a label space or class IDs that do not map cleanly into the current downstream vocabulary?
- What happens when region growing leaves some reduced-cloud points unassigned to a kept segment?
- What happens when a segment contains mixed semantic evidence, such as wall-like geometry with clutter-heavy RandLA votes?
- What happens when the RandLA sidecar is unavailable, times out, fails to load its checkpoint, or returns non-finite confidences?
- What happens when the default scan-quality gate rejects a real room that otherwise works for learned validation?
- What happens when the worker remains configured to the placeholder backend even though the custom TF1 path has already been validated?

## Out of Scope

- Replacing scan-quality preflight, normal estimation, DBSCAN, region growing, or PCA feature extraction with learned alternatives.
- Retraining or fine-tuning RandLA-Net in this feature.
- Solving commercial licensing questions beyond documenting them as dependencies or blockers for later promotion.
- Promoting RandLA-Net to an always-on production path without first keeping Tier-B fallback intact.
- Reworking downstream IFC/Revit export behavior in this feature.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The pipeline MUST export the reduced scene for RandLA-Net as an order-preserving point-cloud bundle instead of building a per-segment occupancy grid.
- **FR-002**: The learned-model path MUST invoke RandLA-Net once per reduced scene bundle, while allowing the worker to split the bundle internally when point-count limits require it.
- **FR-003**: The RandLA worker MUST consume raw point-cloud geometry with optional RGB sidecar data and MUST NOT require voxelization as the active request format.
- **FR-004**: The RandLA worker response MUST preserve deterministic reduced-cloud point identity for every predicted point, either by absolute point index or an equivalent lossless mapping.
- **FR-005**: The pipeline MUST preserve the point-to-segment assignment produced during region growing so point-wise RandLA predictions can be reattached to the correct `SegmentCluster` instances.
- **FR-006**: The pipeline MUST map RandLA label IDs from the worker label space into the existing downstream `SegmentLabel` vocabulary before accepting learned evidence.
- **FR-007**: The pipeline MUST aggregate RandLA point predictions to segments using explicit acceptance rules for mapped coverage, winning-vote dominance, and confidence.
- **FR-008**: The pipeline MUST reject RandLA evidence for any segment whose predictions are missing, partial, weak, unmappable, non-finite, or operationally unavailable.
- **FR-009**: The pipeline MUST use the existing Tier-B deterministic classifier as the final fallback for any segment whose RandLA evidence is rejected.
- **FR-010**: Final classification artifacts MUST record whether each segment label came from accepted RandLA evidence or Tier-B fallback, and MUST keep enough trace data for debugging the decision path.
- **FR-011**: The runtime configuration and startup flow MUST expose RandLA endpoint, health, timeout, point-budget, checkpoint directory, checkpoint format, and acceptance-threshold settings without depending on BIM-Net-only naming in the active workflow.
- **FR-012**: The implementation MUST keep the existing pipeline stages before final classification intact: density reduction, conditional scan-quality preflight, normal estimation, optional DBSCAN, region growing, and PCA feature extraction.
- **FR-013**: When RGB sidecar data is absent, the pipeline and worker MUST log geometry-only mode explicitly and continue without pretending RGB was available.
- **FR-014**: The RandLA worker MUST validate that the configured model bundle contains a usable TensorFlow checkpoint set (`checkpoint`, `.meta`, `.index`, and matching `.data-*`) before the worker reports healthy.
- **FR-015**: The RandLA worker MUST allow selecting among the available area-specific checkpoint bundles and MUST report the active checkpoint identity in health or startup logs.
- **FR-016**: The canonical architecture document and the active `006` spec package MUST be updated in the same implementation change because the active learned-model path and its interop assumptions are changing.
- **FR-017**: The `006-randla-net-review` spec package MUST record the completed implementation phases, validation evidence, remaining hardening work, and exact code touchpoints needed for future continuation.

### Key Entities *(include if feature involves data)*

- **Interop Scene Bundle**: The reduced-scene export used for RandLA inference, centered on `scene.xyz`, `scene.metadata.json`, and optional RGB sidecar data.
- **Reduced-Cloud Point Assignment**: The deterministic mapping from reduced-cloud point index to region-growing segment index, derived from the segmentation stage.
- **RandLA Scene Prediction**: The merged per-point prediction set returned by the local worker for the scene bundle, including class IDs, confidences, and label-space metadata.
- **RandLA Checkpoint Bundle**: One area-specific TensorFlow checkpoint set containing a `checkpoint` manifest plus matching `.meta`, `.index`, and `.data-*` files for a selected snapshot.
- **Segment Semantic Vote**: The aggregation record computed for one segment from mapped RandLA point evidence, including coverage and confidence checks.
- **Final Segment Classification Record**: The output row saved after the pipeline chooses either accepted RandLA evidence or Tier-B fallback as the segment's final source.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A RandLA-enabled run performs scene-level point-cloud inference instead of issuing per-segment voxel requests, and the run logs show only one merged learned prediction set for the reduced scene.
- **SC-002**: A full classification run still produces final labels for every segment even when the RandLA worker is unavailable or its evidence is rejected, because Tier-B remains the fallback path.
- **SC-003**: Another developer can inspect the generated artifacts and trace the path from reduced-scene export to RandLA point predictions to final segment labels without needing to infer hidden mapping steps.
- **SC-004**: A scene that exceeds the worker's single-pass point budget still yields one complete, deterministic final classification set after internal chunk handling or equivalent merged processing.
- **SC-005**: Runtime logs, contracts, and quickstart steps consistently describe RandLA-Net as the active learned-model experiment and clearly flag any geometry-only downgrade.
- **SC-006**: The `006` spec package lets a future maintainer identify both the completed implementation history and the remaining productionization tasks without referring back to chat logs.

## Implementation Status

### Completed Phases

- **Phase 1**: strict `office_1.txt` reader
- **Phase 2**: deterministic `XYZRGB` feature contract preparation
- **Phase 3**: offline RandLA hierarchy builder
- **Phase 4**: offline TF1 checkpoint inference
- **Phase 5**: point-indexed worker-contract packaging
- **Phase 6**: worker backend integration behind `POST /predict_randla`
- **Phase 7**: RGB-enabled C# export plus end-to-end validation against the custom TF1 backend

### Validated Evidence

- Phase-3 hierarchy artifact and summary under `ml/artifacts/`
- Phase-4 checkpoint inference artifacts under `ml/artifacts/`
- Phase-5 worker-contract scene prediction artifacts under `ml/artifacts/`
- Multi-block coverage artifacts under `ml/artifacts/`
- End-to-end pipeline validation artifacts under `.tmp/phase7_full_run_relaxed_v2/`

### Remaining Hardening Work

- Promote the validated custom TF1 backend into the default or recommended runtime path.
- Decide how worker auto-launch should pass backend and TensorFlow environment settings.
- Tune default scan-quality threshold profiles for RandLA evaluation runs.
- Tune multi-block coverage defaults for accuracy-versus-runtime tradeoffs.
- Validate on additional rooms beyond `office_1`.
- Remove or update stale wording that still describes the learned path as geometry-only or placeholder-only where no longer accurate.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: RandLA stays behind a local sidecar contract, while C# owns the deterministic point-order export, point-to-segment reattachment, aggregation, provenance, and fallback decisions.
- **Handoff contracts**: Scene bundle inputs, per-point worker outputs, checkpoint selection inputs, point-to-segment assignments, and final provenance rules are documented as explicit contracts before implementation.
- **Fail-fast gates**: Invalid bundle shape, bad config, incomplete checkpoint sets, unknown label spaces, non-finite confidences, and worker startup failures must not emit misleading learned labels; rejected evidence degrades to Tier-B.
- **Canonical docs impact**: This feature changes the active learned-model path and therefore requires an update to `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` during implementation.
- **Local/offline behavior**: The experiment remains local and offline-safe; the worker is local, the deterministic pipeline still runs on the workstation, and Tier-B remains available when RandLA is down.

## Assumptions

- The available trained RandLA assets are TensorFlow-style checkpoint bundles, not PyTorch `.pth` weights.
- The current checkpoint folders are area-specific (`Area_1`, `Area_2`, `Area_3`), so runtime configuration needs a clear way to choose which bundle is active for a run.
- The reduced-cloud point order is the canonical identity bridge between C# and the worker as long as the segmentation stage preserves point-to-segment assignments.
- RGB remains optional at the interop boundary, but RGB-backed runs are preferred for the validated custom TF1 path.
- The downstream semantic vocabulary remains the current `SegmentLabel` set, with out-of-domain indoor classes collapsing to clutter or triggering fallback rather than expanding scope.
- The custom TF1 XYZRGB bridge, multi-block coverage path, RGB-enabled scene export, and end-to-end validation are implemented already; the remaining work is productionization, defaults, tuning, and broader validation.
