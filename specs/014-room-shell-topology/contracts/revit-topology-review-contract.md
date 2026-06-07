# Contract: Revit Topology Review And Execution

## Supported Inputs

- Legacy `ai_revit_action_plan` retains the existing count-only flow.
- `normalized_room_shell_plan` uses topology review and the rules below.

## Modal Review

The WPF review window displays:

- room and coordinate status
- dominant floor and ceiling
- closure and orthogonality status
- walls grouped by observed, normalized, extended, and inferred provenance
- openings with host wall, dimensions, evidence, and confidence
- hosted-family availability/deferred status
- validation errors and warnings

Each inferred wall and opening exposes an independent `Approve` or `Reject`
decision. Overall `Confirm` is enabled only when:

- every inferred item has a non-pending decision
- every required inferred wall is approved
- the resulting room remains a valid closed shell
- no executable opening depends on a rejected host

Cancellation modifies neither the source artifact nor the Revit document.

## Approved Execution Snapshot

The command builds an immutable snapshot from:

- exact normalized-plan bytes
- per-item approval states
- executable action IDs
- rejected action IDs
- deferred hosted-family action IDs

The snapshot identity is a deterministic SHA-256 digest. The command repeats
stale-file and duplicate-ledger checks before transaction start.

## Preflight

Preflight must resolve:

- one active Revit document
- all levels and wall/floor/ceiling types
- four shell wall hosts keyed by `host_key`
- all approved opening host references and contained rectangles
- optional hosted-family symbols and categories
- Extensible Storage and ledger schemas

Missing required references block execution. Missing optional family symbols
mark only those family actions deferred.

## Revit Creation Order

Within one transaction:

1. Create floor.
2. Create all complete shell walls and map `host_key` to Revit element IDs.
3. Create approved rectangular wall openings with
   `Document.Create.NewOpening(Wall, XYZ, XYZ)`.
4. Place available approved hosted door/window families with
   `Document.Create.NewFamilyInstance(...)`.
5. Create ceiling.
6. Attach metadata and Comments to every created element.
7. Record the approved snapshot in the document execution ledger.
8. Commit.

Any required creation, metadata, or ledger failure rolls back the full run.
Unavailable optional family content is not a transaction failure.

## Result Reporting

The execution result extends the existing envelope with:

- `room_id`
- `approved_actions[]`
- `rejected_actions[]`
- `deferred_actions[]`
- `created_openings[]`
- `created_hosted_families[]`
- `shell_status`

Expected committed shell status:

```text
closed_host_ready
```

Expected room-blocked status:

```text
review_required_incomplete_shell
```

## Metadata

Created elements additionally record:

- room ID
- host key
- provenance
- approval state where applicable
- normalized source action-plan identity
- approved execution snapshot identity

Existing source IDs, action ID/type, confidence, reason, Comments, and ledger
requirements remain mandatory.

