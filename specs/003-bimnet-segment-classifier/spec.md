# Feature Specification: Tier-A Segment Classification Handoff

**Feature Branch**: `003-bimnet-segment-classifier`  
**Created**: 2026-05-15  
**Status**: Draft  
**Input**: User description: "T3 - BimNetSegmentClassifier (Tier-A) and SegmentClassificationStage wiring"

## Clarifications

### Session 2026-05-15

- Q: What should happen when the configured preflight artifact path is missing, unreadable, or invalid? -> A: Fail fast when the preflight artifact path is configured but missing, unreadable, or invalid.
- Q: What confidence threshold should accept Tier-A predictions for T3? -> A: Tier-A predictions are accepted when confidence is at least 0.75.
- Q: What per-segment timeout should apply to Tier-A sidecar responses before falling back to Tier-B? -> A: 5s per-segment timeout.
- Q: What should happen when the preflight artifact path is not configured at all? -> A: Continue without preflight artifact context.
- Q: After repeated Tier-A failures/timeouts in one run, should Tier-A remain active? -> A: Disable Tier-A for the rest of the run after 3 consecutive Tier-A failures/timeouts.
- Q: What minimum segment point count is required for Tier-A eligibility? -> A: Tier-A requires at least 64 points per segment.
- Q: How should unknown Tier-A class identifiers be handled? -> A: Treat unknown Tier-A class identifiers as Tier-A rejection and classify via Tier-B.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Use Learned Labels When Available (Priority: P1)

As a scan-to-BIM pipeline operator, I want the segment classification step to use the learned Tier-A classifier when it is available and confident, so that architectural elements receive higher-quality labels before downstream handoff.

**Why this priority**: This is the main value of the feature: improving segment labels while preserving the existing deterministic fallback path.

**Independent Test**: Run classification on a representative S3DIS scene with the learned classifier service available and confirm that eligible, confident segments are marked as Tier-A results.

**Acceptance Scenarios**:

1. **Given** a scan scene with segment groups and the learned classifier service available, **When** classification runs, **Then** eligible segments with confident learned predictions are labelled from the Tier-A result.
2. **Given** a learned prediction for an unsupported output class in this sprint, **When** classification records the label, **Then** the segment is mapped to an in-scope fallback label instead of creating unsupported downstream output.
3. **Given** a learned prediction with an unknown class identifier, **When** the result is evaluated, **Then** the Tier-A result is rejected and the segment is classified by Tier-B.

---

### User Story 2 - Preserve Reliable Fallback Classification (Priority: P2)

As a pipeline operator, I want classification to continue through the deterministic Tier-B rules whenever the learned classifier is unavailable, uncertain, or unsuitable for a segment, so that a failed sidecar does not block BIM handoff.

**Why this priority**: The pipeline must remain dependable even when optional learned services are absent or unstable.

**Independent Test**: Run classification with the learned classifier disabled or interrupted and confirm that the pipeline completes with Tier-B labels for all processed segments.

**Acceptance Scenarios**:

1. **Given** the learned classifier service is unavailable before classification starts, **When** the stage runs, **Then** every segment is classified by Tier-B and the stage completes successfully.
2. **Given** the learned classifier service fails during classification, **When** later segments are processed, **Then** those segments are classified by Tier-B and the pipeline does not crash.
3. **Given** a learned prediction below 0.75 confidence, **When** the result is evaluated, **Then** the segment uses the Tier-B label and records no Tier-A confidence.
4. **Given** 3 consecutive Tier-A failures or timeouts occur in a run, **When** the next eligible segments are evaluated, **Then** Tier-A is disabled for the remainder of the run and those segments are classified by Tier-B.

---

### User Story 3 - Keep HVAC Candidates on Tier-B (Priority: P3)

As a BIM handoff reviewer, I want HVAC-like segment candidates to bypass the learned architectural classifier, so that non-architectural geometry is not mislabeled as architectural scope.

**Why this priority**: HVAC-like segments need deterministic treatment to protect downstream IFC scope and avoid false architectural labels.

**Independent Test**: Run classification on segments matching HVAC candidate traits and confirm that they are always recorded as Tier-B results regardless of learned classifier availability.

**Acceptance Scenarios**:

1. **Given** a segment matches HVAC candidate traits, **When** classification runs with the learned classifier available, **Then** the segment is classified by Tier-B.
2. **Given** a segment matches HVAC candidate traits, **When** classification runs with the learned classifier unavailable, **Then** the segment is classified by Tier-B and the pipeline completes normally.

---

### User Story 4 - Expose Classification Provenance (Priority: P3)

As an engineering handoff reviewer, I want each segment classification record to show which tier produced the result and any Tier-A confidence, so that audit, QA, and downstream decisions can distinguish learned predictions from deterministic fallback labels.

**Why this priority**: Provenance makes the hybrid classification behavior observable and testable.

**Independent Test**: Inspect classification records from runs with and without the learned classifier and confirm that every record includes tier provenance and Tier-A confidence.

**Acceptance Scenarios**:

1. **Given** a segment accepts a learned classifier result, **When** the classification record is produced, **Then** it records Tier-A provenance and the learned confidence value.
2. **Given** a segment uses Tier-B for any reason, **When** the classification record is produced, **Then** it records Tier-B provenance and zero Tier-A confidence.

### Edge Cases

- Segments with fewer than 64 points must use Tier-B classification.
- Segments with a degenerate or zero-volume bounding region must use Tier-B classification.
- Learned classifier responses with unknown class identifiers must not crash the stage and must be rejected for Tier-A and classified by Tier-B.
- Slow learned classifier responses exceeding 5 seconds per segment, malformed responses, or failed responses must not stop the classification stage.
- After 3 consecutive Tier-A failures or timeouts in one run, Tier-A must be disabled for the remainder of that run and classification must continue with Tier-B.
- Unsupported learned classes for doors, windows, and stairs are treated as out-of-scope for this sprint and must not appear as downstream BIM output labels.
- A configured preflight artifact path that is missing, unreadable, or invalid must stop the classification stage with a clear configuration error.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The classification stage MUST select the learned Tier-A path only when the configured sidecar availability indicates it can be used.
- **FR-002**: The classification stage MUST use deterministic Tier-B classification directly when the learned sidecar is not available.
- **FR-003**: The system MUST convert each eligible segment into a normalized 3D occupancy representation before requesting a learned prediction.
- **FR-004**: The system MUST reject learned classification for segments with fewer than 64 points, insufficient geometry, or degenerate bounds and classify those segments through Tier-B.
- **FR-005**: The system MUST map only the learned classifier's supported architectural class identifiers into the existing segment label set.
- **FR-006**: The system MUST map door, window, and stair predictions to the out-of-scope/clutter label for this sprint.
- **FR-007**: The system MUST accept a learned classifier result only when its confidence is at or above 0.75 for T3.
- **FR-008**: The system MUST classify through Tier-B when a learned prediction is low-confidence, missing, malformed, delayed beyond a 5-second per-segment timeout, or unavailable due to any runtime failure.
- **FR-009**: The system MUST identify HVAC candidate segments before invoking the learned classifier and classify those candidates through Tier-B.
- **FR-010**: Every classification record MUST include the tier that produced the final label.
- **FR-011**: Every classification record MUST include the learned confidence value when Tier-A is used and zero learned confidence when Tier-B is used.
- **FR-012**: The classification stage MUST load preflight-derived vertical band context when a preflight artifact path is configured.
- **FR-013**: If no preflight artifact path is configured, the classification stage MUST continue without preflight artifact context.
- **FR-014**: If a preflight artifact path is configured but missing, unreadable, or invalid, the classification stage MUST fail fast with a clear configuration error.
- **FR-015**: The classification stage MUST load Tier-B threshold settings from the project configuration used for deterministic classification.
- **FR-016**: The active classification pipeline MUST no longer use the placeholder classifier for normal execution.
- **FR-017**: Pipeline behavior, configuration, and artifact documentation MUST be updated in the canonical architecture document as part of the same change.
- **FR-018**: The classification stage MUST disable Tier-A for the remainder of a run after 3 consecutive Tier-A failures or timeouts, and MUST continue classifying remaining eligible segments with Tier-B.
- **FR-019**: A learned prediction with an unknown class identifier MUST be treated as a Tier-A rejection and the segment MUST be classified through Tier-B.

### Key Entities

- **Segment**: A grouped set of scan points with geometric properties and bounds used as the classification input.
- **Occupancy Representation**: A normalized 3D presence grid derived from segment points for learned prediction.
- **Learned Prediction**: A candidate class and confidence returned by the Tier-A classifier for an eligible segment.
- **Segment Classification Record**: The final label, tier provenance, and confidence metadata emitted for downstream handoff.
- **Preflight Context**: Quality and vertical-band information produced before classification that informs deterministic fallback behavior.
- **Tier-B Threshold Configuration**: Deterministic rule thresholds used when learned classification is bypassed or rejected.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: With the learned classifier available on a representative S3DIS test scene, at least one eligible segment with at least 64 points and confidence at or above 0.75 is recorded as a Tier-A classification.
- **SC-002**: With the learned classifier unavailable before a run, 100% of processed segments receive final labels and the classification stage completes.
- **SC-003**: If the learned classifier becomes unavailable during a run, the classification stage still completes and all remaining segments receive Tier-B labels.
- **SC-004**: 100% of HVAC candidate segments are recorded as Tier-B classifications across runs with and without the learned classifier.
- **SC-005**: 100% of emitted classification records include tier provenance and Tier-A confidence metadata.
- **SC-006**: No normal pipeline run uses the placeholder classifier as the active classification path.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: The classification stage owns routing between learned Tier-A classification and deterministic Tier-B classification; deterministic rule evaluation remains the guaranteed fallback.
- **Handoff contracts**: Classification records gain tier provenance and Tier-A confidence metadata; sidecar availability, preflight artifact location, and Tier-B threshold configuration affect stage inputs.
- **Fail-fast gates**: Invalid configured inputs, including a configured but unavailable or invalid preflight artifact, should be surfaced clearly; per-segment learned classifier failures should degrade to Tier-B instead of producing misleading output.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` must be updated because this changes classification behavior, configuration, artifacts, and handoff metadata.
- **Local/offline behavior**: The pipeline remains fully runnable without the learned sidecar by classifying segments through Tier-B and recording Tier-B provenance.

## Assumptions

- The learned classifier sidecar is optional for this sprint; the deterministic fallback is the required baseline behavior.
- The confidence threshold for accepting Tier-A predictions in T3 is 0.75.
- The preflight artifact, when configured, contains the vertical-band context needed by deterministic classification.
- Door, window, and stair classes remain outside the current IFC output scope and are intentionally mapped to clutter for this sprint.
- Existing placeholder classifier code may remain in the repository for reference, but it must not be selected by the active pipeline.







