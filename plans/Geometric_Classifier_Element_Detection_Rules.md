# Geometric Classifier Element Detection Rules

## Purpose

This document summarizes the current rules used by the geometric classifier to
detect and label architectural and MEP-like elements from segmented point-cloud
features.

The implementation source of truth is:

- `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `PointCloudEngine/Classification/RandLaGeometryPlausibility.cs`
- `config/tier_b_thresholds.yaml`
- `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`

The classifier works on segment-level PCA and bounding-box features after region
growing. It does not directly classify raw points as standalone BIM elements.
Each segment is evaluated using normals, planarity, linearity, size, area,
scene-derived floor and ceiling Z bands, RGB statistics, and nearby structural
context.

## Important Vocabulary

The active geometric output vocabulary is not only `Wall`, `Door`, and
`Window`.

- `FinishSurface`: a confident visible vertical wall/finish surface.
- `FinishSurfaceCandidate`: a recovered or partial visible finish/wall-like
  surface.
- `Floor`: a confident floor surface.
- `FloorCandidate`: a recovered or partial floor fragment.
- `Ceiling`: a confident ceiling surface.
- `CeilingCandidate`: a recovered or partial ceiling fragment.
- `Door`: a deterministic door/opening panel candidate.
- `Window`: a deterministic window or window-fragment candidate.
- `HvacCandidate`: duct/pipe-scale geometry that still needs a later MEP fit
  stage.
- `ReviewRequired`: plausible target-category evidence that is incomplete or
  conflicting.
- `Clutter`: unsupported geometry, furniture-like rejects, generic residuals,
  or review candidates suppressed outside architectural Z bands.

`Wall`, `Beam`, and `Column` still exist in the shared label enum and in model
fusion, but the active Tier-B geometric classifier primarily emits visible
finish surfaces rather than final structural wall/beam/column BIM claims.

## Base Measurements Used By The Rules

For every segment, the classifier expects these features:

- PCA normal, especially `abs(normal_z)`.
- Planarity, linearity, sphericity, and AABB aspect ratio.
- Axis-aligned extents: `size_x`, `size_y`, `size_z`.
- Area in square meters.
- Centroid and min/max coordinates.
- Point count.
- Optional RGB statistics: average RGB, RGB standard deviation, RGB range, and
  color contrast.
- Scene-derived floor and ceiling Z bands from scan-quality preflight.

Orientation conventions:

- Horizontal surfaces usually require `abs(normal_z) >= 0.85` for confident
  floor/ceiling labels.
- Vertical surfaces usually require `abs(normal_z) <= 0.20` for confident
  finish surfaces.
- Recovery rules are looser and may allow `abs(normal_z) <= 0.35` for vertical
  finish/opening evidence or `abs(normal_z) >= 0.65` for horizontal fragments.

## Global Classification Order

The geometric classifier evaluates rules in a fixed order. Earlier rules win.

1. Confident `Floor`.
2. Mixed-orientation ceiling blocking.
3. Confident `Ceiling`.
4. Recovered `FloorCandidate`.
5. Early beam-like visible finish candidate.
6. Boundary-supported or recovered `CeilingCandidate`.
7. Small horizontal floor/ceiling fragments.
8. Door-panel boundary review and door promotion.
9. Door/window opening review.
10. Window neighbor promotion.
11. Strong-color window surface promotion.
12. Column-like context.
13. Confident and partial `FinishSurface` rules.
14. Wall/finish fragment recovery rules.
15. Post-beam and connected finish recovery.
16. Horizontal finish above opening.
17. Beam-like context.
18. Horizontal non-floor/non-ceiling rejection.
19. Low or flat furniture-like rejection from HVAC.
20. `HvacCandidate`.
21. Fallback to `Clutter`.

After the per-segment pass, window instance consolidation groups nearby
window-like fragments so one physical window has one primary `Window` and
optional `secondary_fragment` windows sharing the same `window_instance_id`.

## Floor Rules

A segment becomes `Floor` when all of these pass:

- Its centroid Z is inside the detected floor band.
- It is horizontal: `abs(normal_z) > 0.85`.
- It is planar: `planarity > 0.40`.
- It has enough area: `area > 4.0 m2`.

A segment becomes `FloorCandidate` when it is floor-band-adjacent and smaller
or weaker:

- Centroid Z is within the floor band plus tolerance.
- Horizontal recovery normal passes, default `abs(normal_z) >= 0.65`.
- Recovery planarity passes, default `planarity >= 0.20`.
- Recovery area passes, default `area >= 1.0 m2`.

Small horizontal floor fragments can also become `FloorCandidate` when they are
near the floor Z band and meet the horizontal review planarity threshold.

## Ceiling Rules

A segment becomes `Ceiling` when all of these pass:

- Its centroid Z is inside the detected ceiling band.
- It is horizontal: `abs(normal_z) > 0.85`.
- It is planar: `planarity > 0.40`.
- It has enough area: `area > 4.0 m2`.
- It is not vertical or mixed wall/ceiling geometry.

A segment becomes `CeilingCandidate` when one of these recovery paths passes:

- Near-ceiling horizontal fragment:
  - Centroid Z is within ceiling band plus tolerance.
  - `abs(normal_z) >= 0.65`.
  - `planarity >= 0.20`.
  - `area >= 1.0 m2`.
- Boundary-supported ceiling span:
  - Top reaches near the ceiling band.
  - Horizontal enough.
  - Area is at least `4.0 m2`.
  - Either footprint coverage is at least `0.45` or room-boundary support is
    present within `0.45 m`.

Ceiling rejection guards:

- Vertical or near-vertical segments cannot become ceiling candidates.
- Mixed full-height ceiling/wall shells are blocked when they have large
  vertical depth, poor ceiling-band purity, and room-scale footprint.
- Tiny overhead fixtures are rejected as `Clutter` when area is at most
  `0.4 m2` and footprint coverage is at most `0.08`.

## Finish Surface And Wall-Like Rules

The active geometric classifier treats visible wall faces as finish surfaces.

A segment becomes `FinishSurface` when:

- It is vertical: `abs(normal_z) < 0.20`.
- It is planar: `planarity > 0.50`.
- It is tall enough: `size_z > 1.5 m`.

A segment becomes `FinishSurfaceCandidate` when it is wall-like but weaker:

- Partial vertical finish:
  - `abs(normal_z) < 0.20`.
  - `planarity > 0.50`.
  - `size_z >= 0.6 m`.
- Structural recovery finish:
  - `abs(normal_z) <= 0.35`.
  - `planarity >= 0.25`.
  - `size_z >= 1.0 m`.
  - `area >= 1.5 m2`.
- Aligned wall fragment:
  - `abs(normal_z) <= 0.35`.
  - `planarity >= 0.20`.
  - `size_z >= 0.6 m`.
  - `area >= 0.35 m2`.
  - It lies within `0.18 m` of a known finish/wall plane with overlap.
- Wall-line fragment:
  - `abs(normal_z) <= 0.35`.
  - `size_z >= 0.75 m`.
  - `area >= 0.5 m2`.
  - Horizontal thickness <= `0.35 m`.
  - Long horizontal extent >= `0.9 m`.
  - It has room-boundary support within `0.45 m` or is aligned to a known
    finish plane.

Coplanar assembly support:

- Wall/finish fragments are grouped when their dominant plane axis matches,
  plane distance is at most `0.25 m`, and major/vertical ranges overlap within
  `0.45 m`.
- An assembly is valid when aggregate area is at least `4.0 m2` and it has at
  least 2 supporting segments.
- Isolated small wall-like fragments are rejected or reviewed when area is at
  most `1.0 m2`, height is at most `1.2 m`, and they lack boundary/assembly
  support.

Small coplanar finish patches:

- Must be vertical-ish: `abs(normal_z) <= 0.35`.
- Height >= `0.45 m`.
- Area >= `0.05 m2`.
- Thickness <= `0.12 m`.
- Must align to an existing finish plane within `0.18 m`.
- If floor-adjacent, top must reach at least `1.0 m` above the floor band to
  avoid promoting low furniture/table strips.

Connected finish recovery:

- Connected finish fragments must join nearby finish support within `0.30 m`.
- Aggregate connected area must reach `4.0 m2`.
- Horizontal finish fragments must be above `1.55 m` from the floor, below the
  ceiling band, and have minimum long/middle extents.
- Vertical strips must reach at least `1.0 m` above the floor and be thin enough
  to look like a finish surface rather than furniture.

## Door Rules

Door detection is geometry plus color/depth/context evidence. A door is not
accepted just because it is vertical.

Door-panel boundary route:

- RGB evidence must be available.
- Color/depth evidence must pass:
  - color contrast >= `25`, or
  - color delta >= `20`, or
  - RGB standard deviation >= `18`, or
  - RGB range >= `70`, or
  - strong cool/dark glass-like color.
- It must be door-panel-like:
  - `abs(normal_z) <= 0.35`.
  - height >= `1.4 m` for panel-likeness.
  - final door boundary route requires height >= `1.7 m`.
  - width >= `0.60 m`.
  - width <= `1.4 m` for panel boundary route.
  - thickness <= `0.35 m`.
  - bottom gap from floor band <= `0.20 m`.
- It must have room-boundary support or nearby finish-plane support.

Opening route:

- RGB evidence must be available.
- The segment must be a vertical wall-associated surface:
  - `abs(normal_z) <= 0.35`.
  - vertical height >= `0.4 m`.
- It must be within `0.15 m` of a known finish/wall plane.
- Door promotion requires:
  - height >= `1.7 m`.
  - width >= `0.60 m`.
  - width <= `2.4 m`.
  - bottom near floor: z above floor <= `0.40 m`.
  - color, RGB texture, or plane-offset evidence.

If integrated RandLA evidence is available, a geometry-only door is downgraded
to `ReviewRequired` unless the model also supports `Door`.

## Window Rules

Window detection uses vertical opening geometry, finish/wall association,
plausible dimensions, RGB/glass/frame evidence, and optional offset from the
wall plane.

Direct opening route:

- RGB evidence must be available.
- The segment must be vertical and wall-associated:
  - `abs(normal_z) <= 0.35`.
  - within `0.15 m` of a known finish/wall plane.
- Plausible dimensions:
  - height >= `0.4 m`.
  - height <= `2.0 m`, or up to `2.4 m` only with strong color evidence.
  - width >= `0.5 m`.
  - width <= `3.0 m`.
  - area <= `5.0 m2`.
  - sill/bottom above floor > `0.4 m`.
  - sill/bottom above floor <= `1.25 m`.
- Strong window evidence requires one or more of:
  - RGB standard deviation >= `18`.
  - RGB range >= `70`.
  - color contrast >= `35`.
  - cool/dark glass-like color.
- Direct color-based `Window` also requires surface shape:
  - planarity >= `0.50`.
  - linearity <= `0.50`.

Strong-color vertical surface route:

- `abs(normal_z) <= 0.35`.
- height from `0.4 m` to `2.4 m`.
- width from `0.5 m` to `3.0 m`.
- thickness <= `0.22 m`.
- sill/bottom above floor is between `0.4 m` and `1.25 m`.
- It has window color/surface evidence.
- Generic area cap is `5.0 m2`; strong average glass color can extend area up
  to `7.0 m2`.
- Strong average glass color means average luminance <= `130`, blue shift >=
  `8`, or average color contrast >= `35`.
- Cool/dark glass-like color means luminance <= `95` or blue is at least `8`
  greater than red or green.

Window-neighbor promotion:

- Candidate has RGB.
- Point count >= `24`.
- height >= `0.25 m`.
- width >= `0.40 m`.
- area >= `0.50 m2`.
- area <= `5.0 m2`.
- height <= `2.75 m`.
- width <= `3.75 m`.
- bottom is above the minimum sill guard.
- It has local color evidence or frame-like shape.
- It is near a window anchor within `0.25 m` and overlaps vertically.

Window anchor candidate:

- Has RGB and `abs(normal_z) <= 0.35`.
- height between `0.4 m` and `2.0 m`.
- width between `0.5 m` and `3.0 m`.
- area <= `5.0 m2`.
- sill/bottom above floor is between `0.4 m` and `1.25 m`.
- It is associated with a nearby wall plane.
- It has color contrast, RGB standard deviation, RGB range, or cool/dark
  glass-like color.

Window instance consolidation:

- Nearby candidates are grouped when bounding-box distance <= `0.35 m` and
  vertical ranges overlap or touch.
- The best group is selected by score.
- At most one primary `Window` is emitted per physical window instance.
- Nearby fragments can become `secondary_fragment` windows when they are close,
  skinny, glass-colored/texture-supported, or small enough:
  - secondary fragment point count can be up to `200`.
  - small secondary fragment distance <= `0.15 m`.
  - small secondary fragment `abs(normal_z) <= 0.45`.
- Out-of-selected-group window candidates are demoted to
  `FinishSurfaceCandidate`.

Integrated model fusion changes window behavior:

- RandLA `Window` evidence has priority over wall-like geometry.
- Geometry-only window fragments are kept only when near learned window
  evidence; isolated geometry-only windows become `Clutter`.
- Wall-like or review fragments near a learned window anchor may be completed
  as `Window` only when deterministic boundary/indentation support exists.
- Otherwise, nearby uncertain spans become `ReviewRequired`.
- A separate post-fusion vertical rectangle pass may complete whole segments of
  any prior label, including accepted clutter, when a strong learned window
  seed and upper window/review cap band prove a corridor. The lower seed may
  merge co-planar `Window` members that overlap the seed's vertical band and
  are horizontally connected within the existing bridge distance. Seed members
  may carry learned `Window` evidence, be existing small bridge promotions, or
  be final geometry-retained windows from the
  `geometry_window_near_learned_window` path; all still must pass the same
  plane, vertical-fragment, and vertical-overlap checks.
  Cap and enclosed segments must be on the same wall plane, at least `80%`
  horizontally contained by the merged seed span, vertically oriented, and
  within the existing window-fragment thickness limit. Caps must lie no more
  than `50%` of the merged seed height above it and jointly cover at least
  `50%` of the merged seed width. Enclosed segment bounds use a `0.05 m`
  tolerance; no segment is clipped and upper cap evidence cannot widen the
  lower seed.
- AI Revit review exports one synthetic `Window` candidate per proven vertical
  rectangle using source ID `window_rectangle_segment_<anchor>`. This gives
  topology a single drawable opening envelope even when some interior fragments
  keep their original semantic labels in the segmentation preview.
- The integrated semantic preview may color non-floor/non-ceiling points inside
  a proven completion rectangle as `Window` even when the source segment label
  remains different. It may also append non-duplicated reduced-cloud residual
  points inside that rectangle as `Window` when their RGB luminance is <= `70`,
  so dark residual glass points missed by region growing are visible in the
  reviewer preview. Segment-level CSV/JSON labels remain authoritative.

## Beam-Like Rules

Geometric beam-like rules are conservative. The current documented contract says
active geometric artifacts should not rely on final direct beam claims unless
the model/fusion policy supports them; beam-like geometry can mainly support
visible finish-surface recovery.

Beam-like candidate geometry:

- Point count >= `200`.
- Longest extent >= `1.2 m`.
- Short and middle extents <= `0.65 m`.
- Not vertically dominant.

After all geometric/model fusion paths complete, a final invariant removes any
remaining `Beam` label whose segment point count is below the configured
threshold. The authoritative label becomes `Clutter` with outcome
`beam_removed_below_minimum_point_count`, preventing low-support Beam labels
from appearing in classification and Revit handoff artifacts.
- Vertical depth <= `0.6 m`.
- Bottom height at least `1.6 m` above floor.
- Bottom height ratio >= `0.60` of room height.
- Top is near ceiling: no more than `0.75 m` below ceiling band and not far
  above it.
- Must have wall-span support:
  - wall-to-wall support within `0.35 m`, or
  - ceiling-side wall-line support within `0.45 m`.

Unsupported elongated near-ceiling candidates are routed to `Clutter`.

Integrated model fusion gives RandLA `Beam` priority over geometry. Geometry-only
beam/column structural labels are routed to `ReviewRequired` unless learned
evidence supports the same structural category. After that conservative gate, a
column-fragment recovery pass can promote adjacent compact vertical fragments to
`Column` when the group forms one small footprint and either contains a
`Column` anchor or every member has strong linear vertical evidence. Mixed
`Column`/`Wall`/`ReviewRequired` groups are eligible; door/window
`opening_review` candidates are excluded to avoid turning jambs or frame edges
into structural columns.

## Column-Like Rules

Column-like geometry is accepted only with strong vertical span and support.

A segment is column-like when:

- height >= `1.6 m`.
- height / room height >= `0.65`.
- shortest horizontal thickness <= `0.55 m`.
- wider horizontal extent <= `0.55 * 2.75 m`.
- It has at least 1 nearby wall/support reference within `0.55 m`, or room
  boundary support if enabled.

Final `Column` requires:

- span ratio >= `0.82`.
- required support count passes.

Otherwise, it becomes `ReviewRequired`. The 005 artifact contract warns that
direct active geometric `Column` output is not the desired final BIM claim for
this phase unless later fusion/handoff policy explicitly supports it.

## HVAC Candidate Rules

`HvacCandidate` is only a candidate for a later MEP fitting stage. It is not a
final duct or pipe.

An HVAC candidate must:

- Have point count >= `96`.
- Be duct/pipe scale:
  - longest extent >= max(`1.2 m`, configured min length).
  - middle and shortest extents <= max(`0.2 m`, `0.6 m` cross-section cap).
  - aspect ratio >= max(`3.0`, `4.0` duct aspect threshold).
- Avoid vertical runs unless explicitly enabled.
- Satisfy either:
  - pipe-like evidence: linearity > `0.70` and sphericity < `0.05`, or
  - duct-like evidence: planarity > `0.50` and linearity > `0.40`.
- Be close to ceiling service band:
  - ceiling distance <= `0.75 m`.
- Be clear of finish/wall context:
  - if wall clearance <= `0.35 m`, it is downgraded to `ReviewRequired`.

Rejection guards:

- Broad floor/ceiling/finish planes are not HVAC.
- Low horizontal furniture-like patches are rejected:
  - centroid <= `1.2 m` above floor.
  - thickness <= `0.18 m`.
  - longest extent <= `2.5 m`.
  - area <= `2.0 m2`.
- Below-service-band candidates become `Clutter` with recorded
  `ceiling_distance_m`.

## Review And Clutter Rules

`ReviewRequired` is only for plausible active target-category evidence that is
blocked by incomplete or conflicting evidence. It is not a generic unknown bin.

Review candidates are suppressed to `Clutter` when:

- Their full Z extent is below the scene mid-height.
- Their minimum Z is above the detected ceiling band.

`Clutter` is used for:

- Unsupported residual geometry.
- Horizontal planes outside floor/ceiling bands.
- Low or flat furniture-like geometry.
- Unsupported beam-like elongated geometry.
- Isolated small wall-like fragments without assembly or boundary support.
- Door/window/finish/HVAC candidates that fail required support gates.

## Integrated Geo-Model Fusion Rules

When classification mode is `integration`, Tier-B geometric labels are fused
with RandLA model evidence.

Current model-priority labels:

- `Door`
- `Beam`
- `Wall`
- `Window`
- `Floor`

For those labels, accepted model evidence overrides geometric disagreement.
For `Door`, `Beam`, `Wall`, and `Window`, the architecture currently records
coverage, confidence, and geometry plausibility as audit metadata rather than
using them as vetoes.

Additional fusion behavior:

- Geometry `Door` without model `Door` support becomes `ReviewRequired`.
- Model wall evidence rejects geometry-only door/window false positives.
- Geometry-only beam/column structural labels become `ReviewRequired` unless
  supported by learned structural evidence.
- Strong soft RandLA `Window` evidence can become final `Window` even if it is
  below the final winning-vote threshold but passes coverage and mean-confidence
  gates.
- Geometry windows near learned window anchors may be retained.
- Isolated geometry windows are rejected as `Clutter` when learned anchors
  exist elsewhere.
- Occluded window completion uses learned anchors plus deterministic geometry
  boundary support; weak completion becomes `ReviewRequired`.

Geometry plausibility checks for accepted learned labels:

- `Wall`: planarity >= `0.35`, verticality >= `0.45`, height >= `0.6 m`.
- `Floor`: planarity >= `0.35`, `abs(normal_z) >= 0.55`, `size_z <= 0.35 m`.
- `Ceiling`: planarity >= `0.35`, `abs(normal_z) >= 0.55`, `size_z <= 0.45 m`.
- `Beam`: linearity >= `0.25` and bounded overhead-like depth.
- `Column`: vertical extent exceeds horizontal footprint by at least `1.2x` and
  height >= `0.5 m`.
- `Door`: planarity >= `0.25`, verticality >= `0.35`, height >= `0.8 m`.
- `Window`: planarity >= `0.25`, verticality >= `0.35`.

## Default Threshold Snapshot

These are the most important current defaults:

| Rule area | Threshold |
| --- | --- |
| Floor min area | `4.0 m2` |
| Ceiling min area | `4.0 m2` |
| Horizontal normal | `abs(normal_z) >= 0.85` |
| Floor/Ceiling planarity | `0.40` |
| Finish surface vertical normal | `abs(normal_z) <= 0.20` |
| Finish surface planarity | `0.50` |
| Finish surface height | `1.5 m` |
| Partial finish height | `0.6 m` |
| Door width | `0.60 m` to `2.40 m` for opening route |
| Door height | `>= 1.7 m` |
| Door floor gap | `<= 0.20 m` for panel route |
| Door panel width | `0.25 m` to `1.40 m` |
| Window width | `0.50 m` to `3.00 m` |
| Window height | `0.40 m` to `2.00 m`; strong color up to `2.40 m` |
| Window area | `<= 5.0 m2`; strong average color up to `7.0 m2` |
| Window sill/bottom | `> 0.40 m` and `<= 1.25 m` above floor |
| Window direct shape | planarity `>= 0.50`, linearity `<= 0.50` |
| Window RGB std dev | `>= 18` |
| Window RGB range | `>= 70` |
| Window color contrast | `>= 35` |
| Window neighbor distance | `<= 0.25 m` |
| Window instance group gap | `<= 0.35 m` |
| Wall/finish assembly area | `>= 4.0 m2` |
| Wall/finish assembly support | `>= 2` segments |
| HVAC point count | `>= 96` |
| HVAC length | `>= 1.2 m` |
| HVAC cross-section | `<= 0.6 m` |
| HVAC ceiling distance | `<= 0.75 m` |
| HVAC wall-clearance downgrade | `<= 0.35 m` |
| Beam-like point count | `>= 200` |
| Beam-like length | `>= 1.2 m` |
| Beam-like cross-section | `<= 0.65 m` |
| Beam-like depth | `<= 0.6 m` |
| Column min height | `>= 1.6 m` |
| Column final span ratio | `>= 0.82` |

## Notes For Future Tuning

- Tune the classifier through threshold files or geometric rule config, not by
  changing documentation first.
- If pipeline behavior, defaults, CLI flags, stages, artifacts, or project
  layout change, update the canonical architecture document in the same change:
  `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
- JSON/CSV classification artifacts are authoritative. Inspection XYZ colors
  are for visual review only.
- Older notes under `plans/legacy/` are historical and should not override this
  current source-derived rule summary.
