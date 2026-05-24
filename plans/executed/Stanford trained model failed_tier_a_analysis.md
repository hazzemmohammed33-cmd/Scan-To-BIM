# Final Question and Answer

## Question

Can you tell me all the possible reasons that we're not applying it correctly and this is what makes the results like this and fail to go to Tier A?

## Answer

What actually happened in the verified run is this:

- Tier-A was available and running
- It did not fail to start
- It was bypassed or rejected for every segment

From the run log:

- `53` segments: skipped because `HVAC candidate`
- `12` segments: skipped because `point count < 64`
- `26` segments: sent to Tier-A, but rejected because confidence was below `0.75`

So the immediate reason Tier-A did not win is not one single bug. It is the combination of gating rules plus low confidence.

## What We Know For Sure

From the successful S3DIS-enabled run:

- Sidecar health was `ok`
- `label_space` was `s3dis13`
- the model loaded
- the runner saw `BIM-Net sidecar available: True`
- no final `tier_a` predictions were accepted

That means the remaining problem is in eligibility, confidence, and semantic fit, not in whether the model can load.

## All Plausible Reasons

### 1. Tier-A confidence threshold is too high

- Current threshold is `0.75`
- The accepted Tier-A candidates were around `0.21` to `0.33`
- Even if predictions were directionally reasonable, they were all rejected

### 2. Too many segments are excluded before Tier-A is even tried

- The current code skips Tier-A for:
  - `HVAC candidate`
  - `point count < 64`
  - degenerate bounds
  - sidecar unavailable
- In this run, `53 + 12 = 65` segments never even reached Tier-A

### 3. The S3DIS model is not a good domain match for the real scan

- `BIM-Net_S3DIS.pth` was trained for S3DIS-style indoor labeled data
- The real scan may differ in:
  - scanner type
  - noise pattern
  - density
  - occlusion
  - segmentation style
  - class balance
- This is the most likely reason confidence stayed low

### 4. The model may expect a different inference unit than the pipeline provides

- The pipeline sends one region-growing segment at a time
- Some trained models behave best on:
  - full-scene crops
  - blocks
  - room chunks
  - different object extents
- If the S3DIS checkpoint was trained on scene blocks rather than isolated segments, confidence can collapse

### 5. Voxelization may not match training-time preprocessing

- The C# side builds a `96 x 96 x 96` occupancy grid from each segment bounding box
- If the checkpoint was trained with different assumptions, confidence can drop:
  - different voxel size logic
  - padding or margins around object
  - centered crop vs bounding-box-fit crop
  - occupancy density normalization
  - binary occupancy vs richer input

### 6. The label mapping may be technically valid but semantically too coarse

- S3DIS `13` classes were mapped into the pipeline labels:
  - ceiling, floor, wall, beam, column
  - everything else -> `Clutter`
- That mapping is reasonable, but it compresses many classes
- If the model mostly predicts furniture, board, table, chair, door, or window clutter-like classes, final output can still look very similar to Tier-B

### 7. Segment quality may be poor for Tier-A

- Tier-A only sees the segment produced by upstream region growing
- If segments are:
  - over-merged
  - under-segmented
  - partial
  - chopped
  - noisy
- then the voxel input to BIM-Net becomes ambiguous
- Low confidence is expected in that case

### 8. The `HVAC candidate` rule may be too aggressive

- The current workflow intentionally bypasses Tier-A for HVAC-like geometry
- If the heuristics are broad, many segments that BIM-Net could have classified are never sent to it
- In this run this was the biggest exclusion category

### 9. The checkpoint-compatible architecture may still not be the exact original training code

- The repo model was adapted to the checkpoint tensor shapes
- That solves loading compatibility
- But shape compatibility does not guarantee identical original behavior
- There may still be subtle differences in:
  - layer ordering assumptions
  - normalization behavior
  - interpolation expectations
  - training and inference script details

### 10. Confidence calibration may be poor

- The model may predict a class consistently but with low softmax confidence
- That means the model is working but poorly calibrated for this dataset
- In that case the hard `0.75` acceptance rule is the blocker

### 11. Real scan classes may be outside what the model learned strongly

- S3DIS is indoor semantic segmentation
- If the scene contains geometry that does not resemble S3DIS training classes well, the model will stay uncertain

### 12. Scale or unit mismatch could hurt

- If training assumed one scale behavior and inference normalizes differently, object shape cues change
- The pipeline bounding-box-normalizes segments into the voxel cube
- That can erase absolute scale cues the model may have relied on

### 13. Orientation mismatch could hurt

- Even though the scan looks Z-up, there may still be orientation differences from training
- If the model learned canonical upright orientation and the segments are slightly rotated or not normalized the same way, confidence can fall

### 14. The model may not have been trained for segment-level classification in the exact same way

- The worker reduces dense voxel logits to one segment prediction by occupancy-weighted averaging
- That is a reasonable design
- But if the original checkpoint was intended for another aggregation strategy, confidence may suffer

### 15. Looking at the old output folder can make the results seem unchanged

- `tmp/real_scene_run` was the old Tier-B-only run
- The verified S3DIS and Tier-A-capable run is in:
  - `tmp/real_scene_run_s3dis_tiera_log`

## Most Likely Root Causes In This Case

If ranked for this run, the top causes are:

1. The S3DIS checkpoint is a weak match for the real segmented scan
2. The Tier-A threshold `0.75` is too strict for this model on this data
3. The current workflow excludes too many segments before Tier-A
4. Segment voxelization and inference format may differ from the model’s original training setup

## What Is Not The Main Problem Anymore

These are no longer the main blocker:

- model file path
- sidecar startup
- checkpoint load failure
- class-count mismatch
- S3DIS label-space mismatch
- conda path issue

Those parts are already fixed.

## Best Next Checks

The highest-signal next steps are:

1. Log raw Tier-A predictions for the `26` eligible segments
   - class id
   - mapped label
   - confidence

2. Rerun with a lower threshold
   - try `0.30`
   - then `0.20`
   - compare how many segments become final `tier_a`

3. Review why `53` segments are marked `HVAC candidate`
   - this gate may be too broad

4. Compare one Tier-A input segment against the model’s expected training sample style
   - voxel crop shape
   - sparsity
   - orientation
   - object completeness
