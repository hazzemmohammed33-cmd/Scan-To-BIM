# Custom Bridge From `office_1.txt` To RandLA Sidecar Workflow

**Branch**: `006-RandLA-Net-Approach`  
**Feature Area**: `specs/006-randla-net-review`  
**Date**: 2026-05-22

## Simple Summary

In simple terms, this plan means:

1. take the room file we already have, `office_1.txt`
2. read it as one colored point cloud with `X Y Z R G B`
3. prepare it in the shape the RandLA TensorFlow checkpoint expects
4. test the trained model on that room outside the pipeline first
5. once that works, put the same logic behind our existing Python sidecar
6. then let the C# pipeline call it the same way it already calls the current placeholder worker

The idea is to avoid getting blocked by the full official Stanford preprocessing path too early.

Instead of first rebuilding the exact original S3DIS workflow, we build a bridge from the data we already have into the sidecar architecture we already use.

So this plan is basically:

- use `office_1.txt` as the starting point
- make the trained RandLA checkpoint understand it
- prove inference works
- then connect that working inference path back into our pipeline

This is meant to be the safer and more practical path for the current project.

## Goal

Build a practical, Windows-friendly bridge from:

- `Test Data Stanford for RandLA/Stanford Scene from Noran/office_1.txt`

into the existing RandLA sidecar workflow, without depending first on the full official S3DIS preprocessing chain.

The file already contains:

- `X Y Z R G B`

which makes it a stronger experimental input than the geometry-only `Office1.xyz`.

## Why This Path

This path is chosen because it is the best fit for the current project structure:

- the C# pipeline already uses a scene-level sidecar seam
- the TensorFlow checkpoint has been proven restorable in a TF1-style environment
- the official upstream S3DIS path is still blocked by:
  - missing raw Stanford annotation folder structure
  - native helper-module compilation on Windows

## Success Criteria

This bridge is considered successful when:

1. `office_1.txt` is parsed deterministically into a validated `XYZRGB` tensor.
2. The preprocessing stage produces the feature/tensor shapes expected by the restored checkpoint.
3. The TensorFlow 1.x checkpoint runs on the prepared input without crashing.
4. The output prediction set is traceable back to point identity.
5. The sidecar can expose those predictions through the current `POST /predict_randla` workflow.
6. The existing C# aggregation path can consume the predictions without contract changes unless truly necessary.

## Implementation Phases

### Phase 1: Freeze The Input Contract For `office_1.txt`

**Purpose**: Define exactly what this experimental bridge accepts before any inference logic is added.

**Work**:

- Confirm file schema:
  - `x y z r g b`
- Confirm numeric ranges:
  - XYZ finite floats
  - RGB integer-like values in `0..255`
- Confirm row count and absence of malformed lines
- Define the room-level bridge input contract in code comments and docs
- Decide whether the bridge accepts:
  - only `.txt`
  - or `.txt` plus future `.csv` / `.ply`

**Output**:

- a validated room reader for `office_1.txt`
- a documented input assumption block

**Gate**:

- the file loads repeatably and produces a clean `N x 6` array

### Phase 2: Align The Experimental Input With Checkpoint Expectations

**Purpose**: Match the checkpoint’s first-layer expectations before attempting meaningful inference.

**Known evidence**:

- the restored checkpoint exposes `layers/fc0/kernel:0` with shape `(6, 8)`
- this strongly indicates the active model expects `6` per-point input features
- the official S3DIS code path builds those six features as `XYZ + RGB`

**Work**:

- normalize RGB consistently for the chosen inference path
- define coordinate normalization rules:
  - preserve absolute XYZ
  - or translate to local room origin
- document how this differs from:
  - official S3DIS preprocessing
  - current C# `scene.xyz` geometry-only export

**Output**:

- one deterministic feature-preparation function producing checkpoint-compatible per-point features

**Gate**:

- preprocessing always emits `N x 6` features with stable dtype and ordering

### Phase 3: Recreate The Minimum RandLA Hierarchical Input Path

**Purpose**: Build only the preprocessing pieces the model actually needs, without cloning the full official S3DIS runtime first.

**Work**:

- design a Windows-friendly preprocessing path for:
  - neighborhood lookup
  - hierarchical point reduction
  - interpolation / pooling index generation
- prefer pure Python / NumPy / scikit-learn prototypes first where feasible
- keep this phase offline and sidecar-independent
- compare the produced tensor structure against the official `main_S3DIS.py` and `RandLANet.py` expectations

**Important note**:

This phase is the highest technical-risk phase because it reproduces the model’s expected input graph structure without yet relying on the official compiled wrappers.

**Output**:

- a prototype tensor-builder that can produce the graph feed structure for one room

**Gate**:

- tensor shapes match the restored graph’s expected feed path closely enough to attempt a forward pass

### Phase 4: Run The First Offline Checkpoint Inference

**Purpose**: Prove that the model can execute on the custom-bridged room input before wiring anything into the worker.

**Work**:

- run inference fully offline in the `randla-tf1` environment
- start with one room only: `office_1.txt`
- record:
  - input point count
  - prepared tensor shapes
  - inference runtime
  - output logits / class IDs shape
  - confidence sanity
- detect common failure modes:
  - feed shape mismatch
  - NaNs
  - empty outputs
  - point-count mismatch

**Output**:

- one offline inference log and artifact set

**Gate**:

- the checkpoint produces a valid prediction tensor for the room

### Phase 5: Reattach Predictions To Scene Identity

**Purpose**: Convert raw model output into the same point-identity semantics our sidecar contract expects.

**Work**:

- decide how predictions map back to the original room points:
  - direct point order
  - chunk-level merged order
  - nearest-point reprojection if internal sampling changes identity
- preserve explicit point identity for every accepted prediction row
- package output in a shape compatible with the existing scene prediction contract

**Output**:

- one merged prediction set aligned to room point identity

**Gate**:

- each returned prediction row can be traced to a stable original point index

### Phase 6: Wrap The Offline Path Behind The Existing Sidecar

**Purpose**: Swap the placeholder geometry bridge for the real custom bridge without disturbing the C# caller contract.

**Work**:

- keep the existing worker entry point:
  - `POST /predict_randla`
- add a bridge backend inside `ml/randla_worker.py`
- keep health, checkpoint identity, and label-space reporting intact
- introduce explicit backend naming, for example:
  - `experimental_geometry_bridge`
  - `custom_tf1_xyzrgb_bridge`

**Output**:

- a real sidecar backend callable through the current HTTP seam

**Gate**:

- the worker returns a valid contract response for one bridged room

### Phase 7: Run End-To-End Pipeline Validation

**Purpose**: Confirm the bridged model path works inside the existing pipeline, not just offline.

**Work**:

- run the worker locally
- run `PipelineRunner` with segment classification enabled
- verify:
  - one scene-level request
  - valid response shape
  - segment aggregation still works
  - provenance artifacts identify learned vs Tier-B fallback output

**Output**:

- one end-to-end test run using the real bridged model path

**Gate**:

- the pipeline completes and produces final segment classifications with real learned evidence

## Risks And How We Handle Them

### Risk 1: Bridge preprocessing diverges too far from the original training path

**Mitigation**:

- validate each stage against the official S3DIS code structure
- keep the implementation incremental and observable
- compare qualitative output against expected room semantics

### Risk 2: Tensor shapes do not match the graph feed path

**Mitigation**:

- stop after Phase 3 until feed shape alignment is explicit
- do not hide shape adaptation inside the worker too early

### Risk 3: Identity is lost during sampling or chunking

**Mitigation**:

- make reprojection / point-index bookkeeping a first-class deliverable in Phase 5

### Risk 4: The custom bridge runs but accuracy is weak

**Mitigation**:

- treat this as an experimental path first
- preserve Tier-B fallback
- keep the official S3DIS path as a later validation track

## Why This Is Safer Than Chasing The Full Official Path First

- avoids blocking immediately on native Windows compilation for upstream helper modules
- uses a file we already have: `office_1.txt`
- stays aligned with the existing scene-level sidecar seam
- gives earlier end-to-end validation inside the real project architecture

## Recommended Next Implementation Step

Start with **Phase 1** and **Phase 2** only:

1. build a strict `office_1.txt` reader
2. lock down the `XYZRGB` feature contract
3. document the exact output tensors we need before attempting the first forward pass

This keeps the next code change small, testable, and reversible.
