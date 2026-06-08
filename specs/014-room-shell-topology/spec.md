# Feature Specification: Room Shell Topology

**Feature Branch**: `014-room-shell-topology`  
**Created**: 2026-06-07  
**Status**: Draft  
**Input**: User description: "Normalize detected room segments into a closed floor-to-ceiling shell; create hosted doors and windows using rounded grouped evidence and resized family types; promote grouped columns and beams into native Revit actions; simplify review; and transform rooms into a shared project coordinate frame."

## Clarifications

### Session 2026-06-07

- Q: How must inferred walls be approved before execution? -> A: Each inferred wall requires explicit per-item approval.
- Q: What happens when the user rejects a required inferred wall? -> A: Block execution for that room shell and return it to review; other rooms and pipeline work continue.
- Q: How must inferred door and window openings be approved before execution? -> A: Each inferred opening requires explicit per-item approval.
- Q: What happens when an approved opening has no suitable loaded Revit family available? -> A: Try a duplicated/resized type, then use raw fallback if family realization fails.
- Q: Does approving a door/window candidate also approve raw fallback if family creation fails? -> A: Yes, the same approval authorizes fallback after family attempts fail.
- Q: Where does the local-to-project transform come from? -> A: Derive it automatically from authoritative point-cloud metadata, not user input.
- Q: How should previously generated family types be handled across rooms and reruns? -> A: Reuse a matching generated type; duplicate only when absent.
- Q: When do multiple column segments represent one physical column? -> A: Require footprint proximity and substantial vertical overlap.
- Q: Should an unrealizable optional door/window/column/beam roll back the whole room? -> A: No, commit valid elements and defer the failed optional item.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create Floor-to-Ceiling Walls (Priority: P1)

As a Scan-to-BIM operator, I need main room walls to use the room's floor and
ceiling bounds rather than the visible height of partial scan segments, so the
created walls form a usable architectural shell instead of floating or shortened
surfaces.

**Why this priority**: The first native smoke test created valid Revit elements,
but partial observed wall extents produced walls that did not meet the floor or
ceiling. Correct vertical bounds are the minimum requirement for a usable shell.

**Independent Test**: Use a room where every observed wall segment starts above
the floor or stops below the ceiling. The normalized output is successful when
each main shell wall starts at the selected floor elevation and ends at the
selected ceiling elevation, while preserving the observed extent as evidence.

**Acceptance Scenarios**:

1. **Given** one dominant floor, one dominant ceiling, and a partial main-wall segment, **When** the shell is normalized, **Then** the wall base matches the floor elevation and the wall top matches the ceiling elevation.
2. **Given** several main-wall segments with different observed vertical extents, **When** they belong to the same room shell, **Then** they receive one consistent floor-to-ceiling vertical span.
3. **Given** a wall candidate explicitly identified as a partial-height partition, **When** the shell is normalized, **Then** it is not silently promoted to a full-height boundary wall.
4. **Given** no reliable floor-to-ceiling span, **When** normalization is attempted, **Then** executable shell creation is blocked and the unresolved vertical bounds are presented for review.

---

### User Story 2 - Complete a Closed Room Footprint (Priority: P2)

As a model reviewer, I need detected wall fragments to be snapped and extended
to a consistent room footprint, with missing boundary sides proposed from floor,
ceiling, and adjacent-wall evidence, so occlusion does not leave an open or
disconnected room.

**Why this priority**: Doors, windows, furniture, and scan occlusion can hide
large parts of a boundary wall. Creating only directly visible wall segments
cannot produce an enclosed room or reliable hosts for later openings.

**Independent Test**: Use a rectangular room with one missing wall side and one
shortened side. The story passes when the output contains four connected
boundary sides, corner gaps remain within tolerance, and inferred geometry is
visibly distinguished from observed geometry.

**Acceptance Scenarios**:

1. **Given** wall fragments near the sides of a dominant rectangular footprint, **When** topology is resolved, **Then** each fragment is assigned to a boundary side and its executable centerline is snapped to that side.
2. **Given** a boundary wall that stops before an adjacent wall because of an opening or occlusion, **When** topology is resolved, **Then** the shell wall extends to the shared corner before opening placement.
3. **Given** one footprint side with no usable wall segment but supporting floor, ceiling, and adjacent-corner evidence, **When** topology is resolved, **Then** a review-required inferred boundary wall is proposed for that side.
4. **Given** conflicting evidence for multiple plausible footprints, **When** topology is resolved, **Then** no arbitrary closed shell is approved automatically and the alternatives are routed to review.
5. **Given** a proposed shell, **When** closure is validated, **Then** disconnected endpoints, duplicate sides, crossing walls, and unsupported boundary gaps block execution.

---

### User Story 3 - Locate Door and Window Openings on Host Walls (Priority: P3)

As a Revit user, I need door and window observations to identify openings in
completed host walls, so an open door leaf or window-covered wall does not
remove the host wall or place a family in free space.

**Why this priority**: Doors are commonly scanned in an open state, so the
observed panel is displaced from the actual opening. Windows can cover most of a
wall and make the underlying boundary appear absent. Both must be interpreted as
opening evidence after the shell wall is completed.

**Independent Test**: Use a room with an open door leaf beside a wall opening
and a fragmented window occupying most of another boundary. The story passes
when both observations are grouped on completed host walls, original dimensions
remain auditable, rounded dimensions drive family matching, and each approved
candidate creates either one hosted family or one approved fallback opening.

**Acceptance Scenarios**:

1. **Given** an open-state door panel near a shell wall, **When** opening evidence is resolved, **Then** the panel is projected toward the nearest plausible host wall and the proposed opening is located on that wall rather than at the panel's final pose.
2. **Given** a likely door opening between wall fragments, **When** a host wall is completed, **Then** the full wall remains the shell boundary and the opening is represented separately.
3. **Given** window evidence covering most of a boundary side, **When** the shell is completed, **Then** the host wall may be inferred from the room footprint and the window is represented as an opening candidate on that wall.
4. **Given** multiple equally plausible host walls, **When** opening placement is evaluated, **Then** the opening remains review-required and no hosted family is executable.
5. **Given** an opening whose width, height, sill, or host location is unsupported or physically invalid, **When** validation runs, **Then** opening and family placement are blocked with a specific reason.
6. **Given** an inferred door or window opening, **When** the user reviews the plan, **Then** that opening has an independent approve or reject decision before it can modify its host wall.
7. **Given** an approved opening with no loaded type inside matching tolerance, **When** a compatible resizable family type exists, **Then** the nearest type is duplicated, named from the rounded target dimensions, resized, activated, and placed.
8. **Given** family duplication, resizing, or hosted placement fails, **When** the door/window candidate is approved, **Then** one grouped-evidence rectangular opening is created and no hosted family is created.
9. **Given** family duplication, resizing, or hosted placement fails, **When** the door/window candidate is not approved, **Then** the candidate remains review-only and its host wall is not modified.

---

### User Story 4 - Create Grouped Columns and Beams (Priority: P4)

As a Revit user, I need meaningful column and beam classifications to be
grouped into physical structural candidates and created as native Revit family
instances, so fragmented semantic segments are not skipped or represented as
multiple duplicate elements.

**Why this priority**: The Office_1 handoff identifies multiple column segments
and one beam classification, but the current normalized plan drops both
categories. The intended result includes one physical column assembled from
related evidence.

**Independent Test**: Use a fixture containing three nearby vertical column
segments representing one physical rectangular column and several collinear
beam fragments. The story passes when normalization emits one `create_column`
action and the expected grouped `create_beam` actions, rounded section sizes
drive existing-or-duplicated type selection, and unsupported resizing remains
review-only.

**Acceptance Scenarios**:

1. **Given** column segments whose horizontal footprints overlap or are within the grouping tolerance and whose vertical spans overlap by at least 60% of the shorter span, **When** structural evidence is grouped, **Then** one column candidate contains all contributing source IDs and one grouped envelope.
2. **Given** beam fragments with compatible direction, elevation, collinearity, and proximity, **When** structural evidence is grouped, **Then** each physical beam produces one centerline candidate.
3. **Given** a grouped rectangular column or beam, **When** section dimensions are estimated, **Then** width and depth are rounded to the nearest 0.05 m before type matching or duplication.
4. **Given** a suitable loaded column or framing type, **When** native execution runs, **Then** the nearest type is placed as a native `FamilyInstance`.
5. **Given** no suitable type inside tolerance but a compatible resizable type exists, **When** native execution runs, **Then** the nearest type is duplicated, resized, activated, and placed.
6. **Given** missing or read-only section parameters, **When** duplication or resizing cannot produce the requested section, **Then** the candidate remains review-only and is not silently skipped.
7. **Given** two grouped column actions with compatible category, type, level, section, and substantially overlapping physical extents, **When** the executable plan is consolidated, **Then** they become one column action containing the union of their geometry and source IDs.
8. **Given** two compatible beam actions whose collinear centerlines overlap, **When** the executable plan is consolidated, **Then** they become one beam action spanning the union of the reviewed beam extent.

---

### User Story 5 - Review Topology Before Native Creation (Priority: P5)

As a reviewer, I need a preview that separates observed, normalized, extended,
and inferred geometry, so I can understand why the proposed shell differs from
the visible scan before approving native creation.

**Why this priority**: Shell completion intentionally adds geometry that may not
be directly visible. Trust requires clear provenance, warnings, and a safe
approval boundary.

**Independent Test**: Preview a room containing direct walls, one extended wall,
one inferred wall, one opening proposal, and several non-actionable diagnostic
items. The preview passes when the main table contains only rows with working
decisions, diagnostics are hidden by default, the confirmation dialog contains
concise counts without a warning dump, and cancellation leaves the model
unchanged.

**Acceptance Scenarios**:

1. **Given** a normalized shell proposal, **When** previewed, **Then** every wall and opening states whether it is observed, vertically normalized, endpoint-extended, or inferred.
2. **Given** inferred boundary geometry or opening placement that requires a user choice, **When** previewed, **Then** the main review table shows its supporting evidence, confidence, source IDs, and a working decision control.
3. **Given** one or more inferred walls, **When** the user reviews the plan, **Then** each inferred wall has an independent approve or reject decision before it can become executable.
4. **Given** an inferred wall that was not explicitly approved, **When** executable counts are calculated, **Then** that wall remains excluded from native creation even if the overall plan is confirmed.
5. **Given** the user rejects an inferred wall required to close the target room, **When** the plan is confirmed, **Then** no elements for that room shell execute, the room returns to review as incomplete, and unrelated rooms or pipeline work remain unaffected.
6. **Given** an inferred opening that was not explicitly approved, **When** executable counts are calculated, **Then** that opening and its hosted-family action remain excluded even if the overall plan is confirmed.
7. **Given** unresolved review items, **When** executable counts are calculated, **Then** those items are not included as approved native creation actions.
8. **Given** a confirmed valid shell plan, **When** native creation runs, **Then** floor and complete host walls are created before openings or hosted families, and the ceiling is created after shell-dependent work.
9. **Given** required shell geometry, host references, coordinate transformation, metadata, or ledger work fails, **When** native creation runs, **Then** all actions attempted in that confirmed run roll back.
10. **Given** an optional door, window, column, or beam cannot be realized after its configured existing-type, duplication/resizing, placement, and applicable fallback attempts, **When** native creation continues, **Then** that item is deferred to review while valid required shell elements and other successful optional items remain eligible to commit.
11. **Given** non-actionable diagnostics, **When** the topology review opens, **Then** those diagnostics are omitted from the main table and may appear only in a collapsed optional details view.
12. **Given** the final confirmation dialog, **When** the user reviews executable scope, **Then** it shows concise counts for walls, floors, ceilings, doors, windows, columns, beams, duplicated types, fallback openings, pending approvals, review-only items, rejected items, and coordinate status without detailed warning text.

---

### User Story 6 - Place Rooms in Project Coordinates (Priority: P6)

As a Revit user preparing adjacent or multiple rooms, I need all local scan
geometry transformed into one project coordinate frame before native creation,
so independently processed rooms land in their correct shared positions.

**Why this priority**: `project_transform_pending` is acceptable for a
single-room demo only. It cannot support trustworthy adjacent-room placement.

**Independent Test**: Process two adjacent room fixtures whose point-cloud
metadata references the same scan/project coordinate frame. The story passes
when the bridge derives their transforms automatically, preview and Revit
projection use the same transformed coordinates, their shared boundary aligns
within topology tolerance, and missing metadata blocks non-demo execution.

**Acceptance Scenarios**:

1. **Given** authoritative point-cloud origin/orientation/scale or matrix metadata, **When** a room handoff is produced, **Then** the system derives and records one canonical `local_to_project` matrix without requesting user-entered placement values.
2. **Given** multiple rooms using the same project frame, **When** they are created, **Then** their relative adjacency is preserved.
3. **Given** missing or inconsistent coordinate metadata and demo placement disabled, **When** execution is requested, **Then** preflight blocks native creation.
4. **Given** missing coordinate metadata and demo placement enabled, **When** execution is requested, **Then** preview reports `demo-local-placement` and makes no multi-room correctness claim.
5. **Given** metadata that resolves to an identity transform, **When** previewed, **Then** coordinate status reports `identity` rather than `missing` or `pending`.

### Edge Cases

- The largest floor and largest ceiling disagree significantly in footprint,
  elevation, orientation, or room association.
- Multiple floors or ceilings belong to adjacent rooms or split-level spaces.
- A room is non-rectangular, curved, angled, or contains more than four boundary
  sides; it must not be forced into the v1 rectangular shell.
- Furniture or clutter creates a false boundary parallel to a real wall.
- A detected partition is close to the footprint boundary but does not enclose
  the room.
- Wall fragments overlap, duplicate one another, cross, or map to the same
  boundary side.
- A boundary side is almost entirely occupied by a door, window, curtain wall,
  or other opening system.
- An open door leaf is closer to the wrong wall than to its actual opening.
- A double door, sliding door, glazed opening, or floor-to-ceiling window does
  not match standard opening assumptions.
- An opening intersects a corner, another opening, the floor, or the ceiling.
- Floor or ceiling evidence is absent, highly incomplete, or belongs to a
  neighboring room.
- Coordinate uncertainty would place the completed shell outside the expected
  local room extent.
- A loaded family has nominal dimensions but exposes only read-only type
  parameters.
- Type duplication succeeds but one or more requested dimension writes fail.
- Grouped column evidence spans two adjacent physical columns.
- Column segments are horizontally close but overlap vertically by less than
  60%; they remain separate candidates.
- Beam fragments are close but differ materially in direction or elevation.
- Same-category candidates touch only at an endpoint, corner, face, or adjacent
  room boundary; touching alone does not prove they are one physical element.
- Overlapping candidates have different host walls, levels, structural roles,
  family categories, or incompatible target types; they remain separate.
- A transform contains non-finite values, zero scale, or a non-invertible
  matrix.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST identify one dominant floor and one dominant ceiling for the target single-room shell or mark the shell unresolved.
- **FR-002**: The system MUST retain observed segment geometry separately from normalized executable geometry.
- **FR-003**: Main boundary walls MUST use the selected floor elevation as their base and the selected ceiling elevation as their top; Revit base offset MUST equal `floor_elevation_m - resolved_level_elevation_m`, and unconnected wall height MUST equal `ceiling_elevation_m - floor_elevation_m`.
- **FR-004**: The system MUST NOT promote an explicitly partial-height partition to a full-height room boundary without review.
- **FR-005**: The system MUST derive a two-dimensional target footprint from consistent floor, ceiling, and wall evidence.
- **FR-006**: The first milestone MUST support one dominant rectangular or orthogonal four-sided room footprint.
- **FR-007**: Non-rectangular, multi-room, split-level, curved, or materially ambiguous footprints MUST remain review-only.
- **FR-008**: Each observed wall fragment MUST be evaluated against the target footprint and assigned to at most one shell side.
- **FR-009**: Executable wall centerlines MUST snap to their assigned footprint sides and meet adjacent shell sides within the configured closure tolerance.
- **FR-010**: A shortened boundary wall MUST be extendable to the adjoining shell corners when the footprint and adjacent-wall evidence support that extension.
- **FR-011**: A missing boundary side MAY be proposed as inferred geometry only when floor, ceiling, and adjacent-boundary evidence support it.
- **FR-012**: Every inferred or extended span MUST include its source evidence, confidence, reason, and review status.
- **FR-013**: Shell validation MUST reject disconnected corners, duplicate sides, crossing sides, implausible dimensions, and unresolved boundary gaps.
- **FR-014**: Door and window observations MUST be treated as opening evidence associated with a completed host wall, not as substitutes for that wall.
- **FR-015**: The system MUST distinguish the observed position of an open door leaf from the inferred position of the doorway opening.
- **FR-016**: Door opening location MUST be derived from nearby host-wall, wall-gap, floor-contact, and door evidence rather than using the open panel centroid as the final placement.
- **FR-017**: Window evidence MAY support inference of an occluded host wall when the room footprint independently supports that boundary side.
- **FR-018**: Every opening candidate MUST identify one host wall, opening center or interval, width, height, sill or base condition, confidence, source IDs, and review status.
- **FR-019**: An opening with no unique valid host wall MUST remain review-only and MUST NOT produce executable family placement.
- **FR-020**: Hosted door or window placement MUST NOT become executable until its host wall and opening geometry are valid and approved.
- **FR-020A**: Related same-kind door/window fragments on one host wall MUST be grouped before width, height, and sill estimation; a single fragment bounding box MUST NOT directly define final family dimensions.
- **FR-020B**: Each approved opening MUST have at most one native realization: nearest compatible loaded hosted family, duplicated/resized hosted family, or raw fallback opening after family attempts fail. The system MUST NOT create both a hosted family and a raw opening for the same candidate.
- **FR-020C**: Window estimates below 0.35 m width or height and door estimates below 0.60 m width or 1.80 m height MUST remain review-only. Door bases MUST be close to floor level.
- **FR-020D**: Loaded Door/Window symbols MUST be matched by readable Width/Height or Rough Width/Rough Height parameters.
- **FR-020E**: Original grouped evidence dimensions MUST remain unchanged for audit. Window target width/height MUST be rounded to the nearest 0.05 m; door target width/height MUST be rounded to the nearest 0.10 m.
- **FR-020F**: When no loaded type is inside tolerance, the system MUST duplicate the nearest compatible loaded type and set writable dimension parameters to the rounded target dimensions. Generated names MUST follow `ScanToBIM_<Category>_<width-mm>x<height-mm>mm`.
- **FR-020F1**: Before duplicating a type, the system MUST search the target category for an existing `ScanToBIM_*` type with the same rounded dimensions and reuse it. Type duplication MUST occur only when that generated type is absent.
- **FR-020G**: A duplicated type MUST NOT be placed when required dimension parameters are absent, read-only, rejected by Revit, or do not verify within 5 mm of the rounded target after regeneration.
- **FR-020H**: Family matching metadata MUST identify original estimates, rounded targets, actual type dimensions, family/type names, match score, whether the type was existing or duplicated, host wall, and source IDs.
- **FR-021**: The executable plan MUST order floor creation before full shell walls, shell walls before hosted doors/windows, columns, beams, and approved fallback openings, and ceiling creation after shell-dependent actions.
- **FR-022**: The preview MUST report observed walls, normalized walls, extended spans, inferred walls, doors, windows, columns, beams, duplicated family types, approved fallback openings, actionable review items, review-only count, and rejected items separately.
- **FR-023**: The preview MUST visually or textually distinguish observed, normalized, extended, and inferred geometry.
- **FR-024**: The user MUST explicitly confirm any plan containing normalized, extended, inferred, opening, or hosted-family actions before native creation.
- **FR-024A**: Each inferred wall MUST have an independent explicit approval state; overall plan confirmation MUST NOT approve an inferred wall that lacks per-item approval.
- **FR-024B**: Rejecting or leaving unapproved an inferred wall required to close the target room MUST block execution for that room shell and return it to review; it MUST NOT block unrelated rooms or pipeline processing.
- **FR-024C**: Each inferred door or window opening MUST have an independent explicit approval state; overall plan confirmation MUST NOT approve an inferred opening that lacks per-item approval.
- **FR-024D**: Every row in the main topology review table MUST expose a working user decision. Non-actionable diagnostics MUST be hidden from the main table and MAY appear in a collapsed optional diagnostics view.
- **FR-024E**: The final confirmation dialog MUST show concise category and state counts and MUST NOT render detailed warning lists.
- **FR-025**: Native creation MUST remain atomic for required shell geometry, host references, coordinate transformation, required metadata, and ledger work; failure in any of these MUST roll back the full room run.
- **FR-025A**: Door, window, column, and beam realizations are optional item-scoped operations. After all allowed realization attempts fail, the item MUST be deferred with a specific reason and MUST NOT roll back otherwise valid required shell elements or successful optional items.
- **FR-026**: Created elements MUST preserve links to observed source IDs and identify which dimensions or spans were normalized or inferred.
- **FR-027**: The system MUST preserve the existing rule that uncertain geometry is never silently represented as directly observed geometry.
- **FR-028**: The system MUST produce a clear review reason when it cannot form a closed, host-ready room shell.
- **FR-029**: The system MUST enumerate loaded Door/Window symbols, select the nearest compatible type from rounded grouped evidence dimensions, and duplicate/resize the nearest compatible type when no loaded type is within tolerance.
- **FR-030**: The current feature MUST NOT infer additional rooms beyond the selected target room, but its coordinate contract MUST support multiple independently processed rooms in one shared project frame.
- **FR-031**: The deterministic bridge MUST group column segments before emitting one `create_column` action only when their horizontal footprints overlap or are within 0.10 m and their vertical spans overlap by at least 60% of the shorter span. The action MUST include center, base, top, section estimates, and every grouped source ID.
- **FR-032**: The deterministic bridge MUST group beam fragments by compatible direction, elevation, collinearity, and proximity before emitting `create_beam` actions with centerline, elevation, length, and section estimates.
- **FR-033**: Rectangular column and beam target section dimensions MUST be rounded to the nearest 0.05 m before family matching, duplication, naming, and parameter writes.
- **FR-034**: Native column execution MUST enumerate `OST_Columns` and `OST_StructuralColumns`; native beam execution MUST enumerate `OST_StructuralFraming` and place beams using `StructuralType.Beam`.
- **FR-035**: Column and beam actions MUST use the nearest suitable loaded family type or duplicate and resize the nearest compatible rectangular type. Failed resizing MUST remain review-only rather than silently disappearing.
- **FR-035A**: Generated column and beam types MUST follow the same reuse-before-duplicate policy as generated door and window types.
- **FR-035B**: Native columns MUST prefer the architectural `M_Rectangular Column` family in `OST_Columns`. When thin horizontal beam evidence establishes a soffit and width but not depth, the system MAY propose the configured default depth, MUST mark it inferred, MUST require explicit approval, and MUST offset the beam location line above the soffit by half the proposed depth.
- **FR-036**: The action-plan schema, validators, approval snapshot, preview, execution order, result writer, and metadata MUST support `create_column` and `create_beam`.
- **FR-037**: The pipeline MUST derive a versioned `local_to_project` transform automatically from authoritative point-cloud coordinate metadata. Metadata MAY provide origin/orientation/scale components or a 4x4 matrix, but both forms MUST normalize to one canonical 4x4 matrix recorded in project context and the normalized artifact. Normal operation MUST NOT depend on user-entered room placement values.
- **FR-038**: All local geometry MUST pass through the effective `local_to_project` transform before Revit unit conversion. Preview and native execution MUST use the same transform implementation.
- **FR-039**: Coordinate status MUST be one of `configured`, `identity`, `missing`, or `demo-local-placement`. Missing transforms MUST block execution unless `allow_local_placement_for_demo` is true.
- **FR-040**: Execution results MUST record created element IDs plus source IDs, host wall where applicable, selected or duplicated family/type, original and rounded dimensions, actual dimensions, match score, and fallback usage.
- **FR-041**: Before native creation, the deterministic bridge MUST consolidate duplicate actions that represent the same physical element. Consolidation eligibility requires the same semantic/Revit category, compatible target or generated type, compatible level and host constraints, and geometric overlap greater than the configured overlap tolerance.
- **FR-042**: Consolidation MUST produce one canonical action with the union of source IDs, evidence, confidence provenance, and executable geometry. The consolidated action MUST retain links to every superseded action ID for audit.
- **FR-043**: Column consolidation MUST use overlapping horizontal footprints plus compatible vertical spans and sections. Beam consolidation MUST use compatible direction, elevation, section, collinearity, and overlapping centerline intervals.
- **FR-044**: Hosted doors and windows MAY consolidate only when they share the same host wall, opening kind, compatible rounded dimensions, and substantially overlapping opening intervals. The strongest grouped estimate becomes the canonical placement and all source IDs are retained.
- **FR-045**: Collinear wall actions with the same level, wall type, thickness, and shell role MUST consolidate when their spans substantially overlap; the canonical wall span is their geometric union. Floor and ceiling actions MAY consolidate only when they belong to the same room/surface identity and have equivalent elevation, type, and substantially overlapping profiles.
- **FR-046**: Mere contact at an endpoint, corner, face, or shared adjacent-room boundary MUST NOT trigger consolidation. Actions with different hosts, levels, categories, structural roles, incompatible types, or materially different dimensions MUST remain separate or route to review.
- **FR-047**: Consolidation MUST occur before Revit element creation. The system MUST NOT create duplicate native elements and then attempt a destructive geometric merge.
- **FR-048**: The execution preview and result JSON MUST report consolidated action counts, canonical action IDs, superseded action IDs, merged source IDs, and the reason/tolerance that authorized each consolidation.

### Key Entities

- **Room Shell Evidence**: Floor, ceiling, wall, door, window, and occlusion observations associated with one target room.
- **Dominant Floor/Ceiling Pair**: The selected horizontal surfaces that define the shell's footprint and vertical range.
- **Room Footprint**: The reviewable two-dimensional enclosure used to normalize and complete boundary walls.
- **Shell Wall**: A complete room-boundary wall with observed, normalized, extended, or inferred provenance.
- **Wall Span Evidence**: The observed wall fragments and contextual evidence supporting a shell wall.
- **Opening Candidate**: A proposed door or window void located on one host wall with dimensions, provenance, approval state, and an execution state independent from family availability.
- **Hosted Family Candidate**: A reviewable door or window placement dependent on an approved host wall and opening; it may be realized by an existing type, a duplicated/resized type, raw fallback after family attempts fail, or review-only deferral.
- **Family Type Realization**: The existing or duplicated Revit family type selected from rounded target dimensions, with writable parameter verification and audit metadata.
- **Column Candidate**: Grouped vertical structural evidence representing one physical column with center, vertical constraints, section dimensions, source IDs, and realization state.
- **Beam Candidate**: Grouped elevated linear structural evidence representing one physical beam with centerline, section dimensions, source IDs, and realization state.
- **Local-to-Project Transform**: The canonical 4x4 mapping derived from point-cloud metadata that places local scan coordinates into the shared Revit project frame.
- **Topology Review Item**: An ambiguity or unsupported inference that prevents automatic execution.
- **Inference Approval**: The per-item user decision that permits or rejects one inferred boundary wall or opening independently from overall plan confirmation.
- **Normalized Room Shell Plan**: The approved, host-aware shell and opening plan consumed by native creation.
- **Consolidated Element Action**: One canonical executable action produced from overlapping compatible actions that represent the same physical element, retaining all source and superseded-action provenance.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In the Office_1 benchmark, 100% of main shell walls meet the selected floor and ceiling within 20 mm.
- **SC-002**: In the Office_1 benchmark, the proposed room shell contains four connected boundary sides with no corner gap greater than 50 mm.
- **SC-003**: Across the versioned hidden-wall benchmark manifest, the system proposes the reviewed missing side as explicitly inferred in at least 90% of cases and never labels it as directly observed.
- **SC-004**: 100% of executable door and window candidates identify one valid host wall before native creation.
- **SC-005**: Across the versioned open-door benchmark manifest, at least 90% of proposed doorway centers fall within 150 mm of the reviewed ground-truth wall opening rather than the displaced door-leaf centroid.
- **SC-006**: 100% of ambiguous host-wall or footprint cases remain review-only and create no unapproved native opening or family.
- **SC-006A**: 100% of inferred walls without recorded per-item approval remain excluded from native creation.
- **SC-006B**: 100% of room shells with a rejected or unapproved required inferred wall create no elements for that room, while unrelated rooms and pipeline work remain eligible to proceed.
- **SC-006C**: 100% of inferred openings without recorded per-item approval leave their host walls unmodified and create no dependent hosted family.
- **SC-006D**: 100% of approved valid door/window candidates follow the ordered realization policy: existing type, duplicated/resized type, approved raw fallback, or review-only.
- **SC-007**: Reviewers can identify whether each shell span is observed, normalized, extended, or inferred from the preview in under two minutes for a single room.
- **SC-008**: A confirmed valid single-room shell leaves no partial required-shell residue: required shell/reference/metadata/ledger work either commits together or leaves zero elements from that run; failed optional family items are explicitly deferred.
- **SC-008A**: In a fixture with one unrealizable optional family item and otherwise valid required shell work, the shell commits, the failed item creates no incorrect element, and the execution result records its deferred reason.
- **SC-009**: The normalized preview for a single-room benchmark is produced in under 10 seconds after the validated action plan is available.
- **SC-010**: The Office_1 output changes from a fragment-based five-element shell to a closed, floor-to-ceiling, host-ready room proposal while retaining traceability to all original evidence.
- **SC-011**: 100% of window matching and duplicated-type targets use dimensions rounded to 0.05 m; 100% of door targets use dimensions rounded to 0.10 m.
- **SC-011A**: Repeated placement of the same category and rounded dimensions across rooms or reruns creates at most one matching `ScanToBIM_*` type in the Revit document.
- **SC-012**: In the Office_1 benchmark, the approved window produces either a hosted Window `FamilyInstance` from an existing or duplicated type, or a fallback opening after family attempts fail; it is never silently omitted.
- **SC-013**: In a versioned structural grouping fixture, three segments representing one physical column emit exactly one `create_column` action containing all three source IDs.
- **SC-014**: 100% of executable column and beam candidates create native Revit family instances or produce an explicit review-only resizing or placement reason.
- **SC-015**: 100% of rows in the main topology review table have enabled decision controls; non-actionable diagnostics do not appear in that table.
- **SC-016**: The final confirmation dialog contains no detailed warning list and reports all required category and state counts.
- **SC-017**: Two adjacent-room fixtures whose metadata references the same scan/project frame preserve their reviewed shared-boundary alignment within 50 mm in preview and Revit projection without manual placement input.
- **SC-018**: 100% of non-demo executions with a missing transform fail preflight before transaction start.
- **SC-019**: In fixtures containing two compatible substantially overlapping actions for one physical wall, door, window, column, beam, floor, or ceiling, native creation produces exactly one element and preserves every contributing source ID.
- **SC-020**: In fixtures where same-category elements only touch or belong to different hosts, levels, rooms, roles, or incompatible types, automatic consolidation produces zero false merges.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: A deterministic room-shell normalization and topology-validation stage owns executable footprint, wall, and opening geometry; AI may review or explain but does not directly create geometry.
- **Handoff contracts**: The review, action-plan, normalized-shell preview, and native execution contracts require provenance for normalized, extended, inferred, opening, and host relationships.
- **Fail-fast gates**: Missing dominant surfaces, ambiguous footprints, invalid closure, unsupported openings, unresolved hosts, and stale or malformed plans stop native execution.
- **Canonical docs impact**: The canonical Scan-to-BIM architecture must describe shell normalization between action planning and native execution, plus shell-first opening/family ordering.
- **Local/offline behavior**: Deterministic normalization, preview, and native execution operate locally from saved artifacts; unavailable AI review must not fabricate a trusted normalized plan.
- **Runtime defaults/source of truth**: Project context and validated artifacts remain the source of truth for levels, types, tolerances, inference policy, opening policy, and coordinate status.

## Assumptions

- The current workflow processes one selected room at a time while preserving a
  project coordinate contract compatible with later adjacent-room execution.
- Point-cloud metadata is the authority for room geolocation and shared-frame
  placement; user-entered transforms are not part of the normal workflow.
- The first milestone targets rectangular or orthogonal four-sided rooms.
- One dominant floor and ceiling pair exists for automatically executable shells.
- Main room-boundary walls normally span from the selected floor to ceiling.
- Partial-height partitions remain distinct from main shell walls.
- Door and window evidence can inform openings even when the host wall is heavily occluded.
- Open door panels are evidence for nearby openings, not final family placement geometry.
- Inferred walls and uncertain openings require visible review status.
- Compatible door, window, rectangular column, and rectangular beam types may
  be duplicated and resized inside the atomic Revit transaction.
- Required shell, coordinate, metadata, duplicate-run, ledger, and confirmation
  safeguards remain atomic; optional family realization failures are item-scoped
  deferrals.
