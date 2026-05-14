# Implementation Plan: Tier-B Preflight Classifier

**Branch**: `002-tier-b-preflight-classifier` | **Date**: 2026-05-14 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/002-tier-b-preflight-classifier/spec.md`

## Summary

Implement the T2 Tier-B path for scan-to-BIM handoff: when semantic classification or building-model export requires scan-quality gates, the runner persists a reduced-cloud `.xyz` artifact after Stage 1 density reduction, invokes Python `scan_quality_preflight.py` against that artifact, then the C# pipeline consumes the resulting Z-bands through a deterministic `RuleBasedSegmentClassifier`. Structural-only C# runs remain usable without Python/SciPy. The work also enriches segment PCA features with centroid height, plane-normal Z, projected area, and AABB aspect ratio; adds scan-quality and Tier-B YAML tuning files; and updates the canonical master architecture when pipeline behavior changes.

The clarified behavior is fail-fast for handoff paths: if preflight cannot confidently detect two floor/ceiling bands at least 2 meters apart, or if density/completeness thresholds fail, the run exits non-zero before any classification-dependent model output is emitted.

## Technical Context

**Language/Version**: C# `net10.0`; Python 3.11 Conda environment `scan2bim`  
**Primary Dependencies**: Existing .NET console/library projects, `MathNet.Numerics`, `YamlDotNet`; Python `numpy`, `scipy`, and standard JSON/YAML file IO already covered by `ml/requirements.txt`  
**Storage**: Local JSON preflight artifact in the output directory; local YAML threshold files under `config/`; no database  
**Testing**: `dotnet build`; Python preflight smoke tests on generated valid/sparse/incomplete/degenerate `.xyz` clouds; structural-only preflight-skip smoke test; runner smoke test with `--run-segment-classification`; optional feature CSV inspection
**Target Platform**: Windows workstation running PowerShell, .NET SDK, Conda/Python, and local file-system artifacts  
**Project Type**: Mixed .NET CLI/pipeline plus Python deterministic sidecar script  
**Performance Goals**: Preflight completes on a reduced single-room cloud before classification without becoming the dominant pipeline stage; rule-based classification is linear in segment count  
**Constraints**: Offline-capable Tier-B path; no new training data; skip Python preflight for structural-only C# runs; fail preflight before classification/model export on invalid Z-bands or failed quality gates; compute DOC from local voxel-subvolume occupancy scores; keep threshold tuning in YAML; update the canonical master architecture when code changes pipeline behavior/defaults/stages/config
**Scale/Scope**: Single-room or single-level indoor scans for T2; multi-storey Z-histogram windowing remains deferred

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The constitution file is still the stock template and defines no enforceable project-specific gates. Local repository instructions are binding constraints:

Validate the feature against the active constitution:

- Deterministic execution boundaries: `DensityReductionStage` produces the reduced in-memory cloud; `PipelineRunner` or an adjacent stage persists the reduced `.xyz`; `ml/scan_quality_preflight.py` owns Z-band/quality computation; `RuleBasedSegmentClassifier` owns Tier-B labels. Each has explicit inputs, outputs, errors, and smoke-test validation.
- Versioned handoff contracts: `preflight.json` has `schema_version: "1.0"`; `config/scan_quality_thresholds.yaml` and `config/tier_b_thresholds.yaml` document defaults and validation; `SegmentFeatures` gains new fields that feature CSV and future segment handoff artifacts must preserve.
- Fail-fast quality gates: malformed threshold config, unreadable reduced cloud, missing/too-close Z peaks, failed density threshold, and failed local-subvolume DOC threshold all stop before classification-dependent building-model output.
- Structural-only compatibility: runs that do not request classification or building-model export must not require Python/SciPy or preflight threshold files.
- Canonical documentation: implementation must update `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` because T2 changes stages, config, artifacts, defaults, and classifier behavior.
- Local/offline-safe operation: preflight and Tier-B classification are local deterministic paths; the learned sidecar may be unavailable without blocking Tier-B labels.
- Analysis findings: prior HIGH finding about reduced-cloud timing is resolved by requiring a persisted Stage 1 reduced-cloud `.xyz` artifact before preflight.

**Initial gate result**: PASS, with canonical-doc updates required during implementation.

## Project Structure

### Documentation (this feature)

```text
specs/002-tier-b-preflight-classifier/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   |-- preflight-json.md
|   |-- scan-quality-thresholds.md
|   `-- tier-b-thresholds.md
`-- tasks.md
```

### Source Code (repository root)

```text
PipelineRunner/
`-- Program.cs                         # Include preflight only when classification/export requires it

PointCloudEngine/
|-- Classification/
|   |-- RuleBasedSegmentClassifier.cs  # Tier-B decision cascade
|   |-- SegmentLabel.cs                # Add/confirm HvacCandidate label contract
|   `-- SegmentClassification.cs       # Existing prediction record
|-- Features/
|   |-- SegmentFeatures.cs             # Add centroid/normal/area/aspect fields
|   `-- PcaFeatureExtractor.cs         # Compute new geometry fields from segment points/PCA
|-- IO/
|   `-- SegmentFeatureCsvWriter.cs     # Include new feature columns when CSV output is enabled
`-- Pipeline/
    |-- PipelineConfig.cs              # Add threshold/preflight config paths if needed
    |-- PipelineContext.cs             # Carry loaded preflight Z-bands if needed
    |-- Stages/ScanQualityPreflightStage.cs
    `-- Stages/SegmentClassificationStage.cs

ml/
`-- scan_quality_preflight.py          # Z-histogram and scan-quality gate

config/
|-- scan_quality_thresholds.yaml
`-- tier_b_thresholds.yaml

plans/
|-- Scan-to-BIM_Pipeline_—_Master_Architecture.md
`-- legacy/
    |-- PROJECT_ARCHITECTURE_CURRENT_STATE.md
    `-- structural element detection pipeline edits.md
```

**Structure Decision**: Keep the existing split: orchestration in `PipelineRunner`, deterministic classification/feature extraction in `PointCloudEngine`, deterministic Python preflight in `ml`, and tuning surfaces in `config`. Do not add a new test project during planning; use smoke tests and build validation unless implementation risk later justifies a formal test project.

## Phase 0: Research

Completed in [research.md](./research.md). Decisions lock these implementation choices:

- Degenerate or too-close Z-band detection is a hard preflight failure for handoff paths, not a fallback; update architecture docs if they still describe fallback bands.
- Preflight consumes the persisted reduced-cloud `.xyz` emitted immediately after Stage 1 density reduction, not the raw scan.
- Preflight is skipped for structural-only C# runs where semantic classification and building-model export are disabled.
- `preflight.json` schema version remains `"1.0"` and carries Z-bands plus PD/DOC metrics and pass flags.
- DOC metrics are computed as p50/p10 over explicit local 3D evaluation subvolume occupancy scores from the voxelized reduced cloud, not XY-column vertical-span ratios.
- Scan-quality thresholds live in `config/scan_quality_thresholds.yaml` with defaults `pd_pts_per_m3_p10_min: 1000` and `doc_p10_min: 0.5`.
- Tier-B thresholds live in `config/tier_b_thresholds.yaml`; defaults come from the handoff rule table.
- `SegmentLabel` must include `HvacCandidate` for T2, because current code does not yet expose that enum member even though the handoff/spec require it.
- Verification stays build + smoke-test oriented because the solution currently has no formal test project.

## Phase 1: Design & Contracts

Completed design artifacts:

- [data-model.md](./data-model.md) defines preflight report, Z-bands, scan-quality thresholds, DOC evaluation subvolumes, Tier-B thresholds, segment features, and classification labels.
- [contracts/preflight-json.md](./contracts/preflight-json.md) defines the JSON artifact consumed by the runner/classifier.
- [contracts/scan-quality-thresholds.md](./contracts/scan-quality-thresholds.md) defines scan-quality YAML defaults and validation.
- [contracts/tier-b-thresholds.md](./contracts/tier-b-thresholds.md) defines rule threshold YAML defaults and validation.
- [quickstart.md](./quickstart.md) defines validation commands for structural-only skip behavior, preflight pass/fail, sparse/incomplete/degenerate failures, build, DOC semantics, and Tier-B smoke testing.

**Post-design gate result**: PASS, with implementation required to update the canonical master architecture alongside code/config changes.

## Complexity Tracking

No constitution violations are introduced. The Python preflight script is justified because SciPy peak detection and histogram smoothing are already part of the handoff and Python dependency set; the C# classifier remains deterministic and local so the pipeline still works offline.
