# Data Model: Tier-A Segment Classification Handoff

## Segment Classification Routing Context

Per-run state used by `SegmentClassificationStage`.

Fields:
- `sidecar_available` (bool): runtime sidecar readiness state.
- `tier_a_confidence_threshold` (float): acceptance threshold, default `0.75`.
- `tier_a_timeout_seconds` (int): per-segment timeout, fixed `5`.
- `tier_a_consecutive_failures` (int): increments on timeout/failure.
- `tier_a_disabled_for_run` (bool): set true after 3 consecutive failures/timeouts.
- `preflight_context_enabled` (bool): true when configured preflight artifact path is provided and valid.

Validation:
- `tier_a_confidence_threshold` must be in `[0,1]`.
- `tier_a_timeout_seconds` must be `5` for T3.
- `tier_a_disabled_for_run` becomes true when `tier_a_consecutive_failures >= 3`.

## Tier-A Eligibility Snapshot

Per-segment derived eligibility before sidecar call.

Fields:
- `segment_index` (int)
- `point_count` (int)
- `is_hvac_candidate` (bool)
- `has_degenerate_bounds` (bool)
- `eligible_for_tier_a` (bool)
- `ineligibility_reason` (string)

Validation:
- `eligible_for_tier_a` is false when `point_count < 64`.
- `eligible_for_tier_a` is false for HVAC candidates.
- `eligible_for_tier_a` is false for degenerate/invalid geometry.

## Tier-A Prediction

Response candidate from sidecar before mapping.

Fields:
- `segment_id` (int)
- `label_id` (int)
- `confidence` (float)

Validation:
- Missing/malformed response is a Tier-A failure.
- `confidence < 0.75` forces Tier-B fallback.
- Unknown `label_id` forces Tier-B fallback.
- Door/window/stair mapped outputs are treated as `Clutter` for this sprint.

## Final Segment Classification Record

Final output record emitted by classification stage.

Fields:
- `segment_index` (int)
- `label` (`SegmentLabel`)
- `confidence` (float)
- `source` (string): canonical values `tier_a` or `tier_b`

Validation:
- Exactly one final record per input segment.
- `source=tier_a` requires accepted Tier-A prediction and `confidence >= 0.75`.
- `source=tier_b` requires `confidence=0` when Tier-B produced final label.
- `label` must be in supported downstream vocabulary.

## Preflight Artifact Path Policy

Config-level behavior applied before classification.

Rules:
- If path is configured and file is missing/unreadable/invalid: fail fast.
- If path is not configured: continue without preflight artifact context.
