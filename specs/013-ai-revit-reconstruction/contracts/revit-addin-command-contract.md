# Contract: Revit Add-In Command Bridge

## Milestone Scope

The first native Revit milestone supports:

```text
Load saved action plan -> read-only preview -> confirm/cancel -> atomic creation
```

Out of scope:

- WebView2 or modeless assistant UI
- point-cloud upload or pipeline launch
- chat
- action-plan edits
- doors, windows, furniture, and hosted families

## Add-In Shape

`App : IExternalApplication` registers a `Scan to BIM` ribbon panel.

`LoadAiPlanCommand : IExternalCommand`:

- selects `*_ai_revit_action_plan.json`
- validates the saved artifact
- computes the execution identity
- shows read-only create/review/ignore counts, coordinate status, and warnings
- stores validated session state
- exposes no plan editing

`CreateFromAiPlanCommand : IExternalCommand`:

- requires an active document and loaded validated plan
- revalidates the plan and loaded file identity
- blocks an identity already recorded in the active document
- resolves all levels/types before transaction work
- asks for explicit confirmation
- recomputes the identity from the current exact file bytes and rejects a
  mismatch before starting the transaction
- repeats duplicate detection after the identity recheck
- creates all native elements in one transaction
- writes element audit entities and the execution ledger
- commits only when every operation succeeds
- writes `*_revit_execution_result.json` after commit

The first milestone uses modal native commands, so `ExternalEvent` is not
required. It becomes necessary if a later modeless WPF/WebView2 UI initiates
Revit document changes.

## Read-Only Preview

Required display:

- create wall count
- create floor count
- create ceiling count
- review and merge-warning counts
- ignore count
- rejected/validation count
- coordinate/local-placement status
- warnings

Allowed operations:

- confirm
- cancel

Forbidden operations:

- change level/type/thickness
- change action to review/ignore
- execute transient or unsaved state

## Preflight Contract

Creation must fail before transaction start when:

- no active document
- no saved loaded plan
- action-plan schema or confirmation contract is invalid
- loaded file bytes no longer match the session identity
- coordinate policy forbids placement
- create geometry or projection data is invalid
- any required level or type cannot be resolved
- an identical successful execution identity exists in the active document
- Extensible Storage schemas cannot be resolved or created

## Execution Identity

```text
algorithm: SHA-256
input: exact bytes of the loaded action-plan file
encoding: lowercase hexadecimal digest
```

The source path is descriptive metadata, not identity input.

The add-in checks the active document execution ledger:

- once before confirmation
- once immediately before creation, after recomputing and matching the current
  exact-file-byte identity against the loaded identity

A matching successful identity blocks execution with a clear duplicate-run
message. An identity mismatch blocks execution with a stale-plan message and
requires the user to load the plan again.

## Atomic Transaction Contract

All executable create actions run in one Revit `Transaction`.

Within the transaction:

1. Create each native wall, floor, and ceiling.
2. Attach Extensible Storage to every created element.
3. Write the required concise Comments summary to every created element.
4. Record the successful run in document-level `DataStorage`.
5. Commit.

Missing/read-only Comments, a rejected Comments value, or any other creation,
metadata, or ledger exception must roll back the entire transaction. No created
element and no successful ledger entry may remain.

`review`, `ignore`, and advisory `merge_wall_fragments` actions create no
elements and are represented in preview/result summaries. They are not
individual transaction failures.

## Native Element Mapping

- `create_wall`: projected centerline, level, wall type, height, base offset
- `create_floor`: projected horizontal profile, level, floor type
- `create_ceiling`: projected horizontal profile, level, ceiling type

The add-in must not substitute hidden default levels or types. The following
v1 demo aliases are explicit contract values and resolve to the active
document's default compatible type:

- `Basic Wall` -> default basic wall type
- `Generic Floor` -> default floor type
- `Generic Ceiling` -> default ceiling type

All other type values require an exact case-insensitive project type match.

## Element Metadata Contract

Authoritative Extensible Storage fields:

- schema version
- execution identity
- source action-plan path
- action ID
- action type
- candidate ID
- source segment IDs
- confidence
- reason

The `confidence` field is stored as invariant decimal text. Confidence is a
dimensionless audit value, and text avoids Revit 2024's measured-unit
requirements for Extensible Storage `double` fields.

Comments summary includes:

- action ID/type
- candidate ID
- source IDs
- confidence
- execution identity prefix

Stable schema identities:

- element audit schema: `ScanToBimElementAuditV2`,
  `efc17d67-574d-4a1d-96fe-5262c9088edc`
- execution ledger schema: `ScanToBimExecutionLedgerV1`,
  `a8adab56-31dc-41e2-bf47-e81f35cc54f4`

These GUIDs are declared once in source and documented in the canonical
architecture.

## Document Execution Ledger

Use a dedicated Revit `DataStorage` entity with a stable Extensible Storage
schema.

Each successful record contains:

- execution identity
- source action-plan path
- UTC completion timestamp
- created element IDs
- action IDs

The record is written in the same transaction as element creation. Failed or
cancelled runs must not create a successful ledger record.

## Execution Result

Required envelope:

```json
{
  "schema_version": "1.0",
  "artifact_type": "revit_execution_result",
  "source_action_plan": "room_ai_revit_action_plan.json",
  "execution_identity": "sha256-hex",
  "confirmed_by_user": true,
  "transaction_status": "rolled_back",
  "created_elements": [],
  "skipped_actions": [],
  "failed_actions": [
    {
      "action_id": "action_0003",
      "code": "comments_write_failed",
      "reason": "Built-in Comments parameter is read-only."
    }
  ],
  "warnings": []
}
```

Each failed-action entry requires `action_id`, `code`, and `reason`. Use the
reserved action ID `$run` for transaction-level failures that cannot be assigned
to one create action.

The result is written after a successful commit or after rollback with
`transaction_status: rolled_back`. Failure to write the external JSON after a
successful Revit commit must be reported separately and must not claim that the
model transaction rolled back.

## Manual Smoke Checklist

1. Load Office_1 and verify 3 walls, 1 floor, 1 ceiling, 2 review groups,
   1 ignored action, 0 rejected actions, and the merge advisory warning.
2. Cancel and verify no elements or successful ledger record exist.
3. Confirm and verify 5 native elements are committed.
4. Inspect Extensible Storage and Comments on created elements.
5. Verify the execution result contains identity and committed status.
6. Modify the loaded plan before confirming and verify the immediate
   pre-transaction rehash blocks execution.
7. Execute the same unchanged plan again and verify it is blocked before
   transaction.
8. Inject a required Comments failure after at least one creation attempt and
   verify the entire run rolls back with a structured failed-action entry.
