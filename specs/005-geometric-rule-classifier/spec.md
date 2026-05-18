# Feature Specification: Geometric Rule Segmenter and Classifier

**Feature Branch**: `005-geometric-rule-classifier`  
**Created**: 2026-05-17  
**Status**: Draft  
**Input**: User description: "Review the researches and determine a complete workflow for the geometric rule segmenter and classifier (literature in D:\ITI\pco data\researches\md)."

## Clarifications

### Session 2026-05-17

- Q: Should geometric rules replace learned BIM-Net for architectural classes, or only serve as fallback? -> A: Geometric rules become the **primary** architectural classification path when this feature is enabled; learned prediction may remain optional for comparison but does not own final architectural labels.
- Q: What is in scope for v1 versus later phases? -> A: v1 covers scan-quality gating, geometric preprocessing, part/instance segmentation, per-segment geometric features, rule-based labeling to the existing BIM vocabulary, residual routing, and reviewer artifacts. Full spatial room/storey segmentation, opening detection, MEP/plumbing, and parametric IFC element reconstruction are **out of scope** for v1.
- Q: Which semantic classes must v1 support? -> A: Wall, floor, ceiling, beam, column, stair, door, window, clutter, and unknown—aligned with current pipeline handoff vocabulary. Door, window, and stair may be marked as deferred or low-confidence when geometry alone cannot support them.

## Research-Informed Workflow (Target Behavior)

The following end-to-end workflow synthesizes indoor scan-to-BIM literature (review papers plus implementation studies: Jung 2014 semi-automatic RANSAC + morphological refinement; VOX2BIM+ storey/room voxel segmentation + wall reconstruction; Macher/Dimitrov region-growing bases; Tran shape-grammar indoor modeling; Bassier wall reconstruction; Thomson progress recognition) and maps them onto what the pipeline already does today.

| Stage | Purpose | Literature pattern | Pipeline outcome |
| ----- | ------- | ------------------ | ---------------- |
| 1. Ingest and quality gate | Reject or flag scans that cannot support reliable geometry | Pre-processing and quality assessment in indoor workflows | Scan passes or fails with actionable diagnostics; floor/ceiling height bands available for later rules |
| 2. Geometric preprocessing | Normalize density, remove outliers, estimate orientation | Standard pre-segmentation in RANSAC/RGA papers | Reduced, analysis-ready point cloud with consistent normals |
| 3. Scene structure (optional, post-v1) | Separate storeys or rooms before element labeling | VOX2BIM+ storey peaks; spatial morphology/RGA paths | Not required for v1; documented as future enhancement |
| 4. Part and instance segmentation | Group points into candidate building elements | Region growing, RANSAC planes, coplanar merge | Segments with stable IDs suitable for feature extraction |
| 5. Geometric feature extraction | Describe each segment's shape and orientation | PCA eigenfeatures, planarity, extent, height | Per-segment feature record linked to segment ID |
| 6. Rule-based classification | Assign BIM-oriented labels from geometry and scene context | Instance rules using height, normal, slenderness, Z-bands | Segment-level labels with confidence and rule provenance |
| 7. Point-level semantic propagation | Spread segment labels to points for QA and downstream use | Segment-to-point mapping in current artifacts | Colored semantic point cloud and classification table |
| 8. Residual routing | Handle unknown, clutter, low-confidence, and out-of-scope regions | Clutter/HVAC split in hybrid pipelines | Explicit residual flags; HVAC remains on geometric path, not learned |
| 9. Reviewer artifacts and handoff | Enable human validation before BIM modeling | Semi-automatic BIM: geometry first, manual BIM second | CSV classifications, semantic labels, routing summary suitable for QA |

This feature specifies **what** that workflow must deliver for operators and downstream BIM preparation—not **how** each algorithm is coded.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Run Deterministic Architectural Classification (Priority: P1)

As a scan-to-BIM operator, I want to classify indoor scan segments using geometry and documented rules alone, so that architectural labels do not depend on a learned model being installed or healthy.

**Why this priority**: The project's constitution requires a shippable offline path. Architectural labeling must remain usable when learned sidecars are absent or untrusted.

**Independent Test**: Run classification on a representative indoor room with learned prediction disabled and verify segment labels and semantic point artifacts are produced with only geometric inputs.

**Acceptance Scenarios**:

1. **Given** a reduced indoor scan that passes quality gate, **When** geometric classification runs, **Then** every segment receives a label from the supported BIM vocabulary or an explicit unknown/clutter residual label.
2. **Given** preflight has established floor and ceiling height bands, **When** a horizontal segment lies near the floor band with floor-like geometry, **Then** it is labeled as floor with documented confidence.
3. **Given** a vertical segment with wall-like normal and extent, **When** rules are applied, **Then** it is labeled as wall unless residual conditions apply.

---

### User Story 2 - Understand and Audit Rule Decisions (Priority: P1)

As a pipeline reviewer, I want to see why each segment received its label, so that I can trust or challenge classifications before BIM modeling.

**Why this priority**: Rule-based systems fail operationally when decisions are opaque. Literature semi-automatic paths assume human verification.

**Independent Test**: Open segment classification output for a test scan and confirm each segment row includes label, confidence, and enough decision context to explain the outcome without rerunning the pipeline.

**Acceptance Scenarios**:

1. **Given** segment classification completes, **When** a reviewer opens the classification table, **Then** each segment shows its assigned class and a confidence or decision tier.
2. **Given** a segment is marked unknown or clutter, **When** the reviewer inspects routing output, **Then** the reason category (e.g., low confidence, failed quality, out-of-scope geometry) is identifiable.
3. **Given** semantic point labels are generated, **When** visualized in QA, **Then** point colors match segment-level decisions for classified segments.

---

### User Story 3 - Preserve Quality Gates and Residual Paths (Priority: P2)

As a project owner, I want weak scans and ambiguous regions routed to explicit residuals instead of forced labels, so that downstream BIM work does not start from misleading semantics.

**Why this priority**: Indoor literature emphasizes preprocessing and segmentation quality as dominant error sources; fail-fast behavior matches project constitution.

**Independent Test**: Run classification on a scan that fails or barely passes quality thresholds and on a scan with deliberate ambiguous segments; verify failures or residual routing behave as documented.

**Acceptance Scenarios**:

1. **Given** a scan fails mandatory quality gate, **When** classification is requested, **Then** the pipeline stops with clear diagnostics rather than emitting confident architectural labels.
2. **Given** a segment matches no rule with sufficient confidence, **When** classification completes, **Then** it is labeled unknown or clutter and included in residual routing artifacts.
3. **Given** regions are designated HVAC or out-of-scope for architectural rules, **When** final routing is applied, **Then** they are not promoted to architectural handoff classes in this feature.

---

### User Story 4 - Compare Against Optional Learned Path (Priority: P3)

As a researcher evaluating methods, I want to run geometric classification as the authoritative path while optionally retaining learned output for comparison, so that we can measure whether rules meet or exceed learned quality on benchmark rooms.

**Why this priority**: Supports evidence-based replacement of learned Tier-A without blocking experimentation.

**Independent Test**: Enable both paths on the same scan and verify geometric labels remain the promoted architectural output while learned output remains visibly separate in QA artifacts when present.

**Acceptance Scenarios**:

1. **Given** learned prediction is available but geometric-primary mode is enabled, **When** results are produced, **Then** handoff-oriented architectural labels follow geometric rules, not learned merges.
2. **Given** learned prediction is unavailable, **When** the same configuration runs, **Then** geometric classification completes successfully without configuration changes.

### Edge Cases

- Scans with missing or unreliable floor/ceiling structure must not invent false horizontal labels; affected segments route to unknown or clutter.
- Very large open atria or double-height spaces may over-segment; fragmentation must be visible in QA rather than silently merged into wrong classes.
- Thin objects (furniture, temporary clutter) must not be promoted to structural classes without rule support.
- Coplanar wall patches split by segmentation must each be classifiable independently; v1 does not require cross-patch merging into single walls.
- Door, window, and stair labels must not be fabricated when opening geometry is insufficient; deferred or unknown is acceptable.
- MEP and plumbing-dominated regions follow residual/HVAC routing, not architectural rules (per Kang-style domain split, excluded from v1 architectural scope).
- Classification must remain deterministic: identical inputs and configuration produce identical labels and artifacts.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST define a documented end-to-end geometric workflow from ingest through reviewer artifacts, aligned with the Research-Informed Workflow table in this spec.
- **FR-002**: The system MUST use scan-quality gating before emitting architectural segment labels, with fail-fast behavior when mandatory quality checks fail.
- **FR-003**: The system MUST perform geometric preprocessing (density normalization, outlier handling, normal estimation) before segmentation and classification unless explicitly skipped by documented degraded mode.
- **FR-004**: The system MUST produce disjoint segments suitable for per-segment geometric feature extraction and labeling.
- **FR-005**: The system MUST compute per-segment geometric descriptors sufficient to distinguish major architectural orientations (horizontal vs vertical vs slender vertical) and basic shape cues used by rules.
- **FR-006**: The system MUST classify segments into the supported vocabulary: wall, floor, ceiling, beam, column, stair, door, window, clutter, and unknown.
- **FR-007**: The system MUST use scene context from quality preflight (including floor and ceiling height bands when available) as inputs to classification rules.
- **FR-008**: The system MUST propagate segment labels to point-level semantic artifacts for visualization and downstream consumption.
- **FR-009**: The system MUST emit a segment classification table that lists segment identifier, assigned class, confidence or decision tier, and enough context for audit.
- **FR-010**: The system MUST route segments that fail rules or quality thresholds to explicit residual categories (unknown, clutter, or documented out-of-scope) rather than forcing architectural labels.
- **FR-011**: The system MUST keep HVAC and non-architectural domains out of architectural handoff when designated by routing policy.
- **FR-012**: When geometric-primary mode is enabled, the system MUST treat geometric rule output as the authoritative architectural classifier; learned prediction MUST NOT override geometric labels for handoff without an explicit separate feature.
- **FR-013**: The system MUST remain runnable without learned sidecars, satisfying offline-safe operation requirements.
- **FR-014**: The system MUST produce deterministic outputs for identical inputs, configuration, and artifact versions.
- **FR-015**: Pipeline behavior, stages, artifacts, and routing contracts MUST be reflected in the canonical architecture documentation as part of implementation.
- **FR-016**: Door, window, and stair classes MUST only be assigned when rule confidence thresholds are met; otherwise segments MUST be marked unknown, clutter, or a documented deferred state.
- **FR-017**: The system MUST document v1 exclusions: full spatial room/storey segmentation, opening reconstruction, MEP/plumbing rule packs, and parametric BIM element generation.

### Key Entities

- **Scan Quality Report**: Preflight outcome with pass/fail, diagnostics, and height band metadata used by rules.
- **Segment**: A disjoint point subset with identifier, point count, and bounding context.
- **Segment Feature Record**: Geometric descriptors for one segment used by classification rules.
- **Segment Classification**: Final or residual label, confidence tier, and audit metadata for one segment.
- **Semantic Point Label Set**: Point-level class assignment derived from segment decisions.
- **Residual Routing Summary**: Aggregated view of unknown, clutter, low-confidence, and out-of-scope regions.
- **Workflow Stage Contract**: Documented inputs, outputs, and failure modes for each stage in the geometric workflow.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a representative benchmark indoor room, geometric-primary classification completes and produces segment and point semantic artifacts without any learned model.
- **SC-002**: At least 90% of segments in a benchmark room receive a non-empty label (architectural or explicit residual) with an auditable decision record in the classification table.
- **SC-003**: When mandatory quality gate fails, 100% of runs stop before architectural handoff artifacts are presented as final deliverables.
- **SC-004**: Re-running the same scan with unchanged configuration produces identical classification tables (row count, segment IDs, labels, and confidence tiers).
- **SC-005**: Reviewers can identify residual regions (unknown/clutter/out-of-scope) in QA output for at least one deliberately ambiguous test scene without rerunning the pipeline.
- **SC-006**: Canonical architecture documentation describes the geometric workflow stages, artifact names, and primary-vs-learned routing policy after implementation.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: Segmentation (region growing and optional plane extraction), feature extraction, rule evaluation, label propagation, and residual routing MUST be deterministic C# stages or documented deterministic scripts—not ad hoc agent steps.
- **Handoff contracts**: Segment classification CSV, semantic point labels, preflight JSON, and any routing summary MUST retain explicit schema/version expectations before downstream BIM stages depend on new fields.
- **Fail-fast gates**: Failed mandatory preflight or invalid configuration MUST halt before misleading architectural labels are promoted as final.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` MUST be updated to describe geometric-primary workflow, stage order, artifacts, and relationship to optional learned paths.
- **Local/offline behavior**: Core geometric workflow MUST run on the target Windows workstation without cloud services; learned sidecars remain optional enhancements only.

## Assumptions

- Target users are scan-to-BIM operators and pipeline reviewers working on indoor terrestrial scans, not outdoor infrastructure or industrial plants.
- Input scans are primarily ASCII `.xyz` or equivalent pipeline-supported formats with metric coordinates.
- Existing preflight, region growing, PCA feature extraction, and rule-based Tier-B components provide the baseline implementation surface; this feature unifies and elevates them into the primary architectural path rather than requiring a greenfield algorithm suite in v1.
- Benchmark validation will use project test rooms (e.g., S3DIS-style office scenes) until a dedicated geometric benchmark set is curated.
- RANSAC plane extraction, morphological room segmentation, and storey detection are valuable follow-ons documented in literature but deferred beyond v1 unless a later spec promotes them.
- Parametric wall/floor/slab reconstruction (VOX2BIM+, Jung manual BIM step) remains downstream of classification and is not part of this feature.
- Performance expectations follow current pipeline smoke-test scale on a 16 GB RAM laptop: complete classification for a single reduced room within interactive review tolerances already accepted for Tier-B runs.
