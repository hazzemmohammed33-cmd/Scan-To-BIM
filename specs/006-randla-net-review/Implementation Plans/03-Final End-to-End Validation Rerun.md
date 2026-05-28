# 03 - Final End-to-End Validation Rerun

## Goal

Re-run the complete learned RandLA workflow after all backend, launch,
threshold, coverage, validation, and wording decisions were finalized, then
lock the quickstart to that exact recommended run.

## Final Chosen Settings

- backend: `custom_tf1_xyzrgb_bridge`
- worker multi-block profile: `balanced`
  - used through the worker default
- threshold profile: `config/scan_quality_thresholds_evaluation.yaml`
- checkpoint area: `Area_1`
- checkpoint snapshot: `snap-26001`

## Command Used

```powershell
dotnet run --project PipelineRunner -- `
  ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\t049_final_run" `
  --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

## Why This Is The Final Recommended Run

- it uses the validated learned backend
- it relies on the chosen `balanced` coverage default rather than one-off tuning
- it uses the checked-in evaluation threshold profile required for `office_1`
- it exercises the real C# pipeline, auto-launched worker, scene export, worker
  request, point prediction, and segment aggregation path together

## Validation Results

Output directory:

- `.tmp/t049_final_run`

Recorded summary:

- `.tmp/t049_final_run/office_1_t049_summary.json`

Key results:

- worker health:
  - `status = ok`
  - `backend = custom_tf1_xyzrgb_bridge`
  - `checkpoint_area = Area_1`
  - `checkpoint_snapshot = snap-26001`
- reduced-scene export:
  - `point_count = 15402`
  - `rgb_available = true`
  - `geometry_only = false`
- preflight:
  - `pd_p10_above_threshold = true`
  - `doc_p10_above_threshold = true`
- final segment classifications:
  - `18` total segments
  - `17` segments from accepted `randla`
  - `1` segment from `tier_b`

## Artifacts Checked

- `.tmp/t049_final_run/office_1_scene_bundle/scene.metadata.json`
- `.tmp/t049_final_run/office_1_preflight.json`
- `.tmp/t049_final_run/office_1_segment_classifications.csv`
- `.tmp/t049_final_run/office_1_semantic_labels.xyz`
- `.tmp/t049_final_run/office_1_t049_summary.json`

## Documentation Update

`specs/006-randla-net-review/quickstart.md` was updated so this run is now the
canonical recommended learned-validation command for `office_1`.

## Result

This rerun closes the current hardening roadmap for the custom bridge path.

At this point:

- the offline bridge is validated
- the worker seam is validated
- the C# pipeline integration is validated
- the defaults and tuning choices are validated
- the quickstart matches the final recommended workflow
