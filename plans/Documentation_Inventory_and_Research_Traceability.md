# Documentation Inventory and Research Traceability

Last reviewed: 2026-06-01

This inventory answers: where is the current documentation, where is the detailed research-to-method traceability, and which documents cover preprocessing, geometric processing, RandLA, fusion, IFC export, and Revit handoff.

## Quick Answer

The detailed research-to-method documents you were looking for are outside this repository:

- `D:\ITI\pco data\researches\research files\MASTER_PIPELINE_TRACEABILITY_DOSSIER.md`
- `D:\ITI\pco data\researches\research files\PIPELINE_TRACEABILITY_INVENTORY.md`

Use them together:

- `MASTER_PIPELINE_TRACEABILITY_DOSSIER.md` is the polished Stage 2 master dossier.
- `PIPELINE_TRACEABILITY_INVENTORY.md` is the Stage 1 evidence working file with the fuller method/source matrices.

Important sections:

- `MASTER_PIPELINE_TRACEABILITY_DOSSIER.md` section 6: method/technique encyclopedia.
- `MASTER_PIPELINE_TRACEABILITY_DOSSIER.md` section 10: master traceability matrix.
- `PIPELINE_TRACEABILITY_INVENTORY.md` section 3: algorithm/method/technique inventory with method names, lifecycle status, phase mentions, immediate research sources, foundational references, and notes/gaps.
- `PIPELINE_TRACEABILITY_INVENTORY.md` section 7: core traceability matrix mapping project components to code location, pipeline stage, research phase, algorithm/method, immediate research source, foundational reference, implementation type, docs, license/cost, and verification status.

The older in-repo handoff document is still useful, but it is not the newer full method/source document:

- `plans/engineering_handoff_hybrid_scan_to_bim.md`

The external research markdown corpus is here:

- `D:\ITI\pco data\researches\md`

At review time, that folder contains 59 markdown research/review files covering scan-to-BIM, preprocessing, segmentation, layout reconstruction, geometric fitting, MEP extraction, IFC/Revit/Dynamo handoff, and learned point-cloud models.

## Canonical Project Documentation

Active architecture and current-state docs:

- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` - canonical architecture, stages, config, artifacts, runtime defaults, and handoff intent.
- `plans/Segmentation_and_TierB_Classification_Current_State.md` - implemented segmentation and Tier-B classification behavior.
- `plans/engineering_handoff_hybrid_scan_to_bim.md` - research-informed hybrid scan-to-BIM handoff and method provenance.

Historical docs:

- `plans/legacy/PROJECT_ARCHITECTURE_CURRENT_STATE.md`
- `plans/legacy/structural element detection pipeline edits.md`

Executed or superseded planning notes:

- `plans/executed/VOXBIM_Plus_Approach.md`
- `plans/executed/Plan_v1_Explanation.md`
- `plans/executed/Plan_v1___Handoff__Ticket__T1_—_Python_environment,_BIM-Net++_sidecar,_and_auto-launch_from_C#.md`
- `plans/executed/Plan_v2_Explanation.md`
- `plans/executed/Plan_v2_Handoff.md`
- `plans/executed/T2 Walkthrough.md`
- `plans/executed/Stanford trained model failed_tier_a_analysis.md`
- `plans/executed/one_thing_one_click_assessment.md`

## Documentation by Pipeline Area

### Preprocessing and Cleaning

Primary docs:

- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- `specs/002-tier-b-preflight-classifier/research.md`
- `specs/002-tier-b-preflight-classifier/contracts/preflight-json.md`
- `specs/002-tier-b-preflight-classifier/contracts/scan-quality-thresholds.md`
- `specs/005-geometric-rule-classifier/research.md`
- `specs/005-geometric-rule-classifier/contracts/ingest-cleaning-report.md`
- `ml/README.md`

Research roots:

- VOX2BIM+ Z-histogram logic is summarized in `plans/executed/VOXBIM_Plus_Approach.md` and `plans/engineering_handoff_hybrid_scan_to_bim.md`.
- Broader preprocessing references are in `D:\ITI\pco data\researches\md`, especially scan-to-BIM reviews, VOX2BIM+, Cloud2BIM, radius outlier filtering, adaptive downsampling, and point cloud filtering papers.

### Geometric Segmentation and Classification

Primary docs:

- `plans/Segmentation_and_TierB_Classification_Current_State.md`
- `specs/005-geometric-rule-classifier/spec.md`
- `specs/005-geometric-rule-classifier/plan.md`
- `specs/005-geometric-rule-classifier/research.md`
- `specs/005-geometric-rule-classifier/contracts/segment-classification-artifacts.md`
- `ml/SEGMENT_FEATURES_CSV.md`

Research roots:

- `plans/engineering_handoff_hybrid_scan_to_bim.md` sections 3, 5, and 8.
- External papers on region growing, PCA/eigenfeatures, structural element extraction, point cloud segmentation, wall/floor/ceiling detection, and MEP extraction in `D:\ITI\pco data\researches\md`.

### RandLA Runtime and Observation

Primary docs:

- `ml/README.md`
- `ml/RANDLA_TENSORFLOW_OFFLINE_TEST.md`
- `specs/006-randla-net-review/research.md`
- `specs/006-randla-net-review/Implementation Plans/00-RandLA End-to-End Roadmap.md`
- `specs/006-randla-net-review/Implementation Plans/01-Custom Bridge From office_1.txt To RandLA Sidecar Workflow.md`
- `specs/006-randla-net-review/Implementation Plans/02-Runtime Hardening And Validation Sequence - Consolidated.md`
- `specs/006-randla-net-review/Implementation Plans/03-Final End-to-End Validation Rerun.md`
- `specs/006-randla-net-review/Implementation Plans/04-How The Final Good RandLA Result Is Produced.md`
- `specs/006-randla-net-review/Implementation Plans/RandLA-Net_Review_and_Pipeline_Integration.md`
- `specs/006-randla-net-review/Implementation Plans/RandLA-Net_ Efficient Semantic Segmentation of Large-Scale Point Clouds.md`
- `specs/007-randla-geometric-fusion/research.md`
- `specs/008-integrate-randla-runtime/research.md`

Research roots:

- Official RandLA paper notes are in `specs/006-randla-net-review/Implementation Plans/RandLA-Net_ Efficient Semantic Segmentation of Large-Scale Point Clouds.md`.
- Checked-out implementation references exist under `external/RandLA-Net/` and `tmp/randla_official_reference/RandLA-Net/`.

### RandLA-Geometric Fusion

Primary docs:

- `specs/007-randla-geometric-fusion/spec.md`
- `specs/007-randla-geometric-fusion/plan.md`
- `specs/007-randla-geometric-fusion/research.md`
- `specs/007-randla-geometric-fusion/contracts/segment-fusion-contract.md`
- `specs/007-randla-geometric-fusion/contracts/randla-observation-contract.md`
- `specs/008-integrate-randla-runtime/spec.md`
- `specs/008-integrate-randla-runtime/plan.md`
- `specs/008-integrate-randla-runtime/contracts/corrected-randla-runtime-contract.md`
- `specs/008-integrate-randla-runtime/contracts/runtime-defaults-contract.md`
- `specs/008-integrate-randla-runtime/contracts/area-runner-contract.md`

Current Spec Kit plan:

- `specs/008-integrate-randla-runtime/plan.md`

Speckit analysis note:

- Required 008 artifacts are present: `spec.md`, `plan.md`, `tasks.md`, `research.md`, `data-model.md`, `contracts/`, and `quickstart.md`.
- 008 tasks cover the runtime migration, 007 fusion authority preservation, area-runner defaults, nested checkout diagnosis, docs, and validation.
- Lookup risk: some 008 lines and `AGENTS.md` contain a mojibake spelling of the canonical architecture filename (`â€”`) while the actual filename uses `—`. Searches for `Scan-to-BIM_Pipeline` still find the affected lines.

### IFC Export and BIM/Revit Handoff

Primary docs:

- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`
- `plans/engineering_handoff_hybrid_scan_to_bim.md`
- `specs/005-geometric-rule-classifier/contracts/bim-handoff.md`
- `specs/005-geometric-rule-classifier/contracts/ifc-revit-qa.md`
- `specs/005-geometric-rule-classifier/contracts/mep-fits.md`
- `specs/005-geometric-rule-classifier/contracts/layout-artifacts.md`
- `comment_responses.md`
- `MCP_SETUP.md`

Research roots:

- IFC/Revit strategy and IfcOpenShell-vs-Revit API tradeoffs are detailed in `plans/engineering_handoff_hybrid_scan_to_bim.md`, especially sections 5.6, 8.6, 10, 11, and 13.
- Revit/Rhino.Inside.Revit discussion and binding issue notes are in `comment_responses.md`.
- Dynamo/Revit method references are in `D:\ITI\pco data\researches\md`, especially `2024 Using Dynamo for Automatic Reconstruction of BIM Elements from Point Clouds.md`.

## Spec Kit Feature Document Sets

Each feature folder has the standard Spec Kit package: `spec.md`, `plan.md`, `research.md`, `data-model.md`, `quickstart.md`, `tasks.md`, and usually `contracts/` plus `checklists/`.

- `specs/001-bimnet-sidecar-handoff` - initial BIM-Net sidecar handoff.
- `specs/002-tier-b-preflight-classifier` - preflight, thresholds, and Tier-B route.
- `specs/003-bimnet-segment-classifier` - per-segment BIM-Net classification and provenance.
- `specs/004-dense-bimnet-blocks` - dense BIM-Net block semantic prior.
- `specs/005-geometric-rule-classifier` - deterministic geometric rule classifier, E57, artifacts, IFC/Revit contracts, and ground-truth evaluation.
- `specs/006-randla-net-review` - RandLA review, custom bridge, and pipeline integration.
- `specs/007-randla-geometric-fusion` - RandLA evidence aggregated onto geometric segments with deterministic fusion authority.
- `specs/008-integrate-randla-runtime` - current plan to port corrected 006 RandLA runtime into 007 fusion.

## External Research Corpus Highlights

Research files found under `D:\ITI\pco data\researches\md` include:

- Scan-to-BIM reviews and workflows: 2026 indoor workflows, 2026 automated scan-to-BIM, 2020 indoor reconstruction review, 2019 construction-industry point cloud applications.
- Open/source pipeline references: 2025 Cloud2BIM, 2023 VOX2BIM+.
- Preprocessing/filtering/downsampling: 2023 fast radius outlier filter, 2020 adaptive hierarchical downsampling, 2018 F-transform filtering.
- Geometric segmentation/reconstruction: 2022 automatic region growing, 2022 structural components, 2020 unsupervised wall objects, 2019 automatic indoor reconstruction, 2017 room segmentation, 2015 building point cloud segmentation, 2015 automatic geometry generation.
- Learned point-cloud segmentation: RandLA notes in the repo, PointGroup, 3D-SIS, SGPN, GSPN, PointRCNN, VoteNet.
- MEP/pipes: 2022 vision-assisted BIM reconstruction for MEP, 2021 fully automated parametric BIM for MEP, 2020 plumbing mapping pipeline, 2016 pipeline segmentation/modeling, 2014 pipe-run extraction, 2014 piping system modeling.
- Revit/Dynamo/BIM handoff: 2024 Dynamo reconstruction, IFC/Revit handoff docs in repo contracts, and Rhino/Revit notes in `comment_responses.md`.

## What To Use As Source Of Truth

Use this order:

1. Active runtime/source code and checked-in config.
2. Current active Spec Kit plan: `specs/008-integrate-randla-runtime/plan.md`.
3. Canonical architecture: `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`.
4. Stage-specific contracts under `specs/*/contracts/`.
5. `plans/engineering_handoff_hybrid_scan_to_bim.md` for research-to-method provenance.
6. External research markdowns under `D:\ITI\pco data\researches\md` for historical/source-paper context.
7. `plans/legacy/` and `plans/executed/` only for history unless explicitly reopened.
