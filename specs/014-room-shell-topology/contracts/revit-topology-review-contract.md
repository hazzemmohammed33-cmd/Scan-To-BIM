# Contract: Revit Topology Review And Execution

## Supported Inputs

- Legacy `ai_revit_action_plan`: existing count-only flow.
- `normalized_room_shell_plan` schema `1.0`: legacy topology compatibility.
- `normalized_room_shell_plan` schema `1.1`: transforms, generated types,
  columns, beams, consolidation, and item-scoped deferrals.

## Modal Review

The main WPF table contains only actionable inferred walls and openings. Each
row exposes a working `pending`, `approved`, or `rejected` decision and shows
provenance, host, source IDs, confidence, grouped estimates, rounded targets,
and expected realization policy.

Non-actionable diagnostics do not appear in the main table. They may appear in
a collapsed details section with no decision control.

Confirm is enabled only when all actionable items have decisions, all required
inferred closure walls are approved, the shell is valid, and no executable
opening depends on a rejected host. Cancellation changes neither artifact nor
document.

## Concise Confirmation

The final confirmation shows counts only:

- walls, floors, ceilings
- doors, windows, columns, beams
- existing/reused/generated family types
- approved raw fallback openings
- consolidations and superseded actions
- pending approvals, review-only diagnostics, rejected and deferred items
- coordinate status

Detailed warning and family-decision lists are excluded.

## Preflight

Preflight resolves:

- active Revit document and immutable approved snapshot
- canonical finite invertible transform
- required levels and shell types
- host wall keys and opening containment
- candidate symbols and readable/writable family parameters
- architectural column category `OST_Columns`, preferring
  `M_Rectangular Column`; `OST_StructuralColumns` is fallback content
- beam category `OST_StructuralFraming`
- metadata and execution ledger schemas
- consolidation uniqueness and dependency ordering

Missing required references block execution. Missing or non-resizable optional
family content marks only that item as eligible for deferred execution.

## Family Type Realization

For each door, window, column, or beam:

1. Search the category for a matching generated `ScanToBIM_*` type.
2. Search compatible loaded symbols and read Width/Height, Rough Width/Rough
   Height, or configured rectangular section parameters.
3. Use the nearest type inside tolerance when available.
4. Otherwise duplicate the nearest compatible resizable type.
5. Set rounded target dimensions on the duplicate.
6. Call `Document.Regenerate`.
7. Verify actual dimensions within 5 mm.
8. Activate and place the symbol.

Existing project types are never resized in place. Failed duplicate/parameter/
verification/activation/placement attempts leave no residue.

## Revit Creation And Transactions

Use one outer manual transaction:

1. Create floor.
2. Create complete shell walls and host-key map.
3. Execute each approved door/window in its own `SubTransaction`.
4. Execute each column in its own `SubTransaction`.
5. Execute each beam in its own `SubTransaction`.
6. For an approved opening, attempt hosted family realization first; after all
   family attempts fail, create one grouped-evidence raw opening in the same
   optional-item lifecycle.
7. Create ceiling.
8. Attach required metadata to every committed element.
9. Record the snapshot in the document ledger.
10. Commit the outer transaction.

An optional subtransaction commits only after its type and instance/fallback
are complete and valid. Otherwise it rolls back and adds a deferred action.
Any required shell, transform, metadata, ledger, or outer commit failure rolls
back the entire room.

Architectural columns are native non-structural `FamilyInstance` elements.
Beams use the transformed centerline and
`StructuralType.Beam`. Doors/windows remain hosted by completed walls.

If the execution ledger already contains the approved identity, creation asks
whether to draw another copy. No duplicate is created without that explicit
confirmation.

## Result Reporting

The result includes:

- `room_id`, plan/snapshot/transform identities
- `transaction_status`, `shell_status`
- created walls/floors/ceilings/openings/hosted families/columns/beams
- approved, rejected, deferred, and failed actions
- original, rounded, and actual dimensions
- selected/reused/duplicated family and type
- match score and raw fallback usage
- canonical and superseded action IDs
- merged source IDs and consolidation rule/tolerance

Expected required success: `closed_host_ready`.
Expected blocked review: `review_required_incomplete_shell`.
Expected optional failure: committed shell plus item in `deferred_actions`.

## Metadata

Created elements retain:

- room, action, canonical action, and superseded action IDs
- all source IDs
- host key and provenance
- approval state
- normalized plan, snapshot, and transform identities
- family/type realization
- original, rounded, and actual dimensions
- consolidation reason where applicable

Schema `1.0` normalized elements continue using `ScanToBimElementAuditV3`
(`3f3f5974-a2f4-40d8-91c9-a89e6fcb7784`). Schema `1.1` elements use
`ScanToBimElementAuditV4`
(`a60d59ea-4f01-4ff0-b290-6eb7cf6659c1`) for transform, consolidation, type
realization, and dimension audit fields. Legacy V2/V3 schemas remain read-only.
