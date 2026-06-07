# Feature Specification: Context-Aware AI Revit Reconstruction

**Feature Branch**: `013-ai-revit-reconstruction`  
**Created**: 2026-06-05  
**Status**: Draft  
**Input**: User description: "Make the labelled segmented point-cloud to Revit flow context-aware. The generic handoff converter is only a v1 test converter; before serious integration it must consume project context, produce clean Revit-ready candidates, and let local AI review/plan while deterministic Revit execution creates native elements after user confirmation."

## Clarifications

### Session 2026-06-05

- Q: Should the integrated pipeline only export compact AI handoff JSON, optionally call local Ollama, or require Ollama during the run? -> A: Integrated pipeline exports `*_ai_revit_review.json`; Revit action-plan generation follows the current required-model rule and must not fabricate a trusted plan when the model is unavailable.

### Session 2026-06-06

- Q: Should local AI produce full action-plan JSON or only compact decisions? -> A: Local AI outputs compact decisions only; the Python sidecar hydrates deterministic Revit parameters and writes the final validated action-plan JSON.
- Q: Is the local model required for the Revit planning/user-communication flow? -> A: The local model is required; if unavailable, Revit action-plan generation fails with a visible error instead of silently producing a model-free plan.
- Q: What is the deterministic fallback when the required planning model is unavailable? -> A: The core pipeline still produces the compact `*_ai_revit_review.json` as the shippable review/export deliverable; only interactive AI planning and trusted action-plan generation are unavailable.
- Q: Which UI scope defines the first Revit milestone? -> A: Native Revit UI for loading an action plan, previewing counts and warnings, confirming, and creating elements.

### Session 2026-06-07

- Q: What should happen if one element fails during creation? -> A: Roll back the entire creation run and leave no partially created model.
- Q: How should created-element metadata be stored? -> A: Store the authoritative structured audit record in Revit Extensible Storage and write a concise summary to the built-in Comments parameter.
- Q: What should happen when the same action plan is executed twice? -> A: Block execution of an action plan that has already completed successfully in the active Revit document.
- Q: Should the first native preview UI allow action-plan edits? -> A: No; the first native preview is read-only and permits only explicit confirm or cancel.
- Q: What should happen if the Comments parameter cannot be written? -> A: Roll back the entire creation run because both Extensible Storage and the Comments summary are required metadata.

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

1. **Given** strong wall, floor, and ceiling candidates, **When** AI review runs, **Then** the returned plan must include `create_wall`, `create_floor`, and `create_ceiling` actions using only the provided source IDs.
2. **Given** small fragments, low-confidence segments, or unsupported labels, **When** AI review runs, **Then** the returned plan uses `review`, `ignore`, or a summarized skipped reason rather than inventing geometry or actions.
3. **Given** a user instruction such as "prepare the model and ask before drawing", **When** the review plan is returned, **Then** the plan requires user confirmation before any Revit element creation.
4. **Given** the integrated pipeline is configured for AI review but the local Ollama sidecar is unavailable, **When** the compact Revit review handoff is produced, **Then** Revit action-plan generation fails with a visible model-unavailable error and does not emit a model-free or fake action plan.
5. **Given** local AI review is enabled, **When** the sidecar calls Ollama, **Then** Ollama returns only compact action decisions and the Python sidecar attaches deterministic Revit metadata, geometry, and projection parameters before saving the final action plan.
6. **Given** the sidecar process is running but Ollama is unreachable or `qwen3:8b` is unavailable, **When** readiness is checked, **Then** the sidecar reports not-ready and action-plan generation fails before writing output.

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
3. **Given** a later milestone supports a level correction such as moving a floor to Level 2, **When** the plan is updated, **Then** the revised action plan reflects the target level before execution; the first native milestone does not expose this editing flow.
4. **Given** the first Revit milestone, **When** the user opens the add-in, **Then** the native Revit UI supports loading a saved action plan, previewing counts and warnings, explicit confirmation, and element creation without requiring WebView2, point-cloud upload, pipeline launch, or chat.
5. **Given** a confirmed action plan with multiple create actions, **When** any element fails during creation, **Then** the entire transaction is rolled back and no elements from that run remain in the model.
6. **Given** an element is created successfully, **When** its properties and add-in audit data are inspected, **Then** Extensible Storage contains the structured source/action metadata and Comments contains a readable audit summary.
7. **Given** an action plan was already executed successfully in the active document, **When** the user attempts to execute the same plan again, **Then** the add-in blocks the run before opening a transaction and reports that the plan was already completed.
8. **Given** a valid action plan is loaded in the first native Revit UI milestone, **When** the preview is displayed, **Then** plan contents are read-only and the user can only confirm creation or cancel without modifying actions, levels, types, or thickness.
9. **Given** one or more elements have been created inside the active transaction, **When** required Extensible Storage or Comments metadata cannot be written, **Then** the entire transaction is rolled back and no elements or successful execution-ledger record remain.

### Edge Cases

- Handoff metadata says `coordinate_system: local_survey_origin`, `local_to_project: identity`, or `source: project_transform_pending`; candidates must preserve that coordinate uncertainty and avoid claiming project-aligned placement unless context supplies a transform.
- Project context is missing, invalid, or incomplete; conversion must fail fast or use explicit demo defaults with visible warnings rather than silently guessing production settings.
- Handoff units and project context units disagree; conversion must normalize or reject with a clear reason before candidate generation.
- A segment category is unsupported for v1 creation; skipped output must be summarized without sending excessive raw skipped objects to AI.
- AI returns an unknown action, unknown source ID, malformed parameter, or geometry outside provided candidate bounds; execution must reject the plan before drawing.
- Any native element creation failure must roll back the entire confirmed run and record the failure without leaving successfully created actions from that run in the model.
- Any required Extensible Storage or Comments metadata-write failure must roll back the entire confirmed run.
- An action plan whose successful execution identity is already recorded in the active document must be rejected before creation to prevent duplicate native elements.
- If the saved action-plan file changes after loading, an immediate pre-transaction identity recheck must reject execution and require the plan to be loaded again.
- AI attempts to emit Revit parameters, geometry, projection data, or other nested execution payloads; the sidecar must ignore or reject those fields and hydrate execution parameters only from converter-provided candidates.
- Local Ollama sidecar is disabled, unreachable, or returns malformed output; the pipeline may keep the compact `*_ai_revit_review.json` artifact for debugging, but the Revit planning/user-communication flow must fail visibly and must not produce a trusted action plan.
- The sidecar process is live but Ollama or the configured model is not ready; readiness must fail and distinguish process liveness from planning readiness.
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
- **FR-008**: The Python sidecar MUST accept only compact local-AI decisions using the bounded actions `create_wall`, `create_floor`, `create_ceiling`, `merge_wall_fragments`, `ignore`, and `review` for v1, and MUST reject model-authored nested execution payloads.
- **FR-009**: The Python sidecar MUST reject AI decisions containing unknown source IDs, category names, levels, family/type names, or geometry outside the converter-provided candidates and project context.
- **FR-010**: The final sidecar-written action plan MUST include user-facing summary text, action reasons, action confidence, source IDs, deterministic parameters required for execution, and whether user confirmation is required.
- **FR-011**: The Revit execution layer MUST execute only confirmed, validated action-plan items and MUST reject malformed, unsupported, or unconfirmed actions before drawing.
- **FR-012**: Created Revit elements MUST retain source metadata linking them back to segment IDs, candidate IDs, and action IDs for audit and later correction.
- **FR-013**: Inferred geometry MUST be explicitly marked in candidates and action plans, and policy MUST allow disabling inferred geometry for conservative demos.
- **FR-014**: Coordinate transform status MUST be carried through candidates and action plans; local coordinates are allowed for the first demo only when the context explicitly accepts local placement.
- **FR-015**: In a later milestone that exposes user corrections such as changing level, ignoring a candidate, or adjusting default wall thickness, every correction MUST be saved into and validated as a revised action plan before execution; the first native milestone MUST NOT expose correction editing.
- **FR-016**: The first demo scope MUST prioritize full-height walls, one main floor, one main ceiling, user confirmation, and source metadata before doors, windows, furniture, or broad family placement.
- **FR-017**: Integrated pipeline runs MUST always export the compact `*_ai_revit_review.json` handoff as the deterministic shippable fallback when Revit review output is enabled; interactive Revit action-plan generation and user communication MUST require a planning-ready local sidecar whose Ollama endpoint is reachable and whose configured model is available, and MUST produce a separate AI action-plan artifact only when the model response is decision-only and schema-valid.
- **FR-018**: The AI bridge MUST deterministically preserve strong v1 creation candidates in the action plan: `strong_wall_candidate` as `create_wall`, `strong_floor_candidate` as `create_floor`, and `strong_ceiling_candidate` as `create_ceiling`, while leaving ambiguous, tiny, disabled, or low-confidence candidates for review/ignore policy.
- **FR-019**: Before Revit execution, create actions MUST carry projection intent so wall centerlines are projected to their wall/base planes and floor/ceiling profiles are projected to horizontal element planes before native elements are drawn.
- **FR-020**: The Python sidecar MUST be the authoritative serializer for `*_ai_revit_action_plan.json`; it MUST hydrate Revit metadata, geometry, and projection parameters from the compact review handoff rather than trusting local AI to produce nested execution payloads.
- **FR-021**: The first Revit UI milestone MUST use native add-in controls for loading a saved action plan, displaying preview counts and warnings, collecting explicit confirmation, and creating native elements; WebView2 hosting, point-cloud upload, pipeline launch, and chat are out of scope for this milestone.
- **FR-022**: Native element creation MUST be atomic for each confirmed run; if any create action or required metadata write fails, the Revit execution layer MUST roll back the entire transaction, leave no elements from that run, and record a structured failed-action entry containing at least `action_id`, `code`, and `reason`.
- **FR-023**: Created elements MUST store the authoritative structured audit metadata in Revit Extensible Storage, including source segment IDs, candidate IDs, action ID/type, confidence, reason, and source run or action-plan path; the built-in Comments parameter MUST contain a concise human-readable summary of that audit link, and inability to write either required metadata representation MUST fail and roll back the run.
- **FR-024**: Before confirmation, the add-in MUST derive a stable action-plan execution identity and check the active document for a matching successful run; immediately before opening the creation transaction, it MUST recompute the identity from the current exact file bytes, reject a mismatch with the loaded identity, repeat the duplicate check, and show a clear stale-plan or duplicate-run message.
- **FR-025**: The first native preview UI MUST present the loaded action plan as read-only and expose only explicit confirm and cancel operations; action, level, type, thickness, review, and ignore editing are deferred beyond this milestone.

### Key Entities

- **Pipeline Handoff**: Raw pipeline output containing segment IDs, categories, bounds, dimensions, confidence, units, and coordinate metadata.
- **Project Context**: Project-specific assumptions and rules used to interpret handoff segments for Revit reconstruction.
- **Revit Candidate**: A project-aware, source-linked element proposal with rule status, target Revit metadata, and geometry intent.
- **AI Decision Plan**: A compact local-AI output containing only proposed actions, source IDs, reasons, confidence values, and confirmation state.
- **AI Review Plan**: The final sidecar-written action-plan artifact containing validated actions plus deterministic Revit parameters hydrated from converter candidates.
- **Inferred Span**: Geometry proposed from occlusion or fragment completion rather than directly observed point-cloud evidence.
- **Execution Preview**: A deterministic dry-run artifact that validates an action plan, projects create geometry, and reports what would be created before Revit is modified.
- **Execution Result**: Audit output linking confirmed plan actions to created, skipped, rejected, or failed Revit elements.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of accepted v1 wall, floor, and ceiling candidates include source IDs, target level, target type, rule status, and confidence/reason metadata.
- **SC-002**: 100% of unsupported or rejected segments are represented in skipped/review summaries with counts and reasons.
- **SC-003**: The same handoff processed with two different valid project contexts produces visibly different candidate defaults where levels, thresholds, or type names differ.
- **SC-004**: 0 malformed AI action plans with unknown actions, unknown source IDs, or unconfirmed drawing requests reach Revit element creation.
- **SC-005**: 100% of created native Revit elements in the v1 demo retain source segment IDs, candidate IDs, and action IDs.
- **SC-006**: For demo inputs with project transform pending, 100% of candidate/action outputs preserve local-coordinate status or explicitly record the configured transform.
- **SC-007**: A reviewer can complete the v1 flow from handoff plus project context to reviewed action plan in under 5 minutes for a single-room scan.
- **SC-008**: 100% of Revit planning attempts with Ollama disabled, unavailable, or malformed fail with a visible model-unavailable/model-invalid error and emit no trusted action plan; when the compact review handoff has already been produced, it remains available for debugging.
- **SC-009**: For a handoff containing strong wall, floor, and ceiling candidates, the saved action plan contains corresponding `create_wall`, `create_floor`, and `create_ceiling` actions with source IDs, Revit metadata, and projection policy before any Revit drawing step.
- **SC-010**: Dry-run validation and projection for tens of v1 create actions completes in under 10 seconds on the target workstation.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: The converter owns project-aware candidate generation and validation; the Python sidecar owns final action-plan serialization and parameter hydration; the AI owns compact review/planning decisions only; the Revit execution layer owns native element creation after user confirmation.
- **Handoff contracts**: The handoff-to-candidate contract adds project context, Revit candidate output, AI action plan output, skipped summaries, inferred-span metadata, and execution audit links.
- **Fail-fast gates**: Missing or invalid project context, unit mismatch, unknown action, unknown source ID, disabled category, missing confirmation, or unresolved coordinate transform policy must stop automatic creation.
- **Canonical docs impact**: Any implementation that changes converter behavior, project context defaults, CLI/API options, action-plan schema, artifacts, or Revit handoff intent must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` in the same change.
- **Local/offline behavior**: The first serious flow must work locally with handoff JSON, project context, required local AI review for user communication/action planning, and deterministic execution. If AI is disabled or unavailable, the compact review handoff remains the shippable deterministic fallback, while interactive Revit action planning fails visibly without pretending an action plan exists.
- **Runtime defaults/source of truth**: Project context is the source of project assumptions; converter defaults must be demo-safe and documented, with no hidden Python/C# hardcoding for levels, thresholds, Revit types, AI permissions, or coordinate placement.

## Assumptions

- The current branch `013-ai-revit-reconstruction` is the active feature branch for this specification.
- The starter converter may remain useful for testing Ollama, but serious pipeline integration requires project context plus schema validation.
- The first demo may place the room around local coordinates if the project context explicitly says the transform is pending and local placement is accepted.
- V1 creation is limited to walls, floors, and ceilings; doors, windows, hosted families, furniture, and broad family placement are later phases.
- AI is allowed to propose review actions, merges, explanations, and plan edits, but not to directly create Revit elements.
- Inferred geometry is valuable for occlusions, but conservative policy defaults should prefer review over automatic drawing when evidence is ambiguous.
