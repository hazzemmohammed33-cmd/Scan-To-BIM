# Research Synthesis: 2026-05-19 Geometric Rule Classifier Update

## Source Priority

Newer 2024-2026 review/layout notes are treated as strongest guidance for stage order, active scope, and BIM/Revit handoff. Older papers are used as foundational algorithm references where they describe implementable deterministic methods.

## Active Decisions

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
- Use ICP refinement only when multi-scan or reference alignment inputs exist; use SIFT/SURF feature matching only when source imagery/RGB evidence exists.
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

References: Kang et al. 2020 `10.3390/app10217422`; Dimitrov and Golparvar-Fard 2015 `10.1016/j.autcon.2014.12.015`; Son and Kim 2016 `10.1016/j.autcon.2016.05.010`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Kawashima, Kanai, and Date 2014 `10.7315/jcde.2014.002`; Qiu, Zhou, and Neumann 2014 `10.1007/978-3-319-10578-9_2`.

### Revit/BIM Handoff

- Emit stable neutral BIM handoff objects before native Revit add-in work.
- Include category, Revit hint, placement, units, geometry, parameters, status, registration transform reference, provenance, and method IDs.
- Support IFC4 export and future Dynamo/Revit automation from the same handoff contract.

References: Kang et al. 2020 `10.3390/app10217422`; Jung et al. 2014 `10.1016/j.autcon.2014.02.021`; Thomson and Boehm 2015 `10.3390/rs70911753`; Wang et al. 2021 `10.1016/j.autcon.2021.103615`; Rocha and Mateus 2024 `10.3390/app14104078`; Rocha, Mateus, and Ferreira 2024 `10.3390/ijgi13020054`.

## References To Request In Markdown

- Sharif et al., "Automated model-based finding of 3D objects in cluttered construction point cloud models", DOI `10.1111/mice.12306`.
- Xu et al., "Digital reproduction of MEP scenes in buildings", Automation in Construction 144 (2022). DOI not verified from local notes.
