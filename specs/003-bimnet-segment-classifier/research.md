# Research: Tier-A Segment Classification Handoff

## Decision: Use a fixed 5-second per-segment Tier-A timeout

**Rationale**: A fixed timeout makes worst-case stage behavior predictable and prevents the optional sidecar from stalling the run.

**Alternatives considered**:
- No timeout: rejected due to unbounded waits.
- 2-second timeout: rejected as too aggressive for cold/loaded local sidecar cases.
- 10-second timeout: rejected as too slow under repeated faults.

## Decision: Disable Tier-A after 3 consecutive failures/timeouts in a run

**Rationale**: This provides a simple circuit-breaker to stop repeated expensive failures while preserving full completion through Tier-B.

**Alternatives considered**:
- Never disable Tier-A: rejected due to repeated timeout cost.
- Disable after first failure: rejected as too brittle for transient startup hiccups.

## Decision: Reject unknown Tier-A class IDs and route to Tier-B

**Rationale**: Unknown IDs cannot be trusted for deterministic downstream mapping. Tier-B maintains label contract integrity.

**Alternatives considered**:
- Map unknown IDs directly to clutter: rejected because it conflates unknown-model output with intentional out-of-scope mapping.
- Emit unknown directly: rejected because downstream labels must remain in the allowed vocabulary.

## Decision: Keep preflight-path semantics asymmetric

**Rationale**: If preflight path is not configured, continue without that context (resilient default). If configured but invalid, fail fast (configuration quality gate).

**Alternatives considered**:
- Always fail when missing config: rejected because optional config should not block baseline runs.
- Auto-discover path: rejected due to hidden coupling and ambiguity.

## Decision: Tier-A eligibility requires at least 64 points and valid geometry

**Rationale**: Very small/degenerate segments produce unstable occupancy encodings and unreliable learned predictions.

**Alternatives considered**:
- 32-point minimum: rejected as too permissive.
- 128-point minimum: rejected as too restrictive for medium segments.

## Decision: Keep HVAC candidates on Tier-B and map door/window/stair to clutter

**Rationale**: T3 scope protects architectural reliability while preserving current IFC output constraints.

**Alternatives considered**:
- Send HVAC candidates through Tier-A: rejected by requirement and risk of architectural mislabeling.
- Output door/window/stair as first-class labels: rejected as out-of-scope this sprint.

## Decision: Provenance must be explicit in every classification record

**Rationale**: QA and downstream stages need deterministic evidence of which tier produced the final label and what confidence was used.

**Alternatives considered**:
- Keep implicit provenance from logs only: rejected as non-contractual and hard to validate.
