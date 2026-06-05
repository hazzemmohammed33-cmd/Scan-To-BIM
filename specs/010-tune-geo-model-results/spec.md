# Feature Specification: Tune Geo-Model Integration Results

**Feature Branch**: `010-tune-geo-model-results`  
**Created**: 2026-06-03  
**Status**: Draft  
**Input**: User description: "Fine tune the results of geo-model integration using observed Area 1 failures. In the image grids, read views from bottom right clockwise: real scan, model classification, geometry classification, integrated classification. Prioritize low-risk fixes first during later task generation."

## Clarifications

### Session 2026-06-03

- Q: What should define an accepted model-over-geometry override? -> A: Geometry segment boundaries always define integrated shapes; model labels may relabel whole geo segments only when the segment RandLA vote passes `--randla-min-coverage`, `--randla-min-vote`, and `--randla-min-confidence`.
- Q: How should the blind-covered window case be resolved when neither classifier sees the full span? -> A: Completion-first; infer the full window span whenever indentation suggests a boundary.
- Q: Should source-preference fixes be global policy or limited to the listed evidence cases? -> A: Apply global class policy for affected labels; EC-001 through EC-009 are regression anchors.

### Session 2026-06-04

- Q: How strongly should accepted RandLA labels influence integrated output? -> A: Favor non-clutter RandLA labels for beam, window, column, and door as final geo-segment labels; lower default vote/confidence gates to `0.55` and `0.60`.
- Q: What should integration do when RandLA's top non-clutter label is high-confidence but mixed below the strict vote gate? -> A: Keep the non-clutter priority label as a soft model-priority result; accepted `Clutter` must not force nearby window regions into review.

### Session 2026-06-05

- Q: What rule should prevent separate planes from being merged into one geo segment before RandLA votes are aggregated? -> A: Require both normal-angle compatibility and plane-offset/coplanarity compatibility before merging neighboring segment surfaces.
- Q: What default gates should define plane-compatible region merging? -> A: Use balanced defaults: maximum normal-angle difference `5 deg` and maximum plane offset `0.05 m`.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Prefer Reliable Model Classifications In Conflicts (Priority: P1)

As a pipeline reviewer, I need the integrated classification to trust threshold-accepted model results over conflicting geometric classifications for doors, beams, columns, walls, and windows as global class policy, while keeping geometry segment boundaries as the integrated shapes, so repeated geometry-only false positives do not degrade the final output.

**Why this priority**: The most frequent observed failures are integration choices that preserve geometry classifier mistakes even when the model classifier has the more plausible result.

**Independent Test**: Can be tested by rerunning the listed Area 1 evidence cases as regression anchors and verifying that integrated labels match the model where the model provides a threshold-accepted door, beam, column, wall, or window segment vote and the geometry classifier conflicts, while integrated XYZ boundaries remain geometry-segment-bounded.

**Acceptance Scenarios**:

1. **Given** a wall segment that the geometry classifier labels as a door and the model classifier does not label as a door, **When** the integrated result is produced, **Then** the segment is not classified as a door.
2. **Given** a beam geo segment whose threshold-accepted model vote is beam and whose geometry label misses or truncates the class, **When** the integrated result is produced, **Then** the geo segment is labeled beam without using model point-level boundaries.
3. **Given** a wall that the model classifier labels as wall and the geometry classifier labels as review required, **When** the integrated result is produced, **Then** the integrated label is wall.
4. **Given** a geometry-only window candidate where the model identifies the same region as wall, **When** the integrated result is produced, **Then** the region remains wall rather than becoming a false window.

---

### User Story 2 - Preserve Elements Found By Either Reliable Source (Priority: P2)

As a pipeline reviewer, I need the integrated output to keep valid floors and model-detected doors, beams, and windows instead of demoting them to clutter or review, so usable BIM elements are not lost during fusion.

**Why this priority**: Missing elements in the integrated output are visually obvious and reduce the usefulness of the final classification, even when one source already found the element.

**Independent Test**: Can be tested by comparing model, geometry, and integrated outputs for the listed evidence cases and confirming that elements found by the trusted source policy remain visible in integration.

**Acceptance Scenarios**:

1. **Given** a floor region classified as floor by either the model classifier or the geometry classifier, **When** integration runs, **Then** the floor region appears as floor rather than clutter.
2. **Given** a door detected by the model classifier and missed by the geometry classifier, **When** integration runs, **Then** the door appears in the integrated classification.
3. **Given** a beam detected by the model classifier and missed by the geometry classifier, **When** integration runs, **Then** the beam appears in the integrated classification.

---

### User Story 3 - Handle Occluded Windows Without Color-Only Dependence (Priority: P3)

As a pipeline reviewer, I need partially occluded windows with blinds to be evaluated using non-color evidence as well as source classifications, so wall-colored blinds do not cause full window spans to be missed.

**Why this priority**: This case is less repetitive than the door and beam conflict pattern, but it exposes a weakness in relying on color cues when blinds obscure the glass.

**Independent Test**: Can be tested on Area 1 conference 2 by confirming the integrated window span better reflects the real scan evidence and does not depend solely on wall/blind color.

**Acceptance Scenarios**:

1. **Given** a window partially covered by wall-colored blinds, **When** the visible color evidence is incomplete, **Then** the integrated result considers non-color boundary evidence before deciding the final window span.
2. **Given** a visible vertical side indentation suggesting a wider window boundary than the detected colored span, **When** integration runs, **Then** the integrated result attempts to complete the missing span using that boundary evidence before falling back to review.
3. **Given** neither source can recover a full window span and no indentation or boundary evidence exists, **When** integration runs, **Then** the result marks the uncertain span for review with an occlusion reason.

---

### User Story 4 - Plan Fixes From Lowest Risk To Highest Risk (Priority: P4)

As the implementation planner, I need later tasks to start with the least risky integration policy corrections before exploratory geometry completion, so fixes can be validated incrementally without masking regressions.

**Why this priority**: The user intends to generate tasks after clarification, and the order should favor small, repeated, low-risk conflict-resolution fixes before more speculative window completion work.

**Independent Test**: Can be tested during task generation by checking that task order starts with direct integration routing fixes and leaves occluded-window completion for later after the source-preference rules are covered.

**Acceptance Scenarios**:

1. **Given** tasks are generated for this feature, **When** they are reviewed, **Then** repeated door, wall, beam, floor, and window source-preference fixes appear before exploratory occluded-window span completion tasks.
2. **Given** a task changes fusion behavior, **When** it is planned, **Then** it includes a validation case from the evidence list or an equivalent regression sample.

### Edge Cases

- Geometry classifier labels a wall segment as door while the model classifier labels the same region as wall or non-door.
- Model classifier detects only part of an element because the scan is sparse; integration must not use blotchy model point boundaries or over-extend beyond geometry segment boundaries unless a separate completion artifact records reviewable inferred geometry.
- Geometry classifier marks a valid model wall as review required.
- Geometry classifier emits a false window over a model wall.
- Model classifier and geometry classifier both miss a partially occluded window span.
- Floor appears in only one source and would otherwise become clutter in integration.
- Source coverage, vote ratio, or confidence is below the existing runtime acceptance gate; integrated output keeps geometry-segment fallback behavior and preserves rejection metadata for audit.
- Neighboring surfaces touch or nearly touch but lie on different planes; region growing must keep them as separate geo segments before segment-level RandLA label aggregation.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The integrated classifier MUST retain source-level evidence sufficient to determine whether a final label came from the model classifier, the geometry classifier, both, or review fallback.
- **FR-002**: As global class policy, the integrated classifier MUST reject geometry-only door labels when the model classifier does not identify the same segment as a door.
- **FR-003**: As global class policy, the integrated classifier MUST preserve model-detected door labels when geometry misses or disagrees only when the whole geo segment has a threshold-accepted RandLA door vote.
- **FR-004**: As global class policy, the integrated classifier MUST treat model beam and column detections as authoritative over geometry classification, including when geometry misses, truncates, or relabels the structural class, only when the whole geo segment has a threshold-accepted non-clutter RandLA beam or column vote.
- **FR-005**: As global class policy, the integrated classifier MUST classify a region as floor when either source identifies it as floor, unless a stronger configured exclusion rule marks the region invalid.
- **FR-006**: As global class policy, the integrated classifier MUST prefer a model wall label over a geometry review-required label for the same geo segment only when the whole segment has a threshold-accepted RandLA wall vote.
- **FR-007**: As global class policy, the integrated classifier MUST prefer model window labels over geometry disagreement and MUST reject geometry-only window labels when the model identifies the same geo segment as wall, only when the whole segment has a threshold-accepted RandLA vote for the final model label.
- **FR-008**: For partially occluded windows, the integrated classifier MUST evaluate non-color boundary evidence before relying on color-based window rejection.
- **FR-009**: For partially occluded windows, the integrated output MUST attempt completion first whenever indentation or non-color boundary evidence suggests a wider span; if no boundary evidence exists, it MUST mark the uncertain span for review with an occlusion-related reason.
- **FR-010**: Review-required output MUST be reserved for unresolved conflicts where the model does not provide a door, beam, column, wall, or window label and MUST NOT override model decisions for those labels.
- **FR-013**: Integrated semantic XYZ artifacts MUST be colored from final classifications over geometry segment point sets; point-level RandLA labels MUST remain limited to model-mode inspection artifacts and MUST NOT create blotchy integrated boundaries.
- **FR-015**: Model-priority behavior for doors, beams, columns, walls, and windows MUST use the runtime acceptance gate defined by `--randla-min-coverage`, `--randla-min-vote`, and `--randla-min-confidence`; the checked-in integration defaults favor RandLA with coverage `0.50`, vote `0.55`, and confidence `0.60`, while `Clutter` does not get priority override authority.
- **FR-017**: When the RandLA top label for a geo segment is a non-clutter priority label with coverage and confidence passing the configured gates but a mixed winning-vote ratio below the strict gate, integration MUST retain that top model label as a soft model-priority final label instead of demoting the segment to `ReviewRequired`; accepted `Clutter` evidence MUST NOT by itself trigger occluded-window review for nearby geometry.
- **FR-016**: Region growing MUST keep clearly horizontal surfaces and clearly vertical surfaces in separate geo segments by default, so large wall faces do not absorb beam/soffit surfaces before model votes are aggregated.
- **FR-018**: Region growing MUST merge neighboring surface regions only when both normal-angle compatibility and plane-offset/coplanarity compatibility pass the configured segmentation gates, so nearby surfaces on different planes do not form one geo segment before RandLA coverage, vote, and confidence are aggregated; checked-in defaults MUST use maximum normal-angle difference `5 deg` and maximum plane offset `0.05 m`.
- **FR-014**: The listed evidence cases MUST be used as regression anchors for validating the global policy, not as room-specific special cases.
- **FR-011**: Regression validation MUST cover the evidence cases listed in this specification before implementation is considered complete.
- **FR-012**: Later task generation MUST order implementation from least risky repeated conflict-resolution changes first, then preservation fixes, then exploratory occluded-window span completion.

### Evidence Cases

Image grids are interpreted from bottom right clockwise: real scan, model classification, geometry classification, integrated classification.

- **EC-001 Area 1 conference 1, image 1**: Geometry misclassifies a wall segment as door; integrated repeats the false door. The beam is fully detected by the model but not fully retained in integration.
- **EC-002 Area 1 conference 2, image 2**: Window is not fully detected because blinds are halfway down; color-based window logic struggles where blinds match wall color, while a vertical side indentation suggests a wider span.
- **EC-003 Area 1 hallway 1, image 3**: Geometry mislabels another wall segment as door and the integrated result preserves the geometry error.
- **EC-004 Area 1 hallway 2, image 4**: Floor is detected by the model, missed by geometry, and missing from integration.
- **EC-005 Area 1 hallway 4, image 5**: Door is detected by the model, missed by geometry, and missing from integration.
- **EC-006 Area 1 hallway 4, image 6**: Wall is classified as wall by the model but review required by geometry and integration.
- **EC-007 Area 1 hallway 5, image 7**: Repeated geometry-only door false positive appears in integration.
- **EC-008 Area 1 office 1, image 8**: Beam is detected by the model but not retained by geometry or integration.
- **EC-009 Area 1 office 10, image 9**: Geometry produces false window behavior where the model is better at distinguishing wall from window.

### Key Entities

- **Evidence Case**: A named room/image observation used to validate a specific integration failure or expected correction.
- **Source Classification**: A per-region label produced by either the model classifier or the geometry classifier, with confidence or review state where available.
- **Integrated Classification**: The final per-region label after source classifications are reconciled.
- **Conflict Resolution Policy**: The ordered decision rules used when source classifications disagree.
- **Review Required Region**: A region where the system cannot safely assign a confident final label and needs human inspection.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of listed geometry-only door false positives in EC-001, EC-003, and EC-007 are absent from the integrated classification after the feature is applied.
- **SC-002**: 100% of listed model-detected doors and beams in EC-001, EC-005, and EC-008 are present in the integrated classification after the feature is applied.
- **SC-003**: The floor region in EC-004 is preserved as floor in the integrated classification after the feature is applied.
- **SC-004**: The model wall in EC-006 is no longer demoted to review required.
- **SC-005**: EC-009 no longer promotes geometry-only false window detections over confident model wall classifications.
- **SC-006**: EC-002 attempts full window span completion when indentation or non-color boundary evidence suggests a wider span, and uses explicit review-required output only when boundary evidence is absent or unusable.
- **SC-007**: No listed evidence case regresses from a correct integrated classification to clutter or review required unless the result is explicitly marked as low-confidence review.
- **SC-008**: In a regression sample containing adjacent but non-coplanar surfaces that exceed either the `5 deg` normal-angle default or the `0.05 m` plane-offset default, region growing outputs distinct geo segment IDs for the surfaces before integrated RandLA voting is applied.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: The deterministic integration/fusion stage owns final label routing, conflict resolution, review fallback, and regression reporting.
- **Handoff contracts**: Classification artifacts and any confidence/review metadata consumed across model, geometry, and integration stages must remain documented; any added evidence fields require contract updates.
- **Fail-fast gates**: Validation must fail before accepting the change if required source classifications, confidence metadata, or evidence-case outputs are missing or malformed.
- **Canonical docs impact**: Changes to integration behavior, thresholds, defaults, artifacts, or stage handoff intent must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` in the same implementation change.
- **Local/offline behavior**: The pipeline must remain runnable locally with existing model and geometry outputs; if the learned model sidecar is unavailable, deterministic fallback behavior must remain explicit rather than silently pretending model authority exists.
- **Runtime defaults/source of truth**: Any confidence gates, class precedence rules, review fallback behavior, or output-label defaults must be reconciled against runtime code, checked-in config, CLI examples, contract documentation, and generated validation artifacts.

## Assumptions

- The current branch `010-tune-geo-model-results` is the active feature branch for this specification.
- Model labels are authoritative over geometry for doors, beams, columns, walls, and windows only after the segment-level RandLA vote passes configured coverage, vote, and confidence thresholds, with confidence and rejection metadata retained for audit.
- Integrated visual/output boundaries come from geometry segmentation; model point-level boundaries are for model-mode inspection only.
- The model classifier is treated as more reliable than the geometry classifier for doors, beams, columns, walls, and window-vs-wall decisions described in the evidence cases.
- Geometry classification remains useful for floors and for non-color structural cues around partially occluded windows.
- Additional user notes may extend this feature later, but the first validation slice is bounded to EC-001 through EC-009 while the source-preference behavior applies globally to the affected classes.
- Task generation will occur after clarification and will order fixes by lowest implementation risk first.
