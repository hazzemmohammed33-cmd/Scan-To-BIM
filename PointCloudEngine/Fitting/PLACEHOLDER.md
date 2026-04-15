# PointCloudEngine/Fitting — Reserved for Stage 5

> **Status:** Empty placeholder — Stage 5 implementation pending.

## Purpose

This directory is the intended home for the **Stage 5 classifier implementation**.

## What Goes Here (Next Active Stage)

Following the direction in `real data research/structural element detection pipeline edits.md §2 (Region-PCA-RF Stack)`:

```
PcaFeatureExtractor.cs
    - Input:  List<List<PointWithNormal>>  (Region Growing cluster output from Stage 4)
    - Output: List<SegmentFeatureVector>   (Linearity, Planarity, Sphericity + height + color)

IClassifier.cs
    - Interface that PcaFeatureExtractor feeds into
    - Allows swapping RF → DL classifier without changing Stage 4

RandomForestClassifier.cs  (or via Python bridge / ONNX)
    - Input:  List<SegmentFeatureVector>
    - Output: List<ClassifiedSegment>     (Wall / Floor / Pipe / Clutter + confidence)
```

## What Was Here Before (Now Archived)

`RansacPlaneFitter.cs` was previously located here. It is now archived at:
`PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs`

See `PointCloudEngine/Legacy/README.md` for details.
