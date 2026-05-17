# Research: Dense BIM-Net Block Semantic Prior

## Decision: Keep the 96-cube BIM-Net input and use fixed physical blocks

**Rationale**: The current model and sidecar sanity check expect `96 x 96 x 96` occupancy. Enlarging the tensor would require model architecture and weight compatibility work. A 2 cm voxel size with 96 voxels gives a 1.92 m block, preserving fixed physical resolution while staying compatible with the model.

**Alternatives considered**:

- Whole-scene 96-cube grid: rejected because voxel size grows with scan size and becomes unreproducible.
- Larger model input grid: rejected because it risks incompatible pretrained weights and higher GPU/memory cost.
- Continue per-segment crops: rejected because it loses context and already produced confident wrong labels.

## Decision: Use 50% overlap for dense blocks

**Rationale**: A 0.96 m stride lets every interior point appear in multiple blocks, reducing block-edge artifacts and improving recovery when a wall, floor, ceiling, door, or window crosses a block boundary.

**Alternatives considered**:

- No overlap: fastest but most vulnerable to cutting through architectural elements.
- More than 50% overlap: potentially better quality but likely too expensive for the target workstation.
- Coarser voxels: faster but undermines the user's resolution goal.

## Decision: Add a new dense sidecar endpoint

**Rationale**: The existing `/predict_bimnet` endpoint returns one pooled label/confidence per request. Dense block classification needs per-voxel labels/confidences and must not silently reuse the pooled contract.

**Alternatives considered**:

- Change `/predict_bimnet` in place: rejected because T3 code and contracts depend on the existing response shape.
- Add a query flag to `/predict_bimnet`: rejected because it creates two incompatible meanings for one endpoint.
- New endpoint: chosen for clear versioned behavior.

## Decision: Merge overlapping predictions with confidence-weighted voting

**Rationale**: Confidence-weighted voting is deterministic and easy to inspect. For each covered point/voxel, confidence is summed by class across overlapping block predictions; the highest total wins.

**Alternatives considered**:

- Max-confidence wins: simple but too sensitive to one overconfident block.
- Center-priority voting: useful later, but harder to explain and tune as the first deterministic merge rule.
- Learned merge model: rejected because no new training is in scope.

## Decision: Preserve deterministic residual routing

**Rationale**: BIM-Net owns architectural semantic hints only. Clutter, low-confidence, unlabeled, and HVAC-like regions must remain available to deterministic geometry so the pipeline remains useful offline and does not falsely assign HVAC to architectural classes.

**Alternatives considered**:

- Dense BIM-Net as full replacement for all classes: rejected because HVAC is out of BIM-Net scope.
- Dense BIM-Net only as QA artifact: rejected by clarification; user chose replacement path for architectural classes.

## Decision: Add fragmentation reporting before downstream BIM handoff

**Rationale**: Dense block prediction may split one wall or slab across multiple blocks. A report that counts connected components, fragmented architectural patches, and fallback regions makes the replacement path auditable before IFC/Revit handoff depends on it.

**Alternatives considered**:

- Emit only colored point cloud: insufficient to detect duplicate/split elements.
- Require perfect reconstruction in this feature: too large for one planning slice.

## Decision: Add semantic candidate grouping for wall/floor/ceiling, not final IFC reconstruction

**Rationale**: The dense replacement path needs to answer whether block-split wall, floor, and ceiling predictions belong to coherent surfaces. Deterministic candidate IDs and component statistics give downstream stages and reviewers a usable surface-level handoff without claiming final IFC/Revit element reconstruction is solved in this feature.

**Alternatives considered**:

- Fragmentation reporting only: rejected because it identifies the problem but does not create candidate surfaces that can be evaluated.
- Full IFC/Revit reconstruction: deferred because it requires element fitting, openings handling, and Revit/IFC handoff rules beyond this dense semantic feature.

## Decision: Preserve door/window/stair as QA-deferred dense labels

**Rationale**: BIM-Net can predict door, window, and stair classes, and reviewers need to see those predictions when evaluating block cuts around openings. This feature keeps those labels in dense semantic QA artifacts while excluding them from final handoff promotion until the active IFC scope supports them.

**Alternatives considered**:

- Map door/window/stair to Clutter: rejected because it hides useful learned evidence and makes opening-fragmentation QA impossible.
- Promote door/window/stair as final classes now: deferred because current downstream IFC output scope does not own those element types.
