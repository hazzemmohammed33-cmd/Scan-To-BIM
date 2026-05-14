# Contract: config/scan_quality_thresholds.yaml

## Purpose

Durable tuning surface for preflight scan-quality gates.

## YAML Shape

```yaml
pd_pts_per_m3_p10_min: 1000
doc_p10_min: 0.5
```

## Defaults

- `pd_pts_per_m3_p10_min`: `1000`
- `doc_p10_min`: `0.5` local-subvolume occupancy score

## Validation

- `pd_pts_per_m3_p10_min` must be positive.
- `doc_p10_min` must be in `[0, 1]`.
- Missing fields use documented defaults only if the implementation explicitly supports default merging; otherwise malformed or incomplete files fail clearly.

## Pass Logic

- `passes.pd_p10_above_threshold = pd_pts_per_m3_p10 >= pd_pts_per_m3_p10_min`
- `passes.doc_p10_above_threshold = doc_p10 >= doc_p10_min`
- Any false pass flag causes non-zero preflight exit.

`doc_p10` must be the 10th percentile of local 3D voxel-subvolume occupancy scores from the reduced cloud evaluation bounds. It must not be computed from an XY-column occupied-z/span heuristic.
