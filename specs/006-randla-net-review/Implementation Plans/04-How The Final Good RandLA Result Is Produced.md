# 04 - How The Final Good RandLA Result Is Produced

## Why This File Exists

This note explains, in one straight line, how the pipeline produced the good
result you saw in:

- `.tmp/t049_final_run/office_1_fullroom_projected_semantic.xyz`

It is meant to answer:

- what exactly happens first, second, and last
- which parts are true pipeline work
- which parts are visualization-only
- what we must repeat if we want the same result again

This file is intentionally simpler than the broader implementation-plan notes.

---

## The Final Result We Are Explaining

The good visual result you liked is:

- `office_1_fullroom_projected_semantic.xyz`

What that file is:

- the **full original room**
- colored by the **final semantic result**
- projected from the reduced-scene pipeline output back onto all original room
  points for easier whole-room viewing

Important:

- this file is the final **visualization**
- the actual semantic decision is made earlier on the reduced scene

---

## The Exact Input We Used

Input room:

- `Test Data Stanford for RandLA/Stanford Scene from Noran/office_1.txt`

Final validation run output directory:

- `.tmp/t049_final_run`

Final chosen settings:

- backend: `custom_tf1_xyzrgb_bridge`
- worker multi-block profile: `balanced`
- threshold profile: `config/scan_quality_thresholds_evaluation.yaml`
- checkpoint area: `Area_1`
- checkpoint snapshot: `snap-26001`
- voxel-size argument used in the final run: `0.08`

Command used:

```powershell
dotnet run --project PipelineRunner -- `
  ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\t049_final_run" `
  --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

---

## The Whole Process In One Diagram

```text
office_1.txt
  |
  v
[Read raw full room]
  |
  v
[Reduce density]
  |
  v
[Run scan-quality preflight]
  |
  v
[Estimate normals]
  |
  v
[Optional DBSCAN stage]
  |
  v
[Region growing segmentation]
  |
  v
[Store reduced-point -> segment assignment]
  |
  v
[Compute Tier-B deterministic features]
  |
  v
[Export reduced scene bundle with RGB]
  |
  v
[Worker receives one scene-level request]
  |
  v
[Custom TF1 RandLA backend predicts reduced-scene point labels]
  |
  v
[Aggregate point labels back to segments]
  |
  v
[Accept RandLA vote or fallback to Tier-B]
  |
  v
[Write reduced-scene semantic result]
  |
  v
[Project semantic colors back to whole raw room for visualization]
  |
  v
office_1_fullroom_projected_semantic.xyz
```

---

## Step-By-Step Explanation

## Step 1 - Load Runtime Configuration

Files involved:

- `PipelineRunner/Program.cs`
- `PointCloudEngine/Pipeline/PipelineConfig.cs`
- `config/pipeline_runtime.yaml`
- `config/pipeline_runtime.local.yaml`

What happens:

- the runner loads the pipeline config
- the local config selects:
  - `custom_tf1_xyzrgb_bridge`
  - `randla-tf1`
  - `Area_1`
- the runner prints the active learned seam and checkpoint settings

Why this matters:

- without this step, the pipeline would not know which learned backend or
  checkpoint to use

---

## Step 2 - Ensure The Worker Is Available

Files involved:

- `PipelineRunner/Program.cs`
- sidecar startup/health logic
- `ml/randla_worker.py`

What happens:

- the runner ensures the local RandLA worker is available
- the worker validates the checkpoint bundle
- health becomes ready only if:
  - `checkpoint`
  - `.meta`
  - `.index`
  - `.data-*`
  are all present

Why this matters:

- learned inference must not start against a broken checkpoint setup

---

## Step 3 - Read The Raw Full Room

Files involved:

- `ReadPointCloudStage`

What happens:

- the raw `office_1.txt` room is read as the input cloud

What this still is at this point:

- the **full original room**
- not reduced
- not segmented
- not semantically labeled

---

## Step 4 - Reduce Density

Files involved:

- `DensityReductionStage`

What happens:

- the pipeline reduces the room using the configured voxel-size input
- for the final run, that argument was `0.08`

Why this matters:

- the learned path should not run on the full raw room directly
- the reduced cloud is the common scene-level representation used by the worker

Important concept:

- the learned pipeline result is based on the **reduced scene**
- not directly on every original point

---

## Step 5 - Run Scan-Quality Preflight

Files involved:

- `ScanQualityPreflightStage`
- `ml/scan_quality_preflight.py`
- `config/scan_quality_thresholds_evaluation.yaml`

What happens:

- the reduced scene is checked for:
  - density
  - DOC
  - floor/ceiling band plausibility

Why the evaluation profile was used:

- `office_1` failed the former strict default density floor
- but passed the checked-in learned-evaluation threshold profile used for that
  validation run

Final result from the successful run:

- `pd_p10_above_threshold = true`
- `doc_p10_above_threshold = true`

Artifact:

- `.tmp/t049_final_run/office_1_preflight.json`

---

## Step 6 - Estimate Normals

Files involved:

- `NormalEstimationStage`

What happens:

- normals are estimated on the reduced cloud

Why this matters:

- region growing depends on geometry and normal agreement

---

## Step 7 - Optional DBSCAN Stage

Files involved:

- `DbscanNoiseRemovalStage`

What happens:

- optional spatial filtering can run before segmentation

Why this matters:

- it can reduce obvious noise before segment formation

---

## Step 8 - Run Region Growing Segmentation

Files involved:

- `RegionGrowingStage`
- `RegionGrowingSegmenter`

What happens:

- the reduced scene is split into geometric segments
- these are geometry-driven segments, not semantic classes

Important:

- this segmentation result is what you saw in:
  - `office_1_segmented.xyz`

What that file means:

- each color = one segment identity
- not one semantic class

---

## Step 9 - Preserve Reduced-Point To Segment Identity

Files involved:

- `PipelineContext`
- `RegionGrowingStage`

What happens:

- the pipeline stores which reduced-scene point belongs to which segment

Why this matters:

- this is the identity bridge
- later, when RandLA predicts point labels, those labels must be grouped back to
  the correct segments

Without this:

- point predictions could not be safely turned into segment labels

---

## Step 10 - Compute Tier-B Deterministic Features

Files involved:

- `PcaFeatureExtractionStage`
- Tier-B logic

What happens:

- the pipeline computes deterministic segment features
- Tier-B fallback is prepared before learned acceptance is decided

Why this matters:

- fallback is always ready
- the run does not depend completely on learned success

---

## Step 11 - Export One Reduced Scene Bundle With RGB

Files involved:

- `SceneInteropArtifactWriter.cs`

What happens:

- the reduced scene is exported as a worker bundle:
  - `scene.xyz`
  - `scene.rgb.csv`
  - `scene.metadata.json`

Final successful metadata:

- `point_count = 15402`
- `rgb_available = true`
- `geometry_only = false`

Why this matters:

- the custom TF1 backend requires an RGB-backed scene bundle

Artifact folder:

- `.tmp/t049_final_run/office_1_scene_bundle/`

---

## Step 12 - Send One Scene-Level Request To The Worker

Files involved:

- `RandLaSceneClassifier.cs`
- `ml/randla_worker.py`

What happens:

- C# sends one `POST /predict_randla` request
- the request references the reduced-scene bundle

Why this matters:

- this is scene-level learned inference
- no longer one request per segment

---

## Step 13 - The Worker Runs The Custom TF1 RandLA Backend

Files involved:

- `ml/randla_worker.py`
- `ml/randla_multiblock_room_infer.py`
- custom bridge modules from earlier phases

What happens inside the worker:

1. read the reduced scene bundle
2. rebuild a strict XYZRGB room representation
3. run the custom TF1 bridge
4. use the chosen multi-block policy
5. merge point predictions
6. return point-wise predictions in the worker response shape

Final chosen policy:

- `balanced`

Why `balanced`:

- it was selected as the best default tradeoff between coverage and runtime

---

## Step 14 - The Worker Returns Reduced-Scene Point Predictions

Files involved:

- `ml/randla_worker.py`

What happens:

- the worker returns semantic predictions keyed by reduced-scene point index
- the response includes checkpoint identity

Why this matters:

- the point order matches the reduced-scene identity bridge

---

## Step 15 - Aggregate Point Predictions Back To Segments

Files involved:

- `RandLaSegmentAggregator.cs`
- `SegmentClassificationStage.cs`

What happens:

- the pipeline groups point predictions by segment
- each segment gets a learned vote
- the pipeline computes:
  - coverage ratio
  - winning vote ratio
  - mean confidence

Why this matters:

- RandLA predicts points
- the pipeline needs final labels for segments

---

## Step 16 - Accept RandLA Or Fallback To Tier-B

Files involved:

- `SegmentClassificationStage.cs`

What happens:

- if the learned vote is strong enough, the segment source becomes `randla`
- otherwise it falls back to `tier_b`

Final successful run:

- `17` segments from `randla`
- `1` segment from `tier_b`

Why this matters:

- the result stays stable and explainable even when a segment has weak learned
  evidence

---

## Step 17 - Write Final Reduced-Scene Semantic Result

Files involved:

- `SegmentClassificationArtifactWriter.cs`

What happens:

- the final semantic colors are written to:
  - `office_1_semantic_labels.xyz`
- the final segment metadata is written to:
  - `office_1_segment_classifications.csv`

Important:

- `office_1_semantic_labels.xyz` is still based on the reduced-scene segment
  points
- it is not the whole raw room yet

---

## Step 18 - Project Final Semantic Colors Back To The Whole Raw Room

Files involved:

- `ml/project_colored_xyz_to_fullroom.py`

What happens:

- every original raw room point is assigned the RGB color of the nearest reduced
  semantic point

This produces:

- `office_1_fullroom_projected_semantic.xyz`

Why this is the file you liked:

- it lets you inspect the whole original room visually
- while still showing the final semantic decision produced by the pipeline

Important honesty note:

- this final full-room file is a **visual back-projection**
- it is not a separate direct raw-point RandLA inference pass

---

## Why The Final Result Looked Good

The good result came from the combination of:

1. the reduced-scene learned path actually working
2. the worker using the validated TF1 backend
3. point predictions being mapped back safely through the identity bridge
4. weak segments still falling back to Tier-B instead of corrupting the final
   output
5. final whole-room visualization being projected back to the original room
   geometry

So the nice-looking whole-room semantic file is not from one magic step.

It is the result of:

- geometry preprocessing
- segmentation
- identity preservation
- learned inference
- aggregation
- fallback logic
- final full-room visualization projection

---

## If We Repeat It Again, What Must Stay The Same

If you want the same result again, keep these stable:

### Input

- same source room:
  - `office_1.txt`

### Runtime path

- same backend:
  - `custom_tf1_xyzrgb_bridge`
- same checkpoint:
  - `Area_1 / snap-26001`

### Threshold policy

- same threshold file:
  - `config/scan_quality_thresholds_evaluation.yaml`

### Coverage policy

- same worker default or explicit profile:
  - `balanced`

### Pipeline settings

- same voxel-size argument:
  - `0.08`

### Environment

- same Conda env wiring:
  - `scan2bim` for worker host
  - `randla-tf1` for TF1 bridge

### Visualization method

- same full-room projection helper:
  - `ml/project_colored_xyz_to_fullroom.py`

If those stay the same, the result should be reproducible in the same general
form.

---

## The Exact Reproduction Sequence

If you want to reproduce the same type of final result again:

1. make sure runtime config still selects the validated custom TF1 backend
2. run:

```powershell
dotnet run --project PipelineRunner -- `
  ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  0.08 `
  --run-segment-classification true `
  --output-dir ".\.tmp\t049_final_run" `
  --scan-quality-thresholds ".\config\scan_quality_thresholds_evaluation.yaml"
```

3. project the full-room semantic visualization:

```powershell
python -m ml.project_colored_xyz_to_fullroom `
  --input-room ".\Test Data Stanford for RandLA\Stanford Scene from Noran\office_1.txt" `
  --colored-xyz ".\.tmp\t049_final_run\office_1_semantic_labels.xyz" `
  --output-xyz ".\.tmp\t049_final_run\office_1_fullroom_projected_semantic.xyz" `
  --summary-json ".\.tmp\t049_final_run\office_1_fullroom_projected_semantic_summary.json"
```

4. open in CloudCompare:
  - `.tmp\t049_final_run\office_1_fullroom_projected_semantic.xyz`

---

## The Most Important Concept To Remember

The final good whole-room file is produced in two layers:

### Layer 1 - Real pipeline result

- reduced scene
- segment aggregation
- final semantic labels

### Layer 2 - Whole-room visualization

- project those final semantic colors back onto the full original room

That is why:

- `office_1_semantic_labels.xyz` is the true reduced-scene semantic output
- `office_1_fullroom_projected_semantic.xyz` is the whole-room visual guide

Both matter, but they are not the same stage.

---

## What To Continue With Next

Now that you understand how the good result was produced, the most sensible
follow-up directions are:

1. validate the same process on more rooms
2. compare `balanced` vs `deep` visually on harder scenes
3. improve whole-room back-projection from nearest-neighbor to an exact
   original-to-reduced mapping
4. tune region growing only if reduced-scene segmentation itself looks weak

For now, the current process is already capable of reproducing the good result
you just reviewed.
