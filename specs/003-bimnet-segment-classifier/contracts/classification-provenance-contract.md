# Contract: Classification Provenance Record (T3)

## Record Shape

`SegmentClassification` must contain:

- `SegmentIndex` (int)
- `Label` (`SegmentLabel`)
- `Confidence` (float)
- `Source` (string)

## Source Values

Allowed values:
- `tier_a`
- `tier_b`

## Invariants

- Exactly one final record per processed segment.
- If `Source=tier_a`, confidence must be >= 0.75.
- If `Source=tier_b`, confidence must be 0 for final output.
- Final `Label` must stay within downstream-supported vocabulary.

## Fallback Rules

Tier-B final classification is mandatory when:
- Segment is ineligible for Tier-A (`point_count < 64`, HVAC candidate, degenerate geometry).
- Tier-A confidence is below 0.75.
- Tier-A response is missing, malformed, timed out, unavailable, or unknown class ID.
- Tier-A is disabled for run after 3 consecutive failures/timeouts.
