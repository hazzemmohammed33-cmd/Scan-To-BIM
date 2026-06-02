# Feature Specification: Window Anchor Completion

**Feature Branch**: `009-window-anchor-completion`  
**Created**: 2026-06-02  
**Status**: Draft  
**Input**: User description: "Complete partially detected conference room windows when RandLA supplies a window anchor and deterministic geometry sees a touching vertical wall-plane offset or boundary line indicating the rest of the window behind blinds."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Complete Occluded Window Extents (Priority: P1)

As a scan-to-BIM reviewer, I need a partially detected window to be completed when learned evidence finds one portion and geometry shows a touching vertical opening boundary for the hidden portion, so blinds or partial occlusion do not split a single window into wall/finish fragments.

**Why this priority**: Conference room scans can show windows with blinds halfway closed. Color-only window detection misses the blind-covered area, but the geometric offset or boundary line still indicates the continuation of the opening.

**Independent Test**: Run the conference 1 integration classification and verify that the window segment detected by learned evidence and the adjacent touching vertical offset/boundary fragment are labeled as one recoverable window extent rather than leaving the covered portion as wall, finish, clutter, or review.

**Acceptance Scenarios**:

1. **Given** a room has a partial learned window anchor and an adjacent vertical opening boundary touching the anchor side, **When** fusion resolves final labels, **Then** the adjacent boundary-supported fragment is labeled as part of the window extent with clear completion provenance.
2. **Given** a blind-covered window area lacks strong glass color evidence but has wall-plane offset evidence in the same plausible window band, **When** fusion evaluates the area, **Then** the geometry evidence may complete the window only when it is anchored by nearby learned window evidence.
3. **Given** a candidate fragment is near a learned window but does not touch, overlap, or align with a plausible window opening boundary, **When** fusion evaluates it, **Then** the fragment is not promoted to window by proximity alone.

---

### User Story 2 - Keep False Positives Conservative (Priority: P2)

As a pipeline maintainer, I need the completion rule to remain conservative, so ordinary wall, finish, furniture, or clutter fragments are not painted as windows just because they are close to a learned window.

**Why this priority**: The existing fusion policy intentionally avoids promoting non-window fragments by proximity alone. This feature must add a stronger geometric condition, not weaken the overall arbitration policy.

**Independent Test**: Run targeted fusion cases where a learned window anchor has nearby non-touching wall/finish fragments and verify those fragments keep their original labels or remain reviewable.

**Acceptance Scenarios**:

1. **Given** a non-window fragment is close to a learned window but lacks vertical offset or opening-boundary support, **When** final labels are produced, **Then** it is not promoted to window.
2. **Given** a candidate fragment has window-like geometry but is outside the expected sill/height/extent envelope, **When** completion is evaluated, **Then** it remains under the existing fallback or review policy.

---

### User Story 3 - Make Completion Auditable (Priority: P3)

As a reviewer, I need completed window fragments to be traceable in artifacts, so I can distinguish direct learned window evidence from deterministic completion around an anchor.

**Why this priority**: Completion changes final semantics for occluded regions. Reviewers need to understand why the label changed and which evidence supported it.

**Independent Test**: Inspect the final classification artifacts for a completed conference 1 window and verify the completed fragments record the learned anchor, geometry completion reason, and confidence/provenance separate from direct learned window authority.

**Acceptance Scenarios**:

1. **Given** a fragment is promoted by anchor completion, **When** artifacts are written, **Then** the output identifies the completion outcome and supporting evidence rather than reporting it as direct learned evidence.
2. **Given** no completion occurred, **When** artifacts are written, **Then** existing learned/fallback provenance remains unchanged.

### Edge Cases

- The learned window anchor is very small or low confidence and should not seed completion.
- The vertical boundary touches the anchor in screen/view terms but is separated in room coordinates.
- Two adjacent windows have nearby anchors and boundary fragments that must not be merged into one excessive extent.
- A door or tall wall panel has offset evidence near a window but starts too close to the floor.
- Blinds create colors that look like wall/finish while the underlying opening boundary remains visible.
- Learned inference is unavailable; deterministic geometry-only behavior must remain usable without this anchor-based completion.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST support completion of a partially detected window when a learned window anchor and a touching deterministic opening-boundary or wall-plane offset cue support the same plausible window extent.
- **FR-002**: The system MUST require accepted or strong learned window evidence before promoting a non-window fragment through the completion rule.
- **FR-003**: The system MUST NOT promote wall, finish, clutter, or review fragments to window by proximity alone.
- **FR-004**: Candidate completion fragments MUST pass verticality, height, width, sill-band, adjacency, and extent constraints before they can be labeled as completed window fragments.
- **FR-005**: Completion MUST preserve existing deterministic fallback behavior when learned inference is unavailable, incomplete, or lacks a usable window anchor.
- **FR-006**: Completed fragments MUST record distinct provenance showing that the final label came from window-anchor geometry completion, not direct learned authority.
- **FR-007**: The feature MUST include a conference 1 validation scenario that demonstrates recovery of the blind-covered window extent.
- **FR-008**: The feature MUST include negative validation showing nearby non-touching or non-offset wall/finish fragments are not promoted.
- **FR-009**: Any change to label routing, thresholds, artifacts, or validation guidance MUST update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` in the same change.

### Key Entities

- **Learned Window Anchor**: A segment or fragment with sufficient learned evidence that it is part of a window.
- **Completion Candidate Fragment**: A neighboring non-window segment that may represent the blind-covered continuation of a window.
- **Opening Boundary Cue**: Deterministic geometric evidence, such as a wall-plane offset or vertical boundary line, indicating a window/opening continuation.
- **Completed Window Extent**: The final auditable grouping of direct learned window evidence and deterministic completion fragments.
- **Completion Provenance**: Artifact evidence that records anchor support, geometry support, and why the final label was completed.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In the conference 1 validation run, the blind-covered continuation adjacent to a learned window anchor is labeled as window completion instead of remaining wall, finish, clutter, or generic review.
- **SC-002**: In targeted negative validation, 100% of nearby non-touching or non-offset wall/finish candidates are not promoted by the completion rule.
- **SC-003**: 100% of completed window fragments include distinct completion provenance in review artifacts.
- **SC-004**: Existing geometry-only and learned-unavailable runs remain valid and do not require learned window anchors to produce their ordinary deterministic outputs.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: Final completion decisions remain deterministic and are applied during fusion after learned evidence is validated.
- **Handoff contracts**: Final classification artifacts must expose completion provenance; no learned worker response contract changes are required.
- **Fail-fast gates**: Weak anchors, missing adjacency, invalid geometry envelopes, and learned-unavailable operation must prevent completion rather than emit misleading window labels.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated because final label routing and window fusion behavior change.
- **Local/offline behavior**: The pipeline remains local and offline-safe; geometry-only fallback remains available when learned evidence is unavailable.
- **Runtime defaults/source of truth**: Any new or reused thresholds must be reconciled with existing runtime defaults, checked-in config, examples, and validation artifacts.

## Assumptions

- The immediate validation target is the conference 1 room where blinds hide part of the window.
- The completion rule should use existing window/opening thresholds where possible rather than introducing broad new defaults.
- The output remains segment-based and auditable; this feature does not attempt raw point-level object reconstruction.
- Direct learned window evidence remains the strongest signal, while geometry completion only extends around a validated anchor.
