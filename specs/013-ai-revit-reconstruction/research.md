# Research: Context-Aware AI Revit Reconstruction

## Decision: Use Both Revit Application And Command Entry Points

**Decision**: Use `App : IExternalApplication` to create ribbon UI and optional dockable panels, and use `IExternalCommand` classes for user-triggered loading, previewing, confirming, and creating Revit elements.

**Rationale**: The existing `D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio` add-in already follows this pattern. `IExternalApplication` runs during Revit startup and is the right place to register UI. `IExternalCommand` runs when the user clicks a button and is the right place to access `ExternalCommandData`, validate the active document, open transactions, and create elements.

**Alternatives considered**:

- `IExternalCommand` only: simpler, but gives no durable ribbon/panel startup wiring.
- `IExternalApplication` only: incorrect for document-changing work because startup should not modify the model or prompt for action-plan files.

## Decision: Build Dry-Run Execution Preview Before Revit Creation

**Decision**: Add a deterministic dry-run preview artifact before the Revit add-in creates native elements.

**Rationale**: Projection can improve Revit geometry quality, but it can also hide bad segmentation if applied too broadly. A dry-run preview lets us inspect projected wall centerlines and floor/ceiling profiles before transactions touch the Revit document.

**Alternatives considered**:

- Draw directly from action plan: too risky while projection and coordinate assumptions are still being validated.
- Let AI choose final projected coordinates: violates deterministic execution boundary and risks invented geometry.

## Decision: Deterministic Projection Belongs In Execution Layer

**Decision**: Create actions carry projection intent, but the dry-run/Revit executor computes the projected geometry.

**Rationale**: Projection is geometric and repeatable. The executor can validate finite coordinates, preserve source bounds for audit, and reject invalid or review-required geometry before drawing. AI output remains bounded to planning/explanation.

**Alternatives considered**:

- Project in `AiRevitReviewArtifactWriter`: too early; action-plan edits and user corrections may change what gets executed.
- Project in Ollama prompt: non-repeatable and hard to validate.

## Decision: Preserve Strong V1 Create Candidates Deterministically

**Decision**: After a valid local-model decision response, the Python sidecar preserves `strong_wall_candidate`, `strong_floor_candidate`, and `strong_ceiling_candidate` as create actions in the final sidecar-authored plan.

**Rationale**: Qwen can over-weight audit text such as `implausible_geometry` and omit create actions even when project-aware rule status says the segment is a strong v1 candidate. Strong-candidate preservation keeps the demo path reliable after model review while still requiring user confirmation before Revit drawing.

**Alternatives considered**:

- Trust Qwen entirely: produced incomplete action plans during smoke testing.
- Ignore AI entirely: rejected because the Revit planning/user-communication flow requires the local model.

## Decision: Local AI Emits Decisions Only

**Decision**: The Ollama/Qwen response contract is an `AI Decision Plan`, not the final `RevitActionPlan`. The model may emit only action, source IDs, confidence, reason, message, and confirmation state. It must not emit Revit parameters, geometry, projection data, centerlines, profile bounds, or other nested execution payloads.

**Rationale**: The previous full-plan generation path asked Qwen to serialize large strict JSON with nested geometry for many candidates, which caused truncation and malformed JSON. Decision-only output keeps the language task small while allowing Python to remain the authoritative serializer for the final action-plan contract.

**Alternatives considered**:

- Let Qwen emit the whole final action plan and repair it: rejected because malformed long JSON remains likely and repair can hide contract drift.
- Use debug-stream output as production source: rejected because streamed raw model text is diagnostic only and can truncate mid-string.
- Remove Qwen from the planning path: rejected because user communication and review are model-mediated in the product flow.

## Decision: Python Sidecar Hydrates The Final Action Plan

**Decision**: `ml/ollama_revit_sidecar.py` hydrates final `RevitAction.parameters` from `*_ai_revit_review.json` after validating the AI decision plan. Create actions receive deterministic `revit`, `geometry_for_revit`, and `projection` parameters from the matching candidate; review/ignore actions receive non-creation parameters only.

**Rationale**: Revit metadata and geometry intent already exist in the compact handoff and are deterministic. Hydrating them in Python keeps source IDs, geometry, levels, types, and projection policy auditable and prevents model-authored execution payloads from reaching Revit.

**Alternatives considered**:

- Hydrate parameters in the Revit add-in: rejected because the add-in should consume a complete validated action plan and focus on preview/transactions.
- Keep parameters in model output: rejected because it recreates the serializer failure mode and lets AI invent execution data.

## Decision: Local Model Is Required For Revit Planning

**Decision**: Revit action-plan generation and user communication require a reachable local Ollama model. If Ollama is unavailable, empty, truncated, malformed, or returns invalid decision JSON, the sidecar must fail visibly and must not save a trusted action plan. The compact `*_ai_revit_review.json` may remain available for inspection/debugging.

**Rationale**: The user communicates through the local model in this flow. A model-free deterministic action plan would be misleading for the intended interaction model. The compact pipeline handoff remains the deterministic shippable fallback deliverable, satisfying offline-safe pipeline operation without pretending that interactive planning occurred.

**Alternatives considered**:

- Always save a deterministic fallback plan: rejected because it bypasses the model-mediated user communication requirement.
- Make model use optional: rejected after clarification; this would conflict with the product flow.
- Block compact handoff export when the model is down: rejected because the handoff artifact is still useful for debugging and does not modify Revit.

## Decision: Health Means Planning Readiness

**Decision**: The AI Revit sidecar health contract distinguishes process liveness from planning readiness. Planning readiness is true only when the sidecar is running, the configured Ollama endpoint responds, and the configured model such as `qwen3:8b` is available.

**Rationale**: A live FastAPI process cannot fulfill the user-communication contract when Ollama is down or the configured model is missing. Treating liveness as readiness would allow action-plan requests to begin from a known-invalid state.

**Alternatives considered**:

- Report healthy when FastAPI starts: rejected because it hides the unavailable model dependency.
- Check Ollama only during `/ai/plan-file`: rejected because operators and integrated callers need a truthful readiness gate before submitting work.

## Decision: First Native Preview Is Read-Only

**Decision**: The first Revit milestone loads a saved action plan and offers only
read-only preview, confirm, and cancel. The existing revision service is retained
as deferred code but is not exposed by the milestone UI.

**Rationale**: The immediate goal is to prove reliable native creation and audit
behavior. Removing transient edits also guarantees that executed intent matches
the saved validated plan.

**Alternatives considered**:

- Allow level/type/thickness edits: deferred until creation is manually proven.
- Allow review/ignore edits only: deferred for the same reason.
- Host the web UI in WebView2: deferred with upload, pipeline launch, and chat.

## Decision: Revit Creation Is Atomic

**Decision**: All v1 create actions execute in one Revit transaction. Any native
creation, metadata, or ledger failure rolls back the entire run.

**Rationale**: A partially created shell is ambiguous and difficult to audit.
Atomic execution gives the user a clear success/failure outcome and supports
safe retries after corrected input.

**Alternatives considered**:

- Keep successful elements and report failed actions: rejected because it leaves
  an incomplete model.
- Roll back only the failing category: rejected because categories form one
  coordinated room-shell result.

## Decision: Use Extensible Storage Plus Comments

**Decision**: Stable Revit Extensible Storage schemas hold the authoritative
structured element audit data. The built-in Comments parameter holds a concise
human-readable summary. Both representations are required for this milestone;
failure to write either one rolls back the full creation transaction.

**Rationale**: Extensible Storage preserves typed add-in-owned fields without
requiring project parameter setup. Comments keeps the main source/action link
visible in standard Revit properties.

**Alternatives considered**:

- Shared/project parameters only: rejected for the first demo because templates
  may not have the required bindings.
- Comments only: rejected because a single display string is not a reliable
  structured audit record.

## Decision: Hash Exact Plan Bytes For Execution Identity

**Decision**: Derive a lowercase SHA-256 identity from the exact bytes of the
loaded action-plan file and retain the normalized source path as descriptive
metadata only.

**Rationale**: File paths can change and timestamps are unstable. Hashing exact
bytes gives identical saved plans the same identity and revised plans a new
identity without inventing a new JSON contract field.

**Alternatives considered**:

- Use file path: rejected because moving or copying the same plan would bypass
  duplicate detection.
- Use action IDs only: rejected because IDs alone omit parameters and geometry.
- Canonicalize parsed JSON: unnecessary for this milestone and more complex than
  identifying the exact trusted artifact the user loaded.

## Decision: Store Successful Runs In Document DataStorage

**Decision**: Record successful execution identities in a dedicated Revit
`DataStorage` entity using a stable Extensible Storage ledger schema. Check the
ledger before confirmation and again immediately before transaction work.

**Rationale**: A document-level record survives element selection changes and
provides one deterministic duplicate check. Recording it in the same transaction
as element creation keeps model geometry and the success marker atomic.

**Alternatives considered**:

- Search created elements only: rejected because deleted or partially edited
  elements make duplicate detection ambiguous.
- Use only the external execution-result JSON: rejected because it may be moved,
  deleted, or belong to another Revit document.

## Decision: Project Context Remains Source Of Runtime Assumptions

**Decision**: Levels, Revit type names, creation enablement, thresholds, AI policy, and local-coordinate allowance come from `config/project_context.json` or an explicit `--project-context`.

**Rationale**: This avoids hidden hardcoding in Python, C#, or the Revit add-in. The same handoff can produce different candidate defaults when project context changes.

**Alternatives considered**:

- Hardcode Level 1/Basic Wall in the Revit add-in: faster for one demo but conflicts with the spec and future projects.
- Store defaults in the action plan only: loses source-of-truth traceability.

## Decision: Native Revit Creation Is V1 Walls/Floors/Ceilings Only

**Decision**: V1 Revit execution creates native walls, floors, and ceilings only. Review/ignore actions produce no Revit elements. Doors, windows, furniture, hosted families, and broad category expansion are later phases.

**Rationale**: Walls/floors/ceilings match the current candidate geometry and rule status. Broader family placement needs stronger semantic contracts and host/opening logic.

**Alternatives considered**:

- Add doors/windows now: tempting, but current geometry is not mature enough for hosted family placement.
- Use DirectShape for everything: easier, but does not satisfy native editable Revit element intent.
