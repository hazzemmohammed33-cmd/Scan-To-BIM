# Contract: Studio Integrated Mode

## Scope

This contract defines how ScanToBIM Studio launches and reviews the current integrated-mode backend run. It complements the geo-model fusion policy contract; it does not make the UI responsible for final label decisions.

## Upload Job Request

Studio creates upload jobs through:

```text
POST /v1/jobs/upload
Content-Type: multipart/form-data
```

Required form fields:

```text
file
RunSegmentClassification=true
WriteFeatureCsv=true
ClassificationMode=integration
AreaName=<safe display/storage area>
RoomName=<safe display/storage room>
```

Integrated-mode option fields:

```text
ScanQualityThresholdsPath=config/scan_quality_thresholds.yaml
RandLaEndpoint=http://localhost:8000/predict_randla
RandLaMinCoverage=0.50
RandLaMinVote=0.55
RandLaMinConfidence=0.60
```

The exact defaults must be reconciled with runtime source of truth before implementation lands. If the backend runtime config changes, Studio defaults must change with it or stop sending explicit values and rely on a tested backend defaults endpoint.

## Backend Request Validation

The API must validate or map request values using the same semantics as `PipelineConfig`:

- `ClassificationMode=integration` enables segment classification and RandLA attempt unless the sidecar is unavailable.
- RandLA thresholds must be finite numbers in `[0, 1]`.
- `ScanQualityThresholdsPath` must resolve to an allowed local threshold profile.
- Missing optional integrated-mode fields must use runtime defaults from the same source as CLI runs.
- Invalid values fail before the job starts and return a clear client error.

## Runtime Behavior

For Studio integrated-mode jobs:

1. Scan-quality preflight runs before semantic classification.
2. The final semantic XYZ is `semantic_candidates.xyz`, backed by the engine artifact suffix `semantic_labels.xyz`.
3. The UI classified preview loads the integrated semantic XYZ, not `model_semantic_labels.xyz`.
4. `model_semantic_labels.xyz` remains a model-mode inspection artifact when present.
5. Final classification evidence comes from `segment_classifications.csv` or JSON, not from point RGB values.

## Required Published Artifacts

Successful integrated jobs should publish these known artifact kinds when files exist:

```text
filtered_xyz
normals_xyz
segmented_xyz
segment_features_csv
segment_classifications.csv
semantic_candidates.xyz
model_semantic_labels.xyz
preflight_json
bim_handoff.json
building.ifc
```

Studio must tolerate absent optional artifacts, but it must not substitute demo classifications for uploaded rooms after a backend job has been submitted.

## Classification Evidence Fields

Studio evidence summaries may consume these columns from `segment_classifications.csv`:

```text
segment_index
label
source
confidence
decision_tier
fusion_outcome
learned_evidence_status
learned_coverage_ratio
learned_winning_vote_ratio
learned_mean_confidence
learned_winning_raw_class_name
learned_mapped_label
geometry_plausibility_status
fallback_reason
randla_label_space
evidence_summary
palette_r
palette_g
palette_b
```

Beam/column diagnostics must distinguish:

- `label=Beam`, `source=randla`, `fusion_outcome=learned_beam_priority_override`
- `label=Column`, `source=randla`, `fusion_outcome=learned_column_priority_override`
- `fusion_outcome=geometry_structural_without_learned_support`
- `fusion_outcome=below_learned_threshold`
- `learned_evidence_status=below_threshold`
- `learned_evidence_status=unavailable`

## Preflight Diagnostics

When a job fails with scan-quality preflight failure, the backend or Studio should expose these fields when a preflight artifact can be read:

```text
pd_pts_per_m3_p10
pd_pts_per_m3_p10_min
pd_p10_above_threshold
doc_p10
doc_p10_min
doc_p10_above_threshold
threshold_profile
```

If the artifact cannot be read through the API, Studio must show a concise fallback naming the output folder and expected `*_preflight.json` artifact.

## UI State Expectations

- Processing status must remain `review` for failed preflight jobs.
- Backend connectivity should not be marked offline solely because a job failed validation or preflight.
- Activity text must avoid implying the backend is unavailable when the backend is connected but the scan failed a quality gate.
- Classified preview title/inspector should make clear it is integrated final classification when `ClassificationMode=integration`.

## Validation

Focused tests should prove:

- `createUploadJob()` sends explicit integrated-mode fields.
- API request mapping produces the same classification mode, threshold profile, RandLA endpoint, and acceptance gates as the validated runtime defaults.
- Classification evidence parsing counts accepted model beam priority separately from geometry-only beam/review fallback.
- Preflight failure explanation includes metric values when a preflight artifact is available and falls back cleanly when it is not.
