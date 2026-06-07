# Research: Room Shell Topology

## Decision: Normalize Between Hydration And Revit Execution

**Decision**: Add a deterministic topology step after the AI decision bridge has
hydrated trusted action parameters and before dry-run/native Revit execution.

**Rationale**: The action plan already contains source IDs, levels, types, and
observed geometry. Shell closure and opening projection are repeatable geometry
operations and must not be delegated to the language model or improvised in
Revit.

**Alternatives considered**:

- Normalize in the AI model: rejected because executable geometry would become
  probabilistic.
- Normalize only in Revit: rejected because preview and automated testing would
  require Revit.
- Change upstream segmentation to emit complete walls: useful later, but does
  not solve occlusion and opening semantics at the room topology layer.

## Decision: Emit A Separate Normalized Artifact

**Decision**: Write `*_normalized_room_shell_plan.json` with
`artifact_type: normalized_room_shell_plan` and `schema_version: 1.0`.

**Rationale**: Keeping observed action plans immutable preserves auditability,
allows before/after comparison, and gives the add-in an explicit compatibility
boundary.

**Alternatives considered**:

- Overwrite the AI action plan: rejected because observed and normalized intent
  would be conflated.
- Store topology only in UI state: rejected because the result would not be
  reproducible or independently testable.

## Decision: Use A Supported Four-Side Footprint

**Decision**: For v1, derive one orthogonal four-sided footprint from compatible
floor/ceiling overlap, then score wall support for each side.

**Rationale**: The Office_1 failure is a room-shell topology problem, not a
general polygon reconstruction problem. A constrained footprint is easier to
validate for closure, corners, host containment, and unsupported inference.

**Alternatives considered**:

- Convex hull of all geometry: rejected because clutter and open doors distort
  the enclosure.
- Arbitrary polygon fitting: deferred because it materially expands ambiguity,
  topology, and UI complexity.
- Largest wall extents only: rejected because a hidden wall side cannot be
  recovered reliably.

## Decision: Preserve Evidence And Executable Geometry Separately

**Decision**: Every normalized wall/opening retains source IDs and observed
geometry while carrying separate executable geometry and provenance flags.

**Rationale**: Full-height and corner-to-corner geometry intentionally differs
from visible scan fragments. Reviewers must see what was observed versus
normalized, extended, or inferred.

**Alternatives considered**:

- Replace observed bounds: rejected because it erases audit evidence.
- Store only a textual reason: rejected because geometric comparison is needed
  for validation and preview.

## Decision: Approval Is Per Inferred Item

**Decision**: Each inferred wall and inferred opening has its own
`approval_state`: `pending`, `approved`, or `rejected`. Overall confirmation
cannot approve a pending item.

**Rationale**: A single confirmation checkbox cannot safely authorize multiple
independent geometric inferences.

**Alternatives considered**:

- Overall plan approval: rejected during clarification.
- Never execute inferred geometry: rejected because closing heavily occluded
  but well-supported rooms is a core goal.

## Decision: Required Wall Rejection Blocks Only Its Room

**Decision**: A rejected or pending inferred wall needed for closure makes that
room non-executable. It does not stop other room artifacts or upstream pipeline
work.

**Rationale**: Executing three sides of a four-side room recreates the original
bad state. Room-level isolation preserves safety without turning one review
decision into a global pipeline failure.

**Alternatives considered**:

- Execute approved fragments: rejected during clarification because the shell
  would remain incomplete.
- Stop the full pipeline: rejected because unrelated work is independent.

## Decision: Use A Modal WPF Review Window

**Decision**: Use a modal WPF window opened by the existing external command to
show topology items and collect independent approvals.

**Rationale**: The existing `TaskDialog` supports count-level confirmation but
not a reviewable list with provenance and per-item decisions. Modal WPF keeps
the command on Revit's supported main-thread flow and avoids modeless
`ExternalEvent` complexity.

**Alternatives considered**:

- Multiple sequential TaskDialogs: rejected because context and comparison
  become poor as item count grows.
- Modeless dockable panel: deferred; it would require `ExternalEvent` for later
  document changes and adds lifecycle complexity.
- WebView2: outside the local native v1 scope.

## Decision: Use Revit Rectangular Wall Openings

**Decision**: Create approved wall openings with Revit 2024
`Document.Create.NewOpening(Wall, XYZ, XYZ)`.

**Rationale**: Autodesk documents this overload for rectangular openings in
straight or arc walls. V1 opening candidates are rectangular and include host,
horizontal interval, base/sill, height, and corner coordinates.

**Alternatives considered**:

- Split walls around openings: rejected because it weakens host continuity and
  complicates joins and metadata.
- Edit wall profiles: deferred for non-rectangular openings.
- Require a family to cut the wall: rejected because opening execution must
  remain independent from family availability.

Reference:
[Autodesk Revit 2024 Opening guide](https://help.autodesk.com/cloudhelp/2024/PTB/Revit-API/files/Revit_API_Developers_Guide/Revit_Geometric_Elements/Walls_Floors_Ceilings_Roofs_and_Openings/Revit_API_Revit_API_Developers_Guide_Revit_Geometric_Elements_Walls_Floors_Ceilings_Roofs_and_Openings_Opening_html.html)

## Decision: Separate Opening And Hosted Family Actions

**Decision**: An approved opening may execute without a suitable family.
Door/window family placement is a dependent optional action requiring a loaded,
active category-compatible `FamilySymbol`.

**Rationale**: Autodesk's hosted family creation requires an appropriate symbol
and host. Missing project content should not invalidate otherwise correct shell
geometry.

**Alternatives considered**:

- Block both actions: rejected during clarification.
- Automatically load an arbitrary family: rejected because project family
  content and type selection are outside v1.
- Place an unhosted placeholder: rejected because it misrepresents Revit
  semantics.

References:
[Autodesk Revit 2024 family guide](https://help.autodesk.com/cloudhelp/2024/ENU/Revit-API/files/Revit_API_Developers_Guide/Revit_Geometric_Elements/Family_Instances/Revit_API_Revit_API_Developers_Guide_Revit_Geometric_Elements_Family_Instances_Family_html.html)
and
[Autodesk hosted door sample](https://help.autodesk.com/cloudhelp/2024/ENU/Revit-API/files/Revit_API_Developers_Guide/Revit_Geometric_Elements/Family_Instances/Revit_API_Revit_API_Developers_Guide_Revit_Geometric_Elements_Family_Instances_Code_Samples_html.html).

## Decision: Keep One Atomic Room Transaction

**Decision**: Create the approved floor, walls, openings, available hosted
families, ceiling, metadata, and execution ledger in one transaction.

**Rationale**: Shell elements and hosted modifications form one coordinated
room result. Required failures must not leave partial room geometry.

**Alternatives considered**:

- Transaction per element: rejected because partial residue would be likely.
- Separate opening transaction: rejected because an opening failure would leave
  a shell that does not match the approved execution snapshot.

## Decision: Make Effective Tolerances Explicit

**Decision**: The normalized artifact records effective metric tolerances for
closure, orthogonality, host association, minimum wall span, opening corner
clearance, and opening overlap.

**Rationale**: These values materially change geometry. Recording effective
values satisfies runtime source-of-truth requirements and makes smoke output
reproducible.

**Alternatives considered**:

- Hidden constants: rejected because documentation and runtime could drift.
- Revit project units as topology defaults: rejected because JSON geometry is
  explicitly metric and Revit internal feet are only an execution detail.

