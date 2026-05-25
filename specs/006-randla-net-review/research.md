# Research: RandLA-Net Review and Experimental Pipeline Integration

## Decision: Treat RandLA-Net as a scene-level point-labeling sidecar, not as a BIM-Net clone

**Rationale**: The paper and review notes describe RandLA-Net as a large-scale point-wise semantic segmentation model over raw point clouds with optional RGB features. Its natural output is one semantic prediction per input point, not one label per already-cut segment and not a `96 x 96 x 96` occupancy-grid response.

**Alternatives considered**:
- Reuse the existing BIM-Net per-segment voxel request: rejected because it conflicts with RandLA-Net's scene-level point semantics.
- Replace the whole segmentation pipeline with RandLA-Net: rejected because this feature is about integrating semantics into the current deterministic pipeline, not rewriting geometry processing.

## Decision: Use reduced-cloud point order as the canonical identity bridge

**Rationale**: The current pipeline already persists the reduced cloud and then derives normals, segmentation, and PCA from that same reduced point set. Preserving reduced-cloud point order lets the worker and C# agree on point identity without introducing lossy nearest-neighbor remapping.

**Alternatives considered**:
- Match points back to segments only by spatial nearest neighbor: rejected because it is less deterministic and can drift on dense or repeated geometry.
- Ignore point identity and vote by segment-only exports: rejected because it loses the main advantage of a point-wise semantic model.

## Decision: Preserve the region-growing assignment map explicitly

**Rationale**: `RegionGrowingResult` already contains `PointClusterId`, but the active pipeline does not keep that mapping in `PipelineContext`. The RandLA bridge needs that assignment recorded so every predicted point can vote for the correct segment deterministically.

**Alternatives considered**:
- Reconstruct segment membership later from `SegmentCluster.Points`: rejected because it is more fragile than preserving the original assignment result.
- Run a second matching pass after inference: rejected because the pipeline already has the needed assignment at segmentation time.

## Decision: Keep the current deterministic stages and Tier-B fallback

**Rationale**: The best integration path is additive. Preflight, normals, optional DBSCAN, region growing, PCA, and the rule-based classifier already provide the offline-safe structure of the pipeline. RandLA-Net should contribute semantic evidence, not remove the safety net.

**Alternatives considered**:
- Make RandLA mandatory for final labels: rejected because the constitution requires a shippable local fallback path.
- Remove Tier-B once RandLA is wired: rejected because evaluation on our own scenes has not happened yet.

## Decision: Accept optional RGB, but require explicit geometry-only logging

**Rationale**: The current C# pipeline is geometry-first and `scene.xyz` remains the stable required contract. However, indoor semantic models often improve when RGB exists, so the contract must continue to preserve optional color data and log clearly when it is absent.

**Alternatives considered**:
- Block the experiment until RGB exists for every run: rejected because it unnecessarily stalls the prototype.
- Silently continue as if RGB was present: rejected because it hides an important model-quality caveat.

## Decision: Handle large scenes through one merged prediction set

**Rationale**: The paper is built for large-scale point clouds, and the review notes call out chunking or windowing only when a scene exceeds practical inference limits. The C# side should still reason about one reduced scene bundle, while the worker may internally chunk and merge if needed.

**Alternatives considered**:
- Force C# to manage per-chunk requests as the first design: rejected because it complicates the contract too early.
- Assume every scene always fits in one pass: rejected because point-count limits are a realistic operational edge case.

## Decision: Hide model-backend and checkpoint details behind the local worker boundary

**Rationale**: The paper review notes that the original RandLA repository is an older TensorFlow 1.x stack, while the current project already uses local Python sidecars and `.pth`-style workflows elsewhere. The safest integration seam is a local worker contract that does not force C# or the spec to depend on one training stack or weight format.

**Alternatives considered**:
- Bind the feature directly to the original TensorFlow repo layout: rejected because it increases operational friction and makes the pipeline seam brittle.
- Specify a final training stack in the feature spec: rejected because that is an implementation choice better isolated inside the worker.

## Decision: Reflect the actual TensorFlow checkpoint bundle in worker planning

**Rationale**: The available trained RandLA assets in this repo are not `.pth` weights. They are TensorFlow checkpoint bundles with `checkpoint`, `.meta`, `.index`, and `.data-*` files under area-specific folders (`Area_1`, `Area_2`, `Area_3`). That changes worker bootstrap work: health checks must validate a complete checkpoint set, runtime config must select a checkpoint directory, and quickstart instructions must point to the selected bundle.

**Alternatives considered**:
- Keep the docs generic and mention only "weights": rejected because it hides the real integration risk and the actual worker startup requirements.
- Rewrite the whole feature around converting checkpoints before any planning: rejected because conversion may help later, but the immediate planning truth is that the current assets are TensorFlow checkpoints.

## Decision: Reuse the existing downstream label vocabulary and map out-of-domain classes safely

**Rationale**: Downstream artifacts and QA already expect `SegmentLabel` values. RandLA predictions therefore need a label-space mapper that translates indoor semantic classes into the current structural vocabulary and rejects or collapses unsupported classes safely.

**Alternatives considered**:
- Emit raw RandLA class IDs downstream: rejected because the rest of the pipeline does not understand them.
- Expand downstream label scope in this feature: rejected because it would widen the experiment beyond semantic integration.

## Decision: Update the review package and canonical architecture together with implementation

**Rationale**: This feature changes the active learned-model story from a BIM-Net segment classifier to a RandLA scene-level experiment. The spec package, quickstart, contracts, and canonical architecture doc all need to say the same thing.

**Alternatives considered**:
- Update only code and leave the old docs in place: rejected because it creates operator and reviewer confusion.
- Keep 006 as a pure review artifact separate from implementation planning: rejected because the user asked for the review and pipeline plan to be integrated in one feature package.

## Decision: Keep the custom bridge path separate from upstream S3DIS and the C++ helper-module path

**Rationale**: The custom bridge was implemented specifically to validate the available checkpoint and the existing pipeline seam without taking on the heavier dependency and build burden of the upstream helper modules or switching the entire workflow to the original S3DIS preprocessing path.

**Alternatives considered**:
- Start with the official helper-module build path: rejected because it adds operational friction before the checkpoint and pipeline seam were even validated.
- Switch implementation to the upstream S3DIS workflow: rejected because it would bypass the custom bridge path the feature was explicitly asked to keep.

## Decision: Use multi-block room coverage before treating worker integration as meaningful validation

**Rationale**: Single-block inference proved checkpoint compatibility, but it covered only a small fraction of the room. Multi-block coverage was necessary before the worker response and segment aggregation could be judged meaningfully in the real pipeline.

**Alternatives considered**:
- Expose the single-block path immediately through the worker: rejected as too misleading for room-wide evaluation.
- Require 100% coverage before any worker validation: rejected because it would delay seam validation and increase debugging complexity too early.

## Decision: Treat RGB-enabled C# export as a prerequisite for true end-to-end validation

**Rationale**: The custom TF1 bridge expects `XYZRGB` input for the validated path. End-to-end phase-7 validation therefore required carrying RGB through point loading, density reduction, scene export, and worker consumption rather than staying geometry-only.

**Alternatives considered**:
- Keep the C# export geometry-only and test only the placeholder backend: rejected because it would not validate the learned path that was actually implemented.
- Delay RGB support until after all worker work was finished: rejected because it would leave the end-to-end seam unproven.
