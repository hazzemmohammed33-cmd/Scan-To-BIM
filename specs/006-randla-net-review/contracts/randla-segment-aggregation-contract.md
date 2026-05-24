# Contract: RandLA Segment Aggregation and Fallback

## Purpose

Define how per-point RandLA predictions become final segment labels in the current deterministic pipeline.

## Schema

**Schema version**: `1.1.0`

## Aggregation Inputs

- Existing `SegmentCluster` instances from region growing
- The stored reduced-cloud point-to-segment assignment map
- `RandLaScenePrediction` response
- RandLA-to-`SegmentLabel` mapping rules
- Tier-B classification result for each segment

## Aggregation Rules

1. Every segment computes its vote only from reduced-cloud points whose stored assignment maps to that segment.
2. RandLA class IDs must map into the existing downstream vocabulary before a vote can be accepted.
3. Points with missing predictions, unmappable classes, or non-finite confidences do not count as accepted semantic evidence.
4. A segment vote is accepted only when:
   - mapped coverage is high enough for that segment,
   - the winning vote is dominant enough for that segment,
   - and mean confidence is above the configured acceptance threshold.
5. If a segment vote is not accepted, Tier-B supplies the final label for that segment.

## Provenance Rules

- `source=randla` when a segment wins through accepted RandLA aggregation.
- `source=tier_b` when Tier-B supplies the final label.
- Final artifacts must retain enough summary detail to explain the accepted source or fallback reason.

## Failure Rules

- Missing worker response for the run -> Tier-B for all segments.
- Partial scene prediction coverage -> per-segment acceptance only where coverage remains sufficient; Tier-B elsewhere.
- Unassigned reduced-cloud points -> ignored for segment voting.
- Unmappable label IDs or non-finite confidences -> affected votes rejected from learned evidence and handled by fallback rules.
