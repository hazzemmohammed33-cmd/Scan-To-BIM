# Data Model: Window Anchor Completion

## Learned Window Anchor

Represents a segment with accepted or strong soft learned evidence for `Window`.

Fields:

- `segment_index`: source segment identifier
- `coverage_ratio`: learned coverage for the segment
- `winning_vote_ratio`: learned window vote share
- `mean_confidence`: learned confidence
- `extent`: segment bounding box used for adjacency and overlap checks

Validation:

- Must map to the project `Window` label.
- Must meet the current window-anchor evidence threshold policy.

## Completion Candidate Fragment

Represents a neighboring segment that is not already a direct learned window but may be the covered continuation of a window.

Fields:

- `segment_index`
- `original_label`
- `extent`
- `planarity`
- `verticality`
- `normal_z`
- `area`
- `height`
- `width`
- `sill_band_relation`

Validation:

- Must be vertical enough for a window/opening face.
- Must fit the plausible window height, width, sill, and area envelope.
- Must be adjacent to or touching a learned anchor in room coordinates.
- Must overlap the anchor vertically enough to represent the same opening extent.

## Opening Boundary Cue

Represents deterministic geometry support that the candidate is part of a window/opening continuation.

Fields:

- `anchor_segment_index`
- `candidate_segment_index`
- `bounding_box_distance_m`
- `vertical_overlap_ratio`
- `side_touch_axis`
- `geometry_reason`

Validation:

- Distance must be within the existing window-neighbor envelope.
- Vertical overlap must support the same window band.
- Cue must represent opening-boundary/offset support, not proximity alone.

## Completed Window Extent

Represents the final semantic grouping of a direct window anchor and one or more completed fragments.

Fields:

- `anchor_segment_index`
- `completed_segment_indexes`
- `member_segment_indexes`
- `completion_reason`

Validation:

- Must not merge separate windows into one excessive extent.
- Must not include floor, ceiling, structural, or door-like candidates.

## Completion Provenance

Represents reviewable output fields explaining why a candidate became a window.

Fields:

- `source`
- `fusion_outcome`
- `geometry_plausibility_status`
- `fallback_reason`
- `evidence_summary`
- learned evidence fields inherited from the anchor or candidate vote where available

Validation:

- Must identify completion separately from direct learned authority.
- Must preserve existing learned/fallback provenance when no completion occurs.
