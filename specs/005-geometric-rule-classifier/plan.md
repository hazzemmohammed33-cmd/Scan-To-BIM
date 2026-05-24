# Implementation Plan: Geometric Rule Segmenter and Classifier

**Branch**: `005-geometric-rule-classifier` | **Date**: 2026-05-20 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/005-geometric-rule-classifier/spec.md`

## Summary

Implement a deterministic, geometry-first scan-to-BIM pipeline phase that accepts E57 as the preferred open/vendor-neutral AEC scan-exchange input, normalizes data for existing C# processing, performs reproducible cleaning/downsampling, computes geometric/color features, reconstructs layout candidates from planes/lines/Cloud2BIM-style rules, fits review-gated MEP candidates, and emits versioned BIM/Revit handoff artifacts plus optional IFC4 export. Learned BIM-Net paths remain optional comparison inputs and must not own final handoff labels.

The active delivery will extend the existing mixed C#/.NET pipeline and Python sidecars rather than introducing a new service. C# owns pipeline orchestration, ingest metadata, core point-cloud artifacts, deterministic segmentation/classification, layout artifacts, and handoff writers. Python remains appropriate for deterministic sidecars such as scan-quality preflight, MEP fitting, validation, and IFC export.

The US2 classifier must be conservative about MEP/HVAC candidates: large horizontal/vertical architectural planes and isolated fixture-like blocks are routed to architectural candidate/review states before any HVAC rule can apply. A lightweight finish/structural-context pass runs before secondary labels: it recovers/promotes obvious finish/floor/ceiling candidates first, then applies surface-clearance rules to HVAC candidates, beam-like ceiling/span/depth context to visible finish recovery or review, and finish-associated color/depth contrast to door/window review candidates. `HvacCandidate` requires duct/pipe-like extents, minimum support count, minimum run length, small cross-section, default horizontal-run bias, and later review-gated fitting.

Earlier classifier refinements were wall-first and are now superseded by the finish-surface vocabulary. The active behavior recovers fragmented coplanar finish patches that are below final area/height thresholds before any opening/MEP decision runs. Beam-like checks reject floor-to-ceiling, deep, or low furniture-like segments; beam-like geometry only supports `FinishSurfaceCandidate` when visible finish-plane evidence passes. Door/window checks require vertical finish-plane association or slight plane offset, reject horizontal furniture-like planes, and keep door/window-like segments review-only until layout opening detection validates them.

The follow-up classifier refinement is boundary-first for rooms. It must recover large ceiling spans using ceiling Z-band plus room-footprint support even when overmerged edge/noise points reduce planarity, and it must keep tiny overhead fixtures out of `CeilingCandidate`. It must also recover finish-line fragments around windows, beams, boards, and furniture occlusions using thin-depth vertical extents and boundary support before clutter/HVAC/opening rules consume them. Low horizontal furniture/floor-like patches are rejected from `HvacCandidate` unless a later MEP fitting stage supplies independent pipe/duct evidence.

The next visual-QA correction is assembly-first for visible architectural fragments. The classifier must stop treating each segment as the final evidence unit: coplanar neighboring finish/floor/ceiling candidates are grouped into assemblies, and final area/support gates are checked on the assembly so true oversegmented finish surfaces are recovered while isolated furniture/table fragments are rejected. This pass also blocks vertical `CeilingCandidate` labels, recovers upper finish fragments above beam-like obstructions when they share the same plane/boundaries as the lower finish surface, records column-like context for slender floor-to-ceiling vertical elements between or adjacent to finishes, and keeps `CableTray` out of all feature outputs by reusing cable-tray-like narrow vertical evidence for door/opening review instead.

The follow-up correction is mixed-orientation-first. Visual QA showed a large segment with ceiling-dominant PCA but full room-height finish/window side extents; this must not remain `CeilingCandidate`. The classifier needs a deterministic mixed-orientation split or blocking pass before ceiling recovery: full-height or finish-depth side faces are separated or demoted from ceiling routing, then finish/window fragments can be recovered independently. The same correction routes supported slender column-like visible surfaces to `FinishSurfaceCandidate`, removes `CableTray` from all output/palette contracts, and retries upper finish recovery after beam-like context exists so the upper finish surface no longer remains generic clutter.

The current visual-QA correction is window-aware. A finish surface with a large window may have weak support because glass/frame points change the color distribution and sit slightly off the finish plane. The classifier therefore records RGB spread statistics, allows strong finish-associated window candidates to emit `Window`, and keeps mixed finish/window/ceiling shells blocked from `CeilingCandidate`. The inspection-only mixed-segment XYZ split must use point normals: only horizontal top-slice points may receive ceiling color, while vertical side points use finish/window/review colors.

The next visual-QA correction keeps semantic safety while reducing visual clutter. `FinishSurface` and `FinishSurfaceCandidate` remain distinct authoritative JSON/CSV labels because they carry different promotion/export meanings, but they use one shared finish color in the inspection XYZ. Window-colored hints in mixed finish/window segments also apply a sill-height guard so cool/dark base strips near the floor are not displayed as windows.

Visual QA color changes alone do not create or remove semantic categories. JSON/CSV labels remain authoritative. The inspection-only `*_semantic_candidates.xyz` may use `context_evidence.rule_outcome` or an equivalent review subtype to color `ReviewRequired` segments differently for beam-like review, opening review, HVAC downgrades, and generic review. Explicit label-contract changes, such as removing `CableTray`, must be reflected in spec, validation, palette metadata, and artifacts together.

The next evaluation correction compares the rule-based classifier against researcher-labelled ground truth. Researcher segmented/labelled TXT files are converted into ordered XYZ and label sidecars, then compared with authoritative pipeline segmentation/classification artifacts. The evaluator reports per-segment "pipeline label Y versus researcher label Z" rows, segmentation split/merge diagnostics, point/category confusion counts, and label-map warnings. Inspection-only semantic XYZ colors remain excluded from scoring.

The active classifier direction is finish-surface-first rather than structure-first. The visible surface we can reliably detect is finish surface, not hidden structural identity. Active `Wall`/`WallCandidate` output semantics are replaced by `FinishSurface`/`FinishSurfaceCandidate`; prior wall-plane recovery becomes finish-surface recovery. Active beam and column promotion rules are retired. Beam-like or column-like geometry may still be useful as finish-surface evidence, but only emits finish labels when visible finish-plane criteria pass; otherwise it becomes `Clutter` unless independent target-category evidence justifies `ReviewRequired`. The horizontal finish soffit/face above a door frame and below the ceiling band should be recovered as finish surface, and small vertical strips should be recovered when their plane equation fits a nearby finish plane.

The latest visual-QA correction is connected-finish recovery. Door-frame sides, horizontal soffit/trim slices above openings, and thin vertical finish strips may begin as `Clutter` or `ReviewRequired` because each segment is small, noisy, or weakly planar. The classifier now treats the configured 4 m2 threshold as an aggregate finish-assembly support gate, not as a standalone label rule: a fragment must have finish-compatible horizontal/vertical strip geometry, sit above low/furniture bands when horizontal, connect to nearby finish support, and record aggregate support evidence before becoming `FinishSurfaceCandidate`. Window-neighborhood recovery is similarly guarded: nearby clutter/review fragments may become `Window` only when a plausible window anchor plus local RGB/glass/frame or frame-shape evidence exists; pure proximity is insufficient.

The next visual-QA correction tightens residual routing. `ReviewRequired` is no longer a generic uncertainty bucket for furniture, lamps, loose fixtures, or unsupported small residuals. It is reserved for segments that still have plausible evidence for an active target category but are blocked by conflicting or incomplete evidence, such as differently colored finish patches, isolated wall-like fragments with possible finish support, mixed finish/window/ceiling shells, or opening-like regions. Low flat furniture-like patches, flat horizontal non-ceiling/non-floor rejects, and unsupported generic geometry should route to `Clutter` with explicit residual reasons. The retired beam-like review path is also folded into finish-surface semantics: beam-like ceiling-side or above-opening surfaces become `FinishSurfaceCandidate` when visible finish-plane/span/assembly evidence passes; unsupported beam-like geometry becomes `Clutter`, not a "maybe Beam" review segment.

The follow-up visual-QA correction adds vertical-band review suppression. After normal target-category rules run, any segment that would still emit `ReviewRequired` is demoted to `Clutter` when its entire Z extent is below the scene mid-height or fully above the detected ceiling level. This targets low furniture remnants and lamp/fixture strips without changing already-supported finish/window/opening labels.

The next correction tightens two geometry gates observed in the second office scan. Door/opening review requires a real door-width candidate: both regular door opening and door-panel-like fallback paths use a minimum 0.60 m width. HVAC candidates remain geometry-first but must also sit in the ceiling service band; by default the candidate top must be within 0.75 m of the detected ceiling level, otherwise sofa-height and similar elongated furniture is routed to `Clutter` with ceiling-distance evidence.

The follow-up window correction handles office scans where the window surface is visibly cool/dark or high-contrast but slightly taller than the strict default window height cap. Strong-color window evidence can use an extended 2.40 m height cap while still requiring vertical wall association, plausible window width, and sill-band placement. This recovers obvious colored windows without reopening generic finish-surface promotion.

The next window correction keeps narrow real windows possible while rejecting strip-like paint on columns or finish edges. Direct color-based window routing now requires planar surface-shape evidence, defaulting to planarity >= 0.60 and linearity <= 0.50, before emitting `Window`. Low-planarity/high-linearity color strips fall back to finish/clutter routing instead of becoming yellow window artifacts.

The next office-3 correction is door/finish-order aware. A color-distinct, thin, near-floor vertical panel with standard door dimensions and room-boundary or nearby-finish support must emit `DoorOpeningReview` before generic finish-surface promotion can absorb it. Small grey wall pieces that are too noisy for regular wall-fragment thresholds but are aligned to an existing finish/wall plane are recovered as `FinishSurfaceCandidate` through a small-coplanar finish-patch path.

The follow-up segmentation correction moves RGB evidence earlier in the pipeline. PCA color features are still extracted per segment after segmentation, but region growing now also has an RGB boundary gate before merge decisions. The default is enabled with a 45 RGB-distance threshold so coplanar but color-distinct surfaces, such as a wood door and painted wall, can split into separate segments instead of relying on post-hoc classification of a merged segment.

## Technical Context

**Language/Version**: C#/.NET 10.0 for `PointCloudEngine` and `PipelineRunner`; Python 3.x sidecars under `ml/`  
**Primary Dependencies**: Existing MathNet.Numerics and YamlDotNet; existing Python sidecar stack in `ml/requirements.txt`; deterministic E57 reader/converter and IFC export tooling must be selected and documented by explicit setup tasks before project/package files are changed; optional geometry libraries require the same justification before use
**Storage**: Local filesystem artifacts only; `.tmp/` remains disposable; durable handoff artifacts are JSON/CSV/IFC in the configured output directory  
**Testing**: `dotnet build PointCloudPipeline.slnx`; CLI smoke runs with `PipelineRunner`; Python sidecar smoke tests with local scripts; artifact schema/contract validation scripts as added  
**Target Platform**: Local Windows workstation, offline capable, with Revit/ReCap available separately for downstream QA  
**Project Type**: Local CLI/library pipeline with deterministic Python sidecars  
**Performance Goals**: Floor/zone-scale processing up to 250M raw points; partitioned/bounded-memory preprocessing required above 50M raw points; no all-pairs point operations  
**Constraints**: No new deep-learning training or required learned inference; E57 input must preserve provenance; Revit point-cloud linking uses ReCap `.rcp`/`.rcs`; final IFC/Revit elements are only validated high-confidence objects  
**Scale/Scope**: Indoor terrestrial scan-to-BIM for rooms, zones, and floor/zone-scale runs; whole-building billion-point processing and native Revit add-in generation are deferred

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

- Deterministic execution boundaries: PASS. New behavior is implemented as C# pipeline stages/writers and deterministic Python sidecars. Required stage boundaries are ingest/normalization, cleaning/downsampling/partitioning, feature extraction, segmentation/classification, registration/layout, MEP fitting, BIM handoff, validation, and optional IFC export.
- Versioned handoff contracts: PASS. Contracts are created under `contracts/` for ingest/cleaning reports, layout candidates, MEP fits, BIM handoff, IFC/Revit QA, and CLI/config behavior. Durable JSON artifacts require `schema_version`.
- Fail-fast quality gates: PASS. Plan preserves preflight fail-fast behavior and adds required schema/config/input-quality/export-promotion gates before final BIM elements are emitted.
- Canonical documentation: PASS. `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` was updated during specification/clarification and must remain updated in implementation tasks whenever stages, artifacts, defaults, or flags change.
- Local/offline-safe operation: PASS. Core route is local/offline. External cloud services are not required. Revit/ReCap are downstream desktop tools and not required for core pipeline execution.
- Runtime source-of-truth defaults: PASS. Default-affecting changes must reconcile runtime code defaults, YAML config, CLI examples, contracts, and generated artifact reports; the 0.02 m office smoke report is the active density reference for visual QA.

No constitution violations are currently justified.

## Project Structure

### Documentation (this feature)

```text
specs/005-geometric-rule-classifier/
|-- plan.md
|-- spec.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- pipeline-cli.md
|   |-- ingest-cleaning-report.md
|   |-- layout-artifacts.md
|   |-- mep-fits.md
|   |-- bim-handoff.md
|   |-- ifc-revit-qa.md
|   `-- segment-classification-artifacts.md
`-- checklists/
    `-- requirements.md
```

### Source Code (repository root)

```text
PipelineRunner/
|-- Program.cs                         # CLI orchestration and stage sequence
`-- PipelineRunner.csproj

PointCloudEngine/
|-- Pipeline/
|   |-- PipelineConfig.cs              # CLI/config additions and validation
|   |-- PipelineContext.cs             # shared artifact paths and stage state
|   `-- Stages/
|       |-- ReadPointCloudStage.cs      # E57/fallback ingest entry point
|       |-- DensityReductionStage.cs
|       |-- ScanQualityPreflightStage.cs
|       |-- NormalEstimationStage.cs
|       |-- DbscanNoiseRemovalStage.cs
|       |-- RegionGrowingStage.cs
|       |-- PcaFeatureExtractionStage.cs
|       |-- SegmentClassificationStage.cs
|       |-- RegistrationStage.cs        # new
|       |-- LayoutReconstructionStage.cs# new
|       |-- MepCandidateStage.cs        # new or sidecar wrapper
|       `-- BimExportStage.cs           # new
|-- IO/
|   |-- XyzFileHandler.cs
|   |-- E57PointCloudReader.cs          # new reader/converter facade
|   |-- IngestReportWriter.cs           # new
|   |-- CleaningReportWriter.cs         # new
|   |-- LayoutArtifactWriter.cs         # new
|   |-- MepFitArtifactWriter.cs         # new
|   `-- BimHandoffArtifactWriter.cs     # new
|-- Classification/
|-- Features/
|-- Filters/
|-- Fitting/
|-- Models/
|-- Normals/
|-- Registration/                       # new
|-- Layout/                             # new
`-- Bim/                                # new

ml/
|-- scan_quality_preflight.py
|-- s3dis_converter.py                  # researcher TXT conversion to XYZ/labels
|-- evaluate_ground_truth.py            # planned researcher ground-truth evaluator
|-- hvac_fit.py                         # new deterministic MEP sidecar
|-- ifc_export.py                       # new deterministic IFC exporter
|-- validate_artifacts.py               # contract validator
`-- requirements.txt

config/
|-- pipeline_runtime.yaml
|-- scan_quality_thresholds.yaml
|-- tier_b_thresholds.yaml
|-- geometric_rules.yaml
|-- evaluation_label_map.yaml            # planned evaluation category normalization
|-- layout_rules.yaml
`-- bim_export.yaml

plans/
`-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
```

**Structure Decision**: Use the existing single-repo mixed C#/.NET plus Python sidecar structure. Add focused C# namespaces for IO, layout, registration, fitting, and BIM contracts while keeping deterministic Python where geometry libraries or IFC tooling are more practical. Do not create a web service or top-level documentation folder.

## Phase 0: Research Decisions

Research synthesis lives in [research.md](./research.md). The planning decisions are:

- E57 is the preferred raw AEC scan-exchange input, with normalized internal artifacts for existing processing.
- Existing `.xyz` support remains as fallback/internal format, and XYZ-compatible `.txt` files are accepted through the same text parser.
- Deterministic cleaning includes statistical, radius, conditional/pass-through, and voxel-grid stages.
- Region growing, PCA eigenfeatures, color/intensity summaries, plane/surface fitting, and Cloud2BIM diagram logic are the active architectural route.
- Finish/structural-context recovery is required before secondary labels: finish/floor/ceiling candidates are recovered from clutter-like planar fragments before HVAC clearance, beam-like span/depth, or opening color/depth rules run.
- Finish-surface recovery must support fragmented coplanar finish patches aligned with existing or recovered finish planes, even when each patch is below the final area threshold; isolated vertical furniture-like patches become `Clutter` unless another plausible target-category ambiguity remains.
- Ceiling recovery must use room-footprint/room-boundary support so dominant overhead slabs recover to `CeilingCandidate` even when planarity is weakened by merged edges; tiny overhead fixture/lamp segments become `Clutter` unless supported by a larger ceiling span or another target-category ambiguity.
- Finish-surface recovery must include finish-line grouping for low-planarity but thin vertical spans around windows/openings/beams/boards/furniture; these fragments become `FinishSurfaceCandidate` before secondary labels.
- Beam-like routing must apply configurable max Z-depth, minimum bottom-height/ceiling-proximity, and span-mode checks, but active outputs only emit finish labels when visible finish evidence passes; deep floor-to-ceiling or furniture-height elements become `Clutter`.
- Door/window routing must require vertical finish-plane association, expected width/height/sill bands, and color/gap/offset evidence; strong RGB/plane-supported window candidates may emit `Window`, while door candidates remain review-only until layout opening detection. Horizontal furniture-like planes cannot become door/window candidates.
- RGB features include average channel values plus RGB spread statistics so glass/frame color variation can be detected even when a finish/window segment has a beige average color.
- Visual QA palette changes are inspection-only. They may use context evidence to color review subtypes differently while preserving authoritative JSON/CSV labels. Mixed-orientation point coloring must check point normals so vertical finish/window points are not colored as ceiling.
- Finish and finish-candidate inspection colors are unified for visual QA, but their labels remain separate so later BIM export can distinguish final finish surfaces from review/candidate finish fragments.
- Mixed-segment window coloring requires a minimum height above the segment bottom to avoid marking base trim or floor-adjacent strips as windows.
- Multi-scan registration is in scope; reference-model alignment is deferred.
- MEP/HVAC stays candidate/review gated, using cylinder, centerline, cross-section slice, joint, and duct profile rules.
- Early HVAC candidate routing must reject architectural planes, low horizontal furniture/floor-like patches, and isolated short blocks by requiring duct/pipe-like extents and default horizontal-run bias before the dedicated MEP fitting stage runs.
- Coplanar assembly is required before final finish/floor/ceiling trust decisions: individual fragments may be small, but assemblies must satisfy configured aggregate area/support; isolated furniture-like fragments become `Clutter`.
- Vertical ceiling prevention is explicit: a segment near ceiling height cannot be a `CeilingCandidate` unless it is horizontally oriented and has ceiling footprint/boundary support.
- Door/opening review reuses narrow vertical panel evidence that previously looked cable-tray-like; `CableTray` is not a supported output label, review subtype, BIM category, or inspection palette entry for this feature.
- Ceiling recovery must reject over-merged mixed-orientation shells: full-room vertical depth, finish/window side extents, or insufficient ceiling-band point purity block `CeilingCandidate` even when dominant PCA normal is horizontal.
- Column-like evidence uses slender vertical geometry, floor-to-ceiling span ratio, and between-finish/adjacent-finish/room-boundary support; supported visible cases emit `FinishSurfaceCandidate`, while incomplete unsupported cases become `Clutter` unless independent target-category evidence justifies `ReviewRequired`.
- Upper finish recovery must retry cluttered upper finish fragments using beam-like adjacent lower finish planes and shared finish-line/boundary support.
- Researcher-labelled TXT annotations are treated as ground truth for evaluation, with `ml/s3dis_converter.py` available to produce ordered `scene.xyz`, `scene.labels.csv`, and metadata sidecars when the source follows the supported dataset layout.
- Ground-truth evaluation must use authoritative segment/classification JSON or CSV artifacts, not semantic inspection colors, and must normalize pipeline and researcher vocabularies through a versioned label map while preserving original labels.
- Evaluation output is per-room first: detailed segment comparisons, segmentation diagnostics, category metrics, and confusion tables can later be aggregated without changing the per-room report contract.
- Active classifier semantics pivot from structural wall/beam/column claims to visible finish surfaces: `FinishSurface`/`FinishSurfaceCandidate` replace `Wall`/`WallCandidate`, `Beam`/`Column` promotion rules are retired, and beam/column-shaped geometry only contributes to finish-surface evidence when the visible surface criteria pass.
- Finish-surface recovery includes vertical finish planes, small coplanar finish strips, and horizontal finish surfaces above openings when they are below the ceiling band, planar, and associated with an adjacent finish/opening span.
- Connected finish recovery uses the configured 4 m2 assembly threshold as a support gate for finish-compatible fragments, never as a standalone rule that swallows arbitrary connected clutter or furniture.
- Window-neighborhood recovery requires both a plausible window anchor and local RGB/glass/frame or frame-shape evidence before promoting nearby clutter/review segments to `Window`.
- Review-required routing is target-category-only: furniture/lamp/fixture residuals, low flat furniture-like rejects, and unsupported generic geometry become `Clutter`; only plausible but blocked finish/floor/ceiling/opening/window/MEP/layout candidates remain `ReviewRequired`.
- Beam-like review output is retired. Beam-like visible finish faces become `FinishSurfaceCandidate` when finish-plane/span/assembly evidence passes; unsupported beam-like geometry becomes `Clutter`.
- Review suppression is applied after classification for residual review decisions: full-segment below-scene-mid-height or above-ceiling-level review candidates become `Clutter` with explicit suppression evidence.
- Door/opening review applies a 0.60 m minimum width to both gap/opening and door-panel-like fallback paths.
- HVAC routing applies a default 0.75 m ceiling-service-band proximity check before emitting `HvacCandidate`.
- Strong-color window routing applies a 2.40 m max-height cap only when cool/dark or high-contrast RGB evidence is present and geometric window constraints otherwise pass.
- Window-neighbor routing requires at least 0.40 m visible width and 0.50 m2 area, and direct color-based window routing additionally requires planar surface-shape evidence so strip-like paint does not emit `Window`.
- Door-panel boundary review runs before generic finish promotion for color-distinct near-floor panels with standard door dimensions, and small coplanar finish patches can recover to `FinishSurfaceCandidate` when aligned to a known finish plane.
- Region growing uses normal/curvature evidence plus an optional RGB boundary gate before PCA feature extraction; the default 45 RGB-distance gate keeps color-distinct coplanar surfaces from merging.
- IFC4 is the primary open BIM exchange; Revit point-cloud linking is documented as ReCap `.rcp`/`.rcs`.
- `.tmp/` smoke outputs are runtime-only and must remain untracked.
- Final IFC/Revit promotion gates are configurable in `config/bim_export.yaml`, defaulting to confidence >= 0.85 plus required fit/support metrics and no review-required flags.

## Phase 1: Design and Contracts

Design artifacts generated for this phase:

- [data-model.md](./data-model.md)
- [quickstart.md](./quickstart.md)
- [contracts/pipeline-cli.md](./contracts/pipeline-cli.md)
- [contracts/ingest-cleaning-report.md](./contracts/ingest-cleaning-report.md)
- [contracts/layout-artifacts.md](./contracts/layout-artifacts.md)
- [contracts/mep-fits.md](./contracts/mep-fits.md)
- [contracts/bim-handoff.md](./contracts/bim-handoff.md)
- [contracts/ifc-revit-qa.md](./contracts/ifc-revit-qa.md)
- [contracts/segment-classification-artifacts.md](./contracts/segment-classification-artifacts.md)

## Post-Design Constitution Check

- Deterministic execution boundaries: PASS. Each new artifact has a producing stage or sidecar and clear inputs/outputs.
- Versioned handoff contracts: PASS. Contracts specify `schema_version`, required fields, status values, and promotion rules.
- Fail-fast quality gates: PASS. Quickstart and contracts include invalid input/config/schema/quality and final-export blocking behavior.
- Canonical documentation: PASS. Canonical architecture doc already reflects current stage order and must be kept in implementation tasks.
- Local/offline-safe operation: PASS. Quickstart uses local commands and local artifacts only.
- Runtime source-of-truth defaults: PASS. Quickstart examples, `PipelineConfig.cs` defaults, and smoke cleaning reports must agree for default-affecting classifier or density changes.

## Complexity Tracking

No constitution exceptions are required.
