# One-Thing-One-Click Assessment For Our Pipeline

## Short answer

`One-Thing-One-Click (OTOC)` is not a plug-and-play inference module for our current pipeline.

It is mainly a **weak-supervision training method** for **point-wise 3D semantic segmentation**:

- the human gives **one labeled point per object instance**
- those very sparse labels are expanded to **super-voxels**
- the model trains iteratively with **pseudo labels**
- a **graph propagation** step keeps spreading labels to unlabeled regions
- a second network called the **relation network** helps decide which super-voxels are semantically similar

So the core idea is:

`few clicks -> pseudo labels -> retrain -> better pseudo labels -> retrain again`

That is very different from our current pipeline, which is mostly:

`XYZ scan -> clean -> normals -> region growing segments -> handcrafted features -> segment classification`

## My honest recommendation

For our project, I would **not integrate their repo directly right now**.

I would rank the options like this:

1. **Best near-term use**: borrow the **annotation idea** and maybe the **pseudo-labeling idea**.
2. **Possible mid-term use**: build a separate research branch that adapts OTOC concepts to our own data and label space.
3. **Worst near-term choice**: try to drop their repo into our production pipeline as-is.

## What the method actually is

The paper is:

- **One Thing One Click: A Self-Training Approach for Weakly Supervised 3D Semantic Segmentation**
- CVPR 2021

The main problem they solve is:

- full point-wise annotation of point clouds is expensive
- instead of labeling every point, the annotator labels only **one point per object**

Their workflow is roughly:

1. Start with a full scene point cloud.
2. Partition the scene into **super-voxels / super-points**.
3. For each object instance, click one point and assign its class.
4. Expand that label to the clicked point's super-voxel to create an initial weak pseudo-label map.
5. Train a 3D segmentation backbone.
6. Build a graph over super-voxels and propagate labels to nearby/similar regions.
7. Use a relation network plus memory-bank prototypes to learn super-voxel similarity better.
8. Keep only confident predictions as new pseudo labels.
9. Repeat for several iterations until performance stabilizes.

Important detail:

- this is **dense point-wise semantic segmentation**
- not instance extraction for BIM by itself
- not a ready-made "click once and get BIM" tool
- not a simple classifier for one segment at a time

## Why it worked in the paper

The paper reports strong results on indoor benchmarks:

- **ScanNet-v2**
- **S3DIS**

The reported idea is impressive because they use around **0.02% labeled points** in the one-click setting, yet still get competitive segmentation quality after self-training.

But there is a catch:

- the experiments are built around benchmark datasets
- the training pipeline is specialized for those datasets
- the released code is old research code, not a clean reusable product

## What their repo contains

Top-level folders in the repo:

- `cvpr2021_version/`
- `s3dis/`
- `scannet/`
- `instance_seg/`

What each one means:

### `cvpr2021_version/`

This is the older/original CVPR 2021 code path.

It is split into three sub-pipelines:

- `3D-U-Net/` - the main segmentation backbone
- `relation/` - the relation network branch
- `merge/` - graph propagation / result merging stage

This folder is the best place to understand the original paper workflow.

### `s3dis/`

This is their later S3DIS-focused version.

It includes:

- data preparation
- super-voxel generation
- training scripts
- evaluation scripts
- configs

This is useful if we want to study how they generate weak labels and super-voxels.

### `scannet/`

This is a later ScanNet-focused version with similar structure:

- `config/`
- `data/`
- `lib/`
- `model/`
- `spconv/`
- `util/`
- `train.py`
- `test.py`
- `test_fortrain.py`
- `evaluate.py`

### `instance_seg/`

This is a later extension for instance segmentation.

It is **not** the main folder I would study first for our use case.

## What many of the files/folders are

This repo looks huge because a lot of it is duplicated or bundled research infrastructure.

### Folders you should care about

- `README.md` files: how each branch works
- `config/`: training hyperparameters and dataset paths
- `data/`: dataset conversion, weak-label generation, super-voxel prep
- `model/`: network definitions
- `train.py`: training entry point
- `test.py`: inference/evaluation entry point
- `test_fortrain.py`: intermediate feature/pseudo-label generation used during self-training
- `evaluate.py`: metric computation

### Folders that are mostly infrastructure/noise unless we fully reproduce

- `lib/`
- `spconv/`
- bundled CUDA/C++ code
- `.so` binaries
- result folders and benchmark artifacts

Those are needed for reproduction, but they are not where the core idea is explained.

## Files I think we should download first

If the goal is **understand and adapt**, not fully reproduce everything, download these first:

1. The paper PDF.
2. The repo root `README.md`.
3. `cvpr2021_version/README.md`
4. `s3dis/README.md`
5. `scannet/README.md`
6. `cvpr2021_version/data/prepare_data_otoc.py`
7. `s3dis/data/partition.py`
8. `s3dis/data/sup_voxel.py`
9. One representative config file such as:
   - `scannet/config/pointgroup_run1_scannet.yaml`
   - `s3dis/code/config/pointgroup_run1_scannet.yaml`

If the goal becomes **full reproduction**, then we would also need:

- the pretrained weights they link in the READMEs
- the full dataset preparation tree
- `spconv`
- the compiled custom ops
- the exact Python/CUDA environment they expect

## Files I would not prioritize now

I would not spend time first on:

- `instance_seg/`
- all bundled third-party low-level CUDA code
- compiled `.so` files
- result folders

unless we decide to reproduce the paper exactly.

## What is useful for our pipeline right now

Our current local pipeline already has:

- C# ingestion
- density reduction
- normal estimation
- region growing segmentation
- PCA segment features
- a segment classification stage
- a BIM-Net sidecar path

Relevant local files:

- `PointCloudEngine/Pipeline/Stages/RegionGrowingStage.cs`
- `PointCloudEngine/Pipeline/Stages/PcaFeatureExtractionStage.cs`
- `PointCloudEngine/Pipeline/Stages/SegmentClassificationStage.cs`
- `PointCloudEngine/Classification/BimNetSegmentClassifier.cs`
- `ml/bimnet_worker.py`
- `ml/s3dis_converter.py`

The biggest mismatch is this:

### Our pipeline today

- works mainly on **segments**
- passes **one segment at a time**
- classifies from geometry and a small voxelized crop
- is aimed at scan-to-BIM structural reasoning

### OTOC

- works on **whole scenes**
- predicts **point-wise semantic labels**
- needs **training**, not just inference
- depends on **super-voxel graph construction**
- depends on **iterative pseudo-label updates**

So OTOC is not a "next stage" after our current segment classifier.
It is closer to an **alternative training branch / alternative semantic backbone strategy**.

## Can we apply it in our pipeline now?

### Directly, as-is

My answer is **no, not safely**.

Reasons:

1. Our active pipeline is mostly geometry-only, while OTOC was designed around benchmark training workflows.
2. OTOC is point-level semantic segmentation, while our current semantic handoff is segment-level.
3. OTOC expects a super-voxel graph and iterative pseudo-label training loop that we do not currently have.
4. Their released code is built around older dependencies:
   - Python 3.7
   - PyTorch 1.3
   - CUDA 10.1
   - old `spconv`
5. Their label spaces are dataset-specific:
   - S3DIS classes like wall/floor/ceiling/chair/table/bookcase
   - ScanNet classes like wall/floor/cabinet/bed/chair/etc.
6. Our target is scan-to-BIM, where success depends not just on semantic labels, but also on stable geometry extraction and downstream BIM conversion.

### Indirectly, with adaptation

Yes, **possibly**, but as a separate R&D track.

The most realistic ways to use the idea are:

1. Use our existing segmentation as the "super-voxel-like" groups.
2. Let a human label one point or one segment per object/region.
3. Expand the click to the whole segment or local cluster.
4. Generate weak pseudo labels.
5. Train a point-wise or segment-wise model on our own data.
6. Use that model as a future Tier-A model.

That would be an **OTOC-inspired workflow**, not the original repo unchanged.

## Best adaptation path for us

If we want to borrow the method without taking on all its technical debt, I would do this:

### Phase 1 - Borrow the annotation philosophy

Add a tiny annotation format for:

- `point_index`
- `x,y,z`
- `class_name`
- `instance_id`
- `scene_id`

Then use our current segments to expand a click into a weak label.

### Phase 2 - Build pseudo labels on top of our current segments

Instead of their super-voxels, use:

- region-growing segments
- maybe DBSCAN sub-clusters for clutter
- maybe local kNN expansion inside a segment

### Phase 3 - Train a modern small model on our own label space

Target classes could be our practical BIM classes first:

- wall
- floor
- ceiling
- column
- beam
- door
- window
- hvac candidate
- clutter

### Phase 4 - Only then think about whole-scene dense segmentation

At that point, we can decide whether to:

- keep segment-level learning
- move to point-wise dense segmentation
- or mix both

## My honest review of the method

### What is strong about it

- Very smart idea for reducing annotation cost.
- Strong academic result for indoor semantic segmentation.
- The self-training loop is conceptually solid.
- Super-voxel expansion makes the first pseudo labels less hopeless than raw single points.
- Good fit for scenes with many repeated indoor categories.

### What is weak about it for us

- It is research code, not a production-ready module.
- The environment is old and likely painful to reproduce on a modern Windows setup.
- It solves semantic segmentation, not the full scan-to-BIM problem.
- It does not directly solve robust geometry fitting, topology, or IFC-quality output.
- It was validated on benchmark indoor datasets, not our exact real-world acquisition conditions.
- The repo does not provide a polished annotation UI for our own scans.

### My bottom-line review

As a **paper idea**, I like it.

As a **repo to directly plug into our pipeline**, I do **not** like it.

As a **source of ideas for a future weak-label training branch**, I think it is **worth studying**.

## Failure / success estimate for our pipeline

These percentages are **my engineering estimates**, not measured numbers.

I am defining "success" here as:

- we invest effort into OTOC
- and it gives a stable, useful improvement for our pipeline goals
- without derailing the project on environment and data issues

### If we try to integrate their repo directly now

- **Failure / non-useful outcome**: **85% to 95%**
- **Success**: **5% to 15%**

Why so high a failure risk:

- task mismatch
- old dependencies
- dataset mismatch
- point-wise vs segment-wise mismatch
- no ready annotation tool for our actual data

### If we only borrow the idea and adapt it to our pipeline

- **Failure / underwhelming result**: **40% to 60%**
- **Useful success**: **40% to 60%**

This is much better because we would keep:

- our current C# pipeline
- our current data contracts
- our current label priorities

and only add:

- weak annotation
- pseudo-label generation
- training experiments

### If we first build a tiny "click -> segment label expansion" tool

- **Failure**: **20% to 35%**
- **Useful success**: **65% to 80%**

This is the path I trust most right now.

## How to click on a point cloud

The repo itself does **not** give us a polished end-user annotation app for our own scenes.

So in practice, we would need to do one of these:

1. Use an existing point-cloud tool such as **CloudCompare** to pick points.
2. Build a small Open3D-based internal annotation viewer.
3. Reuse our pipeline outputs and click on **segments** instead of raw points.

### Practical easiest option: CloudCompare

CloudCompare supports:

- **Point picking**
- **Point list picking**

and its official manual says a picked point can expose:

- point index
- local/global coordinates
- normals
- RGB

That is enough for a first weak-label workflow.

### Suggested manual workflow for us

1. Open the scene in CloudCompare.
2. Run our current preprocessing/segmentation first if possible.
3. Click one point on each object or region we care about.
4. Record:
   - `scene_id`
   - `point_index`
   - `x,y,z`
   - `class_name`
   - optional `instance_id`
5. Expand that click to:
   - the containing region-growing segment, or
   - a super-voxel / local neighborhood
6. Save the expanded result as weak labels.

### Important warning about "one click"

In the paper, "one click" does **not** mean:

- click anywhere once and the whole scene is solved

It means:

- **one labeled point per object instance**

So if a room has:

- 4 walls
- 1 floor
- 1 ceiling
- 10 chairs
- 6 tables

then the annotation is still many clicks, just dramatically fewer than full point-wise labeling.

## What the code suggests about "clicking"

One especially important thing I found:

- parts of their released data prep simulate the one-click annotation from existing ground-truth datasets
- for example, the prep scripts effectively choose one segment/group representative from already-known labels

So the released code is better described as:

- **training/reproduction code for the paper**

not:

- **a ready annotation product for our raw point clouds**

## Can we make it work with our current pipeline later?

Yes, but I would do it in this order:

1. Keep the current pipeline as the main path.
2. Add a simple weak-annotation export/import format.
3. Build click-to-segment label expansion first.
4. Evaluate whether weak labels improve our Tier-A classifier.
5. Only after that, decide whether dense point-wise segmentation is worth the extra complexity.

## Final recommendation

My recommendation is:

- **Do not adopt the OTOC repo as-is**
- **Do study the paper and a few key scripts**
- **Do borrow the weak-labeling idea**
- **Do prototype a simple click-to-segment annotation workflow in our pipeline**

If we want one practical next step, the best one is:

`use our current segments as the unit of weak supervision instead of trying to reproduce their whole training stack`

That gives us the spirit of OTOC with far less risk.

## Sources

- Paper abstract and metadata: https://arxiv.org/abs/2104.02246
- CVPR 2021 paper PDF: https://openaccess.thecvf.com/content/CVPR2021/papers/Liu_One_Thing_One_Click_A_Self-Training_Approach_for_Weakly_Supervised_CVPR_2021_paper.pdf
- Repo root: https://github.com/liuzhengzhe/One-Thing-One-Click
- Repo root README: https://raw.githubusercontent.com/liuzhengzhe/One-Thing-One-Click/master/README.md
- CVPR 2021 version README: https://raw.githubusercontent.com/liuzhengzhe/One-Thing-One-Click/master/cvpr2021_version/README.md
- S3DIS README: https://raw.githubusercontent.com/liuzhengzhe/One-Thing-One-Click/master/s3dis/README.md
- ScanNet README: https://raw.githubusercontent.com/liuzhengzhe/One-Thing-One-Click/master/scannet/README.md
- CloudCompare point picking docs: https://www.cloudcompare.org/doc/wiki/index.php/Point_picking
- CloudCompare user manual PDF: https://www.cloudcompare.org/doc/qCC/CloudCompare%20v2.6.1%20-%20User%20manual.pdf

