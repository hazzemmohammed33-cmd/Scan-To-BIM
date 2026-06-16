# Feature Specification: Element Continuity Draw Queue

**Feature Branch**: `017-element-continuity`  
**Created**: 2026-06-16  
**Status**: Draft  
**Input**: User decision: "Review scans/rooms one by one, add each reviewed room to a draw queue, then after all scans are queued press one button to normalize continuity across the queued set and draw the final resolved elements."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Queue Reviewed Rooms Before Drawing (Priority: P1)

As a Scan-to-BIM operator, I need to review each room output and add it to a draw queue instead of drawing it immediately, so I can collect all adjacent room evidence before creating native Revit elements.

**Why this priority**: The continuity problem cannot be solved well if rooms are drawn one by one. The queue is the UX layer that lets the resolver consider all reviewed rooms together.

**Independent Test**: Review two normalized room-shell plans and add both to the queue. The story passes when the queue records both exact source paths, identities, approval states, room IDs, and coordinate-frame metadata without creating native Revit elements.

**Acceptance Scenarios**:

1. **Given** a reviewed normalized room-shell plan, **When** the user selects `Add to Draw Queue`, **Then** the room is added to a persistent queue with exact source identity and no Revit elements are created.
2. **Given** the user has queued multiple reviewed room plans, **When** the queue is opened, **Then** the UI shows queued rooms, source identities, coordinate status, review completeness, and whether each room is eligible for continuity.
3. **Given** a queued source file changes after it was added, **When** the queue is validated, **Then** the entry is marked stale and cannot be drawn until reviewed or re-queued.

---

### User Story 2 - Resolve Queued Columns And Draw Once (Priority: P1)

As a Scan-to-BIM operator processing adjacent rooms, I need column fragments from queued room scans to resolve into one physical column before drawing, so the Revit model does not contain two side-by-side columns for one real structural element.

**Why this priority**: Columns are commonly split by room visibility. Duplicate columns are immediately visible, structurally misleading, and difficult to clean manually after placement.

**Independent Test**: Queue two adjacent-room fixtures where each room observes a different side of the same rectangular column, resolve continuity, and draw. The feature passes when one canonical column is created with combined footprint, vertical span, source IDs, and provenance instead of two separate native columns.

**Acceptance Scenarios**:

1. **Given** two queued column candidates from adjacent rooms with compatible category, level, section, and overlapping or near-touching footprints, **When** `Resolve and Draw Queue` runs, **Then** one canonical column candidate is produced and only that canonical action is executable.
2. **Given** two nearby queued column candidates whose vertical spans do not substantially overlap, **When** continuity resolution runs, **Then** they remain separate or are routed to review rather than auto-merged.
3. **Given** three or more compatible queued column fragments around one physical column, **When** continuity resolution runs, **Then** all compatible fragments resolve to one canonical column candidate.

---

### User Story 3 - Extend and Center Queued Beam Continuity (Priority: P2)

As a BIM reviewer, I need beam fragments from queued neighboring rooms to become one continuous beam when they share direction, elevation, section, and near-collinear spans, so beams do not appear as duplicated or offset short pieces at room boundaries.

**Independent Test**: Queue two room outputs containing beam fragments with slightly shifted but compatible axes. The story passes when continuity resolution produces one beam spanning the combined interval, using a centered axis when evidence strength is tied.

**Acceptance Scenarios**:

1. **Given** two compatible queued beam candidates whose centerlines are nearly parallel and close enough across a shared boundary, **When** continuity resolution runs, **Then** one canonical beam spans the union of their extents.
2. **Given** compatible queued beam fragments with small lateral axis drift, **When** neither candidate has clearly stronger evidence, **Then** the canonical beam axis is centered between the contributing axes.
3. **Given** nearby queued beams with materially different elevations, directions, sections, or structural roles, **When** continuity resolution runs, **Then** they are not automatically merged.

---

### User Story 4 - Preserve Continuous Queued Floors and Ceilings (Priority: P3)

As a model reviewer, I need queued floor and ceiling slab candidates to resolve into continuous surfaces when they share elevation and compatible boundaries, so a multi-room model has coherent floor and ceiling planes rather than room-by-room overlapping patches.

**Independent Test**: Queue two adjacent rooms with the same floor elevation and ceiling elevation. The story passes when floor and ceiling candidates are joined into continuous slab candidates with combined boundaries while room-specific evidence remains auditable.

**Acceptance Scenarios**:

1. **Given** queued adjacent floor candidates at equivalent elevation with touching or near-touching boundaries, **When** continuity resolution runs, **Then** one continuous floor candidate is produced for the shared physical surface.
2. **Given** queued adjacent ceiling candidates at equivalent elevation with compatible boundaries, **When** continuity resolution runs, **Then** one continuous ceiling candidate is produced for the shared physical surface.
3. **Given** split-level queued rooms or surfaces with materially different elevations, **When** continuity resolution runs, **Then** they remain separate and receive an explicit non-merge reason.

---

### User Story 5 - Align Slightly Shifted Queued Wall Continuations (Priority: P4)

As a Revit user, I need wall candidates from queued adjacent rooms to become continuous when they represent the same physical wall but have small scan or room-normalization offsets, so shared boundaries and long wall runs are not modeled as two nearly overlapping walls.

**Independent Test**: Queue adjacent-room outputs with two same-direction wall candidates that overlap along their length but are shifted slightly normal to the wall plane. The story passes when continuity resolution produces one canonical wall span on a centered or preferred wall axis, while preserving every contributing source ID.

**Acceptance Scenarios**:

1. **Given** two compatible queued wall candidates with near-collinear axes, equivalent level constraints, compatible type/thickness, and overlapping or adjacent spans, **When** continuity resolution runs, **Then** one continuous wall candidate is produced.
2. **Given** compatible queued wall candidates with small normal-axis drift, **When** they are merged, **Then** the canonical wall axis is selected from the strongest evidence or centered when neither candidate is clearly stronger.
3. **Given** two queued walls that only touch at a corner, belong to different levels, have incompatible thickness/type, or represent opposite sides of a room boundary, **When** continuity resolution runs, **Then** they remain separate or require review.

## Edge Cases

- The queue must not create native Revit elements until the user confirms the resolved draw.
- Queued source files may be edited, deleted, or superseded after queuing; stale queue entries must block drawing.
- Nearby elements of different categories must never merge.
- Proximity alone is not enough; candidates must satisfy category-specific compatibility rules.
- Two physical columns or beams that are close together but separated by a meaningful gap must remain separate.
- A wall from one room and a parallel finish surface from another room may be close but not represent one physical wall.
- Missing, inconsistent, demo-only, or invalid project transforms make cross-room continuity unsafe and must block automatic queue drawing.
- Merge groups may contain more than two candidates and must avoid order-dependent results.
- Ambiguous chains where A is close to B and B is close to C but A and C are incompatible must not collapse into one invalid element.
- Door/window openings, hosted families, and room identity metadata must remain attached to the correct canonical host after wall continuity resolution.
- The first milestone must not inspect, delete, or modify already-created Revit elements for automatic merging.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST provide a reviewed draw queue for normalized room-shell plans before native creation.
- **FR-002**: Adding a room to the queue MUST record the source path, source identity, room ID, approval/review state, coordinate status, and matrix identity.
- **FR-003**: The queue MUST validate that every queued source still matches its recorded identity before continuity resolution or drawing.
- **FR-004**: The system MUST run continuity resolution across the queued reviewed rooms after individual room outputs have been normalized into the shared project coordinate frame and before duplicate native elements are created.
- **FR-005**: The continuity layer MUST evaluate at least columns, beams, floors, ceilings, and walls.
- **FR-006**: The continuity layer MUST group candidates only when they share the same semantic/Revit category and satisfy category-specific geometric compatibility.
- **FR-007**: Proximity alone MUST NOT authorize a merge; each merge MUST record the compatibility reasons that allowed it.
- **FR-008**: Column continuity MUST require compatible levels, vertical spans, section dimensions, and overlapping or near-touching horizontal footprints before producing one canonical column.
- **FR-009**: Beam continuity MUST require compatible direction, elevation, section, structural role, and overlapping or adjacent centerline intervals before producing one canonical beam.
- **FR-010**: When compatible beam axes are slightly shifted within tolerance and neither candidate has clearly stronger evidence, the canonical beam axis MUST be centered between the contributing axes.
- **FR-011**: Floor and ceiling continuity MUST require compatible surface kind, elevation, level association, type, and adjacent or overlapping boundaries before producing one continuous slab candidate.
- **FR-012**: Wall continuity MUST require compatible direction, level constraints, type or thickness, shell role, and overlapping or adjacent spans before producing one continuous wall candidate.
- **FR-013**: When compatible wall axes are slightly shifted within tolerance, the canonical wall axis MUST use the strongest evidence axis when one candidate is clearly stronger; otherwise it MUST use a centered axis.
- **FR-014**: The continuity layer MUST support merge groups of more than two candidates and produce stable results regardless of input order.
- **FR-015**: The continuity layer MUST produce one canonical candidate per accepted merge group with unioned source IDs, evidence summaries, room IDs, superseded candidate IDs, and merge rationale.
- **FR-016**: The continuity layer MUST retain observed geometry and executable canonical geometry separately so reviewers can audit what changed during continuity resolution.
- **FR-017**: Candidates that are close but fail compatibility checks MUST remain separate and MUST record a non-merge reason when they were considered.
- **FR-018**: Ambiguous merge groups MUST route to review rather than auto-merge when multiple physically plausible interpretations exist.
- **FR-019**: Hosted openings and dependent hosted-family candidates MUST follow the canonical wall host after wall continuity resolution, or remain review-only if the host cannot be resolved uniquely.
- **FR-020**: Continuity resolution MUST fail fast for automatic queue drawing when required shared project coordinate metadata is missing, inconsistent, demo-only, or non-finite.
- **FR-021**: The preview and result artifacts MUST report queued room counts, original candidate counts, merged group counts, canonical candidate IDs, superseded candidate IDs, merged source IDs, rooms involved, and non-merge reasons.
- **FR-022**: The system MUST expose continuity behavior through project-level defaults or validated runtime options so tolerance choices are visible and repeatable.
- **FR-023**: The feature MUST NOT delete or destructively modify already-created Revit elements as part of the first continuity milestone; automatic continuity applies to queued proposed candidates before native creation unless a later spec explicitly expands scope.
- **FR-024**: The canonical architecture documentation MUST be updated in the same change to describe the draw queue, continuity layer, supported element categories, handoff artifacts, review behavior, and source-of-truth defaults.

### Key Entities

- **Draw Queue**: A persistent set of reviewed normalized room-shell plans selected for one project-level continuity resolution and draw operation.
- **Queue Entry**: One reviewed room plan in the draw queue, including source identity, review state, coordinate metadata, and eligibility status.
- **Continuity Candidate**: A proposed wall, floor, ceiling, column, or beam already normalized into shared project coordinates and eligible for continuity checks.
- **Continuity Group**: A set of compatible candidates believed to represent one physical element across queued room outputs.
- **Canonical Element Candidate**: The single candidate produced from an accepted continuity group, carrying unioned geometry, provenance, and execution-ready parameters.
- **Superseded Candidate**: A candidate absorbed into a canonical element candidate and retained for audit but no longer independently executable.
- **Continuity Tolerance Profile**: The validated project-level values that define category-specific proximity, axis drift, elevation, overlap, and section compatibility limits.
- **Non-Merge Reason**: A recorded explanation for why nearby candidates were not merged automatically.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A reviewer can add at least three reviewed room plans to the draw queue and see their room IDs, source status, and coordinate status before drawing.
- **SC-002**: If any queued source identity changes after queuing, queue validation blocks continuity drawing and reports the stale entry.
- **SC-003**: In adjacent-room fixtures containing split observations of one physical column, queue continuity produces exactly one executable column candidate and preserves 100% of contributing source IDs.
- **SC-004**: In adjacent-room fixtures containing compatible shifted beam fragments, queue continuity produces exactly one beam candidate spanning the combined interval with the canonical axis no farther than half the configured drift tolerance from each contributing axis.
- **SC-005**: In adjacent-room fixtures with shared floor and ceiling planes, queue continuity produces continuous floor and ceiling candidates with no duplicate overlapping executable slabs for the same physical surface.
- **SC-006**: In adjacent-room fixtures with slightly shifted same-wall candidates, queue continuity produces one continuous wall candidate when compatibility checks pass and records the axis-selection rationale.
- **SC-007**: In negative fixtures containing nearby but distinct columns, beams, walls, or split-level slabs, automatic continuity produces zero false merges.
- **SC-008**: 100% of accepted merge groups report canonical candidate ID, superseded candidate IDs, merged source IDs, rooms involved, element category, and merge rationale in the preview/result artifact.
- **SC-009**: 100% of considered nearby pairs that do not merge record at least one non-merge reason.
- **SC-010**: Continuity resolution for a typical queued handoff of up to 200 proposed candidates completes in under 10 seconds after project-coordinate normalization is available.
- **SC-011**: 100% of queued continuity attempts with missing, inconsistent, demo-only, or invalid project transform metadata are blocked before native creation.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: A deterministic queue and continuity resolution stage owns queued source validation, cross-room element merging, and canonical action generation before native creation. AI may explain review items but must not decide geometry merges.
- **Handoff contracts**: The draw queue, continuity artifact, preview, and result artifacts must include queue entries, continuity groups, canonical candidate IDs, superseded candidate IDs, merged source IDs, rooms involved, merge rationale, and non-merge reasons.
- **Fail-fast gates**: Stale queue entries, missing or unsafe shared project coordinates, invalid tolerance profiles, contradictory merge groups, unresolved canonical hosts, and malformed continuity artifacts stop automatic native creation for affected candidates.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated to document the draw queue, continuity layer, supported categories, artifact fields, runtime defaults, and review/fail-fast behavior.
- **Local/offline behavior**: Queueing and continuity resolution run locally from saved room artifacts and project-coordinate metadata. They do not require cloud services or learned sidecars.
- **Runtime defaults/source of truth**: Validated project context or pipeline configuration is the source of truth for continuity tolerances, category eligibility, coordinate status, and whether only queued proposed candidates or existing model context are considered.

## Assumptions

- The first milestone resolves queued proposed candidates before native creation and does not attempt destructive merging of Revit elements that already exist in the model.
- Adjacent room outputs are available in one shared project coordinate frame before continuity resolution runs.
- Existing same-room grouping and consolidation remains in place; this feature focuses on cross-room and multi-room continuity after room-level normalization.
- Supported v1 categories are columns, beams, floors, ceilings, and walls. Door/window opening continuity is limited to preserving or remapping hosted relationships after wall continuity.
- Tolerances will be project-visible defaults rather than hidden constants, with category-specific values finalized during planning.
- Ambiguous or high-risk merges should prefer review over automatic modification.
