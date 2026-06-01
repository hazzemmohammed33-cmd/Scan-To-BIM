# Scan-to-BIM Pipeline - Master Architecture

## Overview

This document is the canonical architecture reference for the active local
pipeline. The current learned-model seam is a scene-level RandLA-style worker
contract layered on top of the deterministic C# geometry pipeline.

## Active Runtime Flow

1. `ReadPointCloudStage` reads the input `.xyz`.
2. `DensityReductionStage` reduces the cloud and writes `*_filtered.xyz` and `*_reduced.xyz`.
3. `ScanQualityPreflightStage` runs only when classification is requested.
4. `NormalEstimationStage` computes point normals.
5. `DbscanNoiseRemovalStage` remains optional.
6. `RegionGrowingStage` segments the reduced cloud and now preserves the reduced-point-to-segment assignment map.
7. `PcaFeatureExtractionStage` computes deterministic segment descriptors for Tier-B fallback.
8. `SegmentClassificationStage` exports one reduced-scene bundle, calls the local RandLA worker once, aggregates point predictions back to segments, applies deterministic geometry plausibility gates, and falls back to Tier-B per segment when learned evidence is unavailable, weak, invalid, or geometrically implausible.

## Learned-Model Boundary

The active learned-model path is no longer the archived BIM-Net per-segment
voxel loop. The runtime now uses one reduced-scene export and one scene-level
request:

- Export directory: `*_scene_bundle/`
- Required files: `scene.xyz`, `scene.metadata.json`
- Optional file: `scene.rgb.csv`
- Worker endpoint: `POST /predict_randla`

The reduced-cloud row order is the canonical point identity. Region growing keeps
the point-to-segment assignment array so learned point labels can vote back onto
existing `SegmentCluster` instances deterministically.

## RandLA Worker

The worker is local and offline-safe. It exposes:

- `GET /health`
- `POST /predict_randla`

Health is ready only when the configured area-specific checkpoint bundle contains:

- `checkpoint`
- one matching `.meta`
- one matching `.index`
- one matching `.data-*`

The worker reports:

- checkpoint area
- checkpoint snapshot
- checkpoint format
- active backend

`PipelineRunner` also probes `POST /predict_randla` before accepting an
already-running worker. This prevents a stale process that exposes `/health`
but not the active RandLA prediction contract from being treated as usable
learned inference.

### External RandLA Reference

The upstream RandLA-Net implementation is tracked as a Git submodule at:

- `external/RandLA-Net`

Clone or refresh it with:

- `git submodule update --init --recursive`

This path is the project-owned reference location for official RandLA code.
Ignored scratch copies under `tmp/` are disposable and must not be treated as
runtime dependencies.

### Current Backend Status

The repository now ships a validated learned RandLA bridge.

- `custom_tf1_xyzrgb_bridge` is the active learned backend when selected
- it runs the TF1 checkpoint through the official-style S3DIS path: build a
  `0.04m` RGB subcloud, run the official spatial sampling/voting loop, and
  project predictions back to every requested worker scene point using the
  original point's deterministic voxel membership rather than a second nearest
  centroid lookup; this preserves sharper object boundaries for standalone
  observation outputs and worker scene predictions
- the worker runs from the Python 3.7 `randla-tf1` environment; install
  `ml/requirements-randla-tf1-worker.txt` so TensorFlow 1.15 and the FastAPI
  sidecar packages are present in the same runtime; `sidecar.conda_env`
  defaults to `randla-tf1`
- RandLA observation runs and the active worker path use S3DIS-style
  preprocessing that grid-subsamples the room at `0.04m` before inference and
  projects predictions back to the full requested scene by voxel membership,
  matching the checkpoint's expected density scale more closely than raw
  dense-room inference while avoiding cross-surface projection blur
- `ml/randla_official_s3dis_observe.py` provides a Windows-compatible
  official-style observation path for annotated S3DIS rooms; it uses the
  official `RandLANet.py` graph and S3DIS voting loop with local Python
  fallbacks for the legacy compiled helper modules
- the older raw multi-block custom bridge remains diagnostic-only; it is not
  the production source for boundary-sensitive learned worker predictions
- it requires an RGB-backed scene bundle
- `experimental_geometry_bridge` remains available only as an explicit geometry-based fallback backend

## Segment Aggregation Rules

Each segment computes a learned evidence record from the reduced-cloud points
assigned to it. The reduced point assignment array is the only point-to-segment
source of truth. Learned evidence records are emitted for every segment,
including segments with no matching learned predictions.

The current 008 RandLA runtime migration defaults are:

- coverage ratio: `0.50`
- winning vote ratio: `0.70`
- mean confidence: `0.70`
- RandLA request timeout: `180s`

The runtime worker must return one schema-compatible prediction for every
requested reduced-scene point before learned evidence is considered available
for segment fusion. Partial, duplicate, out-of-range, non-finite, or
schema-incompatible predictions are rejected with explicit degraded/fallback
provenance instead of being accepted as weak learned evidence.

Learned evidence can control the final label only when all configured thresholds
pass:

- learned coverage ratio
- winning vote ratio
- mean confidence
- raw RandLA class maps into the project vocabulary
- deterministic geometry plausibility passes for the learned label

Rejected or missing learned evidence falls back to `RuleBasedSegmentClassifier`.
For the active S3DIS 13-class RandLA label space, architectural openings are
first-class project labels: raw `window` maps to `Window`, and raw `door` maps
to `Door`. Furniture and board raw classes remain preserved in learned evidence
columns and observation summaries, while their final project labels stay
`Clutter` or review-oriented until downstream BIM handoff owns those categories.
Beam and column labels are fused from both RandLA evidence and deterministic
geometry: RandLA may supply the semantic vote, but beam/column acceptance still
requires explicit geometry plausibility, and final extents remain the existing
geometric segment boundaries instead of raw RandLA point bleed. In integrated
RandLA runs, geometry-only `Beam` or `Column` labels are routed to
`ReviewRequired` unless accepted RandLA evidence supports the same structural
label, preventing inaccurate rule-only structural detections from becoming final
output. Raw RandLA
`board` evidence is handled as a special review path: when it is confident and
the segment is a plausible wall-mounted rectangle, geometry records a
`board_completed_for_review` outcome with deterministic extents while keeping
the final label reviewable. Window fusion gives accepted RandLA `window`
evidence priority over wall-like geometric labels (`Wall`, `WallCandidate`,
`FinishSurface`, `FinishSurfaceCandidate`) when the deterministic window
plausibility gate passes. It also gives geometric window fragments a
neighborhood rule: when learned inference has nearby RandLA window evidence, a
geometric window fragment may remain `Window` even if that fragment's own
learned vote is missing or below threshold. Window evidence includes accepted
`Window` votes and strong soft `Window` votes that pass coverage and
mean-confidence gates while falling slightly below the final winning-vote
threshold; isolated geometry-only windows are routed to `Clutter` when learned
window anchors exist. Non-window wall/finish/clutter/review fragments are not
promoted to `Window` by proximity alone; window expansion must come from direct
RandLA `Window` evidence on the same segment or from a geometric `Window`
fragment near RandLA window evidence.
Final segment records now keep:

- `source`
- `fusion_outcome`
- `learned_evidence_status`
- learned coverage, vote ratio, and mean confidence
- raw RandLA winning class id/name
- top competing learned classes
- geometry plausibility status
- fallback reason
- `randla_label_space`
- `checkpoint_area`
- `checkpoint_snapshot`
- `evidence_summary`

## Runtime Configuration

The active learned-model settings live in `config/pipeline_runtime.yaml` and
optional local overrides in `config/pipeline_runtime.local.yaml`.

Key settings:

- `sidecar.checkpoint_root`
- `sidecar.checkpoint_area`
- `sidecar.checkpoint_snapshot`
- `classification.randla_endpoint`
- `classification.randla_label_space`
- `classification.randla_request_timeout_seconds`
- `classification.randla_max_points_per_pass`
- `classification.randla_min_coverage_ratio`
- `classification.randla_min_winning_vote_ratio`
- `classification.randla_min_mean_confidence`
- `sidecar.randla_multiblock_profile`
- `sidecar.randla_multiblock_coverage_target`
- `sidecar.randla_multiblock_max_blocks`
- `sidecar.randla_multiblock_center_voxel_size`
- `sidecar.randla_multiblock_min_new_points`

CLI flags override YAML, and YAML overrides built-in defaults.
`classification.tier_a_confidence_threshold` is independent from
`classification.randla_min_mean_confidence`; changing Tier-A does not silently
change the RandLA fusion gate.

## Reviewer-Facing Artifacts

When classification runs, the pipeline writes:

- `*_segment_classifications.csv`
- `*_semantic_labels.xyz`
- `*_scene_bundle/`
- `*_preflight.json`

`*_semantic_labels.xyz` is the primary reviewer-facing semantic artifact for
this reduced-scene fusion path. Full-room projection is optional diagnostic or
presentation output only; if projection blurs labels across surfaces, review the
reduced-scene semantic output and JSON/CSV provenance first.

The CSV now includes learned provenance, fusion outcome, geometry plausibility,
fallback reason, and checkpoint identity so another developer can trace whether
each segment used accepted RandLA evidence or Tier-B fallback. RandLA-only
observation outputs remain disposable under `.tmp/` or `ml/artifacts/`; the
official-style observation command records `room_id`, `observation_role`, raw
S3DIS category histograms, mapped project-label histograms, confidence stats,
checkpoint identity, and visual PLY/NPZ output paths.

The dedicated .NET validation project for fusion behavior is:

- `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`

## Archived Components

`PointCloudEngine/Classification/BimNetSegmentClassifier.cs`,
`PointCloudEngine/Classification/BimNetLabelMapper.cs`, and `ml/bimnet_worker.py`
remain in the repository as archived reference implementations. They are no longer
the active learned-model path.
