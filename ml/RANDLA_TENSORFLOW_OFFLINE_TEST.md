# RandLA TensorFlow Offline Test

This note captures the current status of the dedicated TensorFlow sidecar path for the trained RandLA checkpoint before we wire it into `ml/randla_worker.py`.

## Goal

Phase 2 is the offline checkpoint-validation phase:

1. prove the TensorFlow checkpoint bundle is readable
2. inspect what graph/runtime shape it expects
3. verify whether the active pipeline export is compatible
4. only then move to live worker inference

## What We Already Did

### 1. Created a separate TensorFlow environment

- Conda env: `randla-tf`
- Python: `3.9`
- TensorFlow: `2.10.1`
- NumPy pinned to `1.26.4`

This environment is isolated from the current PyTorch-oriented `scan2bim` environment.

### 2. Verified the checkpoint bundle is structurally valid

The active Area 1 bundle under:

- `Trained Model/RandLA-Net/Area_1`

contains:

- `checkpoint`
- `snap-26001.meta`
- `snap-26001.index`
- `snap-26001.data-00000-of-00001`

### 3. Confirmed TensorFlow can see the snapshot

Using `tf.train.latest_checkpoint(...)`, TensorFlow resolves:

- `Area_1/snap-26001`

### 4. Confirmed the checkpoint variables are readable

The bundle exposes hundreds of variables and clearly looks like a real trained network checkpoint instead of a corrupted artifact.

### 5. Confirmed graph import is not yet clean in the current runtime

The `.meta` graph import currently fails in our `TensorFlow 2.10.1` compatibility setup with a graph-shape import error. That does **not** mean the checkpoint is unusable, but it strongly suggests the bundle expects a more TF1-native execution path.

### 6. Confirmed the checkpoint restores successfully in a TF1-style runtime

Using a separate environment:

- env: `randla-tf1`
- Python: `3.7`
- TensorFlow: `1.15.0`
- NumPy: `1.19.5`
- protobuf pinned to `3.20.3`

the same checkpoint:

- imports its `.meta` graph successfully
- restores successfully through `tf.train.Saver.restore(...)`

This is the strongest confirmation so far that the bundle is a real TF1-era RandLA checkpoint and should be approached through a TF1-style inference path.

## What The Official RandLA TensorFlow Repo Expects

From the official TensorFlow repository and README:

- tested environment: `Python 3.5`, `TensorFlow 1.11`, `CUDA 9.0`, `cuDNN 7.4.1`, `Ubuntu 16.04`
- main S3DIS entry points:
  - `RandLANet.py`
  - `main_S3DIS.py`
  - `tester_S3DIS.py`
  - `helper_tool.py`
  - `helper_ply.py`
- compiled helper ops are expected through:
  - `utils/nearest_neighbors`
  - `utils/cpp_wrappers`

The official `compile_op.sh` builds those helper components before inference.

### Important S3DIS config values

From `ConfigS3DIS` in the official repo:

- `num_layers = 5`
- `num_points = 40960`
- `k_n = 16`
- `sub_grid_size = 0.04`
- `sub_sampling_ratio = [4, 4, 4, 4, 2]`

### Important S3DIS feature shape expectation

The official `main_S3DIS.py` concatenates:

- XYZ coordinates
- RGB colors

into the model features before inference/training. That means the original S3DIS path is not geometry-only.

We also confirmed this from the restored checkpoint itself:

- `layers/fc0/kernel:0` has shape `(6, 8)`

So the first dense layer expects `6` input features per point, which matches `XYZRGB`.

## What The Official Offline Path Still Needs

Even with a valid TF1 restore, the official S3DIS path still depends on:

- raw Stanford `Annotations/*.txt` room folders
- generated `original_ply/*.ply`
- generated `input_0.040/*.ply`
- generated `*_KDTree.pkl`
- generated `*_proj.pkl`
- compiled helper modules from:
  - `utils/nearest_neighbors`
  - `utils/cpp_wrappers`

## What We Found On This Machine

### Local Stanford data is currently insufficient for the official path

The current local test folder only contains:

- `Office1.xyz`

That is enough for the current pipeline smoke test, but **not** enough for the official S3DIS TensorFlow path because the official preprocessing expects raw annotation files and RGB-backed room generation.

### Official helper import is still blocked

After patching the sandboxed reference copy to tolerate missing legacy Open3D import syntax, the helper stack still requires:

- `pandas`
- `scikit-learn`
- `scipy`
- compiled `nearest_neighbors`
- compiled `cpp_subsampling`

### First native build attempt on Windows failed

A controlled build attempt for `utils/nearest_neighbors` failed with:

- `Microsoft Visual C++ 14.0 or greater is required`

This means the next prerequisite for running the original helper stack natively on this Windows laptop is a C++ build toolchain. After that, we would still need to verify whether the Linux-oriented compiler flags (`-std=c++11`, `-fopenmp`) work cleanly on Windows or need patching.

## What This Means For Our Pipeline

The current C# export in `SceneInteropArtifactWriter.cs` writes:

- `scene.xyz`
- `scene.metadata.json`

and marks the bundle as:

- `rgb_available = false`
- `geometry_only = true`

So the current pipeline shape is scene-level and point-wise, which is correct for RandLA, but it is not yet a feature-complete match for the original S3DIS TensorFlow path.

## Local Probe Script

Use this script to inspect the checkpoint from the dedicated TensorFlow environment:

```powershell
C:\Users\KTS\miniconda3\Scripts\conda.exe run -n randla-tf python .\ml\randla_checkpoint_probe.py `
  --checkpoint-dir ".\Trained Model\RandLA-Net\Area_1"
```

The probe reports:

- TensorFlow version
- latest checkpoint snapshot
- variable summary
- meta-graph placeholder summary
- a best-effort meta-graph import attempt

## Local TF1 Restore Probe

Use this script from the TF1-style environment:

```powershell
C:\Users\KTS\miniconda3\Scripts\conda.exe run -n randla-tf1 python .\ml\randla_tf1_restore_probe.py `
  --checkpoint ".\Trained Model\RandLA-Net\Area_1\snap-26001"
```

Expected result in the current setup:

- `meta_import=success`
- `restore=success`
- about `655` global variables restored

## Current Interpretation

At this point we know:

1. the checkpoint bundle is structurally valid
2. TensorFlow 2.10 compatibility mode is not enough for a clean graph import
3. TensorFlow 1.15 restores the checkpoint successfully
4. the original S3DIS inference path expects RGB-backed preprocessed data

So the next remaining gap is no longer checkpoint validity. The next gap is reproducing the original RandLA data path closely enough for live inference.

## Recommended Next Steps

1. Bring in the official TensorFlow RandLA inference code in a sandboxed reference location.
2. Test whether the checkpoint restores cleanly in a more TF1-faithful runtime.
3. Confirm whether inference can run from:
   - original S3DIS-preprocessed data
   - or an adapted scene bundle
4. Decide whether we must extend the current export to include RGB sidecars.
5. Provide the missing prerequisites for the original helper stack:
   - raw S3DIS room annotations or equivalent RGB-backed source data
   - Visual C++ build tools
   - compiled nearest-neighbor and subsampling modules
6. Only after a successful offline restore/inference attempt, replace the placeholder backend in `ml/randla_worker.py`.
