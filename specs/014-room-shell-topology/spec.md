# Feature Specification: Room Shell Topology

**Feature Branch**: `014-room-shell-topology`  
**Created**: 2026-06-07  
**Status**: Draft  
**Input**: User description: "Normalize detected room segments into a closed floor-to-ceiling shell, infer occluded boundary walls, and derive host-wall openings for open-state doors and windows before Revit execution."

## Clarifications

### Session 2026-06-07

- Q: How must inferred walls be approved before execution? -> A: Each inferred wall requires explicit per-item approval.
- Q: What happens when the user rejects a required inferred wall? -> A: Block execution for that room shell and return it to review; other rooms and pipeline work continue.
- Q: How must inferred door and window openings be approved before execution? -> A: Each inferred opening requires explicit per-item approval.
- Q: What happens when an approved opening has no suitable Revit family available? -> A: Create the approved opening and defer only family placement to review.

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
and a window occupying most of another boundary. The story passes when both
observations are associated with completed host walls, opening dimensions are
reviewable, and no hosted family is proposed without a valid host.

**Acceptance Scenarios**:

1. **Given** an open-state door panel near a shell wall, **When** opening evidence is resolved, **Then** the panel is projected toward the nearest plausible host wall and the proposed opening is located on that wall rather than at the panel's final pose.
2. **Given** a likely door opening between wall fragments, **When** a host wall is completed, **Then** the full wall remains the shell boundary and the opening is represented separately.
3. **Given** window evidence covering most of a boundary side, **When** the shell is completed, **Then** the host wall may be inferred from the room footprint and the window is represented as an opening candidate on that wall.
4. **Given** multiple equally plausible host walls, **When** opening placement is evaluated, **Then** the opening remains review-required and no hosted family is executable.
5. **Given** an opening whose width, height, sill, or host location is unsupported or physically invalid, **When** validation runs, **Then** opening and family placement are blocked with a specific reason.
6. **Given** an inferred door or window opening, **When** the user reviews the plan, **Then** that opening has an independent approve or reject decision before it can modify its host wall.
7. **Given** an approved opening with valid host geometry but no suitable Revit family, **When** native creation runs, **Then** the opening is created and family placement is deferred to review without invalidating the shell.

---

### User Story 4 - Review Topology Before Native Creation (Priority: P4)

As a reviewer, I need a preview that separates observed, normalized, extended,
and inferred geometry, so I can understand why the proposed shell differs from
the visible scan before approving native creation.

**Why this priority**: Shell completion intentionally adds geometry that may not
be directly visible. Trust requires clear provenance, warnings, and a safe
approval boundary.

**Independent Test**: Preview a room containing direct walls, one extended wall,
one inferred wall, one door-opening proposal, and one ambiguous opening. The
preview passes when each item has a distinct evidence status, executable counts
exclude unresolved items, and cancellation leaves the model unchanged.

**Acceptance Scenarios**:

1. **Given** a normalized shell proposal, **When** previewed, **Then** every wall and opening states whether it is observed, vertically normalized, endpoint-extended, or inferred.
2. **Given** inferred boundary geometry or opening placement, **When** previewed, **Then** the user sees the supporting evidence, confidence, source IDs, and review status.
3. **Given** one or more inferred walls, **When** the user reviews the plan, **Then** each inferred wall has an independent approve or reject decision before it can become executable.
4. **Given** an inferred wall that was not explicitly approved, **When** executable counts are calculated, **Then** that wall remains excluded from native creation even if the overall plan is confirmed.
5. **Given** the user rejects an inferred wall required to close the target room, **When** the plan is confirmed, **Then** no elements for that room shell execute, the room returns to review as incomplete, and unrelated rooms or pipeline work remain unaffected.
6. **Given** an inferred opening that was not explicitly approved, **When** executable counts are calculated, **Then** that opening and its hosted-family action remain excluded even if the overall plan is confirmed.
7. **Given** unresolved review items, **When** executable counts are calculated, **Then** those items are not included as approved native creation actions.
8. **Given** a confirmed valid shell plan, **When** native creation runs, **Then** floor and complete host walls are created before openings or hosted families, and the ceiling is created after shell-dependent work.
9. **Given** any approved shell, opening, family-hosting, or required metadata action fails, **When** native creation runs, **Then** all actions attempted in that confirmed run roll back.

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

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST identify one dominant floor and one dominant ceiling for the target single-room shell or mark the shell unresolved.
- **FR-002**: The system MUST retain observed segment geometry separately from normalized executable geometry.
- **FR-003**: Main boundary walls MUST use the selected floor elevation as their base and the selected ceiling elevation as their top.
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
- **FR-020A**: An approved opening with valid host geometry MUST remain executable when no suitable Revit family is available; only the dependent family placement MUST be deferred to review.
- **FR-021**: The executable plan MUST order floor creation before full shell walls, shell walls before openings and hosted families, and ceiling creation after shell-dependent actions.
- **FR-022**: The preview MUST report observed walls, normalized walls, extended spans, inferred walls, proposed openings, hosted-family candidates, review items, and rejected items separately.
- **FR-023**: The preview MUST visually or textually distinguish observed, normalized, extended, and inferred geometry.
- **FR-024**: The user MUST explicitly confirm any plan containing normalized, extended, inferred, opening, or hosted-family actions before native creation.
- **FR-024A**: Each inferred wall MUST have an independent explicit approval state; overall plan confirmation MUST NOT approve an inferred wall that lacks per-item approval.
- **FR-024B**: Rejecting or leaving unapproved an inferred wall required to close the target room MUST block execution for that room shell and return it to review; it MUST NOT block unrelated rooms or pipeline processing.
- **FR-024C**: Each inferred door or window opening MUST have an independent explicit approval state; overall plan confirmation MUST NOT approve an inferred opening that lacks per-item approval.
- **FR-025**: Native creation MUST remain atomic; any failure in shell geometry, opening creation, family hosting, or required metadata MUST roll back the full run.
- **FR-026**: Created elements MUST preserve links to observed source IDs and identify which dimensions or spans were normalized or inferred.
- **FR-027**: The system MUST preserve the existing rule that uncertain geometry is never silently represented as directly observed geometry.
- **FR-028**: The system MUST produce a clear review reason when it cannot form a closed, host-ready room shell.
- **FR-029**: The v1 feature MUST prioritize shell completion and opening geometry; automatic selection of final door and window family types is out of scope unless explicitly supplied by project context.
- **FR-030**: The v1 feature MUST NOT infer additional rooms beyond the selected target room.

### Key Entities

- **Room Shell Evidence**: Floor, ceiling, wall, door, window, and occlusion observations associated with one target room.
- **Dominant Floor/Ceiling Pair**: The selected horizontal surfaces that define the shell's footprint and vertical range.
- **Room Footprint**: The reviewable two-dimensional enclosure used to normalize and complete boundary walls.
- **Shell Wall**: A complete room-boundary wall with observed, normalized, extended, or inferred provenance.
- **Wall Span Evidence**: The observed wall fragments and contextual evidence supporting a shell wall.
- **Opening Candidate**: A proposed door or window void located on one host wall with dimensions, provenance, approval state, and an execution state independent from family availability.
- **Hosted Family Candidate**: A reviewable door or window placement dependent on an approved host wall and opening; it may remain deferred after the opening is created.
- **Topology Review Item**: An ambiguity or unsupported inference that prevents automatic execution.
- **Inference Approval**: The per-item user decision that permits or rejects one inferred boundary wall or opening independently from overall plan confirmation.
- **Normalized Action Plan**: The approved, host-aware shell and opening plan consumed by native creation.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In the Office_1 benchmark, 100% of main shell walls meet the selected floor and ceiling within 20 mm.
- **SC-002**: In the Office_1 benchmark, the proposed room shell contains four connected boundary sides with no corner gap greater than 50 mm.
- **SC-003**: In benchmark rooms with one deliberately hidden boundary side, the system proposes the missing side as explicitly inferred in at least 90% of cases and never labels it as directly observed.
- **SC-004**: 100% of executable door and window candidates identify one valid host wall before native creation.
- **SC-005**: For open-state door benchmarks, at least 90% of proposed doorway centers fall within 150 mm of the reviewed wall opening rather than the displaced door-leaf centroid.
- **SC-006**: 100% of ambiguous host-wall or footprint cases remain review-only and create no unapproved native opening or family.
- **SC-006A**: 100% of inferred walls without recorded per-item approval remain excluded from native creation.
- **SC-006B**: 100% of room shells with a rejected or unapproved required inferred wall create no elements for that room, while unrelated rooms and pipeline work remain eligible to proceed.
- **SC-006C**: 100% of inferred openings without recorded per-item approval leave their host walls unmodified and create no dependent hosted family.
- **SC-006D**: 100% of approved valid openings remain executable when a suitable family is unavailable, while the unavailable family placement remains review-only.
- **SC-007**: Reviewers can identify whether each shell span is observed, normalized, extended, or inferred from the preview in under two minutes for a single room.
- **SC-008**: A confirmed valid single-room shell creates without partial model residue: either the complete approved run succeeds or zero elements from that run remain.
- **SC-009**: The normalized preview for a single-room benchmark is produced in under 10 seconds after the validated action plan is available.
- **SC-010**: The Office_1 output changes from a fragment-based five-element shell to a closed, floor-to-ceiling, host-ready room proposal while retaining traceability to all original evidence.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: A deterministic room-shell normalization and topology-validation stage owns executable footprint, wall, and opening geometry; AI may review or explain but does not directly create geometry.
- **Handoff contracts**: The review, action-plan, normalized-shell preview, and native execution contracts require provenance for normalized, extended, inferred, opening, and host relationships.
- **Fail-fast gates**: Missing dominant surfaces, ambiguous footprints, invalid closure, unsupported openings, unresolved hosts, and stale or malformed plans stop native execution.
- **Canonical docs impact**: The canonical Scan-to-BIM architecture must describe shell normalization between action planning and native execution, plus shell-first opening/family ordering.
- **Local/offline behavior**: Deterministic normalization, preview, and native execution operate locally from saved artifacts; unavailable AI review must not fabricate a trusted normalized plan.
- **Runtime defaults/source of truth**: Project context and validated artifacts remain the source of truth for levels, types, tolerances, inference policy, opening policy, and coordinate status.

## Assumptions

- The first milestone processes one selected room at a time.
- The first milestone targets rectangular or orthogonal four-sided rooms.
- One dominant floor and ceiling pair exists for automatically executable shells.
- Main room-boundary walls normally span from the selected floor to ceiling.
- Partial-height partitions remain distinct from main shell walls.
- Door and window evidence can inform openings even when the host wall is heavily occluded.
- Open door panels are evidence for nearby openings, not final family placement geometry.
- Inferred walls and uncertain openings require visible review status.
- Final door/window family type selection may be supplied later by project context or user review.
- Existing atomic transaction, metadata, duplicate-run, and confirmation safeguards remain mandatory.
