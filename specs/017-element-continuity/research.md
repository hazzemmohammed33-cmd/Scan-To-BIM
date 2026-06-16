# Research: Element Continuity Draw Queue

## Decision: Use a reviewed draw queue as the primary workflow

**Rationale**: The user processes and reviews rooms one by one today, but the
best continuity decision needs all adjacent room evidence before drawing. A
queue lets each reviewed room become an immutable input to a final project-level
resolve-and-draw operation.

**Alternatives considered**:

- Draw each room immediately and later normalize against already-created Revit
  elements. Rejected for v1 because the result becomes order-dependent and can
  require destructive edits.
- Require the user to select multiple raw scans at once. Rejected because the
  current UI and pipeline review flow already operate on reviewed normalized
  room artifacts.

## Decision: Resolve queued proposed candidates before native Revit creation

**Rationale**: Resolving before creation avoids duplicate native elements,
preserves simple rollback behavior, and keeps the continuity engine independent
from Revit document mutation. The queue is the user-facing collection point; the
continuity artifact is the executable project-level result.

**Alternatives considered**:

- Merge already-created Revit elements after drawing. Deferred to a later spec
  because it requires delete/join policy, ledger migration, and stronger user
  recovery behavior.
- Push continuity into per-room topology. Rejected because the issue appears
  only after multiple reviewed rooms are compared in one coordinate frame.

## Decision: Persist queue entries with exact source identities

**Rationale**: A queued room must represent the reviewed file the user approved.
Recording SHA-256 identity, path, room ID, review state, coordinate status, and
matrix identity lets the queue block stale or unsafe entries before drawing.

**Alternatives considered**:

- Store only paths and reread latest file contents at draw time. Rejected
  because a changed file could bypass the review decision.
- Store full copied room artifacts inside the queue. Rejected for v1 because it
  duplicates data and makes source provenance harder to inspect.

## Decision: Introduce a queue manifest plus continuity-resolved plan artifact

**Rationale**: The queue manifest represents user intent: which reviewed rooms
are included in the final draw. The continuity-resolved plan represents the
resolver output: canonical actions, superseded actions, merge decisions, and
non-merge reasons. Separating them keeps review state distinct from geometry
resolution.

**Alternatives considered**:

- Mutate the normalized room-shell plan in place. Rejected because multi-room
  grouping needs project-level provenance.
- Store continuity decisions only in the Revit execution result. Rejected
  because continuity must be previewable before native creation.

## Decision: Require valid shared project coordinates for automatic queue drawing

**Rationale**: Proximity has meaning only after rooms share one trustworthy
coordinate frame. Missing, demo-only, inconsistent, non-finite, or stale
transforms can make unrelated room-local elements appear close.

**Alternatives considered**:

- Allow local-room coordinates with wider tolerances. Rejected because false
  merge risk is too high.
- Ask the user to manually align rooms during continuity. Rejected because the
  project context and point-cloud metadata should remain the source of truth.

## Decision: Use category-specific compatibility, not proximity alone

**Rationale**: Columns, beams, floors, ceilings, and walls have different
identity rules. Each merge must satisfy category, level/type/role, and geometry
checks and record the measured values that allowed it.

**Alternatives considered**:

- One global distance threshold. Rejected because it cannot distinguish nearby
  distinct elements from fragmented physical elements.
- Learned or LLM merge decisions. Rejected because geometry merging is
  deterministic pipeline logic and must be repeatable.

## Decision: Center shifted beam and wall axes only when evidence strength is tied

**Rationale**: Centering is appropriate when compatible fragments have similar
evidence and drift is within tolerance. When one candidate has stronger support,
using that axis preserves the best observed geometry while still removing the
duplicate.

**Alternatives considered**:

- Always center shifted axes. Rejected because weak fragments could pull strong
  geometry away from better evidence.
- Always choose the first or longest candidate. Rejected because input order
  must not affect results.

## Decision: Make tolerance values project-visible defaults

**Rationale**: Continuity depends on small numeric thresholds for axis drift,
elevation agreement, footprint gap, section compatibility, and overlap. These
values must be visible in project context, reflected in artifacts, and
overrideable through runtime options with precedence `CLI > project context >
built-in`.

**Alternatives considered**:

- Hidden constants in the Python stage. Rejected by the runtime source-of-truth
  constitution principle.
- Hardcode exact values only in the spec. Rejected because implementation needs
  runtime-reconciled defaults and fixture validation.

## Decision: Preserve hosted dependencies through canonical wall hosts

**Rationale**: Wall continuity can absorb source wall action IDs. Door/window
openings and hosted families must follow the canonical wall host when mapping
is unique, otherwise they become review-only.

**Alternatives considered**:

- Drop dependent hosted items during wall merge. Rejected because valid
  openings would be lost.
- Keep dependencies pointing at superseded wall IDs. Rejected because native
  creation executes canonical wall actions only.
