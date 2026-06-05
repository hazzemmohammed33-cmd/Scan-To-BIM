# Feature Specification: Context-Aware AI Revit Reconstruction

**Feature Branch**: `013-ai-revit-reconstruction`  
**Created**: 2026-06-05  
**Status**: Draft  
**Input**: User description: "Make the labelled segmented point-cloud to Revit flow context-aware. The generic handoff converter is only a v1 test converter; before serious integration it must consume project context, produce clean Revit-ready candidates, and let local AI review/plan while deterministic Revit execution creates native elements after user confirmation."

## Clarifications

### Session 2026-06-05

- Q: Should the integrated pipeline only export compact AI handoff JSON, optionally call local Ollama, or require Ollama during the run? -> A: Integrated pipeline exports `*_ai_revit_review.json`, then optionally calls local Ollama sidecar when enabled and saves an AI action-plan artifact; if unavailable, export still succeeds with a visible warning.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Configure Project-Aware Revit Candidates (Priority: P1)

As a scan-to-BIM operator, I need the handoff converter to use explicit project context when turning raw pipeline handoff data into Revit candidates, so level names, allowed categories, size thresholds, type defaults, units, and coordinate assumptions do not have to be hardcoded or guessed.

**Why this priority**: The current generic converter only sees segment labels, bounds, dimensions, confidence, IDs, and units. That is enough for a demo review file but not enough for serious Revit reconstruction.

**Independent Test**: Can be tested by converting the same handoff JSON with two different project contexts and verifying that candidate levels, allowed categories, default types, threshold decisions, and review reasons change according to the selected context without changing converter code.

**Acceptance Scenarios**:

1. **Given** a handoff JSON with wall, floor, and ceiling segments and a project context defining Level 1 and Level 2, **When** the converter runs, **Then** every accepted candidate includes a target Revit level derived from the context.
2. **Given** a project context that disables creation for a category, **When** a matching segment appears in the handoff, **Then** the converter excludes it from automatic creation and records a review or skipped reason.
3. **Given** a project context with wall height, length, and thickness thresholds, **When** a tiny wall-like fragment appears, **Then** the converter marks it as review, ignore, or fragment status rather than a strong wall candidate.

---

### User Story 2 - Produce AI-Reviewable Revit Action Inputs (Priority: P2)

As an AI review user, I need the converter to output compact, project-aware Revit candidates rather than raw segment dumps, so the local AI can return a structured action plan that is bounded, auditable, and ready for user confirmation.

**Why this priority**: The AI should review and plan from clean candidates, not infer project intent from low-level handoff fields or millions of points.

**Independent Test**: Can be tested by giving the AI review step a compact candidate file and verifying that the returned plan contains only allowed actions, only known source IDs, explicit confidence/reasons, and `needs_user_confirmation` before drawing.

**Acceptance Scenarios**:

1. **Given** strong wall, floor, and ceiling candidates, **When** AI review runs, **Then** the returned plan may include `create_wall`, `create_floor`, and `create_ceiling` actions using only the provided source IDs.
2. **Given** small fragments, low-confidence segments, or unsupported labels, **When** AI review runs, **Then** the returned plan uses `review`, `ignore`, or a summarized skipped reason rather than inventing geometry or actions.
3. **Given** a user instruction such as "prepare the model and ask before drawing", **When** the review plan is returned, **Then** the plan requires user confirmation before any Revit element creation.
4. **Given** the integrated pipeline is configured for AI review but the local Ollama sidecar is unavailable, **When** the compact Revit review handoff is produced, **Then** the pipeline still succeeds, records a visible AI-unavailable warning, and does not emit a fake action plan.

---

### User Story 3 - Handle Fragmented Or Occluded Walls Safely (Priority: P3)

As a model reviewer, I need fragmented wall evidence to be represented with merge and inference policy controls, so gaps caused by occlusion can be proposed without silently turning uncertain spans into final BIM geometry.

**Why this priority**: Projection-only wall creation can create visible gaps when furniture or scan occlusion hides parts of a wall. The serious flow needs wall-fragment completion while keeping inferred spans auditable.

**Independent Test**: Can be tested with two collinear wall fragments separated by a small gap and a larger ambiguous gap; the small safe case may produce a merge candidate when policy allows it, while the larger ambiguous case must remain reviewable unless evidence supports completion.

**Acceptance Scenarios**:

1. **Given** two wall fragments that are aligned, coplanar, similar height, close enough, and have no opening evidence in the gap, **When** merge policy allows fragment merging, **Then** the output may propose a merged wall candidate with source IDs and a reason.
2. **Given** a wall gap that could be an opening, missing scan area, or separate wall, **When** inference is not allowed or evidence is ambiguous, **Then** the output marks the candidate for review instead of creating final geometry.
3. **Given** any inferred or completed wall span, **When** the candidate is emitted, **Then** inferred spans are explicitly marked and never treated as directly observed evidence.

---

### User Story 4 - Confirm And Execute Native Revit Elements (Priority: P4)

As a Revit user, I need the AI plan to be confirmed before drawing and executed through the deterministic Revit layer, so the add-in creates editable native elements with source metadata without letting AI directly modify the model.

**Why this priority**: Revit document changes must be controlled by the Revit execution layer. The AI can plan, explain, and update instructions, but deterministic execution owns creation and metadata.

**Independent Test**: Can be tested by approving a valid plan and confirming that native walls, floors, and ceilings are created with source segment metadata, while rejecting or editing the plan prevents or changes creation.

**Acceptance Scenarios**:

1. **Given** an AI action plan requiring confirmation, **When** the user has not approved drawing, **Then** no Revit elements are created.
2. **Given** the user approves a valid action plan, **When** the Revit execution layer runs, **Then** native elements are created only for confirmed actions and include source segment IDs.
3. **Given** the user requests a level correction such as moving a floor to Level 2, **When** the plan is updated, **Then** the revised action plan reflects the target level before execution.

### Edge Cases

- Handoff metadata says `coordinate_system: local_survey_origin`, `local_to_project: identity`, or `source: project_transform_pending`; candidates must preserve that coordinate uncertainty and avoid claiming project-aligned placement unless context supplies a transform.
- Project context is missing, invalid, or incomplete; conversion must fail fast or use explicit demo defaults with visible warnings rather than silently guessing production settings.
- Handoff units and project context units disagree; conversion must normalize or reject with a clear reason before candidate generation.
- A segment category is unsupported for v1 creation; skipped output must be summarized without sending excessive raw skipped objects to AI.
- AI returns an unknown action, unknown source ID, malformed parameter, or geometry outside provided candidate bounds; execution must reject the plan before drawing.
- Local Ollama sidecar is disabled, unreachable, or returns malformed output; the integrated pipeline must keep the compact `*_ai_revit_review.json` artifact and record that no trusted AI action plan was produced.
- Confidence, dimensions, area, or bounds are missing for a segment needed by a rule; that segment must become review-required or skipped with a reason.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The converter MUST accept a project context artifact alongside the pipeline handoff artifact before producing serious Revit review output.
- **FR-002**: The project context MUST define project name, units, target tool, level names/elevations, default level, category creation rules, default Revit family/type names, AI merge/inference policy, confirmation policy, and coordinate transform status.
- **FR-003**: The converter MUST classify each supported segment into a rule status such as strong candidate, review candidate, ignored/skipped fragment, or unsupported category using project-aware thresholds.
- **FR-004**: The converter MUST map accepted candidates to target Revit category, type, level, offsets, and geometry intent while preserving original source segment IDs.
- **FR-005**: Wall candidates MUST include centerline-orientation intent, length, height, thickness, and whether the geometry came from direct evidence, merged fragments, or inferred spans.
- **FR-006**: Floor and ceiling candidates MUST use project-aware area thresholds before they are eligible for automatic creation.
- **FR-007**: Unsupported labels and rejected segments MUST be summarized for AI review by count and main reason, with optional per-label counts, rather than flooding the AI input with all raw skipped objects.
- **FR-008**: AI review MUST return a structured action plan with bounded actions: `create_wall`, `create_floor`, `create_ceiling`, `merge_wall_fragments`, `ignore`, and `review` for v1.
- **FR-009**: AI review MUST NOT invent source IDs, category names, levels, family/type names, or geometry outside the converter-provided candidates and project context.
- **FR-010**: The action plan MUST include user-facing summary text, action reasons, action confidence, source IDs, parameters required for execution, and whether user confirmation is required.
- **FR-011**: The Revit execution layer MUST execute only confirmed, validated action-plan items and MUST reject malformed, unsupported, or unconfirmed actions before drawing.
- **FR-012**: Created Revit elements MUST retain source metadata linking them back to segment IDs and candidate/action IDs for audit and later correction.
- **FR-013**: Inferred geometry MUST be explicitly marked in candidates and action plans, and policy MUST allow disabling inferred geometry for conservative demos.
- **FR-014**: Coordinate transform status MUST be carried through candidates and action plans; local coordinates are allowed for the first demo only when the context explicitly accepts local placement.
- **FR-015**: User corrections such as changing level, ignoring a candidate, or adjusting default wall thickness MUST update the action plan before execution rather than modifying Revit silently.
- **FR-016**: The first demo scope MUST prioritize full-height walls, one main floor, one main ceiling, user confirmation, and source metadata before doors, windows, furniture, or broad family placement.
- **FR-017**: Integrated pipeline runs MUST always export the compact `*_ai_revit_review.json` handoff when Revit review output is enabled; local Ollama sidecar review MUST be optional, enabled by explicit configuration, and produce a separate AI action-plan artifact only when the response is reachable and schema-valid.

### Key Entities

- **Pipeline Handoff**: Raw pipeline output containing segment IDs, categories, bounds, dimensions, confidence, units, and coordinate metadata.
- **Project Context**: Project-specific assumptions and rules used to interpret handoff segments for Revit reconstruction.
- **Revit Candidate**: A project-aware, source-linked element proposal with rule status, target Revit metadata, and geometry intent.
- **AI Review Plan**: A structured, bounded set of proposed actions, reasons, confidence values, and confirmation state.
- **Inferred Span**: Geometry proposed from occlusion or fragment completion rather than directly observed point-cloud evidence.
- **Execution Result**: Audit output linking confirmed plan actions to created, skipped, rejected, or failed Revit elements.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of accepted v1 wall, floor, and ceiling candidates include source IDs, target level, target type, rule status, and confidence/reason metadata.
- **SC-002**: 100% of unsupported or rejected segments are represented in skipped/review summaries with counts and reasons.
- **SC-003**: The same handoff processed with two different valid project contexts produces visibly different candidate defaults where levels, thresholds, or type names differ.
- **SC-004**: 0 malformed AI action plans with unknown actions, unknown source IDs, or unconfirmed drawing requests reach Revit element creation.
- **SC-005**: 100% of created native Revit elements in the v1 demo retain source segment metadata.
- **SC-006**: For demo inputs with project transform pending, 100% of candidate/action outputs preserve local-coordinate status or explicitly record the configured transform.
- **SC-007**: A reviewer can complete the v1 flow from handoff plus project context to reviewed action plan in under 5 minutes for a single-room scan.
- **SC-008**: 100% of integrated runs with Ollama disabled or unavailable still write the compact Revit review handoff and record a visible warning instead of emitting an untrusted action plan.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: The converter owns project-aware candidate generation and validation; the AI owns review/planning only; the Revit execution layer owns native element creation after user confirmation.
- **Handoff contracts**: The handoff-to-candidate contract adds project context, Revit candidate output, AI action plan output, skipped summaries, inferred-span metadata, and execution audit links.
- **Fail-fast gates**: Missing or invalid project context, unit mismatch, unknown action, unknown source ID, disabled category, missing confirmation, or unresolved coordinate transform policy must stop automatic creation.
- **Canonical docs impact**: Any implementation that changes converter behavior, project context defaults, CLI/API options, action-plan schema, artifacts, or Revit handoff intent must update `plans/Scan-to-BIM_Pipeline_â€”_Master_Architecture.md` in the same change.
- **Local/offline behavior**: The first serious flow must work locally with handoff JSON, project context, optional local AI review when enabled, and deterministic execution; if AI is disabled or unavailable, candidates remain reviewable/exportable with a visible warning and without pretending an action plan exists.
- **Runtime defaults/source of truth**: Project context is the source of project assumptions; converter defaults must be demo-safe and documented, with no hidden Python/C# hardcoding for levels, thresholds, Revit types, AI permissions, or coordinate placement.

## Assumptions

- The current branch `013-ai-revit-reconstruction` is the active feature branch for this specification.
- The starter converter may remain useful for testing Ollama, but serious pipeline integration requires project context plus schema validation.
- The first demo may place the room around local coordinates if the project context explicitly says the transform is pending and local placement is accepted.
- V1 creation is limited to walls, floors, and ceilings; doors, windows, hosted families, furniture, and broad family placement are later phases.
- AI is allowed to propose review actions, merges, explanations, and plan edits, but not to directly create Revit elements.
- Inferred geometry is valuable for occlusions, but conservative policy defaults should prefer review over automatic drawing when evidence is ambiguous.
