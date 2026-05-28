# Scan-to-BIM Pipeline - Master Architecture

## Overview

This document is the authoritative architecture reference for the scan-to-BIM pipeline. It describes the active deterministic pipeline, expected artifacts, and the reserved Revit integration path. Older architecture notes under `plans/legacy/` are historical only.

**One-line goal:** Take a raw indoor point cloud, clean and segment it with deterministic geometric methods, reconstruct architectural layout and visible MEP candidates, and produce Revit/IFC-ready handoff artifacts with no new model training.

## Current Direction

The active implementation direction is rule-based and geometry-first. Dense BIM-Net and other learned semantic sidecars are not part of the active phase because the project does not currently have the time or labeled data needed for model training. Deep-learning research may still inform non-trained implementation details such as voxelization, topology restoration, data quality metrics, and evaluation practices.

Every implemented method must emit a method ID that resolves to the Method Reference Registry in `specs/005-geometric-rule-classifier/spec.md`. This is required for traceability from BIM objects back to research-supported methods.

## System Boundaries

```mermaid
graph TD
    A["Raw E57 / point cloud"] --> B["Cleaning + downsampling"]
    B --> C["Normals, PCA, color/intensity features"]
    C --> D["Deterministic segmentation"]
    D --> R["Registration / alignment when requested"]
    R --> E["Layout reconstruction"]
    D --> F["Rule-based MEP fitting"]
    E --> G["BIM handoff objects"]
    F --> G
    G --> H["IFC4 export"]
    G -.-> I["Future Revit add-in"]
    H --> J["Revit IFC import / QA"]
```

The central handoff contract is `*_bim_handoff.json`, supported by `segments.json`, `layout_graph.json`, `*_registration_report.json`, and MEP fit artifacts. The C# pipeline must not need to know whether a downstream consumer is IfcOpenShell, Revit IFC import, Dynamo/Revit automation, or a future Revit add-in; it emits stable geometry, category, placement, project/local transform, parameter, provenance, registration, and method-reference data. Current implementation scaffolding reserves these artifact paths in `PipelineContext` and validates method IDs through `PointCloudEngine/IO/MethodReferenceRegistry.cs`.

## Pipeline Stages

### Stage 1 - Ingest, Clean, and Downsample

**Existing/target files:** `PointCloudEngine/Pipeline/Stages/ReadPointCloudStage.cs`, `PointCloudEngine/Pipeline/Stages/DensityReductionStage.cs`, target `CleaningStage.cs`

Reads the source point cloud and applies deterministic preprocessing. E57 is the preferred raw industry exchange input when available; XYZ and XYZ-compatible TXT files remain fallback or normalized internal artifacts. Ingest must preserve metric coordinates, RGB/intensity when present, scanner/source IDs, registration metadata when present, and provenance.

- Statistical outlier filtering for local-density noise.
- Radius outlier filtering for sparse isolated noise, using an octree density variant when scan size makes neighbor queries too expensive.
- Conditional/pass-through filtering for explicit ROI or coordinate predicates.
- Voxel-grid downsampling as the default reduction method; active inspection/classification smoke runs use 0.02 m voxels unless a coarser benchmark is explicitly requested.
- Spatial partitioning, voxelization, or equivalent bounded-memory processing for scans above 50M raw points. The active scale target is floor/zone-scale processing up to 250M raw points per run.

The stage writes:

- `*_ingest_report.json`
- `*_cleaned.xyz`
- `*_reduced.xyz`
- `*_cleaning_report.json`

The ingest and cleaning reports record input format, standards reference, input/output counts, filter parameters, partition parameters when used, downsampling parameters, timings, and method IDs. RGB and intensity must be preserved when present.

Reference anchors: ASTM E2807-11(2019) E57; Li et al. 2021 `10.3390/info12060235`; Szutor and Zichar 2023 `10.3390/data8100149`; Truong-Hong and Lindenbergh 2022 `10.1016/j.aei.2021.101490`.

### Stage 2 - Normals, Features, and Region Growing

**Existing/target files:** `PointCloudEngine/Pipeline/Stages/NormalEstimationStage.cs`, `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`, `PointCloudEngine/Features/PcaFeatureExtractor.cs`, `PointCloudEngine/Features/SegmentFeatures.cs`

Computes per-point normals using PCA neighborhoods, then groups points with deterministic region growing. Segment features include:

- PCA eigenvalues, linearity, planarity, sphericity, verticality.
- Centroid, normal, area, AABB/OBB, height and aspect descriptors.
- Roughness, curvature, density when available.
- RGB and intensity summaries when available.

Region growing uses explicit thresholds for normal similarity, distance, curvature/roughness, and minimum region size. The adaptive region-growing research is the preferred direction for handling variable density, roughness, clutter, detailed architecture, and MEP-like objects.

Reference anchors: Dimitrov and Golparvar-Fard 2015 `10.1016/j.autcon.2014.12.015`; Macher et al. 2015 `10.5194/isprsannals-II-5-W3-191-2015`; Poux et al. 2022 `10.1016/j.autcon.2022.104250`; Quintana et al. 2018 `10.1016/j.autcon.2017.10.016`.

### Stage 3 - Scan Quality and Z-Band Preflight

**Existing file:** `ml/scan_quality_preflight.py`

Runs when classification, layout reconstruction, or BIM export requires floor/ceiling context. It derives floor and ceiling bands from vertical point distribution and writes `*_preflight.json` with quality metrics such as point density and local-subvolume degree of completeness. When `--preflight-artifact` is supplied, the runner uses that validated artifact directly instead of rerunning the Python preflight gate.

The preflight must fail clearly when the scan does not support reliable floor/ceiling inference. It must not silently invent Z-bands.

Reference anchors: VOX2BIM+ storey/voxel concepts from local 2023 notes; Gao et al. 2024 `10.1016/j.jobe.2024.109238`.

### Stage 4 - Rule-Based Semantic Classification

**Existing file:** `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs`

The active semantic path is deterministic. It classifies or flags segments using geometry, Z-bands, color/intensity evidence, and fit-derived features. No Dense BIM-Net, BIM-Net++, or other learned model is required.

Core active labels:

- `Floor`
- `Ceiling`
- `FinishSurface`
- `Door`
- `Window`
- `HvacCandidate`
- `FloorCandidate`
- `CeilingCandidate`
- `FinishSurfaceCandidate`
- `Clutter`
- review/deferred candidate states for doors, openings, and unresolved MEP where supported by artifacts

Retired historical labels such as `Wall`, `WallCandidate`, `Beam`, and `Column` may remain in code paths for compatibility with older artifacts, but fresh active classification artifacts must not emit them.

Example rule cascade:

| Priority | Condition | Label |
| --- | --- | --- |
| 1 | centroid in floor band, horizontal normal, planar, sufficient area | Floor |
| 2 | centroid in ceiling band, horizontal normal, planar, sufficient area | Ceiling |
| 3 | horizontal floor/ceiling-like fragment near a Z-band but below final area threshold | FloorCandidate or CeilingCandidate |
| 4 | over-merged segment combines ceiling-like horizontal support with full-height wall/window side extents | Split into orientation-compatible candidates or block from ceiling routing |
| 5 | vertical planar visible finish region with sufficient height/support | FinishSurface |
| 6 | vertical finish-like fragment below final height threshold | FinishSurfaceCandidate |
| 7 | context pass recovers finish/floor/ceiling candidates from clutter-like planar fragments, including room-boundary-supported ceiling spans and finish-line fragments below final thresholds | Candidate or target-category review |
| 8 | coplanar neighboring finish/floor/ceiling fragments form an assembly that satisfies aggregate support; isolated table/furniture fragments fail assembly support | Candidate or Clutter |
| 9 | slender vertical element spans most floor-to-ceiling height and is between/adjacent to finish or room-boundary support | FinishSurfaceCandidate or review; no active Column output |
| 10 | near-ceiling elongated element with bounded Z-depth, upper-room bottom elevation, and wall-to-wall or ceiling-side finish-line context | FinishSurfaceCandidate when visible finish evidence passes; otherwise Clutter |
| 11 | duct/pipe-scale MEP geometry with minimum support count, minimum run length, small cross-section, elongated aspect ratio, and wall-clearance context | HvacCandidate or review |
| 12 | vertical wall-associated color/depth contrast, door-panel-like narrow vertical evidence, floor-adjacent support, or opening evidence with plausible opening dimensions | Door or ReviewRequired |
| 13 | otherwise | Clutter |

The finish/structural-context pass is the priority step for this stage. It runs after per-segment features are available and before HVAC and opening refinements. It recovers obvious finish/floor/ceiling fragments from generic clutter when geometry and Z-band/alignment support an architectural interpretation, while keeping `ReviewRequired` only for plausible target-category ambiguity. Ceiling recovery uses ceiling Z-band plus room-footprint/boundary support so dominant ceiling spans are not lost to clutter when edge/noise points reduce planarity; small lamp/fixture segments need stronger support and otherwise become `Clutter`. Vertical orientation is an explicit ceiling rejection, and mixed-orientation segments now follow the same principle: a segment that spans full room height or visibly contains wall/window side faces cannot become `CeilingCandidate` only because PCA is ceiling-dominant. Finish-surface recovery is intentionally early because HVAC and opening rules depend on correctly recovered visible surface context. It may group thin vertical finish-line fragments around windows, beams, boards, and occluding furniture even when individual segment planarity is weak, and groups coplanar neighboring fragments into assemblies so final area/support thresholds are checked after grouping rather than per fragment. This assembly step is also how finish fragments above structural spans are recovered when they share the same visible plane and approximate boundaries as lower finish fragments. Window-bearing surfaces use RGB average and spread statistics plus plane association or offset so glass/frame variation does not collapse into generic review when the geometry is plausible. The current implementation records `footprint_coverage_ratio`, `room_boundary_support`, `wall_line_support`, `orientation`, `coplanar_assembly_id`, `coplanar_neighbor_ids`, `assembly_area_m2`, `assembly_support_count`, `mixed_orientation_reason`, `ceiling_vertical_depth_ratio`, `ceiling_point_purity`, `rgb_std_dev`, `rgb_range`, and `post_beam_wall_source_ids` in `context_evidence` for recovered or blocked finish/structural fragments, alongside wall-clearance HVAC downgrades, opening/window candidates, and retired column-context evidence.

HVAC candidates are intentionally conservative. Large flat architectural planes such as floors, ceilings, and finish surfaces must not be promoted to `HvacCandidate` only because they are planar or elongated. The classifier requires duct/pipe-like extents: a long dominant axis, both cross-section axes under the configured maximum, default horizontal-run bias, enough point support, and clearance from recovered surface candidates unless later MEP fitting supplies independent pipe/duct support. It also rejects flat horizontal non-HVAC surfaces and low, short, furniture/floor-like horizontal patches before HVAC routing so these do not become cyan MEP candidates. The default wall-clearance, low-horizontal, and extent gates are configured in `config/geometric_rules.yaml`.

Beam-like candidates are checked with ceiling proximity, bounded vertical depth, upper-room bottom height, and finish-span or ceiling-side finish-line context, but active outputs no longer claim `Beam`; beam-like geometry is either visible finish-surface evidence or `Clutter`. A floor-to-ceiling, overly deep, or furniture-height elongated element is not a beam even when it is long. Column-like candidates may still record slender vertical geometry, floor-to-ceiling span ratio, and between-finish, adjacent-finish, or room-boundary support, but supported visible cases emit `FinishSurfaceCandidate`; incomplete support remains review/clutter only when plausible target-category evidence remains. Door/window-like candidates use vertical surface association plus color/intensity contrast, opening-size evidence, gap evidence, optional inset/outset distance, and narrow door-panel-like evidence; passing door evidence emits `Door`, weak opening-like evidence remains `ReviewRequired`, and strong window evidence may emit `Window`. Protrusion from the finish plane is helpful but not required for every window, horizontal furniture-like planes are rejected from door/window routing, and `CableTray` is not a supported output label, palette entry, review subtype, or BIM category for this feature.

RGB/intensity are not mandatory for every scan, but when present they must be available to the classifier and review artifacts. Door/finish-surface separation and window/finish-surface separation are the first target use cases. The classification stage must also write `*_semantic_candidates.xyz`, an inspection-only XYZ/RGB artifact colored by candidate type with a deterministic palette recorded in the authoritative segment classification artifact. The XYZ may use context-evidence review-subtype colors for visual QA, and mixed-orientation review segments may use an inspection-only top-slice ceiling color only for horizontal-normal points; vertical side/window points are colored as finish/window/review hints and remain blocked from authoritative `CeilingCandidate` labels. `FinishSurface`/`FinishSurfaceCandidate` and `Ceiling`/`CeilingCandidate` intentionally share their respective inspection colors while JSON/CSV preserve distinct promotion labels, and mixed-segment window hints are suppressed below a sill-height guard so base trim or floor-adjacent strips do not appear as windows. The paired JSON artifact records palette metadata, but JSON/CSV labels remain authoritative.

The active classifier correction pivots from structural semantics to visible finish semantics. The project should not infer hidden `Beam` or `Column` objects from partial visible geometry in this phase. The wall-surface category becomes `FinishSurface`/`FinishSurfaceCandidate`, and prior wall-plane recovery becomes finish-surface recovery. Beam-like shapes are finish surfaces only when visible plane evidence passes; otherwise they are `Clutter`. Column-like shapes follow finish support rules and remain reviewable only when plausible target-category evidence remains. Horizontal finish faces above openings and below the ceiling band, plus small vertical strips that fit nearby finish-surface plane equations, should be recovered as finish surfaces.

Connected finish recovery now treats the configured 4 m2 support threshold as an aggregate assembly gate, not as a blanket connected-component relabel. Door-frame side strips, upper horizontal soffit/trim slices, and thin vertical finish strips may recover from clutter/review only when they have finish-compatible geometry, connect to nearby finish support, avoid low/furniture horizontal bands, and record support IDs, orientation, `assembly_area_m2`, and `assembly_support_count` in context evidence. Window-neighborhood recovery is guarded separately: nearby clutter/review fragments may become `Window` only with a plausible window anchor plus local RGB/glass/frame or frame-shape evidence; pure proximity is not enough.

Review-required routing is target-category-only. Furniture, lamps, loose fixtures, low flat furniture-like rejects, and unsupported generic residuals should be `Clutter`, not review. `ReviewRequired` is reserved for plausible active target-category ambiguity, such as differently colored finish patches, isolated wall-like fragments with possible finish support, mixed finish/window/ceiling shells, or opening-like regions. The retired beam-like review bucket is folded into visible finish semantics: beam-like ceiling-side or above-opening surfaces become `FinishSurfaceCandidate` when finish-plane/span/assembly evidence passes; unsupported beam-like geometry becomes `Clutter`.

Residual review output is also bounded by vertical scene context. After the normal target-category rules run, a remaining `ReviewRequired` segment whose full Z extent is below the scene mid-height or fully above the detected ceiling level is demoted to `Clutter` with explicit suppression evidence. This keeps low furniture fragments and overhead lamp/fixture strips out of review while preserving supported finish/window/opening labels.

Door/opening and HVAC false-positive guards are intentionally geometric. Door routing requires at least 0.60 m candidate width on both normal opening spans and door-panel-like fallback paths, and door-panel-like candidates must start within the configured `door_panel_max_floor_gap_m` of the detected floor band. HVAC candidates must sit near the detected ceiling service band; the default gate requires the candidate top to be within 0.75 m of the ceiling level, so sofa-height elongated furniture routes to `Clutter` with ceiling-distance evidence instead of cyan HVAC.

Window recovery includes a bounded strong-color path. A vertical wall-associated candidate with cool/dark or high-contrast RGB evidence may emit `Window` up to 2.40 m tall when width and sill-band constraints still pass. This path is for visibly different glass/frame surfaces and does not relax generic finish-surface or door routing.

Window-neighbor promotion is intentionally stricter for fragments around the opening. Nearby fragments must satisfy minimum 0.40 m visible width, 0.50 m2 minimum area, and 5.00 m2 maximum area gates before emitting `Window`, so thin painted column or finish strips and room-scale mixed wall/window leftovers remain finish/review/clutter instead of yellow window fragments.

Direct color-based window routing also requires surface-shape and area evidence before emitting `Window`. By default a color-based window surface must have planarity >= 0.50, linearity <= 0.50, and area <= 5.00 m2, which preserves noisy but plausible glass/frame panes while demoting low-planarity/high-linearity painted finish, column strips, or room-scale mixed wall/window bodies back to finish/clutter routing.

Window instance consolidation runs after per-segment classification. Close window-classified or window-plausible fragments are grouped as one physical window instance; the best-supported member receives the primary `Window` role, while visually valid secondary close fragments may remain yellow `Window` labels with `window_instance_id`, `window_instance_role`, `window_instance_member_ids`, and `window_instance_score` evidence. Physical window counts use distinct `window_instance_id` values rather than raw `Window` label counts. The recovery fallback is guarded against short high-sill dark patches so non-window wall objects do not become the selected window when a taller, lower-sill pane exists.

Large direct window routing is allowed only when average color is itself glass-like. The generic 5.00 m2 cap still blocks room-scale mixed wall/window leftovers, but candidates up to the guarded 7.00 m2 strong-color cap may emit `Window` when cool/dark, blue-shifted, or high-contrast average RGB combines with plausible window geometry. Fallback recovery also requires this average glass-like color, so beige wall patches with RGB variation alone do not become windows.

Secondary window-pane recovery is post-primary only. After a physical window instance has a primary member, nearby skinny top or continuation fragments with cool/dark or blue-shifted glass average color and RGB texture support may remain yellow `Window` labels as `secondary_fragment` members of that same `window_instance_id`. They cannot create or select a new physical window instance, which keeps counts stable while making visual QA show the full pane coverage.

Tiny secondary window-fragment recovery is also post-primary only. Vertical segments below the configured point-count threshold and within the configured 3D distance of the selected window group may be promoted as `secondary_fragment` `Window` members, even when they lack enough RGB texture to pass the normal pane-fragment path. This is strictly a visual coverage repair for small frame/glass leftovers: promoted fragments inherit the selected `window_instance_id`, and physical window counts still use distinct instance IDs instead of raw `Window` rows.

Door-panel boundary routing runs before generic finish promotion for visually distinct floor-adjacent panels with standard door dimensions. When a thin vertical panel has color/RGB evidence plus room-boundary or nearby-finish support and passes the bottom-gap guard, it emits `Door` so a real door is not absorbed into `FinishSurface`. Elevated normal wall/corner patches are blocked from this path even if they are thin and color-varied. Small coplanar finish-patch recovery also handles noisy grey wall pieces that are below regular wall-fragment planarity or area gates: if the fragment is thin, vertical, and aligned to an existing finish/wall plane, it emits `FinishSurfaceCandidate` with small-coplanar evidence rather than unsupported `Clutter`.

Connected vertical finish-strip recovery requires the candidate to reach at least 1.00 m above the detected floor before aggregate finish support can promote it. This keeps low table/furniture strips out of `FinishSurfaceCandidate` even when they sit close to a large finish plane.

Small coplanar finish-patch recovery applies the same low furniture principle: floor-adjacent vertical fragments whose top stays below the configured furniture-height guard remain `Clutter`, even if they loosely align to a nearby finish/wall plane. This prevents Office 3 table pieces and similar low furniture strips from being colored as paint/finish.

Region growing is now RGB-aware before PCA feature extraction. The normal/curvature merge test remains primary, but when both neighboring points have RGB, a default 25.0 RGB-distance boundary blocks merges across strong color edges. This prevents coplanar but visually different surfaces, such as a wood door leaf against a painted wall or glass panes against surrounding finish, from becoming one segment that classification can only describe after the merge has already happened. The CLI exposes `--segment-color-boundary` and `--segment-color-threshold` for runtime verification and targeted smoke runs.

Researcher-labelled TXT annotations can be used as ground truth for classifier/segmenter evaluation. `ml/s3dis_converter.py` converts supported researcher room annotations into ordered `scene.xyz`, `scene.labels.csv`, and `scene.metadata.json` sidecars. A deterministic evaluator should compare those labels with authoritative segment/classification artifacts, not semantic inspection colors, using a versioned label map to normalize researcher classes and pipeline final/candidate/review labels. Researcher board, chair, table, bookcase, and similar non-permanent objects normalize to `furniture`; pipeline `Clutter` is the preferred match, `ReviewRequired` is acceptable only with explicit target-category ambiguity evidence, and false finish/structural promotions on furniture remain mismatches. The evaluator must produce per-segment "pipeline label Y versus researcher label Z" comparisons, segmentation split/merge diagnostics, category metrics, confusion rows, matched/unmatched point counts, and fail-fast warnings for unmapped labels or incompatible scenes.

### Stage 5 - Registration and Layout Reconstruction

**Target files:** `PointCloudEngine/Pipeline/Stages/RegistrationStage.cs`, `PointCloudEngine/Pipeline/Stages/LayoutReconstructionStage.cs`

This is the most important architectural stage for the current phase. It reconstructs layout using traditional geometric methods and the local Cloud2BIM diagram workflow:

1. When multiple scans from the same project are supplied, write an explicit registration artifact with transform matrices, residual metrics, and method IDs. For a single scan, write an explicit registration-skipped status.
2. Use ICP refinement for deterministic multi-scan alignment; use SIFT/SURF-style image feature matching only when multi-scan RGB/source images exist.
3. Detect slabs from Z histograms, horizontal surface candidates, median Z values, slab top/bottom/thickness, and polygon hull extraction.
4. Split the point cloud into storey point clouds between adjacent slab bounds.
5. Use Z-bands and normals to identify floor, ceiling, and wall-like points.
6. Fit planes/surfaces for floors, ceilings, and finish-surface candidates.
7. Analyze finish-surface vertical distribution to reject furniture/clutter where possible.
8. Project finish/storey points to 2D histograms, use morphology/contours/line segments, merge colinear segments, group parallel segments, and compute layout axes/thicknesses.
9. Generate zone/space candidates from wall centerlines, snapping distance, boundaries, and space dimensions.
10. Detect wall openings from wall faces and projected-point x/z histograms with width, height, aspect, and door-height thresholds.
11. Preserve non-Manhattan directions and unresolved gaps as warnings.

The stage writes:

- `*_registration_report.json` or an explicit registration-skipped status
- `*_slab_candidates.json`
- `*_storey_cloud_index.json`
- `*_layout_candidates.json`
- `*_layout_graph.json`
- `*_space_candidates.json`
- `*_opening_candidates.json`

Each candidate records category, plane/line/surface geometry, support counts, residual metrics, topology warnings, source segments, status, and method IDs.

Reference anchors: Nezerka and Zbirovsky 2025 Cloud2BIM `10.1016/j.autcon.2025.106303`; local Cloud2BIM diagrams under `D:\ITI\pco data\researches\geometric rule based classifiers\diagrams`; Gao et al. 2024 `10.1016/j.jobe.2024.109238`; Schnabel et al. 2007 `10.1111/j.1467-8659.2007.01016.x`; Kang et al. 2020 `10.3390/ijgi9050330`; Tsai 1994 `10.1016/0031-3203(94)90115-5`; Besl and McKay 1992 `10.1117/12.57955`; Lowe 2004 `10.1023/B:VISI.0000029664.99615.94`; Bay et al. 2008 `10.1016/j.cviu.2007.09.014`.

### Stage 6 - Rule-Based MEP/HVAC Fitting

**Target file:** `ml/hvac_fit.py`

Reads segment/layout candidates and fits visible MEP candidates with deterministic rules:

1. Identify pipe-like clusters and attempt RANSAC cylinder fitting.
2. Identify regular pipe/duct candidates with 2D slice and cross-section fitting, then integrate accepted profiles back into 3D.
3. Identify elongated rectangular candidates and attempt OBB/profile duct fitting.
4. Infer possible elbows/connections from endpoint proximity, direction, fitted axes, pipe-run similarity, and joint recovery rules.
5. Optionally map precomputed RGB/depth semantic labels to LiDAR points as rough MEP location hints; do not train or run learned semantic models in this active phase.
6. Mark weak or unsupported candidates as `review_required`.

This stage consumes only the conservative `HvacCandidate` set from Stage 4. Candidate extraction must reject floor/ceiling/wall planes, wall-adjacent beam/trim-like elements, and isolated short fixture-like blocks before pipe/duct fitting is attempted.

The stage writes `*_hvac_fits.json` with axis, radius/width/height, length, support count, residual, inlier ratio, slice/cross-section metrics when available, topology hints, source IDs, status, and method IDs.

Reference anchors: Kang et al. 2020 plumbing pipeline `10.3390/app10217422`; Son and Kim 2016 `10.1016/j.autcon.2016.05.010`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022 `10.1016/j.autcon.2021.103997`; Kawashima, Kanai, and Date 2014 `10.7315/jcde.2014.002`; Qiu, Zhou, and Neumann 2014 `10.1007/978-3-319-10578-9_2`; Schnabel et al. 2007 `10.1111/j.1467-8659.2007.01016.x`.

### Stage 7 - BIM/Revit Handoff

**Target files:** `PointCloudEngine/Pipeline/Stages/BimExportStage.cs`, `PointCloudEngine/IO/BimHandoffArtifactWriter.cs`, `ml/ifc_export.py`

Exports layout and MEP candidates into a stable BIM handoff contract. IFC4 is the primary open BIM exchange output; native Revit family/add-in creation remains downstream. If the original point cloud must be linked into Revit for visual QA, the QA path must record whether ReCap-indexed `.rcp`/`.rcs` files exist or must be generated from E57. Final IFC/Revit element export includes only validated high-confidence objects; low-confidence, unsupported, and `review_required` candidates remain in JSON/QA artifacts for reviewer inspection.

- `segments.json`
- `*_segment_classifications.json`
- `*_semantic_candidates.xyz`
- `*_ground_truth_evaluation.json` or `evaluation_report.json` when researcher labels are supplied
- `segment_comparisons.csv`, `segmentation_diagnostics.csv`, `category_metrics.csv`, and `confusion_matrix.csv` when researcher labels are supplied
- `*_registration_report.json`
- `*_slab_candidates.json`
- `*_storey_cloud_index.json`
- `*_layout_graph.json`
- `*_space_candidates.json`
- `*_opening_candidates.json`
- `*_hvac_fits.json`
- `*_bim_handoff.json`
- `building.ifc` when IFC export is requested
- `*_revit_bim_qa.json` or equivalent validation report

Handoff objects include category, native Revit hint, placement, units, geometry, parameters, confidence/status, registration transform reference when applicable, source coordinate metadata, project/local transform, source provenance, and method IDs. Dynamo/Revit automation may consume the same candidate geometry and parameter set; native Revit add-in work remains downstream of the stable handoff contract.

IFC4 mapping:

| Candidate | IFC4 entity | Notes |
| --- | --- | --- |
| Wall | `IfcWallStandardCase` or fallback proxy | Rectangular/extruded profile from wall geometry |
| Floor | `IfcSlab` FLOOR | Derived from floor candidate/footprint |
| Ceiling | `IfcSlab` ROOF or ceiling proxy | Derived from ceiling plane/footprint |
| Space/zone | `IfcSpace` when enabled | Derived from zone boundaries and storey height; review-gated |
| Opening | `IfcOpeningElement` when enabled | Derived from wall-face histogram candidates; review-gated |
| Pipe | `IfcPipeSegment` | Circular profile from cylinder fit |
| Duct | `IfcDuctSegment` | Rectangular profile from OBB/profile fit |
| Review candidate | not exported as final element | preserved in QA/handoff with `review_required` |

Reference anchors: buildingSMART IFC/ISO 16739; Autodesk ReCap/Revit point-cloud documentation; Kang et al. 2020 `10.3390/app10217422`; Jung et al. 2014 `10.1016/j.autcon.2014.02.021`; Thomson and Boehm 2015 `10.3390/rs70911753`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022 `10.1016/j.autcon.2021.103997`; Rocha and Mateus 2024 `10.3390/app14104078`; Rocha, Mateus, and Ferreira 2024 `10.3390/ijgi13020054`.

## Sidecar Policy

Python sidecars are allowed for deterministic preprocessing, fitting, validation, and IFC export. They must not be learned semantic classifiers in the active phase.

Allowed:

- `scan_quality_preflight.py`
- `validate_artifacts.py`
- `hvac_fit.py`
- `ifc_export.py`
- deterministic validators or report generators

Deferred/out of active scope:

- Dense BIM-Net block routing.
- BIM-Net++ per-segment classification.
- Any newly trained semantic segmentation model.

## Data Flow Summary

```mermaid
sequenceDiagram
    participant Runner as PipelineRunner
    participant Engine as PointCloudEngine
    participant Preflight as scan_quality_preflight.py
    participant HvacFit as hvac_fit.py
    participant IFCExport as ifc_export.py

    Runner->>Engine: Read E57/raw cloud and write ingest report
    Engine->>Engine: Statistical/radius/conditional cleaning
    Engine->>Engine: Voxel-grid downsampling
    Runner->>Preflight: Run quality/Z-band preflight when needed
    Engine->>Engine: Normals, PCA/color features, region growing
    Engine->>Engine: Rule-based classification
    Engine->>Engine: Registration/alignment when requested
    Engine->>Engine: Slabs, storeys, walls, zones, openings
    Engine->>Engine: Plane/surface fitting and layout reconstruction
    Runner->>HvacFit: Fit pipe/duct/elbow candidates
    Engine->>Runner: segments/layout/handoff artifacts
    Runner->>IFCExport: Export IFC when requested
    Runner->>Runner: Write BIM/Revit QA report
```

## Acceptance Gates

| Gate | Threshold | Failure protocol |
| --- | --- | --- |
| G-1: Input and cleaning reproducibility | Input standard/provenance plus filter, partition, and parameter records captured; repeated run with same config is deterministic | Fail with ingest/cleaning report mismatch |
| G-2: No learned dependency | Smoke run completes without Dense BIM-Net/model inference | Disable learned path; keep deterministic route |
| G-3: Layout candidates | Slab/storey/wall/floor/ceiling/zone/opening candidates include fit metrics or extraction parameters and method IDs | Route weak candidates to review |
| G-4: Registration traceability | Multi-scan registration report records transform/error metrics when requested or explicit skipped status for single-scan input | Block layout/handoff if requested registration fails without review status |
| G-5: Layout topology | `layout_graph.json` records line support and unresolved gaps | Do not force closed rooms |
| G-6: MEP fits | Pipe/duct candidates include inlier/support metrics when present | Mark unsupported candidates `review_required` |
| G-7: Method references | 100% of emitted method IDs resolve to `specs/005-geometric-rule-classifier/spec.md` | Block handoff export |
| G-8: IFC/Revit handoff | Final exports contain only validated high-confidence objects; handoff objects have category, placement, units, geometry, source coordinate metadata, project/local transform, provenance, IFC/Revit standard references | Emit QA errors and block final export-ready status; preserve weak candidates as review-only |

## Phase-2 Deferral Map

| Item | Trigger |
| --- | --- |
| Revit add-in | When native Revit families are required; consumes existing `*_bim_handoff.json` |
| Dynamo/Revit automation | When Revit-side reconstruction is exercised; consumes existing layout/MEP candidate geometry and references Rocha and Mateus 2024 |
| Dense BIM-Net or learned classifiers | After labeled scenes and training/evaluation time are available |
| Reference/as-designed model registration or model-based object finding | Only if the user later adds reference-model scope |
| Door/window final modeling | After color/topology candidates are validated and rule set is stable |
| Final multi-storey BIM promotion | After slab/storey candidates are validated on multi-storey scans |
| Final `IfcSpace` export | After zone/space candidates are validated and downstream consumers require room graphs/spaces |

## Key Files Reference

| Role | File |
| --- | --- |
| Pipeline entry point | `PipelineRunner/Program.cs` |
| Pipeline config | `PointCloudEngine/Pipeline/PipelineConfig.cs` |
| Pipeline context | `PointCloudEngine/Pipeline/PipelineContext.cs` |
| Geometric rule config | `config/geometric_rules.yaml`, `config/layout_rules.yaml`, `config/bim_export.yaml` |
| Artifact validation | `ml/validate_artifacts.py` |
| Artifact/schema helpers | `PointCloudEngine/IO/ArtifactSchemas.cs`, `PointCloudEngine/IO/MethodReferenceRegistry.cs`, `PointCloudEngine/IO/JsonArtifactWriter.cs`, `PointCloudEngine/IO/ArtifactSchemaValidator.cs` |
| Provenance and handoff models | `PointCloudEngine/Models/PointCloudMetadata.cs`, `PointCloudEngine/Models/SourceProvenance.cs`, `PointCloudEngine/Models/ProjectLocalTransform.cs`, `PointCloudEngine/Models/CandidateStatus.cs` |
| Rule classifier | `PointCloudEngine/Classification/RuleBasedSegmentClassifier.cs` |
| Label vocabulary | `PointCloudEngine/Classification/SegmentLabel.cs` |
| PCA/features | `PointCloudEngine/Features/PcaFeatureExtractor.cs`, `PointCloudEngine/Features/SegmentFeatures.cs` |
| Scan quality preflight | `ml/scan_quality_preflight.py` |
| MEP fitting | `ml/hvac_fit.py` |
| IFC export | `ml/ifc_export.py` |
| Active phase spec | `specs/005-geometric-rule-classifier/spec.md` |
| Research registry | Method Reference Registry in `specs/005-geometric-rule-classifier/spec.md` |
| Research synthesis | `specs/005-geometric-rule-classifier/research.md` |
