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
8. `SegmentClassificationStage` exports one reduced-scene bundle, calls the local RandLA worker once, aggregates point predictions back to segments, and falls back to Tier-B per segment when learned evidence is unavailable or weak.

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

### Current Backend Status

The repository now ships a validated learned RandLA bridge.

- `custom_tf1_xyzrgb_bridge` is the active learned backend when selected
- it runs the TF1 checkpoint through the custom multi-block XYZRGB path
- RandLA observation runs can use an S3DIS-style preprocessing mode that
  deterministically grid-subsamples the room at `0.04m` before inference and
  projects predictions back to the full room, matching the checkpoint's expected
  density scale more closely than raw dense-room inference
- `ml/randla_official_s3dis_observe.py` provides a Windows-compatible
  official-style observation path for annotated S3DIS rooms; it uses the
  official `RandLANet.py` graph and S3DIS voting loop with local Python
  fallbacks for the legacy compiled helper modules
- each queried block is deterministically shuffled before hierarchy
  subsampling to match the official S3DIS RandLA preprocessing expectation
  without making repeated local runs nondeterministic
- it requires an RGB-backed scene bundle
- `experimental_geometry_bridge` remains available only as an explicit geometry-based fallback backend

## Segment Aggregation Rules

Each segment computes a learned vote from the reduced-cloud points assigned to it.
Learned evidence is accepted only when all configured thresholds pass:

- mapped coverage ratio
- winning vote ratio
- mean confidence

Rejected or missing learned evidence falls back to `RuleBasedSegmentClassifier`.
Final segment records now keep:

- `source`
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

CLI flags override YAML, and YAML overrides built-in defaults.

## Reviewer-Facing Artifacts

When classification runs, the pipeline writes:

- `*_segment_classifications.csv`
- `*_semantic_labels.xyz`
- `*_scene_bundle/`
- `*_preflight.json`

The CSV now includes learned provenance and checkpoint identity so another
developer can trace whether each segment used accepted RandLA evidence or Tier-B
fallback.

## Archived Components

`PointCloudEngine/Classification/BimNetSegmentClassifier.cs`,
`PointCloudEngine/Classification/BimNetLabelMapper.cs`, and `ml/bimnet_worker.py`
remain in the repository as archived reference implementations. They are no longer
the active learned-model path.
