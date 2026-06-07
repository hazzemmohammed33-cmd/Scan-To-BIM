# Data Model: Context-Aware AI Revit Reconstruction

## Pipeline Handoff

Raw/compatibility artifact used by IFC and earlier handoff paths.

Key fields:

- `schema_version`
- `artifact_type`
- source segment identifiers
- labels/categories
- bounds/dimensions/confidence
- skipped segments

Validation:

- Must be valid JSON.
- Durable handoff files must include `schema_version`.
- Not the preferred input for AI/Revit v1; use compact AI review handoff.

## Project Context

Project-specific rules loaded by the converter.

Fields:

- `project_name`
- `units`
- `target_tool`
- `levels[]`: name and elevation
- `default_level`
- `category_rules`: creation enablement, thresholds, default types
- `ai_policy`: merge/inference/confirmation flags
- `coordinates`: coordinate system, transform status, local placement permission

Validation:

- Missing or invalid context must fail fast or use explicit demo defaults with visible warnings.
- Units must match or be normalized before candidate generation.
- Default level must resolve to a configured level.

## Revit Candidate

Compact, project-aware candidate emitted in `*_ai_revit_review.json`.

Fields:

- `id`
- `source_ids`
- `segment_id`
- `category`
- `rule_status`
- `confidence`
- `revit`: target category, type, level, base offset, confirmation flag
- `geometry_for_revit`: wall centerline or floor/ceiling profile intent
- `evidence`: source bounds, dimensions, labels, provenance, warnings
- `inference`: inferred geometry and merge policy flags

Validation:

- Source IDs must refer to known segment IDs.
- Strong candidates must include executable geometry intent.
- Review/fragment candidates must not be silently promoted to final geometry.

## AI Decision Plan

Model-authored response from local Ollama/Qwen. This is not saved as the trusted
Revit execution artifact unless explicitly captured for debug.

Fields:

- `message_to_user`
- `needs_user_confirmation`: must be `true`
- `actions[]`

Decision action fields:

- `action`: `create_wall`, `create_floor`, `create_ceiling`, `merge_wall_fragments`, `ignore`, `review`
- `source_ids`
- `confidence`
- `reason`

Forbidden fields:

- Revit metadata
- geometry payloads
- projection data
- centerlines
- profile bounds
- arbitrary nested execution parameters

Validation:

- Unknown actions rejected.
- Unknown source IDs rejected.
- `needs_user_confirmation` must be `true`.
- Model output must be valid JSON matching the decision-only schema.
- Model-authored execution fields must be ignored or rejected before hydration.

## Planning Readiness

Runtime state exposed by the local AI Revit sidecar.

Fields:

- `status`: `ok` or `not_ready`
- `sidecar_live`
- `ollama_reachable`
- `configured_model`
- `model_available`
- `detail`

Validation:

- `status=ok` requires all readiness booleans to be true.
- A live sidecar with unreachable Ollama or missing configured model is not ready.
- Action-plan generation must fail before output when readiness is not `ok`.

## AI Review Plan / Revit Action Plan

Saved artifact: `*_ai_revit_action_plan.json`.

Producer: Python sidecar after validating a local-model `AI Decision Plan` and
hydrating deterministic parameters from `*_ai_revit_review.json`.

Fields:

- `schema_version`
- `artifact_type`: `ai_revit_action_plan`
- `message_to_user`
- `needs_user_confirmation`: must be `true`
- `actions[]`

Action fields:

- `action`: `create_wall`, `create_floor`, `create_ceiling`, `merge_wall_fragments`, `ignore`, `review`
- `source_ids`
- `confidence`
- `reason`
- `parameters`: deterministic Revit metadata, geometry, projection policy for create actions

Validation:

- Unknown actions rejected.
- Unknown source IDs rejected.
- Duplicate source IDs across actions resolved or rejected before execution.
- Strong v1 candidates become deterministic create actions.
- Create-action parameters must come from compact review candidates, not from local AI output.
- If local model is unavailable, empty, truncated, malformed, or decision-invalid, no trusted action plan is saved.
- The compact review handoff remains the deterministic fallback deliverable when interactive planning is unavailable.

## Revised Action Plan (Deferred)

The first native Revit milestone does not edit plans. Level, type, thickness,
review, and ignore corrections remain a later workflow that must save and
revalidate a new action-plan artifact before execution.

Validation for the current milestone:

- The loaded saved action plan is immutable in the UI.
- No transient UI state may alter execution parameters.
- The user may only confirm or cancel.

## Projection Intent

Execution instruction attached to create actions.

Wall projection:

- `mode`: `project_centerline_to_wall_base_plane`
- `plane`: vertical wall plane from centerline and Z axis
- source geometry: axis-aligned segment box centerline

Floor/ceiling projection:

- `mode`: `project_profile_to_horizontal_plane`
- `plane_elevation_m`
- source geometry: axis-aligned segment box profile bounds

Validation:

- Projection applies only to create actions.
- Projection must not be applied to review-required or ignore actions.
- Original source bounds remain available for audit.

## Execution Preview

Dry-run artifact: `*_revit_execution_preview.json`.

Fields:

- `schema_version`
- `artifact_type`: `revit_execution_preview`
- `source_action_plan`
- `needs_user_confirmation`
- counts: would create, review, ignore, rejected
- `projected_actions[]`
- `warnings[]`
- `rejections[]`

State transitions:

1. Load action plan.
2. Validate schema and source uniqueness.
3. Project create geometry.
4. Emit preview without touching Revit.

## Execution Result

Future Revit artifact: `*_revit_execution_result.json`.

Fields:

- `schema_version`
- `artifact_type`: `revit_execution_result`
- `source_action_plan`
- `execution_identity`: SHA-256 digest of the exact loaded plan bytes
- `confirmed_by_user`
- `transaction_status`: `committed` or `rolled_back`
- `created_elements[]`: action ID/source IDs/Revit element ID/category/type/level
- `skipped_actions[]`
- `failed_actions[]`: structured entries containing `action_id`, `code`, and
  `reason`; use reserved action ID `$run` for transaction-level failures
- `warnings[]`

State transitions:

1. Preview accepted by user.
2. Stable execution identity is checked against the active document ledger.
3. Revit transaction starts.
4. All native elements are created.
5. Element audit metadata and the successful-run ledger record are written.
6. Transaction commits only if every create and metadata operation succeeds;
   otherwise the entire run rolls back.
7. External result JSON is written after commit.

## Action-Plan Execution Identity

Fields:

- `algorithm`: `SHA-256`
- `digest`: lowercase hexadecimal hash of the exact action-plan file bytes
- `source_action_plan`: normalized descriptive path

Validation:

- Identity is computed after loading the file and before confirmation.
- Identity is recomputed from the current exact file bytes immediately before
  transaction start and must match the loaded identity.
- A matching successful identity in the active document blocks execution.
- A revised file with different bytes receives a different identity.

## Revit Element Audit Entity

Stored on every created element through Extensible Storage.

Fields:

- schema version
- execution identity
- source action-plan path
- action ID
- action type
- candidate ID
- source segment IDs
- confidence
- reason

Comments summary:

- concise action ID/type, candidate ID, source IDs, confidence, and execution
  identity prefix

Validation:

- Extensible Storage write failure is a transaction failure.
- Comments is required; a missing, read-only, or rejected Comments write is a
  transaction failure.
- Structured Extensible Storage remains authoritative.

## Revit Execution Ledger

Stored in a dedicated document-level `DataStorage` entity.

Fields per successful run:

- execution identity
- source action-plan path
- UTC completion timestamp
- created element IDs
- action IDs

Validation:

- Ledger schema uses a stable GUID.
- A successful record is written in the same transaction as created elements.
- Duplicate identity blocks a new run before creation.
- Rolled-back runs leave no successful ledger entry.

## Revit Add-In Command State

Runtime state inside the add-in.

States:

- `NoPlanLoaded`
- `PlanLoaded`
- `PreviewValidated`
- `DuplicateBlocked`
- `AwaitingConfirmation`
- `Executing`
- `Completed`
- `Failed`

Validation:

- `Executing` can only follow explicit user confirmation.
- Revit document changes happen only inside manual transactions.
- The preview is read-only in the first milestone.
- `DuplicateBlocked` cannot transition to `Executing`.
- Any failure during `Executing` transitions to `Failed` after full rollback.
