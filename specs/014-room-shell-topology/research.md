# Research: Room Shell Topology

## Decision: Keep Geometry Decisions Outside Revit

**Decision**: `execution/room_shell_topology.py` remains the deterministic stage
between hydrated review evidence and native Revit execution. It owns shell
normalization, host-coordinate evidence grouping, structural candidate
grouping, target dimension rounding, and action consolidation.

**Rationale**: These operations must be reproducible in preview and tests
without Revit. Revit should resolve document-specific family content and create
elements, not reinterpret scan geometry.

**Alternatives considered**:

- Let the AI decide grouping or final dimensions: rejected as probabilistic.
- Perform grouping only in the add-in: rejected because offline preview would
  disagree with native execution.

## Decision: Advance The Normalized Artifact To Schema 1.1

**Decision**: Add canonical transform, rounded target, type realization,
structural action, consolidation, and deferral fields under schema `1.1`.
Readers may accept `1.0` with safe legacy defaults; producers write `1.1`.

**Rationale**: The new fields affect cross-language execution behavior and need
an explicit compatibility boundary.

## Decision: Derive Coordinates From Point-Cloud Metadata

**Decision**: The pipeline extracts authoritative origin/orientation/scale or a
4x4 matrix from point-cloud metadata and normalizes it to a row-major 4x4
`local_to_project` matrix. The matrix must be finite, affine, non-zero scale,
and invertible. Identity is a valid configured result, not a missing result.

**Rationale**: Independently processed rooms must preserve relative position
without manual placement. One canonical matrix avoids divergent coordinate
interpretations across Python and C#.

**Alternatives considered**:

- User-entered transform: rejected for the normal workflow.
- Per-room local demo placement: retained only behind
  `allow_local_placement_for_demo`.
- Revit-only transform: rejected because preview and validation must use the
  same coordinates.

## Decision: Group Evidence Before Sizing

**Decision**: Door/window fragments are grouped by kind and host wall before
estimating span along the host, vertical height, and sill. Column fragments
group when footprints overlap or are within `0.10 m` and vertical overlap is at
least 60% of the shorter span. Beam fragments group by direction, elevation,
collinearity, proximity, and interval continuity.

**Rationale**: Semantic segments are observations, not final BIM dimensions.
Grouping prevents small frame, glass, shutter, leaf, or partial structural
fragments from becoming undersized native elements.

## Decision: Round Targets But Preserve Original Estimates

**Decision**: Preserve unrounded grouped estimates for audit. Round window
width/height and rectangular column/beam sections to `0.05 m`; round door
width/height to `0.10 m`. Matching, generated names, and parameter writes use
the rounded target.

**Rationale**: Revit type catalogs use practical nominal sizes while the scan
estimate remains essential evidence.

## Decision: Reuse, Match, Then Duplicate And Verify

**Decision**: For each category:

1. Reuse an existing `ScanToBIM_*` type with matching rounded dimensions.
2. Otherwise select the nearest compatible loaded type inside tolerance.
3. Otherwise duplicate the nearest compatible resizable type.
4. Set writable width/height or section parameters.
5. Regenerate and verify actual values within `0.005 m`.
6. Activate and place the verified symbol.

Generated names use
`ScanToBIM_<Category>_<width-mm>x<height-or-depth-mm>mm`.

**Rationale**: `FamilySymbol` represents a type and type parameter changes
affect all instances of that symbol. Duplicating before mutation protects
existing project content, while reuse avoids duplicate generated types across
rooms and reruns.

**Alternatives considered**:

- Resize an existing project type in place: rejected because existing instances
  would change.
- Always choose the closest loaded type: rejected when the mismatch is
  materially visible.
- Load arbitrary external families: rejected because the feature is local and
  project-content-aware.

Reference:
[Autodesk Revit 2024 FamilySymbol guide](https://help.autodesk.com/cloudhelp/2024/ESP/Revit-API/files/Revit_API_Developers_Guide/Revit_Geometric_Elements/Family_Instances/Revit_API_Revit_API_Developers_Guide_Revit_Geometric_Elements_Family_Instances_FamilySymbol_html.html)

## Decision: Place Native Structural Family Instances

**Decision**: Columns enumerate `OST_Columns` and
`OST_StructuralColumns`; beams enumerate `OST_StructuralFraming`. Columns use a
point/level placement compatible with `StructuralType.Column`; beams use the
transformed centerline and `StructuralType.Beam`.

**Rationale**: Revit represents structural columns and beams as
`FamilyInstance` elements distinguished by `StructuralType`.

Reference:
[Autodesk Revit 2024 family instance samples](https://help.autodesk.com/cloudhelp/2024/ENU/Revit-API/files/Revit_API_Developers_Guide/Revit_Geometric_Elements/Family_Instances/Revit_API_Revit_API_Developers_Guide_Revit_Geometric_Elements_Family_Instances_Code_Samples_html.html)

## Decision: One Approval Authorizes Ordered Opening Realization

**Decision**: Approval of one door/window candidate authorizes the ordered
attempt: existing/generated hosted type, duplicated/resized hosted type, then
one grouped-evidence raw rectangular opening. A candidate is realized at most
once.

**Rationale**: The reviewer approves the physical opening candidate, not an
implementation detail. Raw fallback remains last and uses grouped dimensions,
never one fragment's bounds.

## Decision: Isolate Optional Failures With Subtransactions

**Decision**: Use one outer transaction for the room. Required floor, shell
walls, coordinate projection, required metadata, and ledger behavior remain
atomic. Each optional door, window, column, or beam realization runs inside a
`SubTransaction`; failure rolls back that item and records a specific deferral.

**Rationale**: Revit supports subtransactions inside an active transaction.
This preserves room-level atomicity for required work while preventing one
missing or non-resizable optional family from deleting a valid shell.

**Alternatives considered**:

- Transaction per item: rejected because it weakens room-level rollback and
  produces multiple undo records.
- Catch exceptions without subtransaction rollback: rejected because partial
  type or instance changes could remain.
- Roll back the room for any optional failure: rejected by clarification.

Reference:
[Autodesk Revit 2024 transactions guide](https://help.autodesk.com/cloudhelp/2024/ENU/Revit-API/files/Revit_API_Developers_Guide/Basic_Interaction_with_Revit_Elements/Revit_API_Revit_API_Developers_Guide_Basic_Interaction_with_Revit_Elements_Transactions_html.html)

## Decision: Consolidate Actions Before Native Creation

**Decision**: Build a deterministic overlap graph within compatible category,
type, level, host, room, and structural-role partitions. Connected components
with overlap greater than the effective tolerance become one canonical action
with union geometry, source IDs, evidence, and `superseded_action_ids`.
Boundary contact alone does not create an edge.

**Rationale**: Duplicate native elements should never be created and then
destructively merged. Pre-creation consolidation is auditable and testable.

**Category rules**:

- Walls: collinear overlapping spans, same level/type/thickness/shell role.
- Floors/ceilings: same room/surface identity, elevation/type, overlapping
  equivalent profiles.
- Doors/windows: same host and kind, compatible rounded dimensions,
  substantially overlapping opening intervals.
- Columns: overlapping footprints plus compatible vertical span and section.
- Beams: compatible direction/elevation/section and overlapping collinear
  intervals.

## Decision: Keep Review Actionable And Confirmation Concise

**Decision**: The main WPF table contains only rows with a working decision.
Non-actionable diagnostics move to a collapsed details section. The final
confirmation reports category/state counts, coordinate status, generated type
count, fallback count, and consolidation count without warning text.

**Rationale**: Disabled rows look actionable but cannot affect execution, and a
large warning dump obscures the actual creation scope.

## Effective Defaults

Precedence is `CLI > project context > built-in`. Every normalized artifact
records effective values.

| Field | Default |
|---|---:|
| `closure_m` | 0.05 |
| `vertical_bound_m` | 0.02 |
| `orthogonality_deg` | 5.0 |
| `side_assignment_m` | 0.25 |
| `minimum_wall_span_m` | 0.80 |
| `opening_host_m` | 0.35 |
| `opening_corner_clearance_m` | 0.15 |
| `opening_overlap_m` | 0.05 |
| `column_grouping_distance_m` | 0.10 |
| `column_vertical_overlap_ratio` | 0.60 |
| `window_rounding_m` | 0.05 |
| `door_rounding_m` | 0.10 |
| `structural_section_rounding_m` | 0.05 |
| `beam_unobserved_depth_m` | 0.30 |
| `type_dimension_verify_m` | 0.005 |
| `element_consolidation_overlap_m` | 0.02 |

## Decision: Preserve Versioned Audit Metadata

**Decision**: Keep schema `1.0` normalized elements on
`ScanToBimElementAuditV3`. Write schema `1.1` elements through
`ScanToBimElementAuditV4`
(`a60d59ea-4f01-4ff0-b290-6eb7cf6659c1`) so transform identity,
selected/generated type, original/rounded/actual dimensions, canonical action
ID, and superseded action IDs have real fields. V2 and V3 remain readable and
immutable.
