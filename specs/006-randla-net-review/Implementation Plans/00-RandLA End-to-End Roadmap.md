# 00 - RandLA End-to-End Roadmap

## Why This File Exists

This file is the high-level roadmap for the whole RandLA process, from first
offline validation to final pipeline integration.

Its purpose is to answer:

- what comes first
- what comes after that
- what must be finished before pipeline integration
- what is already done
- what is optional later

This is the simplest “big picture” map for the feature.

---

## The Big Idea

There are **two possible tracks**:

1. **Track A: Custom bridge path**
   - this is the path we chose
   - this is the path already implemented
   - this avoids the official upstream helper-module blocker

2. **Track B: Official upstream/helper path**
   - this is the optional future path
   - this is the path that may involve helper modules, C++ pieces, and a more
     Linux-like upstream workflow
   - this is **not required** for the current branch of work

For this project, the active roadmap is:

- **Track A first**
- **Track B only later if you decide to replace the custom bridge**

---

## One-Screen Diagram

```text
START
  |
  v
[Understand RandLA checkpoint + pipeline seam]
  |
  v
[Offline custom bridge]
  |
  +--> Phase 1: strict office_1.txt reader
  |
  +--> Phase 2: XYZRGB feature contract
  |
  +--> Phase 3: RandLA hierarchy builder
  |
  +--> Phase 4: offline TF1 checkpoint inference
  |
  +--> Phase 5: point-indexed scene packaging
  |
  +--> Multi-block extension: broader room coverage
  |
  v
[Worker integration]
  |
  +--> Phase 6: expose real backend in randla_worker.py
  |
  v
[Pipeline integration]
  |
  +--> RGB-backed C# scene export
  +--> C# request to worker
  +--> point predictions -> segment aggregation
  |
  v
[End-to-end validation]
  |
  +--> Phase 7: full learned path works through pipeline
  |
  v
[Hardening / defaults / tuning]
  |
  +--> T038: backend selection
  +--> T039: TF1 auto-launch env propagation
  +--> T040: strict vs evaluation thresholds
  +--> T041: fast / balanced / deep coverage presets
  +--> T042: additional-scene validation
  +--> T043: wording cleanup
  +--> T049: final rerun with chosen defaults
  |
  v
READY FOR NORMAL TEAM USE


Optional later branch:

[Replace custom bridge with closer-to-upstream path]
  |
  +--> official helper modules
  +--> possible C++ build requirements
  +--> possible Linux-first upstream setup
```

---

## The Same Roadmap By Stages

## Stage A - Understand The Problem First

This stage happens before implementation.

Goal:

- understand what the trained RandLA checkpoint expects
- understand what the current C# pipeline exports
- understand the mismatch between them

Main question:

- “Why can’t we just point the pipeline directly at the checkpoint?”

Answer:

- because the checkpoint expects more than plain XYZ
- it expects a very specific feature contract and hierarchy feed
- the current pipeline originally exported a geometry-only seam

Outcome:

- the project needs a bridge, not just a file rename

---

## Stage B - Offline Custom Bridge Proof

This is the first major block.

This is where RandLA is made to work **before** full pipeline integration.

This stage is the answer to:

- “Can the checkpoint work on our data at all?”

### Phase 1 - Strict `office_1.txt` Reader

Goal:

- freeze the room input contract

What it does:

- read `office_1.txt`
- require exact `x y z r g b`
- reject malformed rows
- produce a clean room tensor

Why it must come first:

- if the room contract is unstable, everything after it is untrustworthy

Status:

- completed

### Phase 2 - XYZRGB Feature Contract

Goal:

- prepare the exact per-point feature shape the checkpoint expects

What it does:

- preserve point identity
- convert RGB to normalized values
- emit stable `[x, y, z, r, g, b]`
- output `float32`

Why it comes after phase 1:

- you cannot build correct features from an unstable reader

Status:

- completed

### Phase 3 - RandLA Hierarchy Builder

Goal:

- build the true graph-style input structure RandLA needs

What it does:

- query block sampling
- kNN neighborhood indices
- subsampling hierarchy
- interpolation indices

Why it comes after phase 2:

- the hierarchy is built on top of the validated point/features contract

Status:

- completed

### Phase 4 - Offline TF1 Checkpoint Inference

Goal:

- prove the actual trained checkpoint runs on the custom-built feed

What it does:

- inspect the graph/checkpoint
- rebuild the required placeholder feed
- run one real forward pass

Why it comes after phase 3:

- no hierarchy feed means no true RandLA inference

Status:

- completed

### Phase 5 - Point-Indexed Scene Packaging

Goal:

- make the offline output usable by the pipeline seam

What it does:

- map predictions back to original point indices
- package them in the worker response shape

Why it comes after phase 4:

- first you need real predictions, then you can package them

Status:

- completed

### Multi-Block Extension

Goal:

- broaden room coverage beyond one local block

What it does:

- sample many blocks
- run inference across them
- merge overlapping predictions

Why it matters:

- single-block proof is enough for technical validation
- but broader coverage is much better for useful semantic results

Status:

- completed

---

## Stage C - Worker Integration

This is where the offline bridge becomes a real callable service seam.

This stage answers:

- “Can the pipeline call this through the worker contract?”

### Phase 6 - Real Backend In `randla_worker.py`

Goal:

- expose the learned backend through `POST /predict_randla`

What it does:

- keep the request/response contract
- call the custom TF1 bridge internally
- still allow a fallback backend

Why it comes after Stage B:

- the worker should wrap a proven learned path, not an unproven one

Status:

- completed

---

## Stage D - Pipeline Integration

This is where the learned worker is attached to the actual C# flow.

This stage answers:

- “Can the real pipeline export, call, receive, and use the predictions?”

Main pieces:

- RGB-backed scene export from C#
- worker request through the scene bundle
- point predictions returned
- point predictions aggregated back to segments
- fallback to Tier-B when learned evidence is rejected

Important note:

- this stage is not just “call the worker”
- it also includes identity preservation and segment aggregation

Status:

- completed

---

## Stage E - End-to-End Validation

This is where the full learned path is proven in one run.

This stage answers:

- “Does the whole chain work together?”

Chain:

```text
Input room
 -> C# reduction/export
 -> worker call
 -> RandLA prediction
 -> point-to-segment aggregation
 -> final segment classifications
```

Expected evidence:

- `scene.metadata.json` shows RGB-backed export
- worker health is ready
- point predictions are returned
- final segment output contains RandLA provenance

Status:

- completed

---

## Stage F - Hardening And Productionization

This is the post-validation track.

This stage answers:

- “Now that it works, how do we make it clean, repeatable, and usable?”

### T038 - Backend Selection Strategy

Decision:

- config-driven

Why:

- backend choice becomes visible and reproducible

Status:

- completed

### T039 - TF1 Auto-Launch Environment Propagation

Decision:

- config-driven

Why:

- auto-launched workers need the right TF1 env without manual shell steps

Status:

- completed

### T040 - Threshold Policy

Decision:

- two profiles:
  - strict
  - evaluation

Why:

- keep the normal quality gate
- still allow learned evaluation on rooms like `office_1`

Status:

- completed

### T041 - Coverage Tuning

Decision:

- preset-based:
  - `fast`
  - `balanced`
  - `deep`

Default:

- `balanced`

Why:

- best tradeoff between coverage and runtime

Status:

- completed

### T042 - Additional Scene Validation

Goal:

- prove the learned path on more than one validated scene shape

Status:

- completed

### T043 - Wording Cleanup

Goal:

- make the live docs match the real validated status

Status:

- completed

### T049 - Final End-to-End Rerun

Goal:

- rerun the whole system using the final selected defaults
- lock the final quickstart around that exact recommended run

Status:

- completed

---

## What Comes First, What Comes Last

If you want the shortest practical order, it is:

```text
1. Understand checkpoint and seam
2. Phase 1 reader
3. Phase 2 features
4. Phase 3 hierarchy
5. Phase 4 offline inference
6. Phase 5 packaging
7. Multi-block coverage
8. Phase 6 worker integration
9. RGB-backed C# export + pipeline aggregation
10. Phase 7 end-to-end validation
11. T038-T043 hardening
12. T049 final rerun
```

So:

- **first**: offline proof
- **middle**: worker and pipeline integration
- **last**: hardening and final rerun

---

## What Is Already Finished

Finished:

- offline custom bridge phases
- multi-block coverage extension
- worker integration
- RGB-backed scene export
- full pipeline validation
- backend/default/env hardening
- threshold policy
- coverage presets
- extra-scene validation
- wording cleanup

Still left:

- no required steps remain in the current custom bridge roadmap

---

## What Is Not Part Of This Current Roadmap

The following topic is **not** part of the current chosen implementation path:

- official upstream helper-module / C++ path
- Linux-first upstream reconstruction path

That is a separate future track only if you later decide:

- to replace the custom bridge
- or to move closer to the original upstream RandLA preprocessing/toolchain

So if you are asking:

- “Do I need to do C++ or Linux now?”

The answer is:

- **No**

---

## Recommended Next Move

The required roadmap is now complete for the current custom bridge path.

If you continue from here, the next move is no longer a required roadmap step.
It is one of these optional follow-up tracks:

1. broader validation on more real rooms
2. deeper result analysis and threshold tuning
3. future upstream/helper-module replacement work
