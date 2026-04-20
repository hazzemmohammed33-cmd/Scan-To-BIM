# PointCloudEngine/Fitting - Legacy placeholder

> Status: retained only as a breadcrumb from the pre-archival layout.

## Purpose

This folder is no longer the preferred home for the active Stage 5 work.

The corrected active architecture now uses:

- `PointCloudEngine/Features/`
  - `PcaFeatureExtractor`
  - `SegmentFeatures`
  - `ISegmentFeatureExtractor`
- `PointCloudEngine/Classification/`
  - `ISegmentClassifier`
  - future Random Forest / model-backed inference adapters
- `PointCloudEngine/Pipeline/`
  - stage orchestration contracts and active stage implementations

## Why this file still exists

Keeping this placeholder avoids confusion for teammates who still remember the old `Fitting/` idea and points them to the newer `Features/` plus `Classification/` split instead.

## What Was Here Before

`RansacPlaneFitter.cs` used to live here before archival.

It is now preserved at:
`PointCloudEngine/Legacy/Fitting/RansacPlaneFitter.cs`
