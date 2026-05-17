# Feature Specification: Dense BIM-Net Block Semantic Prior

**Feature Branch**: `004-dense-bimnet-blocks`  
**Created**: 2026-05-17  
**Status**: Draft  
**Input**: User description: "Evaluate and specify a scene/block-level BIM-Net approach that voxelises fixed-resolution blocks, obtains dense per-voxel architectural predictions, projects labels back to points/segments, and sends clutter, low-confidence, unlabeled, and HVAC regions to the geometric pipeline."

## Clarifications

### Session 2026-05-17

- Q: Should dense BIM-Net be prototype-only, optional, or the replacement path for architectural classes? -> A: Replacement path; when dense BIM-Net runs, it becomes the primary classifier for architectural classes, with geometric fallback for residual and HVAC regions.
- Q: What voxel resolution and block overlap should dense BIM-Net use? -> A: Use 2 cm voxels with 50% overlapping 96-cube blocks, giving 1.92 m blocks and 0.96 m stride.
- Q: How should overlapping dense BIM-Net block predictions be merged? -> A: Use deterministic confidence-weighted voting by summing confidence per class and choosing the highest total.
- Q: Does fragmentation handling require final IFC/Revit reconstruction? -> A: No. This feature must create deterministic semantic candidates for wall, floor, and ceiling patches across block boundaries, then either mark them coherent enough for later handoff or route them to fallback/reviewer attention.
- Q: How should dense door, window, and stair predictions be handled? -> A: Preserve them as QA/deferred dense labels in dense semantic artifacts, but do not promote them to final handoff classes or silently map them to Clutter in this feature.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Inspect Dense Architectural Predictions (Priority: P1)

As a pipeline reviewer, I want BIM-Net predictions to be produced over fixed-resolution scene blocks rather than isolated region-growing segments, so that learned architectural labels have enough surrounding context to be evaluated fairly.

**Why this priority**: The current per-segment Tier-A path loses scene context and can confidently mislabel wall-sized geometry. Dense block prediction is the smallest useful experiment that tests whether BIM-Net is worth keeping.

**Independent Test**: Run the pipeline on a representative S3DIS room and inspect point-level or voxel-level architectural labels from dense block predictions without requiring final BIM element merging.

**Acceptance Scenarios**:

1. **Given** a reduced indoor scan, **When** dense block prediction runs, **Then** architectural predictions are produced for occupied space using a consistent physical voxel size.
2. **Given** overlapping block predictions for the same world-space location, **When** predictions are merged, **Then** the output keeps one final label and confidence per covered point or voxel.
3. **Given** a reviewer opens the semantic QA output, **When** they inspect the scene, **Then** they can visually compare predicted architectural labels against the source geometry.

---

### User Story 2 - Preserve Geometric Fallback for Residual Regions (Priority: P1)

As a scan-to-BIM engineer, I want low-confidence, unlabeled, clutter, and HVAC-like regions to remain available to the deterministic geometric path, so that BIM-Net does not become a single point of failure.

**Why this priority**: BIM-Net does not own HVAC and may still be wrong on architectural classes. The deterministic path must remain the reliable backbone.

**Independent Test**: Run dense prediction with intentionally low-confidence or clutter regions and confirm those regions are passed to geometric segmentation/classification instead of being treated as final architectural output.

**Acceptance Scenarios**:

1. **Given** a point or voxel has low learned confidence, **When** final routing is decided, **Then** it is marked for geometric fallback.
2. **Given** a point or voxel is predicted as clutter, **When** residual routing is decided, **Then** it remains available for deterministic geometry and HVAC processing.
3. **Given** a region has HVAC-like geometry, **When** dense architectural predictions exist, **Then** the HVAC path remains geometric and is not replaced by BIM-Net.

---

### User Story 3 - Control Fragmentation During Replacement (Priority: P2)

As a project owner, I want dense BIM-Net block output to include deterministic semantic candidate grouping while serving as the architectural replacement path, so that the pipeline does not trade wrong labels for unusable disconnected fragments.

**Why this priority**: Fixed-size blocks can cut through walls, floors, ceilings, doors, and windows. The replacement path needs a semantic candidate layer that can group wall, floor, and ceiling patches across block boundaries before any later IFC/Revit handoff.

**Independent Test**: Run dense block prediction on a scan with walls/floors/ceilings crossing block boundaries and verify that architectural labels are grouped into semantic candidates or flagged before handoff.

**Acceptance Scenarios**:

1. **Given** one physical wall crosses multiple blocks, **When** dense predictions are merged, **Then** the QA output assigns one semantic candidate ID when those patches can be treated as one wall surface.
2. **Given** a floor or ceiling spans multiple blocks, **When** dense predictions are merged, **Then** the QA output preserves continuous slab-like semantic candidates or clearly flags fragmentation.
3. **Given** dense predictions are too fragmented or low-quality for a region, **When** final routing is decided, **Then** that region is flagged for geometric fallback or reviewer attention instead of silently producing a final architectural element.

### Edge Cases

- Large scans must not be squeezed into one coarse global grid.
- Dense BIM-Net blocks must use 2 cm voxels with 50% overlap so voxel meaning stays stable across scan sizes.
- Blocks that cut through openings must not silently create duplicate final elements.
- Door, window, and stair predictions must remain visible for QA/deferred review without being promoted to final handoff classes in this feature.
- Areas with no block coverage must be routed to geometric fallback.
- Conflicting labels from overlapping blocks must resolve deterministically.
- BIM-Net failures must not prevent deterministic Tier-B classification from running.
- HVAC remains out of scope for BIM-Net even when dense predictions are available.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST support dense learned prediction over fixed physical-resolution scene blocks instead of relying only on isolated segment crops.
- **FR-002**: The system MUST preserve a stable 2 cm physical voxel size across small and large scans so that larger scans create more blocks rather than coarser voxels.
- **FR-003**: The system MUST use 96-cube blocks with 50% spatial overlap, corresponding to 1.92 m blocks and 0.96 m stride at 2 cm resolution.
- **FR-004**: The system MUST produce dense learned labels and confidence values that can be projected back into scene/world coordinates.
- **FR-005**: The system MUST merge overlapping block predictions into one deterministic label and confidence per covered point or voxel using confidence-weighted voting by class.
- **FR-006**: The system MUST identify unlabeled, low-confidence, and clutter regions as residual regions for deterministic geometric processing.
- **FR-007**: The system MUST keep HVAC detection and fitting on the geometric path rather than assigning HVAC ownership to BIM-Net.
- **FR-008**: The system MUST provide reviewer-facing artifacts that visualize dense learned labels, residual regions, and final fallback routing.
- **FR-009**: The system MUST report fragmentation indicators for architectural classes so reviewers can decide whether dense BIM-Net output is coherent enough to promote.
- **FR-010**: The system MUST preserve the existing Tier-B classifier as the active fallback path when dense learned predictions fail, are unavailable, or are rejected.
- **FR-011**: When dense BIM-Net is enabled and available, the system MUST use it as the primary architectural classifier while preserving deterministic geometric fallback for residual and HVAC regions.
- **FR-012**: Pipeline behavior, artifacts, and handoff documentation MUST be updated in the canonical architecture documentation as part of the change.
- **FR-013**: The system MUST group wall, floor, and ceiling dense predictions into deterministic semantic candidates with candidate IDs and component statistics before downstream handoff treats them as coherent surfaces.
- **FR-014**: The system MUST preserve door, window, and stair dense predictions as QA/deferred labels and MUST NOT silently map them to Clutter or promote them to final handoff classes in this feature.

### Key Entities

- **Scene Block**: A fixed physical-size 3D region sampled into the learned model's expected grid shape.
- **Dense Prediction Field**: Per-voxel learned class and confidence results in block-local coordinates.
- **World Semantic Field**: Dense predictions merged into scan/world coordinates across all blocks.
- **Residual Region**: Points or voxels routed to deterministic geometry because learned prediction was clutter, low-confidence, absent, or out of scope.
- **Fragmentation Report**: QA summary describing whether predicted architectural regions are coherent or split into many disconnected patches.
- **Semantic Architectural Candidate**: A deterministic grouping of wall, floor, or ceiling dense predictions that can be reviewed as one candidate surface before later BIM element reconstruction.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a representative S3DIS room, the feature produces reviewer-visible dense semantic output for covered occupied space using 2 cm voxels and 50% overlapping 96-cube blocks.
- **SC-002**: For overlapping blocks, 100% of covered points or voxels receive one deterministic merged label/confidence result.
- **SC-003**: 100% of low-confidence, unlabeled, clutter, and HVAC-like regions remain available to deterministic geometric fallback.
- **SC-004**: The replacement path identifies fragmented wall, floor, and ceiling predictions and either groups them into coherent semantic architectural candidates or routes them to fallback/reviewer attention.
- **SC-005**: The existing Tier-B classification path still runs successfully when dense BIM-Net prediction is unavailable or rejected.
- **SC-006**: Each dense smoke run reports block count, occupied point coverage, merge statistics, and elapsed dense-inference time so larger-scan behavior can be compared across runs.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: Dense prediction may call a learned sidecar, but block generation, prediction merging, residual routing, and promotion decisions must be deterministic and reproducible.
- **Handoff contracts**: Dense prediction artifacts, residual routing artifacts, and any merged semantic field must have documented schemas/contracts before downstream stages depend on them.
- **Fail-fast gates**: Invalid configuration or malformed learned outputs must fail clearly or route to Tier-B according to the documented fallback contract.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated because this changes classification behavior, artifacts, and handoff intent.
- **Local/offline behavior**: The pipeline must remain runnable without BIM-Net by using deterministic segmentation and Tier-B classification.

## Assumptions

- BIM-Net continues to use the current 96-cube input shape, so 2 cm fixed physical resolution is achieved with 1.92 m spatial blocks and 0.96 m stride rather than one whole-scene grid.
- Dense BIM-Net is intended to replace the current per-segment Tier-A architectural path when enabled and available.
- BIM-Net owns architectural semantic hints only; HVAC remains deterministic/geometric.
- A semantic candidate grouping layer is required before dense predictions can support later final BIM element reconstruction; final IFC/Revit element creation is outside this feature.
