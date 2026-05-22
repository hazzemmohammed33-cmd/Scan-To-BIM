# Quickstart: Geometric Rule Segmenter and Classifier

## Prerequisites

- Windows workstation.
- .NET SDK compatible with `net10.0`.
- Python environment with `ml/requirements.txt` installed for deterministic sidecars.
- Local scan input, preferably E57. Existing `.xyz` files remain valid fallback/internal smoke inputs.

Smoke-test output paths under `.tmp/005-geometric-rule-classifier/` are created by the commands below at runtime. They are disposable generated intermediates and must remain untracked.

## 1. Build

```powershell
dotnet build .\PointCloudPipeline.slnx
```

Expected: build succeeds without requiring BIM-Net or cloud services.

## 2. Smoke Run With Existing XYZ Input

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  .\room.xyz `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\xyz-smoke `
  --sor true `
  --sor-mean-k 20 `
  --sor-std-mult 2.0 `
  --dbscan true `
  --write-feature-csv `
  --run-segment-classification true
```

Expected artifacts:

- reduced/filtered point cloud artifacts.
- scan-quality preflight report when classification is enabled.
- segment feature CSV.
- segment classification artifact.
- `*_semantic_candidates.xyz` candidate-type-colored point cloud for visual inspection.
- structured run summary.

The semantic candidate XYZ uses `X Y Z R G B` where RGB encodes candidate type from the deterministic palette recorded in the segment classification artifact. The JSON/CSV classification artifact remains the authoritative label source.

Visual QA should confirm that broad horizontal/vertical planes are not colored as `HvacCandidate`. Fragmented architectural surfaces should appear as final structural labels when enough support exists, or as `FloorCandidate`, `CeilingCandidate`, `WallCandidate`, `ReviewRequired`, or `Clutter` when they are not yet safe to promote.

For the structural-context refinement smoke, inspect the semantic XYZ and classification JSON for these checks:

- Obvious flat wall/floor fragments, including coplanar wall patches below final wall thresholds, are recovered from generic `Clutter` into wall/floor/ceiling candidate states when scene context supports them.
- Dominant ceiling spans are recovered using ceiling Z-band plus room-boundary/footprint support; small lamp/fixture segments are not promoted to `CeilingCandidate` by height alone.
- Major wall fragments around windows, beams, boards, and furniture occlusions are recovered using wall-line/thin-depth support even when per-segment planarity is weak.
- No vertical, near-vertical, or mixed full-height wall/ceiling segment is promoted to `CeilingCandidate`; vertical top-side or window/wall side fragments must be split or route to wall, column, opening review, or clutter/review.
- Coplanar neighboring wall fragments are grouped into wall assemblies before final wall trust checks; isolated small table/furniture fragments must not survive as wall candidates without assembly support.
- Wall fragments above beams are recovered when they are coplanar with the lower wall and share approximate wall boundaries or wall-line support, including a post-beam retry before final clutter routing.
- Narrow vertical panel segments that look cable-tray-like in geometry are routed to door/opening review when wall-associated; `CableTray` must be absent from labels and inspection palette metadata.
- Slender floor-to-ceiling vertical strips between or adjacent to wall/room-boundary support are routed to `Column` with context evidence; unsupported or incomplete verticals remain clutter/review.
- Wall-adjacent elongated elements are downgraded from `HvacCandidate` unless later MEP fitting supplies independent support.
- Low, flat, short, or furniture-like horizontal patches are rejected from `HvacCandidate` in the no-HVAC office smoke.
- Beam-like candidates include ceiling-distance, bounded Z-depth, bottom-height, and wall-to-wall or ceiling-side wall-line span evidence, but remain `ReviewRequired` in US2B. Floor-to-ceiling, overly deep, or furniture-height elongated elements must remain review/clutter.
- Door/window-like review candidates include vertical wall association plus color/intensity contrast, opening-size evidence, or optional wall-plane offset evidence, but remain `DoorOpeningReview` or `ReviewRequired` in US2B. Horizontal flat furniture-like surfaces must not become door/window candidates.
- Review subtype colors in `*_semantic_candidates.xyz` are inspection-only. Confirm the paired JSON/CSV label remains authoritative and records the context evidence explaining subtype colors.

Validated office-scene smoke on 2026-05-20:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: default runner with `--output-dir .\.tmp\005-geometric-rule-classifier --run-segment-classification true`.
- Result: `HvacCandidate` count is 0 for the no-HVAC office scene; near-wall elongated candidates are routed to `ReviewRequired` with wall-clearance `context_evidence`.
- Result: recovered structural labels include `FloorCandidate`, `CeilingCandidate`, and `WallCandidate` records with `classify.structural_context_pass` evidence.

Validated US2D office-scene smoke on 2026-05-21:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: runner with `--output-dir .\.tmp\005-geometric-rule-classifier --write-feature-csv --run-segment-classification` plus SOR, radius-outlier, and Z conditional filtering.
- Result: active `CableTray` and `HvacCandidate` counts are 0 for the no-HVAC office scene.
- Result: no vertical segment is emitted as `CeilingCandidate`; the dominant ceiling span remains the only ceiling candidate in this smoke.
- Result: isolated small wall-like/table-like fragments are routed to `ReviewRequired` with `isolated_wall_fragment_rejected_by_assembly_support` and coplanar assembly evidence instead of surviving as trusted wall candidates.
- Result: the narrow vertical door-panel-like segment is routed to `DoorOpeningReview` with `door_panel_opening_review` evidence instead of `CableTray`.
- Result: column-like vertical strips are routed to `ReviewRequired` with `classify.column_context_pass`, `column_span_ratio`, `column_support_mode`, and nearest wall candidate evidence.

Validated US2E office-scene smoke on 2026-05-21:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: runner with `--output-dir .\.tmp\005-geometric-rule-classifier --write-feature-csv --run-segment-classification` plus SOR, radius-outlier, and Z conditional filtering.
- Result: active `CableTray`, `HvacCandidate`, and `CeilingCandidate` counts are 0 for the no-HVAC office scene because the formerly blue side/window/ceiling shell is blocked as mixed orientation instead of being emitted as a ceiling candidate.
- Result: the mixed wall/window/ceiling shell remains authoritative JSON `ReviewRequired` with `mixed_orientation_ceiling_blocked`, `ceiling_vertical_depth_ratio`, `ceiling_point_purity`, and `mixed_orientation_reason` evidence. In the inspection-only semantic XYZ, only the top slice may use ceiling-candidate color to make the split visible; the JSON/CSV label remains authoritative.
- Result: the visible slender floor-to-ceiling strip with room-boundary support is promoted to final `Column` with `column_span_ratio`, `column_support_mode`, and support IDs.
- Result: the upper wall fragment above the beam is recovered as `WallCandidate` with `post_beam_wall_fragment_recovered` and `post_beam_wall_source_ids` evidence instead of generic clutter.
- Result: the narrow vertical door-panel-like segment remains `DoorOpeningReview`; no `CableTray` palette or review-subtype color is emitted.

Validated US2F office-scene visual-QA expectation on 2026-05-21:

- RGB spread columns `rgb_std_dev` and `rgb_range` are present in the segment feature CSV for window/glass-frame evidence.
- Strong wall-associated window candidates may emit yellow `Window` when plausible dimensions, RGB spread/glass-frame evidence, and wall-plane association are present.
- Mixed wall/window/ceiling review segments remain blocked from authoritative `CeilingCandidate`; in `*_semantic_candidates.xyz`, top-slice ceiling color is applied only to horizontal-normal points, while vertical-normal points use wall/window/review inspection colors.
- A thin vertical patch on the window wall must not appear as ceiling-colored in the semantic XYZ.

Validated US2G visual-QA expectation on 2026-05-21:

- `Wall` and `WallCandidate` share the same wall inspection color in `*_semantic_candidates.xyz`, while the JSON/CSV labels remain distinct for promotion/export safety.
- Window-colored hints in mixed wall/window segments are suppressed near the segment bottom; floor-adjacent lower strips on the window wall should remain wall/review colored rather than yellow.

## 3. E57 Ingest Smoke

When an E57 sample is available:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\sample.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\e57-smoke `
  --run-segment-classification true
```

Expected:

- `*_ingest_report.json` identifies E57 as the preferred open/vendor-neutral AEC scan-exchange input.
- `io.e57_input` appears in method IDs.
- RGB/intensity/source metadata preservation status is recorded.
- normalized processing artifact is written for downstream deterministic stages.

## 4. Floor/Zone-Scale Partition Smoke

For inputs above 50M raw points, configure partitioned/bounded-memory processing once implemented:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\floor-or-zone.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\partition-smoke `
  --run-segment-classification true
```

Expected:

- cleaning report includes partition parameters.
- bounded-memory status is recorded.
- no all-pairs neighbor stage is used.

## 5. Layout and BIM Handoff Smoke

After layout and handoff stages are implemented:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\room-or-zone.e57 `
  0.05 `
  --output-dir .\.tmp\005-geometric-rule-classifier\bim-smoke `
  --run-segment-classification true `
  --export-mode ifc
```

Expected artifacts:

- `*_layout_candidates.json`
- `*_layout_graph.json`
- `*_space_candidates.json`
- `*_opening_candidates.json`
- `*_hvac_fits.json`
- `*_bim_handoff.json`
- `building.ifc` when final export is requested and validated high-confidence objects exist.
- `*_revit_bim_qa.json`

## 6. Researcher Ground-Truth Evaluation Smoke

When researcher segmented/labelled TXT annotations are available, first convert them into ordered scene sidecars:

```powershell
python .\ml\s3dis_converter.py `
  --input-root "D:\path\to\researcher_dataset_root" `
  --output-root .\.tmp\005-geometric-rule-classifier\ground_truth `
  --areas "Area_1" `
  --rooms "office_1" `
  --overwrite `
  --strict
```

Run evaluation:

```powershell
python .\ml\evaluate_ground_truth.py `
  --ground-truth-labels .\.tmp\005-geometric-rule-classifier\ground_truth\Area_1\office_1\scene.labels.csv `
  --ground-truth-metadata .\.tmp\005-geometric-rule-classifier\ground_truth\Area_1\office_1\scene.metadata.json `
  --pipeline-segments ".\.tmp\005-geometric-rule-classifier\office_1 - Copy_segmented.xyz" `
  --pipeline-classifications ".\.tmp\005-geometric-rule-classifier\office_1 - Copy_segment_classifications.json" `
  --label-map .\config\evaluation_label_map.yaml `
  --output-dir .\.tmp\005-geometric-rule-classifier\ground_truth_eval\office_1 `
  --matching-method nearest_xyz `
  --match-tolerance 0.005 `
  --comparison-status-filter classification_mismatch `
  --strict
```

Expected:

- `evaluation_report.json` records input paths, label-map version, matching method, and matched/unmatched counts.
- `segment_comparisons.csv` answers: segment X is labelled as Y by our pipeline but researcher-majority label is Z.
- `filtered_segment_comparisons.csv` defaults to only `classification_mismatch` rows; use `--comparison-status-filter all` and/or `--comparison-category-filter wall,beam,window` to focus the table.
- `segmentation_diagnostics.csv` separates over-segmentation, under-segmentation, mixed-label, and unmatched cases from pure classifier mistakes.
- `category_metrics.csv` and `confusion_matrix.csv` show per-category errors and top predicted-versus-actual confusions.
- Researcher board, chair, table, and bookcase labels normalize to `furniture`; pipeline `Clutter`, `ReviewRequired`, or `Unknown` is acceptable for furniture, while structural labels remain mismatches.
- `*_semantic_candidates.xyz` is not used as the label source because it is inspection-only.

## 7. Contract Validation

Run the artifact validator once implemented:

```powershell
python .\ml\validate_artifacts.py `
  --input-dir .\.tmp\005-geometric-rule-classifier\bim-smoke `
  --contracts .\specs\005-geometric-rule-classifier\contracts
```

Expected:

- all durable JSON artifacts include `schema_version`.
- method IDs resolve to the spec registry.
- review-only candidates are excluded from final IFC/Revit elements.
- BIM handoff objects include source coordinate metadata and project/local transform.

## 8. Required Failure Checks

These failures must stop before final BIM export:

- unreadable or unsupported input.
- missing or invalid required config.
- failed mandatory scan-quality gate.
- malformed durable artifact schema.
- low-confidence or unsupported candidate selected for final IFC/Revit export.
- multi-scan registration requested but failed without review status.
- strict ground-truth evaluation requested with missing labels, unmapped classes, incompatible scene identity, or matched-point coverage below threshold.
