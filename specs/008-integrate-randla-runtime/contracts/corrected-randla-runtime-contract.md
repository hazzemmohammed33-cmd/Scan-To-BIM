# Contract: Corrected RandLA Runtime

## Purpose

Define the learned runtime behavior required before 007 geometric fusion may consume RandLA evidence.

## Worker Availability

A worker is considered learned-available only when:

- health reports an active RandLA-compatible backend
- `POST /predict_randla` is available and schema-compatible
- the active checkpoint identity is reported
- RGB-backed scene bundles are accepted when required by the selected backend

Health alone is not enough if the prediction route is missing or incompatible.

## Prediction Completeness

For every request:

- response must include `schema_version`
- response must include `requested_point_count`
- response must include exactly one prediction for each requested reduced-scene point
- response must preserve point identity by explicit `point_index` or documented order-preserving layout
- duplicate, missing, extra, or out-of-range point identities are invalid

## Prediction Fields

Each prediction must include:

- raw RandLA class ID or name
- mapped project label or explicit unmappable status
- confidence
- label space
- checkpoint area/snapshot or equivalent checkpoint identity

## Rejection Behavior

The C# pipeline must reject learned evidence and record degraded/fallback provenance when:

- worker route is unavailable
- schema version is incompatible
- prediction count does not match request count
- point identities are missing, duplicated, or out of range
- confidences are non-finite or outside `[0, 1]`
- label space is unknown
- checkpoint identity is missing

Rejected learned evidence must not appear as accepted learned provenance in final segment labels.

## Fusion Boundary

This contract ends at valid point-wise learned evidence. Final labels remain controlled by 007 segment aggregation, threshold checks, geometry plausibility, fallback, and provenance policy.
