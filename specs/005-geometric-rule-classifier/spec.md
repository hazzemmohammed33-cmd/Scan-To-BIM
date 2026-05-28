# Feature Specification: Geometric Rule Segmenter and Classifier

**Feature Branch**: `005-geometric-rule-classifier`  
**Created**: 2026-05-17  
**Revised**: 2026-05-20
**Status**: Draft  
**Input**: User description: "Review the researches and determine a complete workflow for the geometric rule segmenter and classifier (literature in D:\ITI\pco data\researches\md), prioritizing newer research while using older papers for foundational concepts."

## Clarifications

### Session 2026-05-17

- Q: Should geometric rules replace learned BIM-Net for architectural classes, or only serve as fallback? -> A: Geometric rules become the **primary** architectural classification path when this feature is enabled; learned prediction may remain optional for comparison but does not own final architectural labels.
- Q: What is in scope for v1 versus later phases? -> A: v1 covers scan-quality gating, geometric preprocessing, part/instance segmentation, per-segment geometric features, rule-based labeling to the existing BIM vocabulary, residual routing, and reviewer artifacts. The 2026-05-19/20 research update promotes slab/storey, zone/space, opening, MEP/plumbing, and BIM handoff candidates into current scope as review-gated outputs, while complete final room graphs, complete MEP systems, and native Revit-family generation remain downstream unless validation support is strong.
- Q: Which semantic classes must v1 support? -> A: The current active classifier vocabulary supports visible `FinishSurface`/`FinishSurfaceCandidate`, floor, ceiling, stair, door/opening review, window, clutter, unknown, and review/deferred categories. Earlier wall/beam/column vocabulary is retained only for historical compatibility and evaluation mapping.

### Session 2026-05-19

- Q: Should this feature still avoid learned semantic models? -> A: Yes. There is no time or labeled data for model training; deep-learning papers may only contribute non-trained ideas such as quality metrics, voxelization, topology, or evaluation patterns.
- Q: Which research areas are now highest priority? -> A: Data cleaning/downsampling, deterministic segmentation, layout/registration through plane and line extraction, Revit/BIM integration, and rule-based MEP/plumbing candidates where research supports them.
- Q: Should point color be included as a segmentation/classification feature? -> A: Yes. RGB/intensity must be preserved and exposed to rules/review, especially for separating doors/openings from walls.
- Q: Should the spec cite references for implemented methods? -> A: Yes. Every method that this feature asks the implementation to use must list a supporting reference and DOI where available.
- Q: Does the 2026-05-19 research update expand the original v1 scope? -> A: Yes. Layout reconstruction and BIM/Revit handoff contracts are promoted into this feature's specification. MEP/HVAC remains candidate-level and review-safe, not a promise of complete automated MEP modeling.

### Session 2026-05-20

- Q: Can the pipeline accept E57 data as an industry-standard input? -> A: Yes. E57 is the preferred raw scan exchange input when available; the pipeline may normalize it into internal XYZ/PLY/LAZ-style artifacts for deterministic processing while preserving metric coordinates, RGB, intensity, scanner/source IDs, and provenance.
- Q: Should input/output industry standards be referenced? -> A: Yes. E57 input must cite ASTM E2807/E57; BIM exchange output must cite buildingSMART/ISO IFC, with Autodesk ReCap RCP/RCS documented as the Revit-side point-cloud linking path.
- Q: Is reference-model registration in current scope? -> A: No. Current registration scope is multi-scan alignment only. Methods that require an as-designed BIM/reference model are recorded as deferred research paths, not active requirements.
- Q: How should the newly added MEP/HVAC papers be used? -> A: Use deterministic geometry from the new papers for pipes, ducts, centerlines, cross-sections, joints, and Revit/Dynamo handoff. Vision-assisted work may contribute optional external semantic-hint transfer only when precomputed labels/images are supplied; no training or learned semantic inference is required.
- Q: How should the spec describe E57's AEC status? -> A: E57 is the preferred open/vendor-neutral AEC scan-exchange standard; Revit point-cloud linking still uses ReCap-indexed `.rcp`/`.rcs`.
- Q: What scan scale should the active phase target? -> A: Floor/zone-scale first: up to 250M raw points per run, with partitioning required above 50M.
- Q: How should coordinates be handled for BIM/Revit handoff? -> A: Preserve source scan coordinates and emit an explicit project/local transform for BIM handoff.
- Q: Which candidates become final IFC/Revit elements? -> A: Export only validated high-confidence objects as final IFC/Revit elements; include low-confidence candidates in JSON/QA as review-only.
- Q: How should smoke-test output directories be handled? -> A: Smoke-test directories under `.tmp/` are created at runtime only and must remain untracked; do not commit `.gitkeep` or generated artifacts there.
- Q: What is the default final-export confidence gate? -> A: Use configurable BIM export gates, defaulting to confidence >= 0.85 plus required fit/support metrics and no review-required flags.
- Q: Should US2 include an inspection-friendly colorized semantic XYZ output? -> A: Yes. US2 must emit a deterministic candidate-type-colored XYZ artifact for visual inspection, paired with JSON/CSV labels as the authoritative source.
- Q: How should HVAC candidates avoid taking over walls, floors, ceilings, and small fixtures? -> A: Early HVAC routing must be conservative: reject architectural planes and isolated short fixture-like blocks before HVAC labeling, and require duct/pipe-like extents with minimum run length, small cross-section, sufficient point support, and horizontal-run bias unless vertical runs are explicitly enabled.
- Q: How should finish/floor recovery, HVAC clearance, beam-like detection, and window/door review be ordered? -> A: Add a lightweight finish/structural-context pass before secondary labels: recover/promote obvious finish/floor/ceiling candidates first, then apply clearance to HVAC candidates, ceiling/span context to beam-like candidates, and color/depth contrast to window/door review candidates.
- Q: What is the next correction after visual QA showed grey finish patches and false beam/opening candidates? -> A: Finish-surface recovery is the first priority. Fragmented coplanar vertical finish patches below final thresholds must be recovered before beam-like/opening/HVAC rules run.
- Q: How should beam-like candidates avoid furniture and floor-to-ceiling false positives? -> A: Beam-like candidates must be near the ceiling, have bounded vertical Z-depth, have a bottom elevation in the upper room band, and either span between finish-surface candidates or run along a ceiling-side finish line; floor-to-ceiling, deep, furniture-height, or unsupported segments must become `Clutter` unless independent target-category evidence justifies review. Active outputs no longer emit `Beam`.
- Q: How should door/window review avoid furniture-like false positives? -> A: Door/window candidates must be vertical finish-plane-associated regions with expected width/height/sill bands plus color, gap, or slight plane-offset evidence; horizontal flat surfaces cannot be door/window candidates.
- Q: Should US2B directly label beam candidates as `Beam` when rules pass? -> A: No. This was originally review-only; as of the finish-surface pivot, active `Beam` labels are retired entirely and beam-like geometry is only advisory evidence for finish-surface recovery or review/clutter routing.
- Q: How should fragmented finish patches below final area thresholds be recovered? -> A: Recover fragmented coplanar vertical patches when aligned with an existing or recovered finish plane, even if each patch is below final area; do not recover isolated flat vertical furniture-like patches without finish context.
- Q: Should US2B directly label door/window candidates when color, size, and finish-plane checks pass? -> A: Door candidates now emit `Door` when door geometry, color/depth evidence, and floor-contact guards pass; uncertain opening-like regions remain `ReviewRequired`, and strong window candidates may emit `Window`.
- Q: Should visual QA colors change the semantic categories? -> A: No. Palette changes alone must not change categories; semantic category additions/removals require explicit spec decisions such as the permanent removal of `CableTray`.
- Q: Can the inspection XYZ use different colors for review subtypes while the authoritative label remains `ReviewRequired`? -> A: Yes. The inspection-only XYZ may color `ReviewRequired` points by `context_evidence.rule_outcome` or equivalent review subtype, while JSON/CSV labels remain authoritative and unchanged.
- Q: How should ceiling recovery avoid labeling lamps as ceiling candidates? -> A: Ceiling recovery must require room-boundary or large-footprint support before small overhead fixture segments can become `CeilingCandidate`; tiny overhead fixture segments become `Clutter` unless independent target-category evidence justifies review.
- Q: How should missed finish surfaces around windows, beams, and openings be recovered? -> A: Finish recovery must group thin vertical finish-line fragments across openings/objects, using extent/thickness/boundary support even when per-segment planarity is weak.
- Q: How should HVAC avoid low horizontal furniture or floor-like false positives? -> A: HVAC routing must run after architectural recovery and reject low, flat, short, or furniture-like horizontal patches unless later MEP fitting supplies pipe/duct support.

### Session 2026-05-21

- Q: How should cable-tray-like narrow vertical features be handled in the current office-scene classifier? -> A: Do not use `CableTray` as a classification category for this feature. Reuse the useful narrow-vertical/elongated-panel evidence for finish-associated `Door` or opening review, because the observed yellow segment is part of a door.
- Q: How should vertical segments near the top of the room be protected from false ceiling labels? -> A: `CeilingCandidate` requires horizontal orientation plus ceiling Z-band/footprint support; vertical segments near the ceiling must be routed to finish surface, opening review, target-category review, or clutter, never ceiling.
- Q: How should oversegmented finish surfaces be validated without forcing every fragment to satisfy the full finish area threshold? -> A: First group coplanar neighboring finish candidates into finish assemblies, then apply final finish area/support thresholds to the assembly. Isolated table/furniture fragments that do not join a valid finish assembly must become `Clutter`.
- Q: How should finish fragments above an unusual beam-like obstruction be recovered? -> A: Recover upper finish fragments when they are coplanar with the finish surface below, share approximate boundaries/line support, and together satisfy assembly support; the beam-like obstruction itself must not block finish-surface recovery.
- Q: How should column-like clutter strips be detected safely? -> A: Add a column-like evidence path for slender vertical elements that span most of the floor-to-ceiling height and sit between or adjacent to finish candidates; partial occlusion is allowed, but unsupported furniture-like verticals become `Clutter`.
- Q: Should `CableTray` remain a possible classifier/output category? -> A: No. Remove `CableTray` from active and future outputs for this feature; narrow vertical evidence should support door/opening review or door promotion, not cable-tray labels or palette colors.
- Q: How should over-merged ceiling/finish/window shells be handled? -> A: A segment with full-room vertical depth or mixed finish/ceiling extents must be split or reclassified before ceiling routing; dominant horizontal PCA alone is not enough for `CeilingCandidate`.
- Q: How should the old final-column rule be interpreted now? -> A: Superseded by the 2026-05-22 finish-surface pivot. Supported visible column-like surfaces emit `FinishSurfaceCandidate`; unsupported or incomplete verticals become `Clutter` unless independent target-category evidence justifies review.
- Q: How should upper finish recovery handle the still-missed strip above a beam-like obstruction? -> A: Run an upper finish-surface recovery retry that uses lower finish planes, same line/boundary support, and vertical coplanarity to recover the upper finish fragment from clutter.

### Session 2026-05-22

- Q: Should the geometric classifier keep trying to infer hidden structural beam/column semantics from visible surfaces? -> A: No. Retire active `Beam` and `Column` semantic promotion rules for this phase. The classifier should classify visible finish surfaces as `FinishSurface`/`FinishSurfaceCandidate` rather than claiming structural elements that may be hidden or only partially visible.
- Q: What replaces the prior wall category? -> A: Rename the active wall-surface category to `FinishSurface`; prior `Wall`/`WallCandidate` visual QA intent becomes `FinishSurface`/`FinishSurfaceCandidate`, preserving coplanar vertical and horizontal finish-surface recovery but avoiding structural wall/beam/column claims.
- Q: How should the horizontal surface above a door frame and below the ceiling be handled? -> A: If it is a visible finish planar surface below the ceiling band and associated with a nearby finish plane/opening span, recover it as `FinishSurfaceCandidate`/`FinishSurface` rather than clutter or beam.
- Q: How should small vertical or strip-like finish fragments be handled? -> A: Recover them as `FinishSurfaceCandidate` when their plane equation, normal orientation, and proximity fit an existing finish plane, even if the fragment is too small for a standalone final surface.
- Q: What happens to the previously beam-detected element that ground truth showed as clutter? -> A: It must remain `Clutter` or review, not beam and not finish surface, unless it satisfies visible finish-plane evidence.

### Session 2026-05-23

- Q: What should `ReviewRequired` mean after visual QA showed furniture and lamp fragments mixed with true uncertain building elements? -> A: `ReviewRequired` is reserved for segments with plausible evidence for a target BIM category that are blocked by conflicting or insufficient evidence. Obvious furniture, lamp fragments, low flat furniture-like patches, unsupported generic geometry, and non-target residuals should route to `Clutter` with a residual reason rather than review.
- Q: How should beam-like review output be handled now that active `Beam` labels are retired? -> A: Beam-like geometry near the ceiling or above openings should emit `FinishSurfaceCandidate` when it has visible finish-plane/assembly/span evidence. Unsupported beam-like geometry should route to `Clutter`; a generic "maybe beam" review bucket should not remain in the active output.

### Session 2026-05-24

- Q: How should remaining furniture-like review segments below the room midpoint be handled? -> A: A segment whose full Z extent is below the scan/scene mid-height must not emit `ReviewRequired`; it must become `Clutter` unless an explicit non-review target label has already been assigned.
- Q: How should lamp/fixture strips above the ceiling level be handled? -> A: A segment whose full Z extent is above the detected ceiling level must not emit `ReviewRequired`; it must become `Clutter` rather than review.
- Q: How should narrow wall strips avoid being misclassified as door/opening candidates? -> A: Door-like and door-panel-like candidates must satisfy a minimum 0.60 m width before emitting `Door`.
- Q: How should sofa-height objects avoid being misclassified as HVAC? -> A: HVAC candidates must be close to the ceiling service band; by default their top must be within 0.75 m of the detected ceiling level or they become `Clutter`.
- Q: How should clearly different cool/dark window surfaces avoid being absorbed into finish surfaces? -> A: Vertical wall-associated candidates with strong cool/dark or high-contrast RGB evidence may emit `Window` up to a 2.40 m height cap while still requiring plausible width and sill-band constraints.
- Q: How should thin painted column/finish strips avoid being promoted as neighboring window fragments? -> A: Window-neighbor promotion must require at least 0.40 m visible width and 0.50 m2 segment area before emitting `Window`.
- Q: How should visually distinct door panels avoid being absorbed into finish surfaces? -> A: Thin, floor-adjacent, color-distinct vertical panels with standard door width/height/area and room-boundary or nearby-finish support must emit `Door` before generic finish-surface promotion.
- Q: How should small grey wall pieces be handled when they are coplanar with other walls? -> A: Small, noisy, thin vertical fragments that are aligned to an existing finish/wall plane must recover as `FinishSurfaceCandidate` rather than generic `Clutter`.
- Q: Why did the office 3 wood door merge with the wall during segmentation? -> A: Region growing previously used normal/curvature evidence only; RGB/PCA color features were computed after segmentation, so they could classify a merged segment but could not split a color boundary. Segmentation must use an RGB boundary gate before PCA feature extraction.
- Q: Should door candidates keep a separate `DoorOpeningReview` category? -> A: No. `DoorOpeningReview` is retired as an active output; door/opening evidence that passes the door rules emits `Door`, while uncertain opening-like evidence remains `ReviewRequired`.
- Q: How should elevated wall/corner panels avoid false `Door` labels? -> A: Door-panel-like candidates must start close to the floor using a configurable bottom-gap guard, defaulting to 0.20 m above the detected floor band; higher wall fragments route to finish/review/clutter instead.
- Q: How should mixed wall/window segments avoid turning the whole wall into `Window`? -> A: RGB-aware segmentation defaults to a stricter 25 RGB-distance gate, and authoritative `Window` routing is capped to plausible window-scale segment area; oversized mixed wall/window leftovers route through finish/review/clutter instead of `Window`.
- Q: How should low table/furniture strips avoid finish-surface recovery? -> A: Connected vertical finish-strip recovery requires the candidate to reach a configurable minimum top height above the floor, defaulting to 1.00 m, before aggregate finish support can promote it.
- Q: How should correctly segmented but noisy/large Office 2 windows avoid falling back to finish surface? -> A: Direct color-based windows allow a 5.00 m2 max segment area and 0.50 planarity minimum when width, height, sill, linearity, and strong RGB/glass evidence still pass; larger room-scale mixed wall/window bodies remain blocked.
- Q: How should close oversegmented window panes in offices 1 and 4 be counted? -> A: Treat close pane/frame fragments as one physical window instance. The classifier keeps visually valid fragments labelled `Window`, records shared `window_instance_id`/role/member evidence, and counts physical windows by distinct instance ID rather than by raw yellow segment count.
- Q: How should Office 3 avoid selecting a beige wall patch as the fallback window while missing the real large glass panel? -> A: No-window fallback must require strong average glass-like color in addition to RGB spread/range, and direct strong-color routing may exceed the generic 5.00 m2 area cap only up to a guarded 7.00 m2 cap when average color is cool/dark, blue-shifted, or high-contrast.
- Q: How should top or continuation pane pieces be recovered when they are correctly segmented but too small to be standalone windows? -> A: After the primary physical window is selected, nearby skinny secondary fragments may become `Window` only when they are cool/dark or blue-shifted glass-like pieces with RGB spread/range support, share the primary `window_instance_id`, and cannot create a new physical window.

## Research-Informed Workflow (Target Behavior)

The workflow below synthesizes the newer 2024-2026 review/layout notes with older foundational scan-to-BIM papers. Newer sources are weighted more strongly for active stage ordering and layout decisions; older sources provide algorithmic foundations.

| Stage | Purpose | Literature pattern | Pipeline outcome |
| ----- | ------- | ------------------ | ---------------- |
| 1. Ingest and quality gate | Read preferred open/vendor-neutral AEC scan-exchange input and reject or flag scans that cannot support reliable geometry | ASTM E57 input exchange; Indoor scan-to-BIM reviews; VOX2BIM+ vertical/voxel concepts | Raw E57/fallback scan normalized with provenance; scan passes/fails with diagnostics; floor/ceiling height bands available |
| 2. Cleaning and downsampling | Remove noise and normalize density | Statistical/radius/conditional filters; voxel-grid downsampling | Cleaned/reduced point cloud with counts, parameters, and method references |
| 3. Feature preservation | Keep geometry and appearance evidence | PCA normals/eigenfeatures; color-aware door detection | XYZ, normals, PCA features, roughness/curvature, RGB/intensity available to rules |
| 4. Part and instance segmentation | Group points into candidate elements | Adaptive region growing, RANSAC shape fitting, coplanar merge | Segments/candidates with stable IDs and source provenance |
| 5. Layout and registration | Align multiple source scans when present and reconstruct architectural structure | ICP refinement, optional image-feature matching for multi-scan imagery, Cloud2BIM slab/storey/finish-surface/zone/opening flow, plane detection, surface fitting, layout extraction, iterative RANSAC line segmentation | Multi-scan registration transforms when needed, finish/floor/ceiling candidates, storey/zone/opening candidates, vector layout/topology artifacts |
| 6. Rule-based classification | Assign visible-surface-oriented labels from geometry, context, and color evidence | Z-bands, normal/extent rules, finish/structural-context recovery, surface-clearance rules, beam-like ceiling/span/depth context, color/topology review rules | Segment/candidate labels with confidence, context evidence, rule provenance, and residual status |
| 7. Rule-based MEP candidates | Extract visible pipe/duct candidates without learning | Plumbing pipeline rules, cylinder fitting, endpoint/elbow inference | Pipe/duct/elbow candidates with fit metrics or `review_required` status |
| 8. Revit/BIM handoff | Prepare candidates for BIM tools | Rule-based geometry-to-BIM mapping; IFC4 open exchange; Revit/ReCap point-cloud linking constraints | `segments.json`, `layout_graph.json`, `bim_handoff.json`, optional IFC4 export, Revit/IFC QA |
| 9. Reviewer artifacts | Make failures and uncertainty visible | Semi-automatic scan-to-BIM verification | Semantic point cloud, classification table, residual summaries, topology warnings |

This feature specifies what the workflow must deliver for operators and downstream BIM preparation. The implementation should use deterministic code or deterministic scripts, not manual agent-only processing.

## Method Reference Registry

Every implemented method in this feature must emit a method/reference ID that resolves to this registry.

| Method ID | Method Required by Spec | Reference |
| --- | --- | --- |
| `io.e57_input` | E57 raw scan ingest as the preferred open/vendor-neutral AEC point-cloud exchange input, with preservation of metric coordinates, RGB/intensity, scanner/source IDs, and provenance | ASTM E2807-11(2019), "Standard Specification for 3D Imaging Data Exchange, Version 1.0" |
| `io.recap_rcp_rcs_link` | Revit-side point-cloud linking through ReCap-indexed `.rcp`/`.rcs` files when Revit visualization/reference of the original scan is needed | Autodesk ReCap supported file formats; Autodesk Revit "Insert a Point Cloud File" documentation |
| `clean.statistical_outlier` | Statistical filtering for local-density noise removal | Li et al. 2021, DOI `10.3390/info12060235`; Yerokhin et al. 2018 F-transform filtering, DOI not available in local notes |
| `clean.radius_outlier` | Radius filtering for sparse isolated points, with octree density variant for large scans | Szutor and Zichar 2023, DOI `10.3390/data8100149`; Li et al. 2021, DOI `10.3390/info12060235` |
| `clean.conditional_passthrough` | Conditional/pass-through filtering by bounds or explicit predicates | Li et al. 2021, DOI `10.3390/info12060235` |
| `downsample.voxel_grid` | Voxel-grid downsampling with representative points | Truong-Hong and Lindenbergh 2022, DOI `10.1016/j.aei.2021.101490`; Kang et al. 2020 review, DOI `10.3390/ijgi9050330` |
| `segment.adaptive_region_growing` | Region growing with normals, roughness/curvature, connectivity, and local adaptive thresholds | Dimitrov and Golparvar-Fard 2015, DOI `10.1016/j.autcon.2014.12.015`; Macher et al. 2015, DOI `10.5194/isprsannals-II-5-W3-191-2015`; Poux et al. 2022, DOI `10.1016/j.autcon.2022.104250` |
| `features.pca_normals` | PCA normal estimation and eigenfeature descriptors | Dimitrov and Golparvar-Fard 2015, DOI `10.1016/j.autcon.2014.12.015`; Thomson and Boehm 2015, DOI `10.3390/rs70911753` |
| `features.color_rgb_intensity` | RGB/intensity preservation and color-aware review/classification | Quintana et al. 2018, DOI `10.1016/j.autcon.2017.10.016` |
| `features.multiscale_curvature_roughness` | Multi-scale roughness/curvature descriptors for detailed architectural/structural and MEP-rich scenes | Dimitrov and Golparvar-Fard 2015, DOI `10.1016/j.autcon.2014.12.015` |
| `classify.structural_context_pass` | Lightweight post-segmentation context pass that recovers/promotes finish, floor, and ceiling candidates before secondary HVAC/beam-like/opening labels | Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x`; Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303` |
| `classify.coplanar_structural_assembly` | Group coplanar neighboring finish/floor/ceiling fragments into assemblies, apply area/support thresholds to the assembly, and reject isolated furniture-like fragments that cannot join a valid assembly | Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x`; Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303` |
| `classify.mixed_orientation_split` | Detect and split or block over-merged segments that combine ceiling-like horizontal support with finish/window side extents before assigning final candidates | Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x`; Dimitrov and Golparvar-Fard 2015, DOI `10.1016/j.autcon.2014.12.015`; Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303` |
| `classify.column_context_pass` | Column-like visible-surface context from slender vertical elements with high floor-to-ceiling span ratio and between-finish, adjacent-finish, or room-boundary support | Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Kang et al. 2020 review, DOI `10.3390/ijgi9050330`; Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x` |
| `classify.post_beam_wall_recovery` | Retry upper finish-fragment recovery after beam-like context is available so coplanar upper finish fragments are recovered instead of remaining generic clutter | Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x` |
| `classify.hvac_wall_clearance` | Reject early HVAC candidates that are too close to recovered finish candidates unless later MEP fitting proves a valid routed service element | Kang et al. 2020, DOI `10.3390/app10217422`; Wang et al. 2021, DOI `10.1016/j.autcon.2021.103615` |
| `classify.beam_span_ceiling_context` | Beam-like candidate review using ceiling proximity, bounded vertical depth, upper-room bottom-height, horizontal elongation, finish-span context, or ceiling-side finish-line context | Kang et al. 2020 review, DOI `10.3390/ijgi9050330`; Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238` |
| `classify.opening_color_depth_review` | Door/window review using vertical finish-plane association, RGB/intensity contrast, gap or inset/outset evidence, expected width/height/sill bands, and explicit rejection of horizontal furniture-like planes | Quintana et al. 2018, DOI `10.1016/j.autcon.2017.10.016`; Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `identify_openings_flowchart.mmd` |
| `classify.window_instance_consolidation` | Consolidate close window-classified or window-plausible segment fragments into one physical window instance with primary/secondary `Window` roles and shared instance evidence | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; Quintana et al. 2018, DOI `10.1016/j.autcon.2017.10.016`; Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x` |
| `layout.z_band_quality` | Floor/ceiling/storey inference by vertical distribution or voxelized cuts | Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; VOX2BIM+ 2023 local notes, DOI not recorded |
| `layout.cloud2bim_slab_detection` | Slab detection using Z histogram peaks, horizontal-surface candidates, slab top/bottom/thickness, and polygon hull extraction | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `slab_detection_flowchart.mmd` |
| `layout.cloud2bim_storey_split` | Storey segmentation between detected slab bounds with tolerance offsets | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `point_cloud_story_segmentation_flowchart.mmd` |
| `layout.plane_surface_fit` | Plane detection and surface fitting for walls, floors, ceilings | Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x`; Kang et al. 2020 review, DOI `10.3390/ijgi9050330` |
| `layout.wall_vertical_distribution` | Wall extraction by vertical continuity and clutter rejection | Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238` |
| `layout.cloud2bim_wall_contours` | Storey-level wall extraction from height-banded 2D histograms, morphology, contours, line segments, colinear merging, parallel grouping, wall axes/thicknesses, and intersection adjustment | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `identify_walls_flowchart.mmd` |
| `layout.iterative_ransac_lines` | 2D wall projection, iterative RANSAC line segmentation, merging, topology restoration | Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Tsai 1994, DOI `10.1016/0031-3203(94)90115-5` |
| `layout.cloud2bim_zone_boundaries` | Zone/space candidates from processed wall centerlines, snapping distance, space boundaries, space dimensions, and segments-in-space adjustment | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `identify_zones_flowchart.mmd` |
| `layout.opening_gap_candidates` | Opening/door candidates from wall faces, projected wall points, x/z histograms, width/height/aspect thresholds, and color/depth evidence; review-first, not automatic final door modeling | Nezerka and Zbirovsky 2025 Cloud2BIM, DOI `10.1016/j.autcon.2025.106303`; local Cloud2BIM `identify_openings_flowchart.mmd`; Gao et al. 2024, DOI `10.1016/j.jobe.2024.109238`; Quintana et al. 2018, DOI `10.1016/j.autcon.2017.10.016` |
| `registration.icp_refinement` | Deterministic rigid registration refinement for multi-scan alignment | Rusinkiewicz and Levoy 2001, DOI not available in local notes; Besl and McKay 1992, DOI `10.1117/12.57955` |
| `registration.image_feature_matching` | Optional RGB/photo-assisted multi-scan registration using SIFT/SURF feature matching when source imagery exists | Lowe 2004, DOI `10.1023/B:VISI.0000029664.99615.94`; Bay et al. 2008, DOI `10.1016/j.cviu.2007.09.014` |
| `mep.pipe_cylinder_fit` | Pipe candidates using region growing plus RANSAC cylinder fitting | Kang et al. 2020, DOI `10.3390/app10217422`; Son and Kim 2016, DOI `10.1016/j.autcon.2016.05.010`; Schnabel et al. 2007, DOI `10.1111/j.1467-8659.2007.01016.x` |
| `mep.normal_region_growing_pipe` | Pipe extraction using normal-based region growing and cylindrical surface fitting | Kawashima, Kanai, and Date 2014, DOI `10.7315/jcde.2014.002` |
| `mep.pipe_run_similarity_joints` | Pipe-run primitive extraction using normal-orientation similarity, primitive placement, and T/curved/boundary joint recovery | Qiu, Zhou, and Neumann 2014, DOI `10.1007/978-3-319-10578-9_2` |
| `mep.axis_tracing_connections` | Pipe connection recognition by tracing fitted axes, arc-line elbow completion, and isolated-axis cleanup | Kawashima, Kanai, and Date 2014, DOI `10.7315/jcde.2014.002` |
| `mep.centerline_component_rules` | Pipeline component segmentation into straight pipes, elbows, reducers, and tees from centerlines/radii | Son and Kim 2016, DOI `10.1016/j.autcon.2016.05.010`; Qiu, Zhou, and Neumann 2014, DOI `10.1007/978-3-319-10578-9_2`; Kawashima, Kanai, and Date 2014, DOI `10.7315/jcde.2014.002` |
| `mep.cross_section_slice_fit` | Pipe/duct regular-component extraction from 2D slices, circle/rectangular cross-sections, Hough/fit checks, and 3D integration | Wang et al. 2021, DOI `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022, DOI `10.1016/j.autcon.2021.103997` |
| `mep.duct_obb_fit` | Rectangular duct candidates using elongated OBB/profile rules and slice/profile support metrics | Kang et al. 2020, DOI `10.3390/app10217422`; Wang et al. 2021, DOI `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022, DOI `10.1016/j.autcon.2021.103997` |
| `mep.endpoint_elbow_rules` | Endpoint proximity, direction, intersection, and fitted-axis rules for pipe/elbow candidates | Kang et al. 2020, DOI `10.3390/app10217422`; Son and Kim 2016, DOI `10.1016/j.autcon.2016.05.010`; Kawashima, Kanai, and Date 2014, DOI `10.7315/jcde.2014.002` |
| `mep.external_semantic_hint_transfer` | Optional rough MEP location hints from precomputed RGB/depth semantic labels mapped to LiDAR points; active only when labels are supplied and no training/inference is required | Wang, Wang, Cheng, Song, and Yin 2022, DOI `10.1016/j.autcon.2021.103997` |
| `mep.model_based_object_finding_deferred` | Deferred model-based object finding for cluttered construction point clouds when an as-designed/reference model is available | Sharif et al. 2017, DOI `10.1111/mice.12306` |
| `bim.rule_mapping` | Mapping geometric candidates to BIM object type/properties | Kang et al. 2020, DOI `10.3390/app10217422`; Jung et al. 2014, DOI `10.1016/j.autcon.2014.02.021` |
| `bim.dynamo_revit_reconstruction` | Dynamo/Revit reconstruction from point-cloud-derived candidate geometry | Wang et al. 2021, DOI `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022, DOI `10.1016/j.autcon.2021.103997`; Rocha and Mateus 2024, DOI `10.3390/app14104078`; Rocha, Mateus, and Ferreira 2024, DOI `10.3390/ijgi13020054` |
| `bim.ifc_revit_handoff` | IFC4/Revit-ready handoff with placement, category, dimensions, provenance, and method references | buildingSMART IFC/ISO 16739; Jung et al. 2014, DOI `10.1016/j.autcon.2014.02.021`; Thomson and Boehm 2015, DOI `10.3390/rs70911753`; Wang et al. 2021, DOI `10.1016/j.autcon.2021.103615`; Rocha and Mateus 2024, DOI `10.3390/app14104078` |

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Clean and Downsample Point Clouds (Priority: P1)

As a scan-to-BIM operator, I want configurable cleaning and downsampling before segmentation so that noise, isolated points, and excessive density do not destabilize geometric extraction.

**Why this priority**: Segmentation, layout, and BIM handoff are only as reliable as the cloud handed to them.

**Independent Test**: Run a representative indoor scan through statistical filtering, radius filtering, conditional filtering, and voxel-grid downsampling; verify cleaned/reduced artifacts and a cleaning report with method IDs.

**Acceptance Scenarios**:

1. **Given** a scan with isolated outliers, **When** statistical filtering runs, **Then** removed point counts and parameters are recorded with `clean.statistical_outlier`.
2. **Given** sparse floating noise, **When** radius filtering runs, **Then** points without enough neighbors inside the configured radius are removed and counted with `clean.radius_outlier`.
3. **Given** explicit ROI or pass-through bounds, **When** conditional filtering runs, **Then** excluded points are removed and the predicate is recorded with `clean.conditional_passthrough`.
4. **Given** a dense scan, **When** voxel-grid downsampling runs, **Then** a reduced cloud is written while preserving RGB/intensity fields when present and recording `downsample.voxel_grid`.

---

### User Story 2 - Run Deterministic Segmentation and Classification (Priority: P1)

As a scan-to-BIM operator, I want to segment and classify indoor scan regions using geometry, color evidence, and documented rules alone, so that architectural labels do not depend on a learned model.

**Why this priority**: The project needs a shippable offline path and does not have training data/time for a learned classifier.

**Independent Test**: Run segmentation/classification on a representative indoor room with learned prediction disabled and verify segment labels, feature records, and semantic point artifacts are produced.

**Acceptance Scenarios**:

1. **Given** a cleaned indoor scan that passes quality gate, **When** geometric classification runs, **Then** every segment receives a supported BIM label or explicit unknown/clutter/review residual label.
2. **Given** floor and ceiling height bands, **When** a horizontal segment lies near the floor band with floor-like geometry, **Then** it is labeled floor with documented confidence and method references.
3. **Given** a vertical planar segment with finish-surface-like normal and extent, **When** rules are applied, **Then** it is labeled `FinishSurface` or `FinishSurfaceCandidate` unless residual conditions apply.
4. **Given** colored points, **When** adjacent regions have similar geometry but different RGB/intensity distributions, **Then** color evidence is preserved for rule evaluation or review flags.
5. **Given** large flat floors, ceilings, finish surfaces, fragmented architectural planes, or isolated small fixture-like blocks, **When** early classification runs, **Then** those regions are routed to finish/structural candidate, review, or clutter states rather than `HvacCandidate`.
6. **Given** flat vertical finish patches currently below final finish thresholds or split around openings/objects, **When** the finish-context pass finds coplanarity and alignment with an existing or recovered finish plane, **Then** they are promoted to `FinishSurfaceCandidate` or `FinishSurface` rather than left as generic `Clutter`; isolated flat vertical furniture-like patches without finish context remain `Clutter` unless they preserve plausible target-category evidence.
7. **Given** a flat horizontal segment at the lowest reliable Z band, **When** it has floor-like support but is fragmented or below final area thresholds, **Then** it is promoted to `FloorCandidate` rather than left as generic `Clutter`.
8. **Given** an elongated early HVAC candidate near recovered finish candidates, **When** its distance to architectural finish surfaces is below the configured clearance threshold, **Then** it is rejected or downgraded before MEP/HVAC fitting.
9. **Given** an elongated horizontal element near the ceiling, **When** beam-like context checks show bounded Z-depth, upper-room bottom elevation, and finish-surface support, **Then** it emits `FinishSurfaceCandidate` only if visible finish-plane evidence passes; otherwise it becomes `Clutter` and must not become HVAC, `Beam`, or generic beam review.
10. **Given** a wall-associated vertical region with RGB/intensity contrast, expected opening dimensions, or slight inset/outset from the wall plane, **When** color/depth opening review runs, **Then** US2B marks passing door evidence as `Door`, uncertain opening evidence as `ReviewRequired`, and strong window evidence as `Window`; horizontal furniture-like surfaces become `Clutter`.
11. **Given** a large overhead horizontal segment that spans most room boundaries even when edge/noise points reduce planarity, **When** structural-context recovery runs, **Then** it is promoted to `CeilingCandidate` before clutter/HVAC/beam routing; small overhead fixture segments without room-boundary support become `Clutter`.
12. **Given** a finish surface split by a window, door, beam-like obstruction, board, or occluding furniture, **When** vertical fragments share a finish line, thin depth, and room-boundary support, **Then** the upper/lower/side fragments are promoted to `FinishSurfaceCandidate` before opening/HVAC routing.
13. **Given** a vertical or mixed finish/ceiling segment near the ceiling band, **When** it has full-room vertical depth, vertical side extents, window/finish side faces, or lacks thin horizontal ceiling support, **Then** it MUST NOT be labeled `CeilingCandidate`; it is split or routed to finish surface, opening review, target-category review, or clutter based on evidence.
14. **Given** multiple finish fragments on the same plane that are adjacent or boundary-aligned, **When** their combined assembly satisfies finish-surface area/support thresholds, **Then** the fragments are kept as `FinishSurfaceCandidate`/`FinishSurface`; isolated table/furniture fragments that cannot join a valid finish assembly become `Clutter`.
15. **Given** a finish surface has a beam-like obstruction in front of it or below part of it, **When** an upper fragment is coplanar with the lower finish surface and shares approximate boundary/line support, **Then** the upper fragment is recovered as finish-surface candidate evidence rather than left as generic clutter.
16. **Given** a narrow vertical door-panel-like segment previously resembling cable-tray geometry, **When** it is wall/opening-associated, floor-adjacent, and has plausible door dimensions plus color/depth contrast, **Then** it is routed to `Door`; `CableTray` is never emitted by this feature.
17. **Given** a slender vertical segment adjacent to or between finish/room-boundary supports and spanning most floor-to-ceiling height, **When** column-like context checks pass, **Then** it is labeled `FinishSurfaceCandidate`; unsupported or incomplete column-like verticals become `Clutter` unless independent target-category evidence justifies review.
18. **Given** a ceiling-dominant segment also contains a vertical wall/window side because region growing over-merged architectural surfaces, **When** classification runs, **Then** the mixed segment is split into orientation-compatible candidates or blocked from `CeilingCandidate` until the vertical points are separated.
19. **Given** a finish fragment above a beam-like obstruction remains clutter after the first finish pass, **When** upper finish recovery runs, **Then** the fragment is recovered as `FinishSurfaceCandidate` if it is coplanar with the finish surface below and shares the same line/boundary support.
20. **Given** a wall/window region has strong RGB spread, glass/frame-like color evidence, plausible window dimensions, and wall-plane association or slight offset, **When** opening classification runs, **Then** it may emit `Window` with `classify.opening_color_depth_review` evidence; mixed wall/window/ceiling shells remain blocked from `CeilingCandidate` and their inspection-only XYZ colors must not mark vertical points as ceiling.
20a. **Given** a large but correctly segmented glass panel exceeds the generic 5.00 m2 window cap, **When** its average RGB is strongly glass-like and width/height/sill/shape gates pass, **Then** it may emit `Window` up to the guarded strong-color area cap; beige wall-colored patches with only RGB spread/range evidence must not become the fallback window.
20b. **Given** a selected primary physical window with nearby small top/continuation pane fragments, **When** the fragments are skinny, close to the selected instance, glass-colored, and have RGB texture support, **Then** they are promoted only as `secondary_fragment` `Window` members sharing the primary `window_instance_id`.
21. **Given** visual QA is inspecting finish-surface output, **When** a segment is labeled `FinishSurface` or `FinishSurfaceCandidate`, **Then** both use the same finish inspection color while JSON/CSV labels preserve the promotion state for export safety.
22. **Given** a mixed finish/window segment contains cool or dark floor-adjacent trim/strip points, **When** inspection-only window coloring runs, **Then** points below the configured sill-height guard remain finish/review colored and are not colored as `Window`.

---

### User Story 3 - Reconstruct Architectural Layout From Geometry (Priority: P1)

As a BIM modeler, I want walls, floors, ceilings, and layout lines reconstructed through traditional geometry so that BIM handoff starts from interpretable surfaces and topology.

**Why this priority**: The layout/registration research is the strongest and most important part of this phase.

**Independent Test**: Run registration/layout reconstruction on a room scan and verify any required transforms, floor/ceiling bands, wall planes, projected 2D line segments, topology restoration, and fit metrics.

**Acceptance Scenarios**:

1. **Given** floor and ceiling point distributions, **When** Z-band detection runs, **Then** candidate bands are found or the run fails with clear quality diagnostics.
2. **Given** wall-like points, **When** plane detection and surface fitting run, **Then** wall/floor/ceiling candidates include plane equations, support counts, residual metrics, and source IDs.
3. **Given** projected wall points, **When** iterative RANSAC line segmentation runs, **Then** vector line segments are produced with endpoints, support points, merge decisions, and method references.
4. **Given** non-Manhattan or incomplete rooms, **When** topology restoration runs, **Then** unsupported gaps remain warnings rather than being forced into false closed polygons.
5. **Given** multiple scans from the same project, **When** registration is requested, **Then** the output includes transform matrices, fit/error metrics, source IDs, and `registration.icp_refinement` or `registration.image_feature_matching` as applicable.
6. **Given** a multi-storey or slab-rich scan, **When** Cloud2BIM-style slab/storey extraction runs, **Then** slab candidates include polygon hull, bottom Z, thickness, source points, and method references, and storey point clouds are bounded between adjacent slabs.
7. **Given** extracted wall centerlines, **When** zone extraction runs, **Then** space candidates include vertices, height, storey, source walls, snapping parameters, and method references.
8. **Given** wall faces with possible doors/windows, **When** opening detection runs, **Then** opening candidates include width, height, type, wall reference, histogram thresholds, and review/final status.

---

### User Story 4 - Generate Rule-Based MEP/HVAC Candidates (Priority: P2)

As a pipeline reviewer, I want visible plumbing/HVAC-like elements detected with rule-based geometry where possible so that MEP candidates can be reviewed or handed off without learned MEP segmentation.

**Why this priority**: MEP is important to BIM/Revit handoff, but rule-based HVAC research is thinner than architectural layout research.

**Independent Test**: Run candidate detection on a scan with visible pipes or ducts and verify cylinder/duct fit metrics plus endpoint/topology candidates.

**Acceptance Scenarios**:

1. **Given** cylindrical point clusters, **When** pipe fitting runs, **Then** the candidate includes axis, radius, length, residual, inlier ratio, and `mep.pipe_cylinder_fit`.
2. **Given** elongated rectangular clusters, **When** duct fitting runs, **Then** a rectangular profile/OBB candidate is emitted with width, height, length, confidence metrics, and `mep.duct_obb_fit`.
3. **Given** adjacent straight pipe candidates, **When** endpoint/topology rules run, **Then** possible elbows or plumbing connections are reported with `mep.endpoint_elbow_rules`, `mep.axis_tracing_connections`, or `mep.pipe_run_similarity_joints`.
4. **Given** regular pipe or duct candidates with enough cross-section evidence, **When** slice-based fitting runs, **Then** profiles and 3D integration metrics are emitted with `mep.cross_section_slice_fit`.
5. **Given** insufficient support, **When** a MEP candidate cannot be fitted, **Then** it remains `review_required` rather than being silently exported.

---

### User Story 5 - Hand Off to Revit/BIM Software (Priority: P1)

As a Revit/BIM user, I want deterministic geometry candidates exported through documented BIM handoff contracts so that Revit integration can be tested without guessing how pipeline labels map to BIM objects.

**Why this priority**: The pipeline is only useful if outputs can become BIM elements or reviewable BIM candidates in Revit/BIM tools.

**Independent Test**: Produce `segments.json`, `layout_graph.json`, `bim_handoff.json`, optional IFC4 output, and a Revit/IFC QA report from a representative scan.

**Acceptance Scenarios**:

1. **Given** reconstructed architectural candidates, **When** BIM handoff export runs, **Then** each candidate includes category, geometry, units, placement, parameters, provenance, and method references.
2. **Given** MEP fit candidates, **When** BIM handoff export runs, **Then** pipes and ducts map to BIM categories with profile geometry and review status.
3. **Given** an exported IFC or Revit-ready JSON, **When** it is imported or inspected, **Then** geometry/category warnings are recorded in a BIM QA artifact.
4. **Given** a future Revit add-in is not ready, **When** export mode is IFC or neutral JSON, **Then** the same handoff contract remains usable by later Revit-native integration.
5. **Given** the original scan must be viewed in Revit, **When** point-cloud linking is requested, **Then** the QA artifact records whether ReCap-indexed `.rcp`/`.rcs` files exist or must be generated from E57.
6. **Given** handoff objects are exported, **When** source coordinates differ from the BIM working origin, **Then** each export includes source coordinate metadata and a project/local transform used for placement.
7. **Given** low-confidence or unsupported candidates, **When** IFC/Revit export runs, **Then** those candidates remain in JSON/QA review artifacts and are not promoted to final IFC/Revit elements.

---

### User Story 6 - Compare Against Optional Learned Path (Priority: P3)

As a researcher evaluating methods, I want geometric classification to remain authoritative while optional learned output stays separate for comparison.

**Why this priority**: Comparison is useful, but must not block or override the deterministic implementation.

**Independent Test**: Enable any optional learned output on the same scan and verify geometric labels remain the promoted architectural handoff output while learned output is visibly separate when present.

**Acceptance Scenarios**:

1. **Given** learned prediction is available but geometric-primary mode is enabled, **When** results are produced, **Then** handoff-oriented architectural labels follow geometric rules.
2. **Given** learned prediction is unavailable, **When** the same configuration runs, **Then** geometric classification completes successfully without configuration changes.

---

### User Story 7 - Evaluate Against Researcher Ground Truth (Priority: P3)

As a scan-to-BIM developer, I want to compare the pipeline's segmentation and classification outputs against researcher-labelled TXT annotations so that I can see where our classifier says segment X is Y but the researcher ground truth says Z.

**Why this priority**: Visual QA tells us what looks wrong, but researcher-labelled data gives a repeatable benchmark for improving the rule-based segmenter/classifier.

**Independent Test**: Convert one researcher-labelled room into ordered XYZ/label sidecars, run the pipeline on the matching raw input, then generate an evaluation report with per-segment predicted labels, researcher-majority labels, overlap metrics, segmentation diagnostics, and category confusion summaries.

**Acceptance Scenarios**:

1. **Given** a pipeline segment classification artifact and matching researcher labels, **When** ground-truth evaluation runs, **Then** every matched pipeline segment reports segment id, pipeline label, researcher-majority label, normalized categories, point support, purity, coverage, and match/mismatch status.
2. **Given** a pipeline segment whose normalized label differs from the researcher-majority category, **When** evaluation runs, **Then** the report includes a row showing segment id, pipeline label Y, researcher label Z, supporting point counts, and available classifier evidence.
3. **Given** one researcher instance is split across multiple pipeline segments, **When** evaluation runs, **Then** the report flags over-segmentation and lists the contributing segment ids.
4. **Given** one pipeline segment contains multiple researcher classes or instances, **When** evaluation runs, **Then** the report flags under-segmentation or mixed-label segmentation and lists dominant and secondary researcher labels.
5. **Given** pipeline candidate/review labels such as `FinishSurfaceCandidate`, `Door`, or `ReviewRequired`, **When** evaluation runs, **Then** the configured evaluation label map normalizes categories for scoring while preserving the original pipeline label in detailed output.
6. **Given** researcher labels for non-permanent furniture-like objects such as board, chair, table, or bookcase, **When** evaluation runs, **Then** those labels normalize to `furniture` and prefer pipeline `Clutter`; `ReviewRequired` is accepted only with explicit target-category ambiguity evidence, while false finish/structural promotions remain mismatches.

### Edge Cases

- Scans with missing or unreliable floor/ceiling structure must not invent false horizontal labels.
- Thin objects, furniture, temporary clutter, and low-support patches must not be promoted to structural classes without rule support.
- Large flat architectural planes and isolated short fixture-like blocks must not be labeled `HvacCandidate`; HVAC candidates must show duct/pipe-like proportions, continuity/run length, support count, and horizontal-run bias before later MEP fitting unless vertical runs are explicitly enabled.
- Finish/structural candidate recovery must run before HVAC, beam-like, and opening refinements so finish/floor/ceiling context is available to downstream rules.
- Ceiling recovery must consider room-boundary/footprint support before tiny overhead fixtures can become `CeilingCandidate`; large ceiling spans may be recovered from clutter even when merged edge/noise points reduce planarity.
- Finish-surface recovery must group thin vertical finish-line fragments around windows, beams, whiteboards, and furniture occlusions; low-planarity vertical spans with finish-line/boundary support should become `FinishSurfaceCandidate` rather than clutter.
- Finish-surface recovery must support coplanar assemblies: per-segment finish candidates may be below the final area threshold, but a neighboring coplanar assembly must satisfy final finish support before fragments are trusted; isolated table/furniture fragments must not become finish surfaces.
- Upper finish fragments above beam-like obstructions must be recoverable when they are coplanar with the finish surface below and share approximate boundary/line support, including a retry for fragments missed before obstruction context exists.
- Vertical or mixed finish/ceiling segments must not be labeled `CeilingCandidate`; ceiling candidates require horizontal orientation, bounded ceiling-like Z-depth or ceiling-band point purity, and footprint/room-boundary support.
- `CableTray` is not a supported output category for this feature; cable-tray-like vertical/elongated evidence may be reused only for door/opening review or door promotion.
- Column-like candidates require slender vertical geometry plus floor-to-ceiling span and finish or room-boundary support; supported visible cases emit `FinishSurfaceCandidate`, while unsupported furniture-like verticals become `Clutter` unless another plausible target-category ambiguity remains.
- Wall-adjacent elongated objects must not remain `HvacCandidate` when they are within the configured wall-clearance threshold and lack independent pipe/duct fit evidence.
- Beam-like candidates must be near the ceiling, have bounded vertical depth, have bottom elevation in the upper room band, and either span between finish candidates or run along a ceiling-side finish line; active outputs emit `FinishSurfaceCandidate` when visible finish-plane evidence passes, and elongated objects that fail ceiling/depth/span context become `Clutter` rather than `Beam` or generic beam review.
- Window/door candidates may use color contrast, finish-plane gap evidence, and slight plane offset, but must be vertical finish-associated candidates with plausible opening dimensions; absence of offset alone must not block review because not all windows protrude from the plane.
- Strong window candidates may use RGB spread/statistics, glass/frame color cues, plausible dimensions, and finish-plane association to emit `Window`; mixed over-merged shells may show inspection-only finish/window/ceiling point hints, but vertical point normals must never be colored as ceiling.
- `FinishSurfaceCandidate` and `FinishSurface` represent visible finish geometry at different promotion states; the inspection XYZ may color them identically, but JSON/CSV must keep the distinction for review and final-export gates.
- Inspection-only window hints must satisfy a sill-height guard so low floor-adjacent strips on a window wall are not colored as windows.
- Coplanar finish patches split by segmentation may remain separate candidates, but layout artifacts must make fragmentation visible.
- Door, window, and stair labels must not be fabricated when geometry/color/topology evidence is insufficient; deferred or unknown is acceptable.
- MEP/plumbing regions are candidate/review outputs unless fit support is strong enough for BIM handoff.
- IFC/Revit final export must not promote low-confidence or unsupported candidates; review-only JSON/QA artifacts preserve them for human inspection.
- Single-scan inputs must record registration as skipped unless multiple scans are supplied.
- Non-Manhattan layouts must not be forced into orthogonal rooms unless a rule explicitly declares that assumption.
- Conditional filters must be explicit and reproducible; hidden manual cropping is not acceptable.
- Large scans above 50M raw points must use spatial partitioning, voxelization, or equivalent bounded-memory processing rather than all-pairs point operations.
- Classification must remain deterministic: identical inputs and configuration produce identical labels and artifacts.
- Active classifier output must not claim hidden structural `Beam` or `Column` semantics from visible finish geometry. Visible finish surfaces on walls, columns, soffits, beam faces, or door-frame-adjacent spans are evaluated as `FinishSurface`/`FinishSurfaceCandidate`; unsupported non-finish geometry becomes `Clutter` unless independent target-category evidence justifies review.
- Researcher annotations may contain duplicate coordinates or repeated XYZ/RGB rows; evaluation must preserve point order or deterministic duplicate disambiguation.
- Researcher classes may use names that do not exactly match pipeline labels, such as lowercase S3DIS-style labels or annotation instance suffixes.
- Pipeline downsampling or filtering may remove points; evaluation must report matched, omitted, and unavailable points rather than forcing false one-to-one scores.
- Candidate/review labels represent uncertainty and must be scored through an explicit label map without hiding their original promotion state.
- Non-permanent furniture-like researcher labels may be evaluated as `furniture`; `Clutter` handling is preferred, `ReviewRequired` is acceptable only with target-category ambiguity evidence, and structural promotion remains a mismatch.
- `*_semantic_candidates.xyz` colors are inspection-only and must not be treated as the authoritative source for ground-truth evaluation.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST define a documented end-to-end geometric workflow from ingest through BIM/Revit handoff, aligned with the Research-Informed Workflow table.
- **FR-002**: The system MUST use scan-quality gating before emitting architectural labels or handoff objects, with fail-fast behavior when mandatory quality checks fail.
- **FR-003**: The system MUST implement statistical outlier filtering, radius outlier filtering, conditional/pass-through filtering, and voxel-grid downsampling as configurable preprocessing stages.
- **FR-004**: The system MUST preserve RGB and intensity fields when present and expose them to segmentation/classification/review artifacts.
- **FR-005**: The system MUST produce disjoint segments or candidates suitable for per-segment geometric feature extraction and labeling.
- **FR-006**: The system MUST compute descriptors sufficient for rule decisions: normals, PCA eigenfeatures, planarity, linearity, sphericity, verticality, extent, height, roughness/curvature when available, density, and color/intensity summaries/spread statistics when available.
- **FR-007**: The active segmentation/classification path MUST NOT require new deep-learning training or learned inference.
- **FR-008**: The system MUST classify or route segments into `FinishSurface`/`FinishSurfaceCandidate`, floor, ceiling, stair, door/opening, window, clutter, unknown, review/deferred, and MEP/HVAC candidate categories as supported by visible evidence; active `Beam` and `Column` semantic promotion is retired for this phase.
- **FR-009**: The system MUST use scene context from quality preflight, including floor and ceiling height bands when available, as inputs to classification rules.
- **FR-010**: The system MUST reconstruct layout candidates using plane detection/surface fitting, projected line segment detection, and Cloud2BIM-style slab/storey/wall/zone/opening extraction where the scan provides enough support.
- **FR-011**: The system MUST emit layout artifacts containing candidate geometry, fit metrics, support counts, topology warnings, source IDs, configurable parameters, and method references.
- **FR-012**: When multiple scans or multi-scan source imagery are provided, the system MUST emit deterministic registration artifacts with transforms, error metrics, source IDs, and method references; registration MUST be skipped explicitly for single-scan inputs or when no registration input exists.
- **FR-013**: The system MUST support rule-based MEP/HVAC candidate outputs for pipe, duct, and elbow/connection candidates where geometric support exists; early HVAC candidate routing MUST reject floor/ceiling/wall planes and isolated short fixture-like blocks by requiring duct/pipe-like extents, minimum run length, small cross-section, sufficient point support, and horizontal-run bias unless vertical runs are explicitly enabled.
- **FR-014**: The system MUST route low-confidence, unsupported, or out-of-scope regions to explicit residual or `review_required` categories rather than forcing labels.
- **FR-015**: The system MUST propagate segment/candidate labels to point-level semantic artifacts for visualization and downstream consumption, including a deterministic candidate-type-colored XYZ artifact for visual inspection.
- **FR-016**: The system MUST emit a segment classification table that lists segment identifier, assigned class, confidence or decision tier, residual reason when applicable, and method/reference IDs.
- **FR-017**: The system MUST export BIM/Revit-ready handoff artifacts containing category, placement, units, geometry, parameters, status, source provenance, and method/reference IDs.
- **FR-018**: When geometric-primary mode is enabled, learned prediction MUST NOT override geometric labels for handoff without an explicit separate feature.
- **FR-019**: The system MUST remain runnable without learned sidecars.
- **FR-020**: The system MUST produce deterministic outputs for identical inputs, configuration, and artifact versions.
- **FR-021**: Pipeline behavior, stages, artifacts, and routing/handoff contracts MUST be reflected in the canonical architecture documentation as part of implementation.
- **FR-022**: Every implemented method MUST have a reference ID from the Method Reference Registry; emitted IDs MUST be resolvable in the spec.
- **FR-023**: The system MUST accept E57 as the preferred open/vendor-neutral AEC scan-exchange input when available, preserving metric coordinates, RGB, intensity, scanner/source identifiers, registration metadata when present, and provenance; fallback/internal formats such as `.xyz` MUST be documented as normalized processing artifacts rather than the only industry input.
- **FR-024**: IFC export MUST identify the IFC schema/version and standards reference used for exchange; Revit point-cloud QA MUST distinguish standards-based E57 input from ReCap `.rcp`/`.rcs` files used for Revit linking.
- **FR-025**: The active phase MUST support floor/zone-scale runs up to 250M raw points; runs above 50M raw points MUST use partitioned or bounded-memory processing and record partition parameters in preprocessing artifacts.
- **FR-026**: BIM handoff artifacts MUST preserve source scan coordinate metadata and emit an explicit project/local transform for Revit/IFC placement; transformed coordinates MUST remain traceable to the original scan coordinates.
- **FR-027**: IFC/Revit final-element export MUST include only validated high-confidence objects; low-confidence, unsupported, or review-required candidates MUST remain available in JSON/QA artifacts without being promoted to final BIM elements.
- **FR-028**: Final BIM export promotion gates MUST be configurable in `config/bim_export.yaml`, default to minimum confidence `0.85`, require object-type fit/support metrics, and reject candidates with `review_required`, `blocked`, unsupported geometry, or failed quality/schema status.
- **FR-029**: The system MUST run a finish/structural-context pass before secondary HVAC/opening refinements, using recovered finish, floor, and ceiling candidates as context.
- **FR-030**: The system MUST recover flat vertical or horizontal architectural segments from generic clutter into `FinishSurfaceCandidate`, `FloorCandidate`, or `CeilingCandidate` when their geometry and scene context support architectural interpretation but final promotion is not yet safe; finish-surface recovery MUST support fragmented coplanar finish patches below final area thresholds when aligned with an existing or recovered finish plane, while isolated flat vertical furniture-like patches without finish context become `Clutter` unless another plausible target-category ambiguity remains.
- **FR-031**: The system MUST reject or downgrade early HVAC candidates that fall within a configurable clearance distance from finish candidates unless a later MEP fitting stage supplies independent pipe/duct support.
- **FR-032**: The system MUST route beam-like candidates using ceiling proximity, bounded vertical Z-depth, upper-room bottom elevation, horizontal elongation, and finish-surface support; these candidates MUST emit `FinishSurfaceCandidate` only when visible finish-plane evidence passes, while floor-to-ceiling, overly deep, furniture-height, or unsupported elongated segments MUST become `Clutter` rather than being forced to `Beam` or generic beam review.
- **FR-033**: The system MUST flag finish-surface-associated door/window candidates using vertical finish-plane association, color/intensity contrast or RGB spread, opening-size heuristics, plane gap evidence, and optional inset/outset distance without requiring protrusion for every window; door candidates MUST emit `Door` when door-specific geometry and floor-contact guards pass, uncertain opening evidence remains `ReviewRequired`, and strong window candidates MAY emit `Window` when plausible dimensions plus RGB/glass/frame and finish-plane evidence are present; horizontal flat surfaces MUST NOT be routed to door/window labels.
- **FR-034**: The system MUST keep semantic label categories unchanged when only improving visual QA colors; palette changes affect only inspection RGB output and paired palette metadata, while explicit label-contract changes such as removing `CableTray` MUST be documented in spec, plan, validation, and artifacts.
- **FR-035**: The inspection-only candidate-colored XYZ MAY use `context_evidence` review subtypes such as beam-like review, opening review, HVAC downgrade, or generic review to assign distinct visual colors, but the paired JSON/CSV `label` field MUST remain the authoritative semantic category.
- **FR-036**: The system MUST recover room-boundary-supported ceiling spans before clutter/HVAC/beam routing, using footprint/room-boundary support and ceiling Z-band evidence; small overhead fixture segments without sufficient footprint support MUST NOT be promoted to `CeilingCandidate`.
- **FR-037**: The system MUST recover finish-line-supported vertical fragments around windows, doors, beams, boards, and occluding furniture into `FinishSurfaceCandidate` when they share thin depth, vertical extent, and room-boundary/finish-line support, even when per-segment planarity is weak.
- **FR-038**: The system MUST reject low, flat, short, or furniture-like horizontal patches from `HvacCandidate` before MEP fitting unless a later MEP fitting stage supplies independent pipe/duct support.
- **FR-039**: The system MUST NOT emit `CableTray` as a classification label, semantic XYZ palette entry, final BIM category, or review subtype for this feature; cable-tray-like narrow/elongated evidence MAY support wall-associated `Door` or opening review only.
- **FR-040**: The system MUST prohibit vertical, near-vertical, or mixed wall/ceiling segments from being labeled `CeilingCandidate`; ceiling recovery requires horizontal orientation, ceiling Z-band support, room-footprint/room-boundary support, and either bounded ceiling-like Z-depth or point/subsegment evidence that vertical side faces have been split away.
- **FR-041**: The system MUST group neighboring coplanar finish/floor/ceiling candidate fragments into assemblies and apply final area/support thresholds to the assembly, not only to individual fragments; isolated furniture-like fragments that cannot join a valid assembly MUST become `Clutter` unless another plausible target-category ambiguity remains.
- **FR-042**: The system MUST recover finish-above-beam-like fragments when they are coplanar with lower finish fragments and share approximate boundary or finish-line support, without letting the occlusion block finish recovery; if the first finish pass misses the fragment, a retry MUST use adjacent lower finish context before final clutter routing.
- **FR-043**: The system MUST identify column-like candidates using slender vertical geometry, floor-to-ceiling span evidence, and between-finish, adjacent-finish, or room-boundary support; supported visible cases MUST emit `FinishSurfaceCandidate`, while unsupported or furniture-like vertical segments MUST become `Clutter` unless another plausible target-category ambiguity remains.
- **FR-044**: The system MUST detect over-merged mixed-orientation structural segments before final candidate coloring; when a segment contains both ceiling-like horizontal support and full-height wall/window side extents, it MUST be split into orientation-compatible candidates or blocked from `CeilingCandidate` until vertical points are separated.
- **FR-045**: The inspection-only semantic XYZ split for mixed-orientation segments MUST use point normal orientation before applying ceiling color; vertical points in a mixed finish/window/ceiling segment MUST be colored as finish/window/review hints, never as ceiling or `CeilingCandidate`.
- **FR-046**: The inspection-only semantic XYZ MUST color `FinishSurface` and `FinishSurfaceCandidate` with the same finish color while preserving distinct authoritative labels and promotion states in JSON/CSV artifacts.
- **FR-047**: The inspection-only mixed-segment window-color hint MUST apply a sill-height guard so floor-adjacent strips or base trim below plausible window height are not colored as `Window`.
- **FR-048**: The system MUST support deterministic evaluation against researcher-labelled TXT-derived ground truth for a matching raw scan or room.
- **FR-049**: Ground-truth evaluation MUST compare authoritative pipeline segment classification artifacts against researcher labels rather than relying on inspection-only colors.
- **FR-050**: Ground-truth evaluation MUST use an explicit evaluation label map that normalizes researcher classes and pipeline final/candidate/review labels into comparable categories while preserving original labels.
- **FR-050A**: Ground-truth evaluation MUST support acceptable non-target category matches so researcher `furniture` labels such as board, chair, table, and bookcase prefer pipeline `Clutter`; `ReviewRequired` is acceptable only when context evidence records plausible target-category ambiguity, without hiding false structural promotions.
- **FR-051**: Ground-truth evaluation MUST report per-segment comparison rows containing segment id, pipeline label, researcher-majority label, normalized categories, matched point count, purity, coverage, and match/mismatch status.
- **FR-052**: Ground-truth evaluation MUST report segmentation diagnostics for over-segmentation, under-segmentation, mixed-label segments, unmatched pipeline segments, and unmatched researcher instances.
- **FR-053**: Ground-truth evaluation MUST report point/category confusion counts and per-category metrics for categories present in pipeline output or researcher labels.
- **FR-054**: Ground-truth evaluation MUST fail fast with clear diagnostics when required inputs are missing, malformed, refer to different scenes, fall below the configured match threshold, or contain unmapped labels in strict mode.
- **FR-055**: Ground-truth evaluation MUST record ground-truth source paths, pipeline artifact paths, label-map version, point matching method, matched/unmatched counts, and evaluation parameters in the report.
- **FR-056**: The classifier MUST rename active wall-surface semantics to `FinishSurface`/`FinishSurfaceCandidate` and preserve original finish-surface recovery behavior for coplanar vertical planes and supported small fragments.
- **FR-057**: The classifier MUST retire active beam and column promotion rules; beam-like or column-like geometry MAY contribute finish-plane evidence when visible finish-surface criteria pass, but MUST otherwise route to `Clutter` or `ReviewRequired`.
- **FR-058**: The classifier MUST recover horizontal finish surfaces above door/opening frames and below the ceiling band when they are planar, near a finish/opening span, and not part of the ceiling plane.
- **FR-059**: The classifier MUST recover small vertical finish strips when their plane equation, normal orientation, and proximity fit an existing finish plane, even when the segment is too small to satisfy standalone surface thresholds.
- **FR-060**: The classifier MUST recover connected finish fragments from `Clutter`/`ReviewRequired` only when the fragment has finish-compatible shape and a nearby finish support assembly reaches the configured aggregate area threshold; the aggregate area threshold MUST NOT be a standalone promotion rule.
- **FR-061**: Horizontal finish recovery MUST allow upper door-frame, soffit, and trim-like surfaces below the ceiling band even when per-segment planarity is weak, provided they are connected to a supported finish assembly and are above low/furniture bands.
- **FR-062**: Thin vertical finish strips along door frames, window returns, and finish edges MUST recover as `FinishSurfaceCandidate` when they are slender, vertical or near-vertical, and connected to a supported finish surface assembly.
- **FR-063**: Window-neighborhood promotion MUST require a plausible window anchor plus local color/glass/frame or frame-shape evidence; pure proximity to a `Window`/opening-like segment MUST NOT be sufficient to relabel clutter/review points as `Window`.
- **FR-064**: `ReviewRequired` MUST be reserved for segments with plausible evidence for an active target category (`FinishSurface`, `Floor`, `Ceiling`, `Door`, `Window`, MEP candidate, layout/opening candidate) that cannot be safely promoted because evidence is conflicting or incomplete; non-target furniture/lamp/fixture residuals MUST route to `Clutter`.
- **FR-065**: Beam-like review routing MUST be retired from active output. Beam-like geometry with visible finish-plane, ceiling-side finish-line, above-opening, or connected assembly evidence MUST route to `FinishSurfaceCandidate`; beam-like geometry without such visible finish evidence MUST route to `Clutter`.
- **FR-066**: The classifier MUST suppress `ReviewRequired` for segments whose entire Z extent is below the scene mid-height or above the detected ceiling level, routing those cases to `Clutter` with explicit suppression evidence.
- **FR-067**: Door routing MUST require at least 0.60 m candidate width for both opening-span and door-panel-like paths before emitting `Door`.
- **FR-068**: HVAC candidate routing MUST require a ceiling-service-band proximity gate, defaulting to max 0.75 m from the detected ceiling level to candidate top; lower duct/pipe-like false positives MUST route to `Clutter` with ceiling-distance evidence.
- **FR-069**: Strong-color window routing MUST allow vertical wall-associated candidates with cool/dark or high-contrast RGB evidence to emit `Window` up to 2.40 m height, provided width and sill-band constraints remain plausible.
- **FR-070**: Window-neighbor promotion MUST require at least 0.40 m visible width and 0.50 m2 segment area before emitting `Window`; thinner paint/finish strips MUST remain finish/review/clutter according to their primary evidence.
- **FR-071**: Direct color-based window routing MUST require surface-shape evidence before emitting `Window`, defaulting to planarity at least 0.50 and linearity at most 0.50 so noisy glass/frame panes can pass while strip-like painted finish/column surfaces route through finish/clutter logic instead.
- **FR-072**: Door-panel routing MUST run before generic finish-surface promotion for thin, floor-adjacent, color-distinct vertical panels that satisfy standard door width/height/area constraints and have room-boundary or nearby-finish support.
- **FR-073**: Small coplanar finish recovery MUST recover thin vertical fragments as `FinishSurfaceCandidate` when they are aligned to an existing finish/wall plane, even if the individual patch is too noisy or small for regular wall-fragment planarity/area thresholds.
- **FR-074**: Region-growing segmentation MUST optionally apply RGB boundary evidence before PCA feature extraction, defaulting on with a 25 RGB-distance threshold, so coplanar but color-distinct surfaces such as a wood door, painted wall, and window/glass panel can split into separate segments.
- **FR-075**: Door-panel-like routing MUST require the candidate bottom to be no more than 0.20 m above the detected floor band by default, configurable through `door_panel_max_floor_gap_m`, before emitting `Door`.
- **FR-076**: Window instance consolidation MUST group close window-classified or window-plausible fragments into one physical window instance, emit at most one `primary` `Window` role for that instance, and record `window_instance_id`, `window_instance_role`, `window_instance_member_ids`, and `window_instance_score` in `context_evidence`; visually valid secondary close fragments MAY remain labelled `Window` with `secondary_fragment` role, while physical window counts MUST use distinct `window_instance_id` values.

### Key Entities

- **Raw Scan Input**: Original scan file, preferably E57, with coordinate units, optional color/intensity, scanner/source identifiers, and provenance before normalization.
- **Scan Quality Report**: Preflight outcome with pass/fail, diagnostics, quality metrics, and height-band metadata used by rules.
- **Cleaning Report**: Preprocessing artifact recording filters, downsampling, counts, parameters, and method IDs.
- **Reduced Cloud**: Cleaned/downsampled point cloud retaining XYZ and available RGB/intensity fields.
- **Segment**: A disjoint point subset with identifier, point count, and geometric context.
- **Segment Feature Record**: Geometry and color descriptors for one segment used by classification rules.
- **Layout Candidate**: Finish-surface, floor, ceiling, opening, or line/topology candidate derived from plane/line/surface fitting.
- **Storey Candidate**: A bounded subset of the point cloud between slab surfaces, with source slab references, Z limits, tolerance parameters, and method IDs.
- **Space Candidate**: A room/zone candidate derived from wall centerlines and boundaries, with vertices, height, storey, source walls, snapping parameters, and method IDs.
- **Registration Transform**: Alignment artifact containing source/target identifiers, transform matrix, registration method, error metrics, and quality/status flags.
- **Project/Local Transform**: Coordinate transform used for BIM/Revit placement, linking source scan coordinates to the project/local working origin while preserving traceability.
- **MEP Candidate**: Pipe, duct, elbow, or unresolved MEP-like cluster produced by geometric rules.
- **Segment Classification**: Final or residual label, confidence tier, method IDs, and audit metadata for one segment/candidate.
- **Semantic Point Label Set**: Point-level class assignment derived from segment/candidate decisions; JSON/CSV label records are authoritative.
- **Candidate-Type Colored Point Cloud**: Inspection-only XYZ/RGB artifact where RGB encodes candidate type using a deterministic palette; color is a visualization aid, not the authoritative label contract.
- **Residual Routing Summary**: Aggregated view of unknown, clutter, low-confidence, review-required, and out-of-scope regions.
- **Finish Surface Context Record**: Lightweight per-run or per-segment context linking recovered finish surfaces, floor, ceiling, and opening candidates to source segments, nearby support surfaces, clearance distances, and rule evidence used before secondary labels are assigned.
- **Finish Surface Assembly**: A deterministic grouping of coplanar neighboring finish-surface fragments with aggregate area, support counts, plane equation, boundary support, and source segment IDs used to validate finish planes and small finish strips.
- **Window Instance**: A deterministic grouping of close window-classified or window-plausible segment fragments representing one physical window, with one primary `Window` role and optional secondary `Window` fragments for oversegmented panes/frames.
- **Ground Truth Scene**: Researcher-labelled room or scan with source points, semantic class labels, optional instance identifiers, and source annotation provenance.
- **Evaluation Label Map**: Versioned mapping between researcher labels, pipeline labels, candidate/review labels, and normalized evaluation categories.
- **Segment Comparison**: Per-segment evaluation record containing predicted label, researcher-majority label, normalized categories, overlap counts, purity, coverage, status, and evidence summary.
- **Segmentation Diagnostic**: Ground-truth comparison record that identifies split, merge, mixed-label, or unmatched segment/instance cases.
- **Ground Truth Evaluation Report**: Human-readable and machine-readable artifact summarizing point, segment, segmentation, and category-level agreement against researcher labels.
- **BIM Handoff Object**: Revit/IFC-ready object with category, placement, geometry, parameters, provenance, and method IDs.
- **Industry Standard Reference**: Standards citation or documentation link attached to input/output artifacts, including ASTM E57/E2807 for raw scan exchange, buildingSMART/ISO IFC for BIM exchange, and Autodesk ReCap/Revit documentation for Revit point-cloud links.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a representative benchmark indoor room, geometric-primary processing completes and produces cleaning, segment, classification, layout, and point-semantic artifacts without any learned model.
- **SC-002**: At least 90% of segments in a benchmark room receive a non-empty label or explicit residual/review status with an auditable decision record.
- **SC-003**: Cleaning reports list statistical, radius, conditional, and voxel-grid methods with parameters and count deltas.
- **SC-004**: Wall, floor, and ceiling candidates include fit metrics, support counts, source IDs, and method references.
- **SC-005**: Layout output includes projected line/topology artifacts with support counts and warnings for unresolved gaps.
- **SC-006**: When registration is requested, registration output includes transforms, residual/error metrics, source IDs, status, and method IDs; when not requested, the run records an explicit registration-skipped status.
- **SC-007**: Cloud2BIM-style layout outputs include slab/storey/wall/zone/opening candidates with extraction parameters, source IDs, review/final status, and method IDs when those candidate types are enabled and supported by the scan.
- **SC-008**: MEP/HVAC candidate fitting emits cylinder or duct metrics when candidates are present and routes unsupported candidates to review.
- **SC-009**: BIM handoff exports include category, placement, units, geometry, status, provenance, method IDs, and the IFC/Revit standard or documentation reference used for every exported object or QA path.
- **SC-010**: 100% of emitted method IDs resolve to the Method Reference Registry in this spec.
- **SC-011**: When mandatory quality gate fails, 100% of runs stop before architectural/BIM handoff artifacts are presented as final deliverables.
- **SC-012**: Re-running the same scan with unchanged configuration produces identical classification tables for row count, segment IDs, labels, and confidence tiers.
- **SC-013**: Canonical architecture documentation describes the geometric workflow stages, artifact names, Revit/BIM handoff intent, registration policy, Cloud2BIM-derived layout candidates, and primary-vs-learned routing policy after implementation.
- **SC-014**: An E57 smoke input can be ingested or deterministically converted into the normalized internal cloud while preserving coordinates, RGB/intensity when present, source IDs/provenance, and `io.e57_input` in the ingest report.
- **SC-015**: Registration documentation and artifacts do not require or imply an as-designed/reference model in the active phase; model-based object finding remains explicitly deferred.
- **SC-016**: A representative 50M-250M point floor/zone-scale scan completes preprocessing with partition metadata, bounded-memory processing status, and no all-pairs neighbor operations.
- **SC-017**: BIM handoff exports include source coordinate metadata, project/local transform matrix, units, and placement status for every exported object.
- **SC-018**: 100% of low-confidence, unsupported, and `review_required` candidates are excluded from final IFC/Revit element export while remaining visible in JSON/QA review artifacts.
- **SC-019**: BIM export QA reports record the configured final-export gate values, including confidence threshold, required fit/support checks, and each excluded candidate's gate failure reason.
- **SC-020**: US2 smoke runs produce a deterministic candidate-type-colored XYZ artifact whose palette mapping is documented in the paired semantic label artifact and remains stable across identical reruns.
- **SC-021**: In a representative room smoke run, obvious flat wall and floor fragments are not left as generic clutter when they satisfy structural-context candidate rules, including coplanar wall patches aligned to an existing or recovered wall plane even when individual patches are below final wall area.
- **SC-022**: In a representative room with no visible HVAC, wall-adjacent elongated beam/trim-like elements are rejected or downgraded from `HvacCandidate` by the wall-clearance rule.
- **SC-023**: Beam-like review candidates include ceiling-distance, bounded Z-depth, bottom-height, and span-mode evidence; active outputs do not emit final `Beam` labels, and candidates failing visible finish-surface checks are not promoted to `Beam` or `FinishSurfaceCandidate`.
- **SC-024**: Door/window-like candidates include vertical wall association plus color/intensity contrast or RGB spread, plausible opening dimensions, gap evidence, or plane-offset evidence; passing door evidence emits `Door`, strong window evidence may emit `Window`, uncertain opening evidence remains `ReviewRequired`, horizontal furniture-like surfaces are not labeled as door/window candidates, and absence of plane offset alone does not prevent review.
- **SC-025**: Visual QA palette updates do not silently change classification categories: JSON/CSV labels remain authoritative, paired palette metadata documents RGB-only inspection color changes, and explicit label-contract removals such as `CableTray` are validated.
- **SC-026**: When review-subtype colors are used in `*_semantic_candidates.xyz`, the paired classification artifact records enough palette/context metadata to explain why a `ReviewRequired` segment appears with a subtype-specific inspection color.
- **SC-027**: In the representative office smoke run, the dominant overhead ceiling span is emitted as `CeilingCandidate` or `Ceiling`, and small lamp/fixture segments are not emitted as `CeilingCandidate`.
- **SC-028**: In the representative office smoke run, major finish fragments around windows/openings/beam-like obstructions are emitted as `FinishSurfaceCandidate` or `FinishSurface` rather than generic `Clutter` when they satisfy finish-line support rules.
- **SC-029**: In the representative no-HVAC office smoke run, low horizontal furniture/floor-like patches are not emitted as `HvacCandidate`; unsupported furniture-like cases become `Clutter`.
- **SC-030**: In the representative office smoke run, no vertical, near-vertical, or full-room-depth mixed finish/ceiling segment is emitted as `CeilingCandidate`; the misclassified blue side/window segment is split or routes to finish surface, opening review, target-category review, or clutter with evidence.
- **SC-031**: Finish-surface candidate assemblies record aggregate coplanar support, and at least one finish surface split by a beam/window/opening includes upper/lower/side fragments as `FinishSurfaceCandidate`/`FinishSurface` when the assembly satisfies the configured support threshold.
- **SC-032**: Door-panel-like narrow vertical segments that previously appeared as `CableTray`-colored candidates are emitted as `Door`; `CableTray` label count is zero and no `CableTray` inspection palette color is used.
- **SC-033**: Column-like vertical strips spanning most of the room height with adjacent-finish, between-finish, or room-boundary support are emitted as `FinishSurfaceCandidate` with `classify.column_context_pass` evidence, while unsupported furniture-like verticals become `Clutter`.
- **SC-034**: The representative office smoke run records zero `CeilingCandidate` segments whose `size_z` spans most of the room height or whose source points include unsplit finish/window side faces.
- **SC-035**: The representative office smoke run recovers the finish fragment above the beam-like obstruction as `FinishSurfaceCandidate`/`FinishSurface` or emits a targeted upper-finish review record with coplanar lower-finish evidence rather than generic `Clutter`.
- **SC-036**: In the representative office smoke run, no vertical point in a mixed finish/window/ceiling segment is colored as ceiling in `*_semantic_candidates.xyz`; top-slice ceiling color is limited to horizontal-normal points, and vertical side points use finish/window/review inspection colors.
- **SC-037**: In the representative office smoke run, `FinishSurface` and `FinishSurfaceCandidate` share the same finish inspection color, while the segment classification JSON still distinguishes final finish surfaces from candidate/review finish fragments.
- **SC-038**: In the representative office smoke run, yellow window-colored points in mixed finish/window segments appear only above the sill-height guard; floor-adjacent lower strips on the window finish surface remain finish/review colored.
- **SC-039**: For a labelled room with at least 95% matchable points, ground-truth evaluation produces per-segment comparison rows for 100% of pipeline segments that contain matched points.
- **SC-040**: Ground-truth evaluation identifies top predicted-versus-actual category confusions for every category with at least 100 matched researcher points.
- **SC-041**: Ground-truth evaluation distinguishes classifier disagreements from segmentation split/merge diagnostics for every segment whose researcher-majority category differs from the normalized pipeline category.
- **SC-042**: A developer can answer "segment X is labelled as Y by our pipeline but actually Z according to researchers" from the detailed evaluation report without opening the point cloud viewer.
- **SC-043**: In the representative office smoke run, active classifier outputs contain zero final `Beam` or `Column` labels; visible finish faces formerly routed through beam/column logic are `FinishSurface`/`FinishSurfaceCandidate` when finish-plane evidence passes or `Clutter`/review otherwise.
- **SC-044**: The horizontal finish surface above the door frame and below the ceiling band is recovered as `FinishSurfaceCandidate`/`FinishSurface` rather than generic clutter when it is planar and associated with the adjacent finish/opening span.
- **SC-045**: Small vertical finish strips coplanar or near-coplanar with a neighboring finish plane are recovered as `FinishSurfaceCandidate`, while the previously false beam/clutter element remains `Clutter` or review unless it satisfies finish-surface evidence.
- **SC-046**: In the representative office smoke run, connected horizontal and thin vertical finish fragments recovered from clutter/review include `assembly_area_m2`, `assembly_support_count`, orientation, and support segment IDs in context evidence.
- **SC-047**: Window-neighborhood recovery emits `Window` only with window-anchor evidence, RGB/color/frame evidence, vertical opening orientation, and wall/anchor association context; unsupported nearby fragments remain finish/review/clutter.
- **SC-048**: In the representative office smoke run, furniture/lamp-like low horizontal, flat horizontal, and unsupported generic residuals are `Clutter` rather than `ReviewRequired`, while differently colored or isolated wall-like fragments remain reviewable only when they preserve plausible finish/opening/layout evidence.
- **SC-049**: In the representative office smoke run, no active segment uses `beam_like_review` or a "maybe beam" review bucket; beam-like visible finish faces become `FinishSurfaceCandidate` with finish evidence, and unsupported beam-like fragments become `Clutter`.
- **SC-050**: In the representative office smoke run, no `ReviewRequired` segment has its full Z extent below scene mid-height or fully above the detected ceiling level; those rows emit `Clutter` with `review_required_suppressed_below_scene_mid_height` or `review_required_suppressed_above_ceiling_band` evidence.
- **SC-051**: In the representative office smoke run, no door/opening review candidate has width below 0.60 m.
- **SC-052**: In the representative office smoke run, sofa-height or other low non-ceiling duct/pipe-like shapes do not emit `HvacCandidate`; below-ceiling-service-band cases emit `Clutter` with `hvac_candidate_rejected_below_ceiling_service_band` evidence.
- **SC-053**: In the representative office smoke runs, clearly cool/dark wall-associated window surfaces that satisfy width and sill constraints emit `Window` rather than being absorbed as `FinishSurface`.
- **SC-054**: In the representative office smoke runs, thin painted column/finish strips below 0.40 m visible width or 0.50 m2 area do not emit `Window` via neighbor promotion.
- **SC-055**: In the representative office 3 smoke run, the strip-like false positive with low planarity and high linearity no longer emits `Window`, while the planar strong-color window candidate remains `Window`.
- **SC-056**: In the representative office 3 smoke run, the visually distinct door panel emits `Door` with boundary/color evidence instead of `FinishSurface`.
- **SC-057**: In the representative office 3 smoke run, the small grey coplanar wall fragment emits `FinishSurfaceCandidate` with small-coplanar finish evidence instead of unsupported `Clutter`.
- **SC-058**: In the representative office 3 smoke run, color-aware region growing separates the wood door leaf from the adjacent coplanar wall/finish segment and emits the door leaf as `Door`.
- **SC-059**: In the representative office 3 smoke run, elevated normal wall/corner segments whose bottom is more than 0.20 m above the detected floor band do not emit `Door`.
- **SC-060**: `Ceiling` and `CeilingCandidate` share the same inspection RGB in `*_semantic_candidates.xyz`, while JSON/CSV labels remain distinct and authoritative.
- **SC-061**: In the representative office 3 smoke run, low floor-adjacent vertical table/furniture fragments whose top remains below the configured small-coplanar finish furniture-height guard emit `Clutter`, not `FinishSurfaceCandidate`, even when loosely coplanar with a nearby finish/wall plane.
- **SC-062**: After a primary physical window instance is selected, tiny nearby vertical fragments below the configured point-count threshold, within the configured 3D distance threshold, and within the configured max `abs(normal_z)` gate may emit `Window` with `window_instance_role = secondary_fragment`, but they inherit the primary `window_instance_id` and do not create additional physical window instances.

## Constitution Alignment *(mandatory)*

- **Deterministic execution boundary**: Cleaning, segmentation, feature extraction, rule evaluation, layout reconstruction, candidate fitting, label propagation, and residual routing MUST be deterministic stages or documented deterministic scripts, not ad hoc agent steps.
- **Handoff contracts**: Cleaning report, segment classification CSV, semantic point labels, layout graph, BIM handoff JSON, preflight JSON, and routing summaries MUST retain explicit schema/version expectations before downstream BIM stages depend on new fields.
- **Fail-fast gates**: Failed mandatory preflight or invalid configuration MUST halt before misleading architectural labels or BIM handoff objects are promoted as final.
- **Canonical docs impact**: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` MUST be updated to describe geometric-primary workflow, stage order, artifacts, references, and relationship to optional learned paths.
- **Local/offline behavior**: Core geometric workflow MUST run on the target Windows workstation without cloud services or learned sidecars.
- **Runtime defaults/source of truth**: Default-affecting guidance MUST reconcile `PipelineConfig.cs`, checked-in YAML config, CLI examples, contracts, and generated smoke reports before examples or docs are treated as active guidance.

## MEP/HVAC Reference Status

The requested MEP/HVAC sources are now available locally except Xu et al., "Digital reproduction of MEP scenes in buildings." The replacement source, Wang, Wang, Cheng, Song, and Yin, "Vision-assisted BIM reconstruction from 3D LiDAR point clouds for MEP scenes," DOI `10.1016/j.autcon.2021.103997`, is sufficient for optional external semantic-hint transfer and deterministic regular-component fitting ideas. Xu is not required for the current deterministic scope unless a later phase activates full semantic digital reproduction.

## Assumptions

- Target users are scan-to-BIM operators, BIM modelers, and pipeline reviewers working on indoor terrestrial scans.
- Input scans are preferably E57 as the raw open/vendor-neutral AEC scan-exchange format. ASCII `.xyz` and similar formats remain valid fallback or normalized internal processing artifacts with metric coordinates.
- The current phase does not require an existing BIM/reference model. Papers requiring as-designed BIM/CAD/reference models are deferred unless the user explicitly adds reference-model scope later.
- Existing preflight, region growing, PCA feature extraction, and rule-based classifier components provide the baseline implementation surface.
- Benchmark validation will use project test rooms until a dedicated geometric benchmark set is curated.
- Floor/zone-scale is the active scale target; whole-building or billion-point processing is deferred unless later tasks add explicit out-of-core requirements.
- Revit-native add-in work may remain downstream, but this feature must produce stable BIM/Revit-ready handoff data. For Revit point-cloud visualization/linking, E57 will normally be converted/indexed through ReCap into `.rcp`/`.rcs`; IFC4 is the primary open BIM exchange output.
- Smoke-test output directories under `.tmp/` are disposable runtime outputs and must not be tracked; quickstart commands create them as needed.
- Full automatic door/window/stair/MEP reconstruction may require later rule packs; this feature must preserve evidence and review status rather than overclaiming.
