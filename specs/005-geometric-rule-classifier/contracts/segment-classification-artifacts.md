# Contract: Segment Classification and Semantic Visualization Artifacts

## Purpose

Define the US2 artifacts that make deterministic segment labels auditable and visually inspectable.

Segment IDs are deterministic for identical input and segmentation settings, but they may change when RGB-aware region growing is enabled/disabled or when its color threshold changes. Smoke reports and CLI summaries must expose the effective color-boundary setting before downstream comparisons depend on segment IDs.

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
- Architectural fragment labels such as `FinishSurfaceCandidate`, `FloorCandidate`, and `CeilingCandidate` must remain distinct from `HvacCandidate` for visual QA.
- `HvacCandidate` records must represent duct/pipe-scale geometry with default horizontal-run bias, not broad floor/ceiling/finish planes or isolated short fixture-like blocks.
- Finish-surface/floor/ceiling context recovery must run before `HvacCandidate`, `Door`, or `Window` refinement decisions.
- Dominant ceiling spans may be recovered to `CeilingCandidate` using ceiling Z-band plus room-boundary/footprint support, but small overhead fixture segments must become `Clutter` unless independent target-category evidence justifies review.
- Finish-surface fragments around windows, openings, boards, and occlusions may be recovered to `FinishSurfaceCandidate` using thin-depth vertical extents plus nearby finish-plane/room-boundary support even when per-segment planarity is weak.
- Active `Beam` and `Column` labels must not be emitted by this phase. Beam-like geometry may be used only as finish-plane evidence when visible finish-surface criteria pass; otherwise it must be `Clutter` unless another active target-category review reason applies.
- Horizontal finish surfaces above door/opening frames and below the ceiling band may be recovered to `FinishSurfaceCandidate` when planar and associated with an adjacent finish/opening span.
- Small vertical finish strips may be recovered to `FinishSurfaceCandidate` when their plane equation, orientation, and proximity fit an existing finish plane.
- Vertical, near-vertical, or mixed full-height finish/ceiling segments must not be emitted as `CeilingCandidate`; ceiling labels require horizontal orientation, bounded ceiling-like Z-depth or split-away vertical side evidence, plus ceiling Z-band and footprint/boundary support.
- Coplanar neighboring finish/floor/ceiling fragments may be grouped into assemblies; final support gates apply to the assembly and isolated furniture/table fragments that cannot join an assembly remain `Clutter`.
- Finish fragments above beam-like obstructions may be recovered as finish candidates when they are coplanar with lower finish fragments and share approximate finish-line/boundary support.
- `CableTray` must not be emitted as a label, review subtype, palette entry, or BIM category by this feature; cable-tray-like narrow vertical evidence can only support door/opening review or later door promotion.
- Column-like candidates must include slender vertical geometry, floor-to-ceiling span evidence, and between-finish/adjacent-finish/room-boundary support before emitting `FinishSurfaceCandidate`; otherwise they remain `ReviewRequired` or `Clutter`.
- Low, flat, short, or furniture-like horizontal patches must not be routed to `HvacCandidate` unless later MEP fitting supplies independent pipe/duct support.
- `HvacCandidate` downgrade/rejection caused by finish-surface proximity must record nearest candidate IDs and clearance distance in `context_evidence`.
- Beam-like candidates must become `FinishSurfaceCandidate` when visible finish-surface evidence passes; otherwise they must become `Clutter`. Direct `Beam` labels and generic beam-like review output are retired.
- Door-like candidates emit `Door` when deterministic door geometry, color/depth evidence, and floor-contact guards pass; uncertain opening-like evidence remains `ReviewRequired`; strong window candidates may emit `Window` when vertical finish association, plausible window dimensions, RGB spread/glass-frame evidence, and optional plane offset support the label.
- Retired beam-like review evidence must not promote `Beam`; any retained evidence is advisory only for finish-surface recovery or clutter diagnostics.
- Door/window-like review or window labels must record vertical finish-surface association, plausible opening dimensions, and color/depth evidence in `context_evidence`.
- Connected finish recovery outcomes must record nearest finish support IDs, orientation, `assembly_area_m2`, and `assembly_support_count`; labels must be `FinishSurface` or `FinishSurfaceCandidate`.
- Window-neighborhood recovery must record anchor/support IDs, RGB/color evidence, vertical opening orientation, and wall/anchor association; labels must be `Window` only when this evidence is present.
- Horizontal furniture-like planes must not be routed to `Door` or `Window`.
- `ReviewRequired` must indicate plausible active target-category evidence blocked by conflicting or incomplete evidence. Furniture, lamp fragments, loose fixtures, low flat furniture-like rejects, and unsupported generic residuals must be `Clutter`.
- Active artifacts must not emit `ReviewRequired` for segments whose full Z extent is below scene mid-height or above the detected ceiling level; these cases must emit `Clutter` with review-suppression evidence.
- `Door` artifacts from door/opening routing must come from candidates at least 0.60 m wide.
- Door-panel boundary artifacts must record vertical orientation, color/RGB evidence, room-boundary or nearby-finish support, bottom-gap evidence through `z_band_relation`, and `door_panel_boundary_color_review` before emitting `Door`.
- `HvacCandidate` artifacts must satisfy ceiling-service-band proximity; below-band rejects must emit `Clutter` with `hvac_candidate_rejected_below_ceiling_service_band` and `ceiling_distance_m`.
- `Window` artifacts from strong-color routing must include RGB evidence fields plus vertical opening orientation and wall/finish-plane association; the extended height cap is limited to 2.40 m.
- Direct color-based `Window` artifacts must satisfy the configured surface-shape gates, defaulting to planarity >= 0.50 and linearity <= 0.50.
- `Window` artifacts from neighbor promotion must satisfy the configured minimum neighbor width and area gates.
- Window instance consolidation must emit at most one `primary` `Window` role per selected physical window instance. Secondary close pane/frame fragments that are visually part of the window may remain labelled `Window` with `secondary_fragment` role and shared instance evidence; physical window counts must use distinct `window_instance_id` values rather than raw `Window` record counts.
- Direct strong-color `Window` artifacts may exceed the generic 5.00 m2 cap only up to the configured strong-color area cap when average RGB is cool/dark, blue-shifted, or high-contrast. Fallback-selected windows must not rely on RGB spread/range alone.
- Secondary-fragment `Window` artifacts must include the shared `window_instance_id`, `window_instance_role = secondary_fragment`, and `rule_outcome = window_instance_secondary_fragment`; they must be close to a selected primary instance and may not create a separate physical instance.
- Small point-count secondary-fragment `Window` artifacts are valid only after primary instance selection, must satisfy the configured vertical-orientation gate and 3D distance threshold to the selected window group, and must include shared `window_instance_*` evidence rather than creating a new physical instance.
- Small coplanar finish-patch artifacts must record aligned finish/wall-plane evidence before emitting `FinishSurfaceCandidate`.
- Floor-adjacent, low-height small coplanar finish-patch candidates must emit `Clutter` when their top remains below the configured furniture-height guard, even if nearby wall/finish-plane evidence exists.
- `palette_color_rgb` must match `palette[label]` unless the inspection-only XYZ uses a documented review-subtype color based on `context_evidence`; JSON/CSV `label` remains authoritative.
- `FinishSurface` and `FinishSurfaceCandidate` may intentionally share one finish inspection RGB color, but the labels and promotion states must remain distinct in JSON/CSV.
- `Ceiling` and `CeilingCandidate` may intentionally share one ceiling inspection RGB color, but the labels and promotion states must remain distinct in JSON/CSV.
- Learned comparison records must not override geometric-primary labels.

## `context_evidence`

Optional object attached to a classification record when structural context changes or supports the label.

Supported fields:

- `structural_context_stage`: string identifier, for example `classify.structural_context_pass`.
- `nearest_wall_candidate_ids`: historical field name for nearest finish candidate segment IDs.
- `wall_clearance_m`: historical field name for numeric distance to nearest finish candidate when used.
- `z_band_relation`: `floor_band`, `ceiling_band`, `near_floor_band`, `above_floor_band`, `between`, or `unknown`.
- `footprint_coverage_ratio`: numeric footprint support ratio used for room-span ceiling/floor recovery.
- `room_boundary_support`: string or boolean-compatible evidence describing room-boundary support.
- `wall_line_support`: historical field name for finish-line support for fragmented finish recovery.
- `orientation`: `horizontal`, `vertical`, or `unknown`.
- `coplanar_assembly_id`: stable identifier for the structural assembly that justified a candidate.
- `coplanar_neighbor_ids`: array of segment IDs grouped into the same structural assembly.
- `assembly_area_m2`: aggregate area used for assembly-level support checks.
- `assembly_support_count`: aggregate point or segment support used for assembly checks.
- `mixed_orientation_reason`: reason an over-merged segment was split or blocked from ceiling routing.
- `ceiling_vertical_depth_ratio`: numeric ratio of segment vertical depth to floor-to-ceiling height when guarding ceiling labels.
- `ceiling_point_purity`: numeric ratio of points or subsegment support belonging to the ceiling band when available.
- `column_span_ratio`: numeric ratio of candidate vertical span to floor-to-ceiling height.
- `column_support_mode`: `between_finishes`, `adjacent_finishes`, `room_boundary`, `partial_occlusion`, or `unsupported`.
- `ceiling_distance_m`: numeric distance used for beam-like candidates.
- `beam_depth_z_m`: numeric vertical thickness/depth used to reject floor-to-ceiling or overly deep beam-like false positives.
- `beam_bottom_height_m`: numeric elevation of the beam-like candidate bottom, used to reject furniture-height candidates.
- `beam_span_mode`: `visible_finish_surface`, `wall_to_wall`, `ceiling_side_wall_line`, or `missing_support`.
- `span_wall_candidate_ids`: historical field name for finish candidate IDs used for span evidence.
- `post_beam_wall_source_ids`: historical field name for lower finish/beam-like segment IDs used for upper finish recovery.
- `color_contrast`: numeric RGB/intensity contrast when used for door/window review.
- `rgb_std_dev`: luminance spread used to detect mixed finish/glass/frame regions.
- `rgb_range`: channel range used to detect glass/frame color variation even when average color resembles the surrounding finish.
- Window candidates must remain within the configured plausible segment area, defaulting to 5.00 m2, except for guarded direct strong-color candidates up to the configured strong-color cap. Oversized mixed wall/window bodies may record RGB spread evidence but must not emit authoritative `Window`.
- `window_instance_id`: stable identifier for a physical window instance after close-fragment consolidation.
- `window_instance_role`: `primary`, `secondary_fragment`, or `outside_selected_group`.
- `window_instance_member_ids`: array of segment IDs grouped into the same physical window instance.
- `window_instance_score`: numeric score used to select or promote the primary window segment.
- `rule_outcome`: primary window instance records use `window_instance_primary` or `window_instance_promoted_primary`; secondary close fragments use `window_instance_secondary_fragment`, and out-of-selected-group demotions use `window_instance_outside_selected_group`.
- Connected vertical finish-strip candidates must reach the configured minimum top height above the detected floor before aggregate finish support can promote them to `FinishSurfaceCandidate`.
- `opening_orientation`: `vertical`, `horizontal`, or `unknown`.
- `wall_plane_association_m`: historical field name for numeric distance/offset to the associated finish plane.
- `plane_offset_m`: numeric finish-plane inset/outset distance when available.
- `review_subtype`: optional inspection-only subtype such as `opening_review`, `hvac_downgrade`, or `generic_review`; `beam_like_review` is historical only and not active after beam-like finish routing.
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
- Mixed-orientation inspection coloring must use point normal orientation: top-slice ceiling color is allowed only for horizontal-normal points, while vertical-normal points use finish/window/review colors.
- Mixed-orientation window-color hints must be suppressed below the sill-height guard so floor-adjacent strips remain finish/review colored.
- `Ceiling` and `CeilingCandidate` points use the same documented ceiling inspection RGB; downstream tools must read JSON/CSV labels instead of inferring final-vs-candidate ceiling state from color.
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
- Acceptable non-target category matches, such as researcher `furniture` accepted primarily as pipeline `clutter`; pipeline `review` is acceptable for furniture only when context evidence shows a plausible target-category ambiguity.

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
