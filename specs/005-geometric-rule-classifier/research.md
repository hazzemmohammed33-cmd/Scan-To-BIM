# Research Synthesis: 2026-05-19/20 Geometric Rule Classifier Update

## Source Priority

Newer 2024-2026 review/layout notes are treated as strongest guidance for stage order, active scope, and BIM/Revit handoff. Older papers are used as foundational algorithm references where they describe implementable deterministic methods.

## Active Decisions

### Planning Decisions

Decision: Use the existing mixed C#/.NET pipeline with deterministic Python sidecars.
Rationale: The current repository already has `PipelineRunner`, `PointCloudEngine`, `ml/scan_quality_preflight.py`, and artifact writers. Extending these keeps execution deterministic and local.
Alternatives considered: A new service or Revit-first add-in was rejected because it would add deployment complexity before stable handoff contracts exist.

Decision: Treat E57 as preferred raw AEC scan-exchange input while preserving `.xyz` fallback/internal artifacts.
Rationale: E57 is ASTM-standardized and widely supported by scan tooling, while existing pipeline code currently processes XYZ-style data. A reader/converter facade lets implementation move safely without breaking smoke tests.
Alternatives considered: Make `.xyz` the only input, which conflicts with AEC practice; require ReCap `.rcp/.rcs` as input, which is Revit-specific rather than vendor-neutral.

Decision: Keep IFC4 as the first standards-based BIM exchange output and keep native Revit add-in generation downstream.
Rationale: IFC4 gives a testable open exchange path and avoids coupling this phase to Revit APIs before geometry and promotion rules are validated.
Alternatives considered: Native RVT/family creation first, rejected because it would hide geometry-contract problems behind Revit-specific automation.

Decision: Use versioned local JSON/CSV/IFC artifacts rather than a database.
Rationale: Current pipeline behavior is file-oriented and local/offline. Versioned artifacts are easier to diff, validate, and hand off to Python/IFC/Revit QA tools.
Alternatives considered: SQLite/PostgreSQL, rejected as unnecessary for the current CLI and sidecar workflow.

Decision: Select and document E57 and IFC tooling before adding dependencies.
Rationale: E57 ingest and IFC export are core contracts, but implementation must remain deterministic and local. A documented tooling decision prevents hidden dependency drift and keeps project files reviewable.
Alternatives considered: Add package references directly in implementation tasks, rejected because it would bypass the constitution requirement to justify new dependencies.

Implementation note: the first implementation slice uses facade boundaries for E57 ingest and IFC export without adding package references. The dependency decision remains local and explicit: prefer a deterministic CLI/library adapter that converts E57 to the pipeline's normalized in-memory point model while preserving metadata, and prefer an IFC4 writer path that can be validated by local artifact contracts before any Revit-native work.

Decision: Keep `.tmp/` smoke outputs untracked and created at runtime.
Rationale: The project constitution treats generated intermediates as disposable. Tracking `.gitkeep` or generated smoke files under `.tmp/` would weaken that boundary.
Alternatives considered: Commit `.tmp` placeholders, rejected because quickstart commands can create the directories when needed.

Decision: Default final IFC/Revit promotion confidence to 0.85 plus fit/support gates.
Rationale: The project needs a concrete default to make validation testable while still allowing threshold tuning in `config/bim_export.yaml`.
Alternatives considered: Leave "high confidence" unquantified, rejected because it blocks repeatable export QA.

### Industry Input and Output Standards

- Treat E57 as the preferred raw scan exchange input where available. The pipeline may convert E57 into normalized internal artifacts such as XYZ/PLY/LAZ for deterministic processing, but ingest reports must preserve source provenance, metric coordinates, RGB/intensity when present, scanner/source IDs, and method ID `io.e57_input`.
- Treat IFC4 as the primary standards-based BIM exchange output. Native Revit add-in/family creation remains downstream; the current phase emits IFC4 and neutral BIM handoff JSON.
- For Revit point-cloud visualization/reference, document ReCap-indexed `.rcp`/`.rcs` as the Revit-side linking path. This is distinct from E57 raw input and from IFC model exchange.

References: ASTM E2807-11(2019), "Standard Specification for 3D Imaging Data Exchange, Version 1.0"; buildingSMART IFC/ISO 16739; Autodesk ReCap supported file formats; Autodesk Revit point-cloud documentation.

### Cleaning and Downsampling

- Implement statistical outlier filtering, radius outlier filtering, conditional/pass-through filtering, and voxel-grid downsampling.
- Preserve XYZ plus RGB/intensity through preprocessing whenever present.
- Use KD-tree radius filtering for normal scans and keep the 2023 octree density variant as the preferred large-scan optimization.

References: Li et al. 2021 `10.3390/info12060235`; Szutor and Zichar 2023 `10.3390/data8100149`; Truong-Hong and Lindenbergh 2022 `10.1016/j.aei.2021.101490`.

### Deterministic Segmentation

- Do not use deep-learning training or learned semantic inference for this phase.
- Use adaptive region growing with normals, roughness/curvature, connectivity, and local thresholds.
- Compute PCA features, multi-scale roughness/curvature, density, and color/intensity summaries for rule decisions and QA.

References: Dimitrov and Golparvar-Fard 2015 `10.1016/j.autcon.2014.12.015`; Macher et al. 2015 `10.5194/isprsannals-II-5-W3-191-2015`; Poux et al. 2022 `10.1016/j.autcon.2022.104250`; Quintana et al. 2018 `10.1016/j.autcon.2017.10.016`.

### Layout and Registration

- Promote layout/registration to the most important architectural stage.
- Use Z-band quality checks, plane/surface fitting, wall vertical-distribution filtering, 2D projection, iterative RANSAC line segmentation, line merging, and topology warnings.
- Incorporate the Cloud2BIM diagram workflow as an implementable deterministic layout path: read E57/XYZ with RGB/intensity, round coordinates for stable processing, detect slabs from Z histograms, split point clouds into storeys between slab bounds, detect walls per storey from 2D histograms/morphology/contours, derive wall axes/thicknesses, generate zone boundaries from wall centerlines, and detect openings from projected wall-face histograms.
- Use ICP refinement only when multiple scan inputs need alignment; use SIFT/SURF feature matching only for multi-scan registration when source imagery/RGB evidence exists.
- Do not require or imply an as-designed BIM/reference model for the current phase. Model-based object-finding papers are deferred unless reference-model scope is explicitly added later.
- Do not force non-Manhattan or incomplete rooms into closed orthogonal polygons.

References: Nezerka and Zbirovsky 2025 Cloud2BIM `10.1016/j.autcon.2025.106303`; local Cloud2BIM diagrams in `D:\ITI\pco data\researches\geometric rule based classifiers\diagrams`; Gao et al. 2024 `10.1016/j.jobe.2024.109238`; Schnabel et al. 2007 `10.1111/j.1467-8659.2007.01016.x`; Tsai 1994 `10.1016/0031-3203(94)90115-5`; Besl and McKay 1992 `10.1117/12.57955`; Lowe 2004 `10.1023/B:VISI.0000029664.99615.94`; Bay et al. 2008 `10.1016/j.cviu.2007.09.014`.

### Cloud2BIM Diagram Details

- `building_model_flowchart.mmd`: orchestrates E57/XYZ loading, RGB/intensity preservation, coordinate rounding, slab detection, point-cloud storey splitting, per-storey wall extraction, zone extraction, and per-wall opening detection.
- `slab_detection_flowchart.mmd`: uses Z min/max, Z-step histogram, half-max thresholding, horizontal surface candidates, median Z, slab top/bottom/thickness, and histogram-derived hull polygons.
- `point_cloud_story_segmentation_flowchart.mmd`: splits points between adjacent slab limits using a 0.1 m offset from upper/lower slab bounds.
- `identify_walls_flowchart.mmd`: takes storey points through height-section filtering, 2D histogram, binary threshold, closing morphology, contours, optional artificial exterior contours, line segment extraction, real-world conversion, length filtering, colinear merging, parallel grouping, wall-axis/thickness calculation, and wall intersection adjustment.
- `identify_zones_flowchart.mmd`: processes wall centerlines with minimum wall length and snapping distance, generates space boundaries, extracts space area/dimensions, finds segments in each space, and outputs space vertices/height/storey.
- `identify_openings_flowchart.mmd`: identifies wall faces, filters points by wall thickness thresholds, projects points, uses x-axis and z-axis histograms with width/height/aspect thresholds, then classifies opening type.

### Color-Aware Door/Openings Evidence

- Preserve and summarize RGB/intensity for segmentation/classification.
- Use color/depth evidence to flag door/opening candidates where geometry alone merges doors into walls.
- Keep door/window outputs review-first unless topology and geometry support final handoff.

References: Quintana et al. 2018 `10.1016/j.autcon.2017.10.016`; Gao et al. 2024 `10.1016/j.jobe.2024.109238`.

### Rule-Based MEP/HVAC Candidates

- Treat MEP/HVAC as candidate/review output unless geometric support is strong.
- Prioritize the rule-based plumbing pipeline for component architecture, independent input/output contracts, parameter variability, and BIM object mapping.
- Implement pipe candidates through region growing plus RANSAC/cylinder fitting; add endpoint/direction rules for elbows/connections; add centerline/component rules where source scans support them.
- Use the newly added 2026-05-20 MEP papers to extend deterministic fitting:
  - Son and Kim 2016: split pipeline point clouds into constituent straight pipes, elbows, reducers, and tees using curvature, principal direction, centerline, and radius evidence.
  - Wang et al. 2021: use 2D-to-3D slice analysis for regular MEP components, construct pipe/duct network candidates, and hand off geometry/connection relationships to Dynamo/Revit-style reconstruction.
  - Kawashima, Kanai, and Date 2014: use normal-based region growing, cylinder fitting, axis tracing, arc-line elbow completion, and isolated-axis cleanup for piping systems.
  - Qiu, Zhou, and Neumann 2014: use Gaussian-sphere normal orientation patterns, primitive similarity, pipe-run placement, and T/curved/boundary joint recovery.
  - Wang, Wang, Cheng, Song, and Yin 2022: use LiDAR geometry as authoritative, with optional RGB/depth semantic label transfer only if precomputed labels are supplied. The trained 2D segmentation part is not active scope.
  - Sharif et al. 2017: keep model-based object finding deferred because it depends on reference/as-designed models, which are not active scope.

References: Kang et al. 2020 `10.3390/app10217422`; Dimitrov and Golparvar-Fard 2015 `10.1016/j.autcon.2014.12.015`; Son and Kim 2016 `10.1016/j.autcon.2016.05.010`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Kawashima, Kanai, and Date 2014 `10.7315/jcde.2014.002`; Qiu, Zhou, and Neumann 2014 `10.1007/978-3-319-10578-9_2`; Wang, Wang, Cheng, Song, and Yin 2022 `10.1016/j.autcon.2021.103997`; Sharif et al. 2017 `10.1111/mice.12306`.

### Revit/BIM Handoff

- Emit stable neutral BIM handoff objects before native Revit add-in work.
- Include category, Revit hint, placement, units, geometry, parameters, status, registration transform reference, provenance, and method IDs.
- Support IFC4 export and future Dynamo/Revit automation from the same handoff contract.
- Record the output standard used: IFC4/buildingSMART/ISO 16739 for BIM exchange, and ReCap `.rcp`/`.rcs` documentation only when the original point cloud must be linked into Revit for visual/reference QA.

References: buildingSMART IFC/ISO 16739; Autodesk ReCap/Revit point-cloud documentation; Kang et al. 2020 `10.3390/app10217422`; Jung et al. 2014 `10.1016/j.autcon.2014.02.021`; Thomson and Boehm 2015 `10.3390/rs70911753`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Wang, Wang, Cheng, Song, and Yin 2022 `10.1016/j.autcon.2021.103997`; Rocha and Mateus 2024 `10.3390/app14104078`; Rocha, Mateus, and Ferreira 2024 `10.3390/ijgi13020054`.

## Remaining Reference Requests

No additional MEP/HVAC source is mandatory for the current deterministic scope. Xu et al., "Digital reproduction of MEP scenes in buildings," may still be useful for a later full digital-reproduction phase, but it is not required now because the replacement vision-assisted MEP paper covers the usable non-trained ideas for this phase.
