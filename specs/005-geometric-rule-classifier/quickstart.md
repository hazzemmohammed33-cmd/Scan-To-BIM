# Quickstart: Geometric Rule Segmenter and Classifier

## Prerequisites

- Windows workstation.
- .NET SDK compatible with `net10.0`.
- Python environment with `ml/requirements.txt` installed for deterministic sidecars.
- Local scan input, preferably E57. Existing `.xyz` files and XYZ-compatible `.txt` files remain valid fallback/internal smoke inputs.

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
  0.02 `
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

Visual QA should confirm that broad horizontal/vertical planes are not colored as `HvacCandidate`. Fragmented architectural surfaces should appear as final visible-surface labels when enough support exists, or as `FloorCandidate`, `CeilingCandidate`, `FinishSurfaceCandidate`, `ReviewRequired`, or `Clutter` when they are not yet safe to promote.

For the finish/structural-context refinement smoke, inspect the semantic XYZ and classification JSON for these checks:

- Obvious flat finish/floor fragments, including coplanar finish patches below final thresholds, are recovered from generic `Clutter` into finish/floor/ceiling candidate states when scene context supports them.
- Dominant ceiling spans are recovered using ceiling Z-band plus room-boundary/footprint support; small lamp/fixture segments are not promoted to `CeilingCandidate` by height alone.
- Major finish fragments around windows, beams, boards, and furniture occlusions are recovered using finish-line/thin-depth support even when per-segment planarity is weak.
- No vertical, near-vertical, or mixed full-height finish/ceiling segment is promoted to `CeilingCandidate`; vertical top-side or window/finish side fragments must be split or route to finish surface, opening review, target-category review, or clutter.
- Coplanar neighboring finish fragments are grouped into assemblies before final finish trust checks; isolated small table/furniture fragments must not survive as finish candidates without assembly support.
- Finish fragments above beam-like obstructions are recovered when they are coplanar with the lower finish surface and share approximate boundaries or finish-line support, including a retry before final clutter routing.
- Narrow vertical panel segments that look cable-tray-like in geometry are routed to door/opening review when finish-associated; `CableTray` must be absent from labels and inspection palette metadata.
- Slender floor-to-ceiling vertical strips between or adjacent to finish/room-boundary support are routed to `FinishSurfaceCandidate` when visible finish evidence passes; unsupported or incomplete verticals become clutter unless plausible target-category evidence remains.
- Finish-adjacent elongated elements are downgraded from `HvacCandidate` unless later MEP fitting supplies independent support.
- Low, flat, short, or furniture-like horizontal patches are rejected from `HvacCandidate` in the no-HVAC office smoke.
- Beam-like candidates include ceiling-distance, bounded Z-depth, bottom-height, and finish-surface span evidence, but become `FinishSurfaceCandidate` only when visible finish evidence passes. Floor-to-ceiling, overly deep, or furniture-height elongated elements become `Clutter`.
- Door/window-like candidates include vertical finish association plus color/intensity contrast, opening-size evidence, or optional plane offset evidence; passing door evidence emits `Door`, uncertain opening evidence remains `ReviewRequired`, and horizontal flat furniture-like surfaces must not become door/window candidates.
- Review subtype colors in `*_semantic_candidates.xyz` are inspection-only. Confirm the paired JSON/CSV label remains authoritative and records the context evidence explaining subtype colors.

Validated office-scene smoke on 2026-05-20:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: default runner with `--output-dir .\.tmp\005-geometric-rule-classifier --run-segment-classification true`.
- Result: `HvacCandidate` count is 0 for the no-HVAC office scene; near-finish elongated candidates are routed to `ReviewRequired` with clearance `context_evidence`.
- Result: recovered labels include `FloorCandidate`, `CeilingCandidate`, and `FinishSurfaceCandidate` records with `classify.structural_context_pass` evidence.

Validated US2D office-scene smoke on 2026-05-21:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: runner with `--output-dir .\.tmp\005-geometric-rule-classifier --write-feature-csv --run-segment-classification` plus SOR, radius-outlier, and Z conditional filtering.
- Result: active `CableTray` and `HvacCandidate` counts are 0 for the no-HVAC office scene.
- Result: no vertical segment is emitted as `CeilingCandidate`; the dominant ceiling span remains the only ceiling candidate in this smoke.
- Result: isolated small finish-like/table-like fragments are routed to `ReviewRequired` with assembly rejection evidence instead of surviving as trusted finish candidates.
- Result: the narrow vertical door-panel-like segment is routed to `Door` with `door_panel_candidate` evidence instead of `CableTray`.
- Result: column-like vertical strips are routed to `FinishSurfaceCandidate` or `ReviewRequired` with `classify.column_context_pass`, `column_span_ratio`, `column_support_mode`, and nearest finish candidate evidence.

Validated US2E office-scene smoke on 2026-05-21:

- Input: `D:\ITI\pco data\test data\Stanford3dDataset_v1.2_Aligned_Version\Stanford3dDataset_v1.2_Aligned_Version\Area_1\office_1\office_1 - Copy.xyz`
- Command: runner with `--output-dir .\.tmp\005-geometric-rule-classifier --write-feature-csv --run-segment-classification` plus SOR, radius-outlier, and Z conditional filtering.
- Result: active `CableTray`, `HvacCandidate`, and `CeilingCandidate` counts are 0 for the no-HVAC office scene because the formerly blue side/window/ceiling shell is blocked as mixed orientation instead of being emitted as a ceiling candidate.
- Result: the mixed finish/window/ceiling shell remains authoritative JSON `ReviewRequired` with `mixed_orientation_ceiling_blocked`, `ceiling_vertical_depth_ratio`, `ceiling_point_purity`, and `mixed_orientation_reason` evidence. In the inspection-only semantic XYZ, only the top slice may use ceiling-candidate color to make the split visible; the JSON/CSV label remains authoritative.
- Result: the visible slender floor-to-ceiling strip with room-boundary support is promoted to `FinishSurfaceCandidate` with `column_span_ratio`, `column_support_mode`, and support IDs.
- Result: the upper finish fragment above the beam-like obstruction is recovered as `FinishSurfaceCandidate` with upper-finish recovery evidence instead of generic clutter.
- Result: the narrow vertical door-panel-like segment remains `Door`; no `CableTray` palette or review-subtype color is emitted.

Validated US2F office-scene visual-QA expectation on 2026-05-21:

- RGB spread columns `rgb_std_dev` and `rgb_range` are present in the segment feature CSV for window/glass-frame evidence.
- Strong finish-associated window candidates may emit yellow `Window` when plausible dimensions, RGB spread/glass-frame evidence, and finish-plane association are present.
- Mixed finish/window/ceiling review segments remain blocked from authoritative `CeilingCandidate`; in `*_semantic_candidates.xyz`, top-slice ceiling color is applied only to horizontal-normal points, while vertical-normal points use finish/window/review inspection colors.
- A thin vertical patch on the window finish surface must not appear as ceiling-colored in the semantic XYZ.

Validated US2G visual-QA expectation on 2026-05-21:

- `FinishSurface` and `FinishSurfaceCandidate` share the same finish inspection color in `*_semantic_candidates.xyz`, while the JSON/CSV labels remain distinct for promotion/export safety.
- Window-colored hints in mixed finish/window segments are suppressed near the segment bottom; floor-adjacent lower strips on the window finish surface should remain finish/review colored rather than yellow.

Finish-surface-first classifier expectation:

- Active wall-surface outputs are replaced by `FinishSurface`/`FinishSurfaceCandidate`; prior `Wall`/`WallCandidate` outputs are retired from the active classifier contract.
- Active `Beam` and `Column` labels are not emitted. Beam-like geometry is `FinishSurfaceCandidate` when visible finish-plane/span/assembly evidence passes; unsupported beam-like geometry is `Clutter`, not generic "maybe beam" review.
- The horizontal finish surface above the door frame and below the ceiling band is recovered as `FinishSurfaceCandidate`/`FinishSurface` when planar and associated with the adjacent finish/opening span.
- Small vertical finish strips are recovered as `FinishSurfaceCandidate` when their plane equation, orientation, and proximity fit an existing finish plane.
- Connected horizontal finish slices and thin vertical strips recovered from clutter/review include aggregate finish support evidence (`assembly_area_m2`, `assembly_support_count`, support IDs, and orientation); the 4 m2 threshold is checked on the supported assembly, not on raw proximity alone.
- Window-neighborhood recovery emits `Window` only when a plausible window anchor and local RGB/glass/frame or frame-shape evidence are present; nearby unsupported clutter/review fragments remain non-window labels.
- `ReviewRequired` is reserved for plausible target-category ambiguities such as unusual finish patches, mixed finish/window/ceiling shells, or opening-like regions. Furniture, lamp fragments, low flat furniture-like rejects, and unsupported generic residuals should be `Clutter`.
- Whole segments below scene mid-height or above the detected ceiling level should not remain `ReviewRequired`; they should appear as grey `Clutter` with review-suppression evidence.
- Door/opening review candidates should be at least 0.60 m wide; skinny wall strips should remain finish/review/clutter according to non-door evidence.
- HVAC candidates should sit near the detected ceiling service band; sofa-height duct-like shapes should be grey `Clutter` with below-ceiling HVAC rejection evidence.
- Clearly cool/dark or high-contrast wall-associated window surfaces up to 2.40 m tall should emit yellow `Window` when width and sill-band constraints pass.
- Thin painted column/finish strips near a window should not emit yellow `Window` unless they satisfy the 0.40 m visible-width and 0.50 m2 area gates.
- Direct color-based window candidates should not emit yellow `Window` when the segment is strip-like with planarity below 0.50 or high linearity; those patches should route to finish/review/clutter.
- Large room-scale mixed wall/window segments above 5.00 m2 should not emit yellow `Window`; stricter RGB segmentation should split the actual glass panes, while oversized leftovers route away from authoritative window output.
- Correctly segmented Office 2 window panes around 3.7 m2 with strong RGB/glass evidence should emit `Window` rather than falling back to `FinishSurface`.
- Offices 1, 2, 3, and 4 should each emit exactly one distinct physical `window_instance_id` for the visible physical window. If one physical window is oversegmented into close panes/frame fragments, secondary fragments may remain yellow `Window` labels but must carry `context_evidence.window_instance_role = secondary_fragment` and the shared `window_instance_id`.
- In Office 3, the large cool/dark glass panel around 6.15 m2 should emit `Window` through guarded strong-color evidence, while the beige wall-colored patch with only RGB spread/range evidence remains non-window.
- In Office 2, the small cool/dark upper pane fragments should be yellow `Window` secondary fragments sharing the main window instance rather than finish-only labels. In Office 3, the small cool/dark top/continuation pane should likewise join the selected primary window instance.
- Tiny vertical fragments near the selected physical window may also become yellow `Window` secondary fragments when they are below the configured point-count threshold and within the configured 3D distance threshold. They must share the primary `window_instance_id` and must not increase the physical window count.
- Low connected table/furniture strips whose top stays below 1.00 m above the floor should not recover as `FinishSurfaceCandidate`.
- `Ceiling` and `CeilingCandidate` should appear with the same blue inspection color in `*_semantic_candidates.xyz`; use the JSON/CSV label to distinguish final ceiling from candidate ceiling.
- Small coplanar floor-adjacent table/furniture strips whose top stays below 1.00 m above the floor should remain grey `Clutter`, even when they sit near or loosely align with a wall/finish plane.
- A color-distinct, floor-adjacent, thin vertical door panel with standard door dimensions should emit `Door` before generic finish-surface promotion.
- Elevated thin wall/corner segments whose bottom is more than 0.20 m above the detected floor band should not emit `Door`.
- Small grey/noisy wall fragments that are coplanar with existing finish/wall planes should emit `FinishSurfaceCandidate` with small-coplanar finish evidence instead of unsupported `Clutter`.
- Region growing should report `Color boundary: 25.0 RGB distance` by default. In office 3, the wood door leaf should separate from the adjacent coplanar wall/finish segment and appear as `Door`; in office 4, real window panes should split from the surrounding finish surface without turning the remaining wall body into `Window`.
- The previously false beam/clutter element remains `Clutter` unless it satisfies visible finish-plane evidence.

## 3. E57 Ingest Smoke

When an E57 sample is available:

```powershell
dotnet run --project .\PipelineRunner\PipelineRunner.csproj -- `
  D:\path\to\sample.e57 `
  0.02 `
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
  0.02 `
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
  0.02 `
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
- `filtered_segment_comparisons.csv` defaults to only `classification_mismatch` rows; use `--comparison-status-filter all` and/or `--comparison-category-filter finish_surface,window` to focus the table.
- `segmentation_diagnostics.csv` separates over-segmentation, under-segmentation, mixed-label, and unmatched cases from pure classifier mistakes.
- `category_metrics.csv` and `confusion_matrix.csv` show per-category errors and top predicted-versus-actual confusions.
- Researcher board, chair, table, and bookcase labels normalize to `furniture`; pipeline `Clutter` is the preferred match, `ReviewRequired` is acceptable only with explicit target-category ambiguity evidence, and false finish/structural promotions remain mismatches.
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
