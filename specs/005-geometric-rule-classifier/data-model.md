# Data Model: Geometric Rule Segmenter and Classifier

## Artifact Conventions

All durable JSON artifacts must include:

- `schema_version`: semantic contract version string.
- `run_id`: deterministic or generated run identifier.
- `source_ids`: original scan/source identifiers.
- `method_ids`: registry IDs from `spec.md`.
- `units`: coordinate and length units, default `m`.
- `status`: one of `final`, `candidate`, `review_required`, `skipped`, `failed`.

Final IFC/Revit element export is allowed only for validated high-confidence objects. Review, unsupported, and low-confidence candidates remain in JSON/QA artifacts.

## Raw Scan Input

Fields:

- `input_path`
- `input_format`: `e57`, `xyz`, or other documented fallback.
- `standard_reference`: ASTM E2807/E57 when E57.
- `coordinate_system_label`
- `units`
- `scanner_source_ids`
- `has_rgb`
- `has_intensity`
- `point_count_raw`
- `bounds_source`
- `metadata_preservation_status`

Validation:

- Input file must exist and be readable.
- E57 ingest must preserve metric coordinates and available RGB/intensity/provenance.
- Fallback/internal formats must be marked as normalized or fallback, not as the preferred AEC exchange input.

## Ingest Report

Fields:

- `schema_version`
- `run_id`
- `raw_scan_input`
- `normalized_artifacts`
- `warnings`
- `method_ids`: includes `io.e57_input` for E57.
- `created_at_utc`

Relationships:

- One ingest report belongs to one run.
- One report may reference multiple source scans for multi-scan registration.

## Cleaning Report

Fields:

- `schema_version`
- `run_id`
- `input_point_count`
- `output_point_count`
- `filters`: ordered list of filter applications.
- `partitioning`: null below 50M raw points, required above 50M.
- `method_ids`
- `timings_ms`
- `bounded_memory_status`

Filter application fields:

- `method_id`
- `enabled`
- `parameters`
- `removed_point_count`
- `input_point_count`
- `output_point_count`

Validation:

- Statistical, radius, conditional/pass-through, and voxel-grid stages must be represented when configured.
- Runs above 50M raw points must record partition parameters.
- Runs must fail before final handoff if preprocessing is incomplete or inconsistent.

## Reduced Cloud

Fields:

- `artifact_path`
- `point_count`
- `fields`: at least XYZ; RGB/intensity when preserved.
- `bounds`
- `source_ingest_report`
- `source_cleaning_report`

Validation:

- Point count must match cleaning report output.
- RGB/intensity preservation status must match ingest report.

## Segment

Fields:

- `segment_id`
- `source_point_indices` or source range/provenance reference.
- `point_count`
- `bounds`
- `source_ids`
- `status`
- `color_boundary_method` and `color_boundary_threshold` when RGB-aware region growing is enabled.

Identity:

- `segment_id` is stable within one run and must be deterministic for identical input/configuration.
- Region-growing merge decisions may use normal/curvature evidence plus an optional RGB boundary gate before segment-level PCA/color features are extracted.

## Segment Feature Record

Fields:

- `segment_id`
- `centroid`
- `normal`
- `pca_eigenvalues`
- `linearity`
- `planarity`
- `sphericity`
- `verticality`
- `extent`
- `height`
- `roughness`
- `curvature`
- `density`
- `rgb_summary`
- `intensity_summary`
- `method_ids`

Validation:

- Feature rows must reference existing segment IDs.
- PCA-derived fields are required when PCA extraction is enabled.

## Segment Classification

Fields:

- `segment_id`
- `label`
- `confidence`
- `decision_tier`
- `source`: `geometric_rule`, `learned_comparison`, `review`, or `residual`.
- `method_ids`
- `residual_reason`
- `promotion_status`
- `palette_color_rgb`: deterministic visualization color for the assigned candidate type.

Validation:

- Geometric-primary mode must promote geometric labels for handoff.
- Learned comparison output cannot override final geometric labels.
- Unknown, clutter, review/deferred, and low-confidence states must be explicit.
- `ReviewRequired` is reserved for plausible target-category candidates blocked by conflicting or insufficient evidence; furniture, lamp fragments, loose fixtures, low flat furniture-like patches, and unsupported generic residuals are `Clutter`.
- A residual `ReviewRequired` decision is suppressed to `Clutter` when the segment's full Z extent is below scene mid-height or above the detected ceiling level.
- `FinishSurfaceCandidate`, `FloorCandidate`, and `CeilingCandidate` are valid review/candidate labels for fragmented visible architectural surfaces that should not be forced to hidden-structure labels or misrouted to MEP/HVAC.
- `HvacCandidate` requires duct/pipe-like extent checks, default horizontal-run bias, and must not be assigned to large architectural planes or isolated short fixture-like blocks.
- Finish-surface context must be computed before HVAC/opening refinements so recovered finish/floor/ceiling candidates can prevent false MEP/window labels.
- Flat finish/floor/ceiling fragments, including coplanar finish-surface patches below final area thresholds, must be recoverable from generic clutter into architectural candidate labels when geometry and scene context support it.
- Dominant ceiling spans must use room-boundary/footprint support and ceiling Z-band evidence; small overhead fixture segments without such support must become `Clutter` rather than `CeilingCandidate`.
- Low-planarity finish fragments around windows, openings, boards, and occluding furniture must be recoverable into `FinishSurfaceCandidate` when thin-depth vertical extents align to a nearby finish plane or room boundary.
- Active `Beam` and `Column` semantic promotion is retired for this phase; beam-like geometry can only emit `FinishSurface`/`FinishSurfaceCandidate` when visible finish-plane, ceiling-side finish-line, above-opening, or assembly evidence passes, otherwise it is `Clutter`. Column-like geometry follows finish-surface support rules, otherwise it becomes `Clutter` unless independent target-category evidence justifies review.
- Horizontal finish faces above door/opening frames and below the ceiling band are finish candidates when planar and associated with an adjacent finish/opening span.
- Vertical, near-vertical, or mixed full-height finish/ceiling segments must never be emitted as `CeilingCandidate`; ceiling candidates require horizontal orientation, bounded ceiling-like Z-depth or point/subsegment evidence that vertical side faces were split away, plus ceiling Z-band and footprint/room-boundary support.
- Coplanar neighboring finish/floor/ceiling fragments may be grouped into assemblies; final area/support gates apply to the assembly so isolated table/furniture fragments do not become finish/floor/ceiling candidates.
- Upper finish fragments above beam-like obstructions must be recoverable when coplanar with lower finish fragments and supported by the same finish line or approximate boundary.
- `CableTray` is not a supported output label, palette entry, review subtype, or BIM category for this feature; cable-tray-like narrow vertical evidence may support door/opening review or later door promotion only.
- Column-like candidates require slender vertical geometry, floor-to-ceiling span evidence, and between-finish, adjacent-finish, or room-boundary support before emitting `FinishSurfaceCandidate`; active `Column` output is retired.
- Low, flat, short, or furniture-like horizontal patches must be rejected from `HvacCandidate` before MEP fitting unless independent pipe/duct evidence exists.
- Beam-like candidates emit `FinishSurfaceCandidate` when visible finish-surface evidence passes; active `Beam` and generic beam-like review output are retired.
- Door/window-like candidates must be vertical and finish-plane-associated. Door-like candidates emit `Door` when deterministic door geometry, color/depth evidence, and floor-contact guards pass; strong window candidates may emit `Window` when plausible dimensions plus RGB spread/glass-frame evidence and finish-plane association are present. Horizontal furniture-like planes cannot be assigned door/window labels.
- Strong-color window candidates may use an extended 2.40 m height cap when cool/dark or high-contrast RGB evidence is present and width/sill/finish-plane constraints pass.
- Window-neighbor promoted candidates must satisfy minimum visible width plus minimum and maximum area gates so thin painted finish strips and room-scale mixed wall/window segments near a window are not labeled `Window`.
- Direct color-based window candidates must satisfy planar surface-shape and maximum-area gates so noisy but plausible glass/frame panes can pass while low-planarity/high-linearity paint or room-scale mixed wall/window segments are not labeled `Window`.
- Window instance consolidation groups close window-classified or window-plausible fragments so one physical window emits one primary `Window` role. Visually valid secondary close fragments can remain `Window` labels with shared instance evidence; physical counts use distinct `window_instance_id` values.
- Large direct color-based window candidates may exceed the generic 5.00 m2 cap only when the average RGB itself is glass-like: cool/dark, blue-shifted, or high-contrast. Fallback window recovery must combine that average-color evidence with RGB spread/range/contrast instead of using RGB variation alone.
- Secondary window fragments are not standalone window candidates. They are attached after primary instance selection when they are nearby, skinny, glass-colored, and RGB-textured enough to represent top/continuation panes.
- Tiny secondary window fragments may also attach after primary instance selection when their point count is below the configured threshold, their orientation is vertical by the configured max `abs(normal_z)` gate, and their 3D bounding box is within the configured distance of the selected window group. This path preserves the shared `window_instance_id` and cannot create a new physical window.
- Door-panel boundary candidates must be thin, floor-adjacent, color-distinct vertical panels with plausible door dimensions and room-boundary or nearby-finish support; they emit `Door` before generic finish-surface promotion.
- Door-like and door-panel-like candidates require at least 0.60 m width and door-panel-like candidates require bottom gap <= `door_panel_max_floor_gap_m` before emitting `Door`.
- Connected finish recovery uses aggregate finish assembly area as support only after the fragment passes finish-compatible horizontal/vertical strip geometry; aggregate area alone cannot promote arbitrary clutter or furniture. Vertical strip recovery also requires the candidate top to reach the configured minimum height above the floor.
- Window-neighborhood promotion requires both a plausible window anchor and local RGB/glass/frame or frame-shape evidence; pure proximity to a window-like segment is insufficient.
- Mixed-orientation inspection coloring must use point normal orientation so vertical side points in over-merged finish/window/ceiling shells are never colored as ceiling.
- Palette color must be derived from the label/candidate type or inspection-only review subtype and must not be treated as the authoritative label. `FinishSurface` and `FinishSurfaceCandidate` may share the same inspection color while retaining distinct labels and promotion states.
- `Ceiling` and `CeilingCandidate` may share the same inspection RGB while retaining distinct labels and promotion states.
- Inspection-only window hints in mixed segments must apply a sill-height guard so low floor-adjacent strips are not colored as `Window`.

Window instance evidence fields in `context_evidence`:

- `window_instance_id`: stable identifier for the selected physical window instance.
- `window_instance_role`: `primary`, `secondary_fragment`, or `outside_selected_group`.
- `window_instance_member_ids`: segment IDs grouped into the same physical window instance.
- `window_instance_score`: numeric consolidation score used to choose or promote the primary window segment.

## Finish/Structural Context Record

Fields:

- `structural_context_id`
- `source_segment_ids`
- `recovered_finish_candidate_ids`
- `recovered_floor_candidate_ids`
- `recovered_ceiling_candidate_ids`
- `room_boundary_support`
- `footprint_coverage_ratio`
- `finish_line_support`
- `coplanar_assembly_id`
- `coplanar_neighbor_ids`
- `assembly_area_m2`
- `assembly_support_count`
- `plane_equations`
- `z_band_relation`
- `orientation`: `horizontal`, `vertical`, or `unknown`.
- `mixed_orientation_reason`
- `ceiling_vertical_depth_ratio`
- `ceiling_point_purity`
- `wall_clearance_m`
- `nearest_finish_candidate_ids`
- `column_span_ratio`
- `column_support_mode`: `between_finishes`, `adjacent_finishes`, `room_boundary`, `partial_occlusion`, or `unsupported`.
- `ceiling_distance_m`
- `beam_depth_z_m`
- `beam_bottom_height_m`
- `beam_span_mode`: `wall_to_wall`, `ceiling_side_wall_line`, or `missing_support`.
- `span_finish_candidate_ids`
- `post_beam_finish_source_ids`
- `color_contrast`
- `rgb_std_dev`
- `rgb_range`
- `opening_orientation`: `vertical`, `horizontal`, or `unknown`.
- `finish_plane_association_m`
- `plane_offset_m`
- `review_subtype`: optional inspection-only subtype such as `opening_review`, `hvac_downgrade`, or `generic_review`; `beam_like_review` is historical only and not active after beam-like finish routing.
- `method_ids`

Validation:

- Context records must be deterministic for identical input/configuration.
- Finish/floor/ceiling recovery must run before HVAC clearance, beam-like span, and opening review rules.
- Ceiling recovery requires ceiling Z-band plus footprint/room-boundary support for dominant spans; tiny overhead fixtures must not become ceiling candidates by height alone.
- Finish fragment recovery may accept weak per-segment planarity when the segment is thin, vertical, and supported by finish-line or room-boundary context.
- Assembly validation must run before trusting final finish/floor/ceiling candidates where segmentation has split one visible element into several fragments.
- A finish fragment above a beam-like obstruction may be recovered when its plane equation, finish-line support, and approximate boundary match the lower finish assembly.
- A connected horizontal soffit/trim slice or thin vertical finish strip may be recovered from clutter/review when the connected support assembly satisfies the configured aggregate area threshold and evidence records `assembly_area_m2`, `assembly_support_count`, orientation, and support IDs.
- Ceiling candidate routing must reject vertical orientation before any ceiling-height shortcut can apply.
- Mixed-orientation context must record why an over-merged segment was split or blocked from ceiling routing, including vertical-depth ratio or ceiling point-purity when available.
- Column-like context must record span ratio and finish/boundary support mode when a slender vertical element is routed to `FinishSurfaceCandidate` or review.
- Door routing may reuse narrow vertical panel features that are cable-tray-like in shape, but `CableTray` is not emitted.
- HVAC candidate routing must reject low horizontal furniture/floor-like patches before pipe/duct fitting.
- HVAC candidates must be close to the detected ceiling level; below-ceiling-service-band rejects emit `Clutter` with `ceiling_distance_m` evidence.
- `wall_clearance_m` is retained as the historical field name and is required when rejecting or downgrading a finish-adjacent `HvacCandidate`.
- `ceiling_distance_m`, `beam_depth_z_m`, `beam_bottom_height_m`, `beam_span_mode`, and span/finish-line evidence are required when beam-like geometry is promoted as visible finish evidence.
- Deep floor-to-ceiling, overly deep, furniture-height, or unsupported elongated segments must route to `Clutter` unless another plausible active target-category review reason applies.
- `opening_orientation`, `color_contrast` or RGB spread fields, finish association, plausible width/height/sill bands, and optional `plane_offset_m` are required when reviewing or emitting a window-like candidate.
- Window-neighborhood labels must record the window anchor support IDs plus local RGB/color/frame evidence; unsupported nearby fragments remain finish labels only when finish evidence applies, otherwise target-category review or `Clutter`.
- Small point-count secondary window labels must be vertical, record shared window-instance evidence, and are valid only after a primary window instance exists.
- Horizontal opening-like or furniture-like surfaces must be rejected from door/window routing before label assignment.
- Small coplanar finish patches must record aligned finish/wall-plane evidence before recovering as `FinishSurfaceCandidate`; unsupported small patches remain `Clutter`.
- Small coplanar finish patches whose bottom is floor-adjacent and whose top remains below the configured furniture-height guard must remain `Clutter`, even if they are near or loosely coplanar with a finish/wall plane.
- `review_required_suppressed_below_scene_mid_height` and `review_required_suppressed_above_ceiling_band` outcomes must emit `Clutter`, not `ReviewRequired`.
- Review subtypes may drive inspection-only XYZ colors, but they do not change the authoritative `label` value in classification JSON/CSV.

## Candidate-Type Colored Point Cloud

Fields:

- `artifact_path`
- `format`: `xyzrgb`
- `palette`: map from label/candidate type to RGB triplet.
- `source_segment_classification_artifact`
- `source_segment_ids`
- `method_ids`

Validation:

- The artifact is inspection-only; JSON/CSV semantic label artifacts remain authoritative.
- Identical input and configuration must produce identical point colors for the same labels.
- Every color used in the XYZ output must exist in the paired palette mapping.
- Multiple labels may intentionally share one inspection RGB color when documented, such as `FinishSurface`/`FinishSurfaceCandidate` and `Ceiling`/`CeilingCandidate`.
- The paired palette mapping must not include `CableTray` for this feature.

## Ground Truth Scene

Fields:

- `scene_id`
- `source_xyz_path`
- `labels_path`
- `metadata_path`
- `point_count`
- `semantic_classes`
- `instance_ids`
- `warnings`

Validation:

- Every label row references a valid point index.
- Unknown or missing researcher labels are explicit.
- Duplicate points are allowed only when point order or duplicate disambiguation remains deterministic.

## Evaluation Label Map

Fields:

- `schema_version`
- `map_version`
- `researcher_labels`
- `pipeline_labels`
- `unmapped_policy`: `warn` or `fail`.
- `candidate_policy`: rule for scoring final, candidate, and review labels.
- `acceptable_category_matches`: normalized researcher categories that may be accepted as one or more different pipeline categories. Researcher `furniture` should primarily match pipeline `clutter`; `review` is acceptable only when a segment has plausible target-category evidence recorded in context.

Validation:

- Every active pipeline label maps to a normalized category, explicit ignore category, or explicit deferred category.
- Strict mode requires every encountered researcher class to map to a normalized category.
- Normalized categories are stable names suitable for confusion tables.

## Ground Truth Evaluation Report

Fields:

- `schema_version`
- `artifact_type`: `ground_truth_evaluation`.
- `scene_id`
- `created_at_utc`
- `inputs`
- `label_map`
- `matching`
- `summary`
- `category_metrics`
- `confusion_matrix`
- `segment_comparisons`
- `segmentation_diagnostics`
- `warnings`

Validation:

- Reports state matched and unmatched point counts.
- `segment_comparisons` preserve `segment_id`, original pipeline label, normalized pipeline category, researcher-majority label, normalized researcher category, purity, coverage, and status.
- `segmentation_diagnostics` distinguish over-segmentation, under-segmentation, mixed-label segments, unmatched pipeline segments, and unmatched researcher instances.
- Category metrics mark categories with no researcher support as `not_applicable`.
- Acceptable non-target matches are counted separately from direct true positives.
- Evaluation uses authoritative JSON/CSV labels, never inspection-only RGB colors.

## Registration Transform

Fields:

- `registration_id`
- `status`: `skipped`, `final`, `review_required`, or `failed`.
- `source_scan_id`
- `target_scan_id`
- `transform_matrix_4x4`
- `error_metrics`
- `method_ids`
- `source_imagery_ids`

Validation:

- Single-scan runs must emit `skipped`.
- Active phase does not require an as-designed/reference BIM model.

## Layout Candidate

Fields:

- `layout_candidate_id`
- `candidate_type`: `slab`, `storey`, `wall`, `floor`, `ceiling`, `line`, `zone`, `opening`.
- `geometry`
- `support_count`
- `fit_metrics`
- `topology_warnings`
- `source_segment_ids`
- `source_ids`
- `method_ids`
- `status`

Validation:

- Plane/surface candidates must include fit metrics.
- Line/topology candidates must preserve unresolved gaps.
- Opening/zone candidates are review-gated unless validation rules promote them.

## Storey Candidate

Fields:

- `storey_id`
- `lower_slab_id`
- `upper_slab_id`
- `z_min`
- `z_max`
- `tolerance`
- `source_cloud_index`
- `method_ids`
- `status`

## Space Candidate

Fields:

- `space_id`
- `storey_id`
- `boundary_vertices`
- `height`
- `area`
- `source_wall_ids`
- `snapping_distance`
- `status`

## MEP Candidate

Fields:

- `mep_candidate_id`
- `candidate_type`: `pipe`, `duct`, `elbow`, `tee`, `reducer`, `junction`, `unresolved_mep`.
- `axis`
- `radius`
- `width`
- `height`
- `length`
- `cross_section_metrics`
- `support_count`
- `inlier_ratio`
- `residual`
- `topology_hints`
- `source_segment_ids`
- `method_ids`
- `status`

Validation:

- Candidate must remain `review_required` when support is insufficient.
- Pipe/duct final promotion requires geometry fit metrics and high-confidence status.

## Project/Local Transform

Fields:

- `transform_id`
- `source_coordinate_system`
- `project_coordinate_system`
- `matrix_4x4`
- `units`
- `origin_policy`
- `status`

Validation:

- Every BIM handoff object must reference a project/local transform.
- Source coordinate traceability must be retained.

## BIM Handoff Object

Fields:

- `bim_object_id`
- `category`
- `ifc_entity`
- `revit_hint`
- `placement`
- `source_coordinates`
- `project_local_transform_id`
- `geometry`
- `parameters`
- `confidence`
- `status`
- `promotion_status`: `final_export`, `review_only`, or `blocked`.
- `source_candidate_ids`
- `source_provenance`
- `method_ids`
- `standard_references`

Validation:

- `final_export` requires validated high-confidence status.
- `final_export` uses configurable gates from `config/bim_export.yaml`, defaulting to `confidence >= 0.85`, required fit/support metrics for the object type, and no `review_required` or `blocked` flags.
- `review_only` objects are included in JSON/QA but excluded from final IFC/Revit element export.
- IFC output must declare schema/version.

## IFC/Revit QA Report

Fields:

- `schema_version`
- `run_id`
- `ifc_schema`
- `export_mode`
- `final_object_count`
- `review_only_count`
- `blocked_count`
- `export_gate_config`
- `warnings`
- `errors`
- `revit_point_cloud_link_status`
- `recap_rcp_rcs_status`

Validation:

- QA report must explain every blocked or review-only candidate.
- Revit point-cloud link status must distinguish E57 input from `.rcp`/`.rcs` Revit link artifacts.
