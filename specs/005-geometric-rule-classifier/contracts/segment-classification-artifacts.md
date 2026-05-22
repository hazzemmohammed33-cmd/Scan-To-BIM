# Contract: Segment Classification and Semantic Visualization Artifacts

## Purpose

Define the US2 artifacts that make deterministic segment labels auditable and visually inspectable.

## Produced Artifacts

- `*_segment_classifications.json`: authoritative segment/candidate classification records.
- `*_segment_classifications.csv`: optional tabular view of the same authoritative records.
- `*_semantic_candidates.xyz`: inspection-only point cloud colored by candidate type.

## `*_segment_classifications.json`

Required top-level fields:

- `schema_version`
- `run_id`
- `source_ids`
- `method_ids`
- `palette`: object mapping candidate label to `[r, g, b]`.
- `classifications`: array of segment/candidate classification records.

Required classification fields:

- `segment_id`
- `label`
- `confidence`
- `decision_tier`
- `source`
- `method_ids`
- `residual_reason`
- `promotion_status`
- `palette_color_rgb`
- `context_evidence` when structural context affects the label

Validation:

- `method_ids` must resolve to the Method Reference Registry in `spec.md`.
- `label` must use the configured semantic vocabulary.
- Architectural fragment labels such as `WallCandidate`, `FloorCandidate`, and `CeilingCandidate` must remain distinct from `HvacCandidate` for visual QA.
- `HvacCandidate` records must represent duct/pipe-scale geometry with default horizontal-run bias, not broad floor/ceiling/wall planes or isolated short fixture-like blocks.
- Wall/floor/ceiling structural-context recovery must run before `HvacCandidate`, `Beam`, `Door`, or `Window` refinement decisions.
- Dominant ceiling spans may be recovered to `CeilingCandidate` using ceiling Z-band plus room-boundary/footprint support, but small overhead fixture segments must remain review/clutter.
- Wall fragments around windows, beams, boards, and occlusions may be recovered to `WallCandidate` using thin-depth vertical extents plus wall-line/room-boundary support even when per-segment planarity is weak.
- Vertical, near-vertical, or mixed full-height wall/ceiling segments must not be emitted as `CeilingCandidate`; ceiling labels require horizontal orientation, bounded ceiling-like Z-depth or split-away vertical side evidence, plus ceiling Z-band and footprint/boundary support.
- Coplanar neighboring structural fragments may be grouped into assemblies; final wall/floor/ceiling support gates apply to the assembly and isolated furniture/table fragments that cannot join an assembly remain clutter/review.
- Wall-above-beam fragments may be recovered as wall candidates when they are coplanar with lower wall fragments and share approximate wall-line/boundary support.
- `CableTray` must not be emitted as a label, review subtype, palette entry, or BIM category by this feature; cable-tray-like narrow vertical evidence can only support door/opening review or later door promotion.
- Column-like candidates must include slender vertical geometry, floor-to-ceiling span evidence, and between-wall/adjacent-wall/room-boundary support before emitting `Column`; otherwise they remain `ReviewRequired` or `Clutter`.
- Low, flat, short, or furniture-like horizontal patches must not be routed to `HvacCandidate` unless later MEP fitting supplies independent pipe/duct support.
- `HvacCandidate` downgrade/rejection caused by wall proximity must record nearest wall candidate IDs and clearance distance in `context_evidence`.
- US2B beam-like candidates must remain `ReviewRequired` with beam evidence; direct `Beam` labels are deferred until stronger layout/wall validation exists.
- Door-like candidates must remain `DoorOpeningReview` or `ReviewRequired` with opening evidence until layout validation; strong window candidates may emit `Window` when vertical wall association, plausible window dimensions, RGB spread/glass-frame evidence, and optional wall-plane offset support the label.
- Beam-like review labels must record ceiling distance, vertical Z-depth, bottom-height/upper-room relation, span mode, and span-wall or ceiling-side wall-line evidence in `context_evidence`.
- Door/window-like review or window labels must record vertical wall association, plausible opening dimensions, and color/depth evidence in `context_evidence`.
- Horizontal furniture-like planes must not be routed to `Door`, `Window`, or `DoorOpeningReview`.
- `palette_color_rgb` must match `palette[label]` unless the inspection-only XYZ uses a documented review-subtype color based on `context_evidence`; JSON/CSV `label` remains authoritative.
- `Wall` and `WallCandidate` may intentionally share one wall inspection RGB color, but the labels and promotion states must remain distinct in JSON/CSV.
- Learned comparison records must not override geometric-primary labels.

## `context_evidence`

Optional object attached to a classification record when structural context changes or supports the label.

Supported fields:

- `structural_context_stage`: string identifier, for example `classify.structural_context_pass`.
- `nearest_wall_candidate_ids`: array of segment IDs.
- `wall_clearance_m`: numeric distance to nearest wall candidate when used.
- `z_band_relation`: `floor_band`, `ceiling_band`, `near_floor_band`, `above_floor_band`, `between`, or `unknown`.
- `footprint_coverage_ratio`: numeric footprint support ratio used for room-span ceiling/floor recovery.
- `room_boundary_support`: string or boolean-compatible evidence describing room-boundary support.
- `wall_line_support`: string evidence describing wall-line support for fragmented wall recovery.
- `orientation`: `horizontal`, `vertical`, or `unknown`.
- `coplanar_assembly_id`: stable identifier for the structural assembly that justified a candidate.
- `coplanar_neighbor_ids`: array of segment IDs grouped into the same structural assembly.
- `assembly_area_m2`: aggregate area used for assembly-level support checks.
- `assembly_support_count`: aggregate point or segment support used for assembly checks.
- `mixed_orientation_reason`: reason an over-merged segment was split or blocked from ceiling routing.
- `ceiling_vertical_depth_ratio`: numeric ratio of segment vertical depth to floor-to-ceiling height when guarding ceiling labels.
- `ceiling_point_purity`: numeric ratio of points or subsegment support belonging to the ceiling band when available.
- `column_span_ratio`: numeric ratio of candidate vertical span to floor-to-ceiling height.
- `column_support_mode`: `between_walls`, `adjacent_walls`, `room_boundary`, `partial_occlusion`, or `unsupported`.
- `ceiling_distance_m`: numeric distance used for beam candidates.
- `beam_depth_z_m`: numeric vertical thickness/depth used to reject floor-to-ceiling or overly deep beam false positives.
- `beam_bottom_height_m`: numeric elevation of the beam candidate bottom, used to reject furniture-height candidates.
- `beam_span_mode`: `wall_to_wall`, `ceiling_side_wall_line`, or `missing_support`.
- `span_wall_candidate_ids`: array of wall candidate IDs used for span evidence.
- `post_beam_wall_source_ids`: array of lower wall/beam segment IDs used for post-beam wall recovery.
- `color_contrast`: numeric RGB/intensity contrast when used for door/window review.
- `rgb_std_dev`: luminance spread used to detect mixed wall/glass/frame regions.
- `rgb_range`: channel range used to detect glass/frame color variation even when average color resembles wall paint.
- `opening_orientation`: `vertical`, `horizontal`, or `unknown`.
- `wall_plane_association_m`: numeric distance/offset to the associated wall plane.
- `plane_offset_m`: numeric wall-plane inset/outset distance when available.
- `review_subtype`: optional inspection-only subtype such as `beam_like_review`, `opening_review`, `hvac_downgrade`, or `generic_review`.
- `rule_outcome`: concise reason for promotion, rejection, downgrade, or review.

## `*_semantic_candidates.xyz`

Format:

```text
X Y Z R G B
```

Rules:

- `R G B` encodes candidate type using the deterministic palette in `*_segment_classifications.json`.
- The XYZ file is for visual inspection only; the JSON/CSV classification artifact is authoritative.
- `ReviewRequired` points may use subtype-specific inspection colors derived from `context_evidence.review_subtype` or `context_evidence.rule_outcome`; this does not change the authoritative JSON/CSV label.
- Mixed-orientation inspection coloring must use point normal orientation: top-slice ceiling color is allowed only for horizontal-normal points, while vertical-normal points use wall/window/review colors.
- Mixed-orientation window-color hints must be suppressed below the sill-height guard so floor-adjacent strips remain wall/review colored.
- Points from unknown, clutter, residual, low-confidence, and review-required categories must remain visible using explicit palette colors.
- Identical inputs and configuration must produce identical candidate colors for the same labels and review subtypes.

## Ground-Truth Evaluation Artifacts

Ground-truth evaluation compares researcher-labelled room/scan annotations with the authoritative pipeline segmentation/classification artifacts.

Inputs:

- `scene.xyz` or equivalent ordered researcher point cloud.
- `scene.labels.csv` with `point_index`, `semantic_class`, `instance_id`, and `source_file`.
- `scene.metadata.json` with point counts, source paths, class counts, and conversion warnings.
- Pipeline segment membership artifact with stable `segment_id` references.
- `*_segment_classifications.json` or `*_segment_classifications.csv`.
- A versioned evaluation label map that normalizes researcher labels and pipeline final/candidate/review labels.
- Acceptable non-target category matches, such as researcher `furniture` accepted as pipeline `clutter`, `review`, or `unknown`.

Required evaluation report outputs:

- `evaluation_report.json`: machine-readable summary with `schema_version`, `artifact_type`, input paths, label-map metadata, matching method, matched/unmatched counts, segment comparisons, category metrics, confusion rows, segmentation diagnostics, and warnings.
- `segment_comparisons.csv`: per-segment table answering pipeline label versus researcher label.
- `category_metrics.csv`: per-category true positive, false positive, false negative, precision, recall, and F1-style metrics.
- `confusion_matrix.csv`: researcher category by pipeline category counts, including `status` values of `match`, `acceptable`, or `mismatch`.
- `segmentation_diagnostics.csv`: over-segmentation, under-segmentation, mixed-label, unmatched pipeline segment, and unmatched researcher instance records.
- `summary.md`: human-readable overview and worst mismatches.

Required `segment_comparisons.csv` fields:

- `segment_id`
- `pipeline_label`
- `pipeline_category`
- `researcher_majority_label`
- `researcher_majority_category`
- `matched_point_count`
- `segment_point_count`
- `majority_point_count`
- `purity`
- `coverage`
- `status`
- `secondary_researcher_labels`
- `evidence_summary`

Validation:

- Evaluation must never use `*_semantic_candidates.xyz` RGB values as authoritative labels.
- Original researcher labels and original pipeline labels must remain visible even when normalized categories match.
- Acceptable non-target matches must remain visible as `acceptable`, not hidden as direct category matches.
- Strict mode must fail on missing files, malformed rows, incompatible scene identity, low matched-point coverage, or unmapped labels.
- Categories with no researcher support must be marked `not_applicable`, not perfect or failed.
