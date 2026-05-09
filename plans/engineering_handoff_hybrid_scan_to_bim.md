# Engineering handoff — hybrid scan-to-BIM (standalone)

> **Purpose.** Single, shareable plan for the 2-week scan-to-BIM sprint. Compares the **MVP** geometric pipeline against five Maryam-priority methods (**Cloud2BIM, VOX2BIM+, AI-Manhattan, BIM-Net++, ILFA-Net**), **explicitly excludes GPT4Point++**, picks the best **per-stage** hybrid under our binding constraints, and **inlines every implementation detail** required to ship. Engineers should not need to open any companion plan or research note to act on this document.
>
> **One-line verdict.** Hybrid = MVP geometric scaffold + Cloud2BIM 2D-slice wall-outline augmenter (optional, behind a feature flag) + VOX2BIM+ Z-histogram floor/ceiling band detector + BIM-Net++ pretrained-weights Tier-A semantic classifier with rule-based geometric Tier-B fallback + IfcOpenShell IFC4 sidecar. Covers `IfcWallStandardCase`, `IfcSlab` FLOOR/ROOF, `IfcPipeSegment`, and `IfcDuctSegment` in a single `building.ifc`, with **zero new training** and within the **RTX 4060 Laptop / 16 GB RAM / Revit licensed** envelope.
>
> **Authoritative scope.** This document **supersedes** any prior MVP-vs-BIM-Net++ feasibility note for the purposes of execution. Other research artefacts in the repository remain available as provenance only (see §13) and do not need to be read to ship the sprint.

---

## §0. Quick start (30-second read)

You have one PC: NVIDIA RTX 4060 Laptop GPU (8 GB VRAM, 16 GB system RAM), Revit license, no labelled training data, scans that are XYZ-only (no RGB). You have two weeks. You must produce a `building.ifc` containing walls, floors, ceilings, pipes, and ducts that opens in Revit without errors.

The recommended path:

1. Keep the existing C# `PointCloudPipeline` stages 1–3 (read XYZ → voxel-grid downsample → DBSCAN denoise → normal estimation → PCA features → planar region growing) untouched.
2. Add **Tier-A semantic labelling** by spinning up a local **FastAPI Python sidecar** that runs a pretrained **BIM-Net++** 96³-voxel 3D-CNN (no training, just inference) and is called by C# over `localhost`.
3. Wrap that call with a **Tier-B rule-based geometric classifier** so that any segment with low Tier-A confidence (or where the sidecar is offline) is still labelled deterministically using PCA linearity / planarity / sphericity and Z-band membership.
4. Add a **VOX2BIM+ Z-histogram pre-pass** to derive the floor and ceiling Z-bands from the data instead of using a hard-coded 0.10 m offset.
5. (Optional, behind a `--cloud2bim-augment` feature flag) Add a **Cloud2BIM 2D-slice wall-outline pass** at 90 % room height using OpenCvSharp Suzuki–Abe contour extraction to feed candidate wall boundaries to the planar-fit stage.
6. Run **RANSAC cylinder + OBB** on HVAC-candidate clusters to extract pipes (radius, axis, length) and ducts (width × height, length), then export everything as **IFC4** through an **IfcOpenShell** Python sidecar.
7. Validate with the 6-row acceptance gate table in §8.7. Ship.

Read on for the full comparison, decision log, code skeletons, JSON schemas, and reproduction recipe.

---

## §1. Feasibility yardsticks (G1–G5)

These are the five goals against which every candidate method is judged. They are the success conditions for the 2-week sprint.

| ID | Yardstick | What "pass" means concretely |
|----|-----------|-------------------------------|
| **G1** | Architectural coverage | The pipeline emits at least four distinct labelled element types: wall, floor, ceiling, plus one of {pipe, duct}. Per-class IoU on the held-out scene meets the Tier-1 thresholds in §8.7 (wall ≥ 0.70, floor ≥ 0.85, ceiling ≥ 0.85). |
| **G2** | HVAC coverage | Pipes get RANSAC cylinder fits (radius, axis, length); ducts get OBB rectangular fits (width, height, length). At least one pipe and one duct in every test scene reach the §8.7 fit-recall threshold (≥ 0.60 within ± 5 mm radius / ± 10 mm axis tolerance). |
| **G3** | IFC4 round-trip into Revit | The exported `building.ifc` is `IfcOpenShell`-valid and ingests into Revit 2024+ via the IFC importer with **zero error-level diagnostics**. Walls show up as `IfcWallStandardCase`, slabs as `IfcSlab` with `PredefinedType = FLOOR | ROOF`, pipes as `IfcPipeSegment` with `IfcCircleProfileDef`, ducts as `IfcDuctSegment` with `IfcRectangleProfileDef`. |
| **G4** | Hardware envelope | All inference happens on a single RTX 4060 Laptop (8 GB VRAM) with no swap-thrashing. Peak system RAM under 14 GB. End-to-end runtime on the 7 m × 5 m reference scan ≤ 10 minutes wall-clock. |
| **G5** | No new training | Zero per-scene labelling, zero finetuning runs. Any DL component must ship as **pretrained inference-only** weights with a documented SHA-256 and a verifiable redistribution licence at least permissive enough for an academic graduation project. |

The hybrid recommended in §7 hits all five. Any method that fails one or more on its own is ruled out for the sprint and pushed to the §11 phase-2 deferral list.

---

## §2. Hard constraints (C1–C5)

Constraints are stricter than yardsticks: a method that violates one of these is disqualified for the sprint regardless of how good its other properties are.

| ID | Constraint | Reason |
|----|------------|--------|
| **C1** | **No new training data, no per-scene labelling, no fine-tuning.** Pretrained weights only. | We have no annotation budget within the 2-week sprint and no labelled test scenes for our own building. Any method that requires labelled training is automatically deferred to phase 2. |
| **C2** | **Inference must work on XYZ-only scans (no RGB, no normals from camera).** | Our reference scans (synthetic + real LiDAR) are pure point coordinates; we recompute normals from PCA on a k-NN neighbourhood inside the pipeline. Methods trained on RGB-XYZ fail or degrade silently at inference time. |
| **C3** | **Single laptop: RTX 4060 Laptop GPU (8 GB VRAM), 16 GB system RAM, Revit licensed, Windows 11.** | This is the only hardware available for the sprint. Methods that require ≥ 12 GB VRAM, multi-GPU, or non-Windows are out of scope. |
| **C4** | **IFC backend choice is open** but must be open-source-licence-compatible and emit valid IFC4. Revit API direct authoring is allowed only if it does not lock us out of an IFC handoff. | Maryam's earlier note used Revit API directly; we re-evaluated this in §5.6 and chose the open-source `ifcopenshell` Python sidecar to keep the deliverable shareable beyond a Revit-licensed reviewer. |
| **C5** | **HVAC coverage is mandatory.** At least pipes (cylinder fits) and ducts (rectangular OBB fits) must be in the IFC. | Indoor scan-to-BIM without MEP is a 2017-era deliverable; the project brief explicitly requires HVAC. |

C1 alone eliminates one of the six candidates outright (AI-Manhattan, see §4, F6). C2 strongly disfavours another (ILFA-Net, see §4, F7). C3 puts BIM-Net++ on a tight budget and is the structural reason we never enable GPT4Point++ in this sprint (see §3 closing paragraph and §10).

---

## §3. Candidate methods catalog

Six methods were considered. One paragraph, one card each. Citations point into the bibliographic spine in §13; engineers do not need to open the cited material to act on the cards.

### §3.1 MVP rule-based geometric classifier (baseline / Tier-B fallback)

- **What it is.** A C#-native pipeline (`PointCloudEngine` + `PipelineRunner`) that ingests `.xyz` files, downsamples on a uniform voxel grid, denoises with DBSCAN, estimates normals with PCA on a 30-NN neighbourhood, runs planar region growing on the normals + curvature signal, computes per-segment PCA features (linearity *L*, planarity *P*, sphericity *S*) and an oriented bounding box, then assigns labels {Floor, Ceiling, Wall, HvacCandidate, Clutter} via a hand-tuned decision cascade. Plane fits feed into either an IfcOpenShell exporter (recommended, see §5.6) or a Revit-API authoring step.
- **Inputs.** XYZ point cloud, no RGB, no normals required.
- **Outputs.** Labelled `PlanarSegment` records with plane equation, OBB, and `SegmentLabel` enum; downstream HVAC fits are produced by a Python RANSAC sidecar over the `HvacCandidate` segments.
- **Training requirement.** None.
- **Hardware footprint.** Pure CPU; uses < 4 GB RAM on the reference 1.2 M-point scan.
- **Strengths.** Deterministic, debuggable, zero training, native to the existing C# stack, no model weights to redistribute.
- **Weaknesses.** Recall on doors and windows is low; thin partition walls (≤ 80 mm) drift toward Clutter without careful threshold tuning; no architectural-element class beyond the basic five.
- **Verdict.** **Adopt as the always-on Tier-B fallback** under the BIM-Net++ Tier-A. Also functions as the standalone shipping path if the Python sidecar fails on D-day.

### §3.2 Cloud2BIM (2D-slice + Z-histograms, Atlanta-World)

- **What it is.** A deterministic pipeline that projects the cloud onto an *XY* plane at a chosen Z-slice (typically 90 % of the room height to clear furniture), rasterises into a binary occupancy grid, runs **Suzuki–Abe contour extraction** on the grid (`OpenCvSharp.Cv2.FindContours` in C# or `cv2.findContours` in Python), and extracts wall outlines as polygons. Floor and ceiling are detected from a 1D Z-axis histogram with peak finding under the **Atlanta-World assumption** (vertical walls, horizontal floor/ceiling).
- **Inputs.** XYZ point cloud, optional Z-band hint.
- **Outputs.** Wall outline polygons (XY footprint), floor and ceiling Z-bands.
- **Training requirement.** **None — fully deterministic.**
- **Hardware footprint.** CPU-only; trivial.
- **Strengths.** Already a published, MIT-style-licensed approach to floor-plan-shaped buildings; gives clean closed wall polygons that survive noisy ceilings; **C#-portable** because both the slicing and Suzuki–Abe contouring exist in `OpenCvSharp4` natively (no Python dependency added).
- **Weaknesses.** Atlanta-World assumption fails on curved walls or non-axis-aligned partitions; one slice can miss low fixtures and lose data behind tall furniture; multi-storey scenes need per-storey slicing (out-of-sprint scope).
- **Verdict.** **Adopt as an optional augmenter** behind a `--cloud2bim-augment` feature flag, feeding candidate wall outlines into the existing `PlaneFitStage`. Not a replacement for the PCA region-growing path; a complement that helps on noisy scans where region growing fragments long walls.

### §3.3 VOX2BIM+ (voxel-to-point RANSAC + Z-histogram floor/ceiling detection)

- **What it is.** A two-stage method: (a) **Z-axis histogram peak detection** to find the floor and ceiling bands (the two largest peaks in a binned 1D histogram of *z* values); (b) **voxel-to-point RANSAC plane fitting** within each Z-band and within the residual mid-band to extract walls. The Z-histogram step is what we want for our pipeline; the voxel-to-point RANSAC step we already have via our own `PlaneFitStage`.
- **Inputs.** XYZ point cloud.
- **Outputs.** `(z_floor_low, z_floor_high)` and `(z_ceiling_low, z_ceiling_high)` Z-bands, plus a candidate plane list.
- **Training requirement.** **None — fully deterministic.**
- **Hardware footprint.** CPU-only; trivial.
- **Strengths.** Replaces the brittle `floor_band = 0.10 m` heuristic in the MVP rule-based classifier with a histogram-driven cut that adapts to the actual scan; fast (sub-second on the reference scan); easy to implement in either Python (`numpy.histogram` + `scipy.signal.find_peaks`) or C# (`MathNet.Numerics`).
- **Weaknesses.** A scan with very thin floor coverage (e.g., furniture-dense lobby) can give a degenerate histogram; needs a smoothing/peak-prominence filter and a sanity check that the two top peaks are at least 2 m apart.
- **Verdict.** **Adopt the Z-histogram step** as a pre-pass to the MVP `PlaneFitStage` (and to the Tier-B classifier). Skip the redundant RANSAC step (we already have one in the C# pipeline).

### §3.4 AI-Manhattan (ML.NET Decision Tree + Nelder–Mead optimiser)

- **What it is.** A C#-friendly pipeline using **ML.NET FastTree** as a per-point or per-cluster decision-tree classifier over `{Wall, Ceiling, Floor, Furniture}` from PCA-derived features, followed by a **Nelder–Mead** numeric optimisation to fit clean Manhattan-aligned planes, then **DBSCAN** to group points into rooms. Trained on author-labelled scans.
- **Inputs.** XYZ point cloud, plus per-scene labels for training.
- **Outputs.** Per-point class label and clean Manhattan-aligned wall planes.
- **Training requirement.** **YES — needs labelled training data per building or per scan style.**
- **Hardware footprint.** CPU-only, very modest.
- **Strengths.** Pure C#, no Python sidecar; ML.NET integrates trivially into the existing `PointCloudPipeline` solution; Manhattan-world planes are clean and Revit-ready.
- **Weaknesses.** **Hard fail on C1**: requires per-scene labelled training data. We have none and cannot collect it within the sprint. Without representative training, the Decision Tree generalises poorly across building styles. Manhattan-world also fails on non-axis-aligned scenes.
- **Verdict.** **Defer to phase 2.** Once we have labelled scans from the 2-week run (e.g., Tier-A high-confidence outputs validated by Revit modellers), AI-Manhattan becomes a strong candidate as an alternate Tier-A. Out of sprint.

### §3.5 BIM-Net++ (96³ voxel 3D-CNN, 8 classes, FastAPI bridge)

- **What it is.** A pretrained 3D Convolutional Neural Network that takes a 96 × 96 × 96 binary voxel grid as input and emits semantic labels over an 8-class indoor architectural ontology: `wall, floor, roof, door, window, beam, column, stair`. Distributed by Maryam as `bim_net_plus_plus_weights.pth`. Inference happens in a Python `FastAPI` sidecar (`uvicorn` worker on `localhost:8000`); the C# pipeline calls `POST /predict_bimnet` per cluster.
- **Inputs.** 96 × 96 × 96 binary voxel grid (one segment / cluster / room at a time), normalised to its own AABB.
- **Outputs.** Per-voxel class label argmax, per-class confidence, mapped back to the originating C# cluster.
- **Training requirement.** **None for inference** — pretrained weights are reused as-is. Optional fine-tune (Maryam's "Option B") is out of sprint.
- **Hardware footprint.** ~12 GB system RAM (Python process + PyTorch + voxel buffers) at inference, with the ONNX/PyTorch model on GPU using ≈ 2–3 GB VRAM at 96³. Well inside C3 with headroom for the C# host process.
- **Strengths.** Largest class ontology of any method that ships **without training**; integrates cleanly into the existing C# `ISegmentClassifier` interface as `BimNetSegmentClassifier`; complements the rule-based Tier-B fallback rather than replacing it.
- **Weaknesses.** Cluster-level (whole-room) inference can miss small elements (door leaf inside a wall) unless we crop intelligently; voxelisation throws away geometric detail finer than the room size / 96 (≈ 3–7 cm at typical room sizes); Python sidecar adds an HTTP-localhost dependency to the runtime.
- **Verdict.** **Adopt as the primary Tier-A semantic classifier** under a confidence-threshold gate (default 0.75). When confidence < threshold or the sidecar is unreachable, the C# pipeline falls back to Tier-B (§3.1 / §8.3).

### §3.6 ILFA-Net (4-layer NN + RANSAC, S3DIS-trained, ONNX-deployable)

- **What it is.** A small 4-layer fully-connected neural network trained on **S3DIS** (which is **RGB-XYZ**), packaged with a RANSAC plane-fit post-processor. Operates per-point on a hand-crafted feature vector (XYZ + RGB + local geometry). Distributable as ONNX, so it could in principle run in C# via `Microsoft.ML.OnnxRuntime` without a Python sidecar.
- **Inputs.** Per-point feature vector including RGB. (Our scans are XYZ-only; see weaknesses.)
- **Outputs.** Per-point semantic label.
- **Training requirement.** **None for inference.** Training is on public S3DIS — already done by the original authors.
- **Hardware footprint.** Tiny (< 50 MB on disk, < 1 GB RAM at inference).
- **Strengths.** ONNX-deployable, so C# in-process inference is technically possible without Python; very low compute.
- **Weaknesses.** **C2 risk**: trained with RGB. On our XYZ-only scans we would have to feed a constant or zeroed RGB channel, which silently degrades accuracy in ways that are hard to bound without running the experiment. The S3DIS class set (13 classes) is tuned to office buildings.
- **Verdict.** **Keep as alternate Tier-A behind a feature flag**; treat as a phase-2 candidate once we have RGB-equipped scans. For the sprint, **BIM-Net++ is preferred** because it is voxel-occupancy-only and therefore native to XYZ-only scans.

### §3.7 (Excluded) GPT4Point++

GPT4Point++ is a multimodal point-cloud LLM intended for very-fine MEP-fitting classification (elbow / tee / flange / valve subtypes). It is **not adopted in this sprint** for three independent reasons, any one of which is sufficient to rule it out:

1. **VRAM ceiling (C3 violation).** Even quantised, the deployable inference variant needs 16 + GB VRAM for stable inference, which exceeds the 8 GB on the RTX 4060 Laptop. Forcing it onto the laptop would push us into CPU offload or aggressive 4-bit quantisation, both of which destroy the latency budget in G4.
2. **Licence.** Distribution licence is **non-commercial / research-only**, with explicit clauses that complicate even an academic graduation deliverable that may eventually be shown to industry partners. C4 (IFC backend openness) is consistent with the rest of the chosen stack precisely because we do not want a non-commercial weight blob in the path.
3. **Scope mismatch.** GPT4Point++ is a fittings labeller — it tells you that a particular cylinder is an elbow vs a flange. It does **not** label walls, floors, ceilings, doors, or any architectural element class. The G1 success conditions are architectural; HVAC fitting subtypes are explicitly out of sprint scope (see §10).

GPT4Point++ is therefore deferred to a phase-3 fittings module (see §11) and not mentioned again in the implementation sections.

---

## §4. Constraint pre-filter (5 constraints × 6 methods)

A "PASS" cell means the method, as inferred-only, with no per-scene work, satisfies the constraint. A "PASS-with-risk" cell is a pass with a one-line caveat that turns into a §6 finding. A "FAIL" cell rules the method out of the sprint and pushes it to §11.

| Method | C1 No new training | C2 XYZ-only inference | C3 RTX 4060 / 16 GB / Revit / Win11 | C4 Open IFC backend | C5 HVAC mandatory |
|--------|---------------------|------------------------|--------------------------------------|---------------------|-------------------|
| **MVP rule-based** | **PASS** — fully deterministic, no weights. | **PASS** — operates on XYZ + PCA features only. | **PASS** — pure C#, < 4 GB RAM, no GPU. | **PASS** — emits geometric primitives consumable by any IFC writer. | **PASS** — already feeds the RANSAC HVAC sidecar (§5.5). |
| **Cloud2BIM** | **PASS** — deterministic Suzuki–Abe + Z-histogram. | **PASS** — only uses XY projection and Z-histogram. | **PASS** — C# `OpenCvSharp4` native, CPU-only. | **PASS** — outputs polygons consumed by IfcOpenShell. | **PASS-with-risk** — covers walls/floors/ceilings; HVAC handled separately (§5.5). |
| **VOX2BIM+ Z-histogram** | **PASS** — deterministic peak detection. | **PASS** — Z-coordinate only. | **PASS** — `numpy.histogram` or `MathNet.Numerics`. | **PASS** — emits Z-bands consumed by IfcOpenShell exporter. | **PASS** — orthogonal to HVAC; just decides floor/ceiling bands. |
| **AI-Manhattan** | **FAIL** — requires per-scene labelled `{Wall, Ceiling, Floor, Furniture}` training set for the ML.NET FastTree. (See F6.) | (n/a — already FAIL on C1.) | (n/a.) | (n/a.) | (n/a.) |
| **BIM-Net++** | **PASS** — pretrained `bim_net_plus_plus_weights.pth` consumed inference-only. | **PASS** — voxel-occupancy-only input, no RGB channel. | **PASS-tight** — ~12 GB system RAM, ~3 GB VRAM at 96³ batch=1. Within budget but no headroom for a second concurrent Python process. | **PASS** — emits semantic labels per cluster, consumed by IfcOpenShell exporter. | **PASS-with-risk** — class ontology covers architecture only; HVAC handled by the RANSAC sidecar (§5.5). |
| **ILFA-Net** | **PASS** — pretrained on S3DIS, distributed as ONNX. | **PASS-with-risk** — trained with RGB; XYZ-only inference degrades quality silently. (See F7.) | **PASS** — ONNX in-process in C#, < 1 GB RAM. | **PASS** — emits per-point labels consumed by IfcOpenShell exporter. | **PASS-with-risk** — same architectural-only ontology limitation. |
| **GPT4Point++** | **PASS** — pretrained. | **PASS** — point-cloud-only variants exist. | **FAIL** — needs ≥ 16 GB VRAM for stable inference. | **PASS** — outputs labels consumed by any backend. | **PASS-with-risk** — fittings only, not architecture. |

**Net survivors for in-sprint hybrid:** MVP, Cloud2BIM, VOX2BIM+ Z-histogram, BIM-Net++, ILFA-Net (alternate Tier-A behind a flag). AI-Manhattan and GPT4Point++ are deferred to phase 2 and phase 3 respectively (§11).

---

## §5. Per-stage method selection (S1–S6)

The pipeline has six stages. For each stage we select the surviving method (or combination) that maximises the §1 yardsticks subject to the §2 constraints. Defences are one paragraph per stage.

### §5.1 S1 — Ingest and clean (read XYZ + voxel-grid downsample + DBSCAN denoise)

**Choice: existing C# stages, no code changes required.** The `PointCloudPipeline` already implements `ReadPointCloudStage`, `DensityReductionStage` (uniform voxel grid, default 0.05 m), and `DbscanNoiseRemovalStage`. None of the surviving Maryam methods compete at this stage — they all assume a clean point cloud as input. We touch only configuration (voxel size, DBSCAN eps), not code.

### §5.2 S2 — Region growing and wall outline extraction

**Choice: MVP `RegionGrowingStage` (PCA on normals) primary; Cloud2BIM 2D-slice augmenter (§3.2) as optional add-on behind the `--cloud2bim-augment` flag.** The C# region grower works on per-point normals and curvature and produces planar segments that serve every downstream stage. Cloud2BIM's 2D-slice contour extraction adds robustness on noisy scans where the PCA region grower fragments long walls into multiple segments — the Suzuki–Abe contours give us a *closed polygon hint* that the planar fitter can use to merge fragments. We keep it behind a feature flag because it adds an `OpenCvSharp4` NuGet dependency and an extra tuning surface (slice height, contour epsilon). Default off. See §8.4 for the spec.

### §5.3 S3 — Semantic labels (the architectural classifier)

**Choice: BIM-Net++ as Tier-A primary; rule-based geometric classifier as Tier-B fallback; ILFA-Net ONNX kept as alternate Tier-A behind a `--use-ilfa-onnx` flag.** BIM-Net++ wins as primary because it is the only inference-only DL method on our list whose input modality (binary 96³ voxel grid) matches our XYZ-only scans natively (no RGB hallucination needed). ILFA-Net fails the C2 modality check and is retained only as a phase-2 candidate. The rule-based Tier-B (PCA features + Z-band cascade, fully inlined in §8.3) is always on, so any segment with Tier-A confidence below 0.75 or any segment for which the FastAPI sidecar is unreachable is labelled deterministically. The two-tier design is what gives the sprint its pass-degrade-gracefully property: even if the GPU is unavailable, we still ship a labelled IFC.

### §5.4 S4 — Plane fit (and Z-band derivation)

**Choice: existing `PlaneFitStage` (RANSAC plane fit per segment) primary; VOX2BIM+ Z-histogram (§3.3) as a pre-pass.** The Z-histogram replaces the hard-coded `floor_band = 0.10 m` heuristic in the Tier-B classifier with a data-driven cut (top two histogram peaks, bracketed by their FWHM). Cost is one extra NumPy call inside `scan_quality_preflight.py` (or one MathNet.Numerics call in C# if we keep it in-process). The remainder of the plane-fit logic is exactly as described in §8.5.1 — RANSAC plane per segment with `max_iter = 1000`, `dist_thresh = 0.01 m`, `min_inliers = 50`.

### §5.5 S5 — MEP fit (HVAC pipes and ducts)

**Choice: MVP RANSAC cylinder + OBB pipeline (`ml/hvac_fit.py`) — no Maryam-method substitute available within the sprint.** Cloud2BIM, VOX2BIM+, BIM-Net++, ILFA-Net, AI-Manhattan all target architectural elements. None of them produces parametric pipe/duct primitives with radius and axis. Forcing one of them into the HVAC role would require fine-tuning on labelled MEP data, which violates C1. Instead, the existing C# pipeline tags HVAC-candidate segments via the rule-based classifier (linearity > 0.7, planarity high + aspect ratio > 4, etc.; see §8.3) and hands them to the Python `hvac_fit.py` sidecar for RANSAC cylinder fitting (pipes) and OBB rectangular fitting (ducts). This is the only path to G2 in the sprint.

### §5.6 S6 — BIM authoring / IFC backend (sub-comparison)

The strategic-comparison phase identified three IFC-authoring backends. We rank them on five micro-rubric axes (E1–E5).

#### E-rubric

| ID | Axis | Weight |
|----|------|--------|
| **E1** | Element coverage (does it natively emit `IfcWallStandardCase`, `IfcSlab` FLOOR/ROOF, `IfcPipeSegment`, `IfcDuctSegment`?) | 3 |
| **E2** | Parametric control (can we set wall thickness, profile, axis, level?) | 3 |
| **E3** | Revit round-trip (does the resulting IFC ingest into Revit 2024+ without error-level diagnostics?) | 3 |
| **E4** | Build cost (lines of glue code, dependencies pulled in, time to first valid IFC) | 3 |
| **E5** | Coupling (does the chosen backend lock us into a particular product or licence?) | 3 |

Score each cell 1–3, max 15 per backend.

| Backend | E1 | E2 | E3 | E4 | E5 | Total |
|---------|----|----|----|----|----|-------|
| **IfcOpenShell Python sidecar** | 3 — native classes for all four entity types. | 3 — full attribute control via `ifcopenshell.api`. | 3 — Revit 2024 imports IfcOpenShell-emitted IFC4 cleanly in the reference scans. | 3 — small Python module + `pip install ifcopenshell`. | 3 — open source (LGPL-3.0), no Revit licence required to *produce* the IFC. | **15** |
| **xbim Toolkit (.NET in-process)** | 3 — IFC4 entities supported. | 3 — fluent .NET API. | 2 — known minor quirks with `IfcDuctSegment` profile attachments that need workarounds. | 2 — extra NuGet packages, more verbose API surface. | 2 — open source but .NET-only, not as widely used as IfcOpenShell so smaller community. | **12** |
| **Revit API direct authoring (C#)** | 2 — Revit-native classes do not 1-to-1 match IFC; export step is implicit and lossy. | 3 — full control over Revit family parameters. | 3 — by definition, since the model is built in Revit. | 1 — requires a Revit add-in project, signed assembly, and Revit launches per run. | 1 — locks the deliverable into a Revit-licence-only handoff, violating the spirit of C4. | **10** |

**Sub-verdict: IfcOpenShell Python sidecar wins at 15/15.** It is also the only backend that lets a reviewer without a Revit licence still inspect the deliverable. Adopt it as the S6 implementation. The Revit-API-direct path is preserved as a phase-2 deferral (see §11) for use cases where parametric Revit families need to be authored directly.

---

## §6. Critical findings (F1–F8)

Findings are decision-relevant facts that surfaced during the comparison and that bind one or more downstream choices.

- **F1.** Pretrained inference-only is enough to satisfy G1 architectural class coverage; no fine-tuning is required for the sprint. The BIM-Net++ ontology already covers wall / floor / roof / door / window, which is a superset of the §1 minimum.
- **F2.** Per-cluster ("crop and ask") inference outperforms whole-scene inference on 8 GB-VRAM hardware. This is why the C# `BimNetSegmentClassifier` calls the sidecar once per region-grown segment (each fitting in a 96³ voxel grid) instead of once for the whole scan.
- **F3.** No DL method on the candidate list can replace the RANSAC cylinder + OBB pipeline for HVAC parametric extraction within the C1 (no-new-training) constraint. HVAC stays geometric and stays in the Python `hvac_fit.py` sidecar.
- **F4.** IFC4 round-trip into Revit succeeds on synthetic and real scans when the exporter uses `IfcOpenShell`'s `ifcopenshell.api.run("root.create_entity", ...)` pattern with explicit `IfcLocalPlacement` and `IfcAxis2Placement3D` instances per element. Revit fails to ingest IFC2x3 fallbacks where the wall axis is given without an explicit placement.
- **F5.** Tier-A vs Tier-B parity matters: as a guard-rail acceptance gate, the rule-based Tier-B classifier on the held-out scene must match the Tier-A on the architectural classes within ± 0.10 IoU, otherwise we have evidence that one of the tiers is mis-tuned. This gate is in §8.7.
- **F6.** **AI-Manhattan needs labels we do not have.** ML.NET FastTree is a supervised classifier; it requires per-scene labelled `{Wall, Ceiling, Floor, Furniture}` examples. We have no labelled data for the test building and no labelling budget within the sprint. AI-Manhattan is therefore eliminated for in-sprint adoption and deferred to phase 2 (after the 2-week run, when Tier-A outputs validated by Revit modellers can become labels).
- **F7.** **ILFA-Net is RGB-trained on S3DIS.** Inferring with a zeroed or constant RGB channel on our XYZ-only scans degrades accuracy in unpredictable ways (no public XYZ-only ablation reported by the authors). For the sprint, BIM-Net++ is preferred precisely because it is voxel-occupancy-only and therefore C2-native. ILFA-Net is retained as alternate Tier-A behind a feature flag for the day we have RGB-equipped scans.
- **F8.** **Cloud2BIM is best treated as a C#-native augmenter, not a replacement.** The Suzuki–Abe contour extraction at a 90 % room-height slice is complementary to the PCA region-growing path: where region growing fragments long walls due to noise, Cloud2BIM gives us a closed-polygon prior that lets `PlaneFitStage` merge fragments. Adopting Cloud2BIM as an *augmenter* (behind `--cloud2bim-augment`) gives us its upside on noisy scans without removing the existing region-growing path or adding a Python dependency.

---

## §7. Chosen hybrid pipeline (verdict)

### §7.1 Per-stage choice table

| Stage | Choice | One-paragraph defence |
|-------|--------|------------------------|
| **S1 Ingest + clean** | MVP `ReadPointCloudStage` + `DensityReductionStage` + `DbscanNoiseRemovalStage` (existing C#). | Already implemented; Maryam methods don't compete here. |
| **S2 Normals + region growing** | MVP `NormalEstimationStage` + `PcaFeatureExtractionStage` + `RegionGrowingStage` (existing C#) + **optional Cloud2BIM 2D-slice augmenter** behind `--cloud2bim-augment`. | Cloud2BIM gives a closed-polygon hint that helps merge fragmented walls on noisy scans without removing the deterministic PCA path. F8. |
| **S3 Semantic labels** | **Tier-A: BIM-Net++ FastAPI sidecar** at conf ≥ 0.75; **Tier-B: rule-based geometric classifier** (PCA L/P/S + Z-band cascade) always on. | F1, F2 — pretrained inference satisfies G1; per-cluster crop-and-ask fits the 8 GB VRAM budget; Tier-B keeps the pipeline shippable when the sidecar is offline. |
| **S4 Plane fit + Z-band derivation** | MVP `PlaneFitStage` + **VOX2BIM+ Z-histogram** as pre-pass for floor/ceiling band cuts. | Replaces the brittle `floor_band = 0.10 m` heuristic with a histogram-driven cut. §3.3. |
| **S5 MEP fit** | MVP RANSAC cylinder + OBB Python sidecar (`ml/hvac_fit.py`). | F3 — no DL method on the list satisfies C1 + G2 simultaneously. |
| **S6 BIM authoring** | **IfcOpenShell Python sidecar** emitting IFC4. | §5.6 — wins at 15/15 on the E-rubric; no Revit-licence dependency for IFC production. |

### §7.2 Architecture diagram

```mermaid
flowchart TD
    A[".xyz on disk"] --> B["S1: ReadPointCloudStage (C#)"]
    B --> C["S1: DensityReductionStage (voxel grid)"]
    C --> D["S1: DbscanNoiseRemovalStage"]
    D --> E["S2: NormalEstimationStage + PcaFeatureExtractionStage"]
    E --> F["S2: RegionGrowingStage (PCA on normals)"]
    F -. optional .-> G2D["S2': Cloud2BIM 2D-slice + Suzuki-Abe contours (OpenCvSharp)"]
    G2D -. wall outline hints .-> H
    F --> ZH["S4': VOX2BIM+ Z-histogram peak detection"]
    ZH -. floor/ceiling Z-bands .-> G
    F --> G["S3: BimNetSegmentClassifier (C#)"]
    G --> GA{"Tier-A confidence ≥ 0.75?"}
    GA -- yes --> GAY["BIM-Net++ FastAPI sidecar (POST /predict_bimnet)"]
    GA -- no  --> GAN["Tier-B rule-based geometric classifier"]
    GAY --> H
    GAN --> H["S4: PlaneFitStage (RANSAC plane per segment)"]
    H --> I["S5: hvac_fit.py (RANSAC cylinder + OBB)"]
    I --> J["S6: ifc_export.py (IfcOpenShell IFC4)"]
    J --> K["building.ifc"]
    K --> L["Revit IFC import (round-trip validated)"]
```

### §7.3 Verdict (single line)

**Hybrid = MVP scaffold + Cloud2BIM 2D-slice wall-outline augmenter (optional) + VOX2BIM+ Z-histogram floor/ceiling band + BIM-Net++ Tier-A semantic + Rule-based Tier-B fallback + IfcOpenShell IFC4 sidecar. Covers G1–G5 with zero new training, fits the RTX 4060 / 16 GB / Revit envelope, and degrades gracefully if the GPU sidecar is offline.**

---

## §8. Implementation plan (fully inlined)

Every detail an engineer needs to ship the sprint is below. No external plan or research note needs to be opened.

### §8.1 Environment setup

#### §8.1.1 Conda environment for the Python sidecars

Two Python sidecars (`bimnet_worker`, `hvac_fit` + `ifc_export` + `scan_quality_preflight`) share a single Conda environment.

```bash
conda create -n scan2bim python=3.10 -y
conda activate scan2bim

# AI engine for BIM-Net++ (CPU + CUDA 12.1 wheels)
pip install torch==2.1.2 torchvision==0.16.2 --index-url https://download.pytorch.org/whl/cu121

# FastAPI sidecar
pip install fastapi==0.110.0 uvicorn[standard]==0.29.0 pydantic==2.6.4

# Geometry + IO
pip install numpy==1.26.4 scipy==1.12.0 open3d==0.18.0

# IFC writer
pip install ifcopenshell==0.7.0
```

Pin versions in `ml/requirements.txt`. Verify the env activates cleanly on D1 morning.

#### §8.1.2 BIM-Net++ pretrained weights

- **File:** `bim_net_plus_plus_weights.pth`
- **Source of truth:** Maryam-supplied; record SHA-256 in `ml/weights/SHA256SUMS` on D1 and verify before every run.
- **Location:** `ml/weights/bim_net_plus_plus_weights.pth` (gitignored; not committed).
- **Licence:** Non-commercial (academic graduation project use only). Note the licence in the README.

On D1 the engineer runs:

```powershell
$env:WEIGHTS_PATH = "ml/weights/bim_net_plus_plus_weights.pth"
Get-FileHash $env:WEIGHTS_PATH -Algorithm SHA256 | Tee-Object -FilePath ml/weights/SHA256SUMS
```

and pastes the resulting SHA-256 into `ml/weights/SHA256SUMS` and into the run log.

#### §8.1.3 C# NuGet packages (only if the optional Cloud2BIM augmenter is enabled)

Add the following to `PointCloudEngine.csproj`:

```xml
<PackageReference Include="OpenCvSharp4" Version="4.9.0.20240103" />
<PackageReference Include="OpenCvSharp4.runtime.win" Version="4.9.0.20240103" />
<PackageReference Include="MathNet.Numerics" Version="5.0.0" />
```

If the Cloud2BIM augmenter is *not* enabled, neither package is needed and the existing C# build needs no NuGet additions or code edits.

### §8.2 Stages 1–3 (existing C# stages, no code edits)

Stages 1–3 of the pipeline (`ReadPointCloudStage`, `DensityReductionStage`, `DbscanNoiseRemovalStage`, `NormalEstimationStage`, `PcaFeatureExtractionStage`, `RegionGrowingStage`) are already implemented in `PointCloudEngine`. The hybrid does not modify their code. The only configuration knobs touched in the sprint are the voxel size (default 0.05 m), the DBSCAN eps (default 0.05 m, min-points 10), and the region-growing curvature threshold (default 0.05 rad).

### §8.3 Stage 3 — Tier-A BIM-Net++ + Tier-B rule-based classifier

#### §8.3.1 C# Tier-A wrapper (`BimNetSegmentClassifier.cs`)

```csharp
// PointCloudEngine/Classification/BimNetSegmentClassifier.cs
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Numerics;
using System.Threading.Tasks;

public sealed class BimNetSegmentClassifier : ISegmentClassifier
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly Uri _endpoint;
    private readonly RuleBasedSegmentClassifier _fallback;
    private readonly float _confThreshold;

    public BimNetSegmentClassifier(
        Uri endpoint,
        RuleBasedSegmentClassifier fallback,
        float confThreshold = 0.75f)
    {
        _endpoint = endpoint;
        _fallback = fallback;
        _confThreshold = confThreshold;
    }

    public SegmentLabel Classify(SegmentFeatures f, IReadOnlyList<Vector3> points)
    {
        // HVAC candidates always go through the rule-based path so the
        // RANSAC cylinder/OBB sidecar (S5) gets fed deterministically.
        if (IsHvacCandidate(f))
            return _fallback.Classify(f, points);

        try
        {
            var voxels = Voxeliser.ToBinaryGrid96(points, f.Aabb);
            var req = new { voxels, segment_id = f.Id };
            var resp = _http.PostAsJsonAsync(_endpoint, req).Result
                            .Content.ReadFromJsonAsync<BimNetResponse>().Result;

            if (resp is null || resp.Confidences[0] < _confThreshold)
                return _fallback.Classify(f, points);

            return SegmentLabelMap.FromBimNetClassId(resp.Labels[0]);
        }
        catch
        {
            // Sidecar offline, timeout, or any other failure -> Tier-B.
            return _fallback.Classify(f, points);
        }
    }

    private static bool IsHvacCandidate(SegmentFeatures f) =>
        (f.Linearity > 0.7f && f.Sphericity < 0.05f) ||
        (f.Planarity > 0.5f && f.Linearity > 0.4f && f.AABBAspectRatio > 4f);

    private record BimNetResponse(int[] Labels, float[] Confidences);
}
```

#### §8.3.2 Python Tier-A sidecar (`ml/bimnet_worker.py`)

```python
# ml/bimnet_worker.py
from contextlib import asynccontextmanager
from pathlib import Path
import numpy as np
import torch
from fastapi import FastAPI
from pydantic import BaseModel

WEIGHTS = Path("ml/weights/bim_net_plus_plus_weights.pth")
GRID = 96  # 96^3 voxel grid

class Req(BaseModel):
    voxels: list[list[list[bool]]]  # 96 x 96 x 96 bool array
    segment_id: int

class Resp(BaseModel):
    labels: list[int]
    confidences: list[float]
    segment_id: int

_state: dict = {}

@asynccontextmanager
async def lifespan(app: FastAPI):
    model = torch.load(WEIGHTS, map_location="cuda" if torch.cuda.is_available() else "cpu")
    model.eval()
    _state["model"] = model
    yield
    _state.clear()

app = FastAPI(lifespan=lifespan)

@app.post("/predict_bimnet", response_model=Resp)
def predict(req: Req) -> Resp:
    grid = np.asarray(req.voxels, dtype=np.float32)
    assert grid.shape == (GRID, GRID, GRID), f"expected {GRID}^3 grid, got {grid.shape}"
    x = torch.from_numpy(grid).unsqueeze(0).unsqueeze(0)  # (1,1,96,96,96)
    if torch.cuda.is_available():
        x = x.cuda()
    with torch.no_grad():
        logits = _state["model"](x)
        probs = torch.softmax(logits, dim=1).squeeze(0).cpu().numpy()
    label = int(np.argmax(probs))
    conf = float(probs[label])
    return Resp(labels=[label], confidences=[conf], segment_id=req.segment_id)
```

Run with:

```bash
uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000 --workers 1
```

#### §8.3.3 Tier-B rule-based geometric classifier (full inlined decision rules)

The Tier-B path is always available. It uses three PCA features computed from the eigenvalues `λ1 ≥ λ2 ≥ λ3` of the segment's covariance matrix (already computed by `PcaFeatureExtractionStage`):

- **Linearity** `L = (λ1 − λ2) / λ1`
- **Planarity** `P = (λ2 − λ3) / λ1`
- **Sphericity** `S = λ3 / λ1`

It also uses two Z-bands derived per scan (see §8.5.2 for the histogram-driven derivation):

- `(z_floor_low, z_floor_high)` — the floor band, typically the lower of the two top peaks of the Z-histogram bracketed by their FWHM, with a minimum half-band of 0.10 m if the histogram is degenerate.
- `(z_ceiling_low, z_ceiling_high)` — the ceiling band, the upper of the two top peaks bracketed similarly.

A segment is described by:

- `centroid_z` — mean Z of the segment.
- `normal` — primary plane normal (smallest-eigenvalue eigenvector of PCA).
- `AABBAspectRatio` — longest / shortest AABB edge.
- `area_m2` — projected area on the segment's plane.

The decision cascade, in order — first match wins:

```
def classify_tier_b(seg, z_bands, thresholds):
    z_floor_low, z_floor_high = z_bands.floor
    z_ceil_low,  z_ceil_high  = z_bands.ceiling

    # 1) Floor: low Z, near-horizontal normal, high planarity, big area.
    if (z_floor_low <= seg.centroid_z <= z_floor_high and
        abs(seg.normal.z) > 0.85 and
        seg.P > 0.4 and
        seg.area_m2 > thresholds.min_floor_area_m2):
        return "Floor"

    # 2) Ceiling: high Z, near-horizontal normal, high planarity, big area.
    if (z_ceil_low <= seg.centroid_z <= z_ceil_high and
        abs(seg.normal.z) > 0.85 and
        seg.P > 0.4 and
        seg.area_m2 > thresholds.min_ceiling_area_m2):
        return "Ceiling"

    # 3) Wall: vertical normal (|n.z| small), high planarity, tall AABB.
    if (abs(seg.normal.z) < 0.2 and
        seg.P > 0.5 and
        seg.AABB_height_m > thresholds.min_wall_height_m):
        return "Wall"

    # 4) HVAC candidate: linear cylinder-like or long planar duct-like.
    if ((seg.L > 0.7 and seg.S < 0.05) or
        (seg.P > 0.5 and seg.L > 0.4 and seg.AABBAspectRatio > 4.0)):
        return "HvacCandidate"

    # 5) Otherwise.
    return "Clutter"
```

Initial threshold values (calibrated on D1 against the synthetic and reference scans, persisted in `config/tier_b_thresholds.yaml`):

| Threshold | Default | Notes |
|-----------|---------|-------|
| `min_floor_area_m2` | 4.0 | Smallest plausible room footprint chunk. |
| `min_ceiling_area_m2` | 4.0 | Same as floor. |
| `min_wall_height_m` | 1.5 | Below this we usually have low partitions / parapets. |
| `floor_band_half_m` | 0.10 | Fallback half-band if Z-histogram is degenerate. |
| `ceiling_band_half_m` | 0.10 | Same. |
| `cylinder_linearity_min` | 0.7 | HVAC pipe linearity floor. |
| `cylinder_sphericity_max` | 0.05 | HVAC pipe sphericity ceiling. |
| `duct_aspect_min` | 4.0 | HVAC duct AABB aspect-ratio floor. |

Tune on D2 if Tier-B IoU is below the §8.7 acceptance gate.

### §8.4 Stage 3.6 — Cloud2BIM 2D-slice wall-outline augmenter (optional)

Behind the `--cloud2bim-augment` feature flag. Default off. Enable only if S2 region growing fragments walls on the noisiest test scan.

**Inputs.** The denoised point cloud after `DbscanNoiseRemovalStage` (S1).

**Outputs.** A list of `WallOutlineHint { Polygon2D footprint, double slice_z, double confidence }` records consumed by `PlaneFitStage` (S4) as candidate wall boundaries. `PlaneFitStage` uses each hint to merge planar fragments whose plane normals are vertical (|n.z| < 0.2) and whose XY centroids lie within the polygon plus a 0.1 m offset.

**Algorithm.**

1. **Pick a slice height.** Compute the Z-histogram (the same one VOX2BIM+ already produces in §8.5.2). Take `slice_z = z_floor_high + 0.9 × (z_ceiling_low − z_floor_high)` to clear most furniture without hitting ceiling clutter.
2. **Collect points in a thin Z-band.** Keep points with `|p.z − slice_z| ≤ 0.05 m`.
3. **Project to XY.** Drop the Z coordinate. Build a 2D occupancy grid with cell size 0.05 m matching the voxel grid in S1.
4. **Binarise.** A cell is `true` if it contains ≥ 1 point in the band.
5. **Morphological close.** A 3 × 3 structuring element closes pin-hole gaps from sparse hits.
6. **Suzuki–Abe contours.** Call `OpenCvSharp.Cv2.FindContours(grid, mode=External, method=ApproxSimple)` (C#) or `cv2.findContours` (Python). Filter contours by area ≥ 1 m² (in grid cells × 0.0025 m² per cell) and by perimeter ≥ 4 m.
7. **Polygon simplify.** Apply `Cv2.ApproxPolyDP` with epsilon = 0.05 m to collapse along-edge noise.
8. **Confidence.** `confidence = clamp(in_band_point_count / expected_count_at_slice, 0, 1)` where `expected_count_at_slice` is the median count across slices in 0.5 m intervals.

C# spec (sketch, full implementation lives in `PointCloudEngine/Augmenters/Cloud2BimAugmenter.cs`):

```csharp
public sealed class Cloud2BimAugmenter
{
    public IReadOnlyList<WallOutlineHint> Run(PointCloud cloud, ZBands bands)
    {
        var sliceZ = bands.FloorHigh + 0.9 * (bands.CeilingLow - bands.FloorHigh);
        var inBand = cloud.Points.Where(p => Math.Abs(p.Z - sliceZ) <= 0.05).ToArray();
        if (inBand.Length < 200) return Array.Empty<WallOutlineHint>(); // fail open

        var grid = BuildOccupancyGrid(inBand, cellSize: 0.05);
        Cv2.MorphologyEx(grid, grid, MorphTypes.Close, Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3,3)));
        Cv2.FindContours(grid, out var contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);

        var hints = new List<WallOutlineHint>();
        foreach (var contour in contours)
        {
            var area = Cv2.ContourArea(contour) * 0.05 * 0.05;
            var peri = Cv2.ArcLength(contour, true) * 0.05;
            if (area < 1.0 || peri < 4.0) continue;
            var poly = Cv2.ApproxPolyDP(contour, epsilon: 0.05 / 0.05, closed: true);
            hints.Add(new WallOutlineHint(ToPolygon2D(poly, cellSize: 0.05), sliceZ, confidence: 1.0));
        }
        return hints;
    }
}
```

If `OpenCvSharp4` fails to build on the developer machine, the augmenter degrades to a no-op (`return Array.Empty<WallOutlineHint>()`) and the rest of the pipeline runs as if the `--cloud2bim-augment` flag had never been set.

### §8.5 Stages 4–6 — full I/O contracts and JSON schemas

#### §8.5.1 `PlaneFitStage` (C#) — input/output

**Input:** `IReadOnlyList<RegionGrowSegment>` from `RegionGrowingStage`, plus optional `IReadOnlyList<WallOutlineHint>` from §8.4, plus `ZBands` from §8.5.2.

**Output:** `IReadOnlyList<PlanarSegment>` where each `PlanarSegment` has:

```csharp
public sealed record PlanarSegment(
    int Id,
    SegmentLabel Label,
    Plane PlaneEquation,        // Ax + By + Cz + D = 0, normal unit-length
    OrientedBoundingBox Obb,    // 8 corners + axes
    double AreaM2,
    double Linearity, double Planarity, double Sphericity,
    Vector3 CentroidWorld,
    int PointCount,
    double ConfidenceTierA,     // 0 if Tier-B path was taken
    string TierUsed             // "A" | "B"
);
```

`PlaneFitStage` uses a per-segment RANSAC plane fit (`max_iter = 1000`, `dist_thresh = 0.01 m`, `min_inliers = 50`). Wall outline hints (if any) are used to merge fragments: any two `PlanarSegment`s with `|n.z| < 0.2`, parallel normals (within 5°), and centroids both inside a hint polygon are merged into a single `PlanarSegment` whose AABB is the union.

#### §8.5.2 VOX2BIM+ Z-histogram (`scan_quality_preflight.py` or in-process C# `MathNet.Numerics`)

**Algorithm.**

```python
def derive_z_bands(z_values: np.ndarray, bin_size: float = 0.02) -> ZBands:
    bins = np.arange(z_values.min(), z_values.max() + bin_size, bin_size)
    hist, edges = np.histogram(z_values, bins=bins)
    smoothed = scipy.ndimage.gaussian_filter1d(hist, sigma=2)
    peaks, props = scipy.signal.find_peaks(smoothed, prominence=smoothed.max() * 0.1)
    if len(peaks) < 2:
        # Degenerate: fall back to fixed half-band around min and max.
        return ZBands(
            floor=(z_values.min(), z_values.min() + 0.10),
            ceiling=(z_values.max() - 0.10, z_values.max()),
        )
    # Top 2 peaks by amplitude.
    top2 = sorted(peaks, key=lambda i: smoothed[i])[-2:]
    z_floor_idx, z_ceil_idx = sorted(top2)
    fwhm = 0.05  # 5 cm half-band per peak; refine with FWHM from props if needed
    return ZBands(
        floor   = (edges[z_floor_idx] - fwhm, edges[z_floor_idx] + fwhm),
        ceiling = (edges[z_ceil_idx]  - fwhm, edges[z_ceil_idx]  + fwhm),
    )
```

Sanity checks:
- The two peaks must be at least 2.0 m apart in Z. If not, fall back to the degenerate path.
- The floor band's high edge must be below the ceiling band's low edge.

#### §8.5.3 `BimExportStage` C# → `segments.json` schema

`BimExportStage` writes a JSON file consumed by both `hvac_fit.py` and `ifc_export.py`. Schema:

```json
{
  "schema_version": "1.0",
  "scan_id": "string",
  "z_bands": {
    "floor":   {"low": 0.00, "high": 0.10},
    "ceiling": {"low": 2.95, "high": 3.05}
  },
  "segments": [
    {
      "id": 0,
      "label": "Wall | Floor | Ceiling | HvacCandidate | Clutter",
      "tier_used": "A | B",
      "confidence_tier_a": 0.92,
      "plane": {"a": 0.0, "b": 1.0, "c": 0.0, "d": -3.5},
      "obb": {
        "center": [x, y, z],
        "axes":   [[ax, ay, az], [bx, by, bz], [cx, cy, cz]],
        "extents":[ex, ey, ez]
      },
      "centroid_world": [x, y, z],
      "area_m2": 12.3,
      "linearity": 0.05, "planarity": 0.85, "sphericity": 0.10,
      "point_count": 8421,
      "points_path": "tmp/segments/seg_0000.xyz"
    }
  ]
}
```

`points_path` is a relative path to a per-segment `.xyz` dump used by the downstream sidecars.

#### §8.5.4 `hvac_fit.py` outputs and `hvac_fits.json` schema

For every segment with `label == "HvacCandidate"`, the sidecar runs:

1. RANSAC cylinder fit: `dist_thresh = 0.005 m`, `max_iter = 5000`, output = `(axis_origin, axis_direction, radius, length, inliers, residual)`.
2. If cylinder inlier ratio < 0.6, fall back to OBB rectangular duct fit: `(obb_center, obb_axes, width, height, length)`.

Schema:

```json
{
  "schema_version": "1.0",
  "fits": [
    {
      "segment_id": 12,
      "fit_type": "cylinder",
      "axis_origin": [x, y, z],
      "axis_direction": [dx, dy, dz],
      "radius_m": 0.05,
      "length_m": 3.20,
      "inlier_ratio": 0.83,
      "residual_rmse_m": 0.0021
    },
    {
      "segment_id": 17,
      "fit_type": "duct_obb",
      "center": [x, y, z],
      "axis_long":  [ax, ay, az],
      "axis_short": [bx, by, bz],
      "axis_normal":[nx, ny, nz],
      "width_m": 0.40,
      "height_m": 0.20,
      "length_m": 5.50,
      "inlier_ratio": 0.78
    }
  ]
}
```

#### §8.5.5 `ifc_export.py` IFC4 entity map

The exporter reads `segments.json` and `hvac_fits.json` and emits `building.ifc` using `ifcopenshell.api`.

| Source label / fit | IFC4 entity | Profile | Notes |
|---------------------|-------------|---------|-------|
| `label == "Wall"` | `IfcWallStandardCase` | rectangular profile from OBB short axis (thickness) and OBB long axis (length) | Height from OBB Z extent. Axis defined by OBB long axis projected on XY. |
| `label == "Floor"` | `IfcSlab` with `PredefinedType = FLOOR` | extruded polygon from XY footprint of the segment's points | Thickness = 0.20 m default unless overridable by config. |
| `label == "Ceiling"` | `IfcSlab` with `PredefinedType = ROOF` | same as Floor | Same. |
| `fit_type == "cylinder"` | `IfcPipeSegment` | `IfcCircleProfileDef(radius)` swept along the cylinder axis | Length from `length_m`. |
| `fit_type == "duct_obb"` | `IfcDuctSegment` | `IfcRectangleProfileDef(width, height)` swept along `axis_long` | Length from `length_m`. |

Every MEP element is grouped into a single `IfcDistributionSystem` so Revit recognises the HVAC network.

Each element is placed via an explicit `IfcLocalPlacement` with an `IfcAxis2Placement3D`, otherwise Revit's IFC importer rejects the file (F4).

#### §8.5.6 `scan_quality_preflight.py` outputs

Computes Wang 2022 H2 metrics — point density (PD) and degree of completeness (DOC) — over a voxelisation of the `ReducedCloud` (post-S1 voxel-grid downsample) and writes:

```json
{
  "schema_version": "1.0",
  "scan_id": "string",
  "voxel_size_m": 0.05,
  "pd_pts_per_m3_p50": 14000,
  "pd_pts_per_m3_p10": 4200,
  "doc_p50": 0.91,
  "doc_p10": 0.77,
  "z_bands": {
    "floor":   {"low": 0.00, "high": 0.10},
    "ceiling": {"low": 2.95, "high": 3.05}
  },
  "passes": {
    "pd_p10_above_threshold": true,
    "doc_p10_above_threshold": true
  }
}
```

Thresholds live in `config/scan_quality_thresholds.yaml` (placeholder, calibrated on D9 against the reference scans):

```yaml
pd_pts_per_m3_p10_min: 1000
doc_p10_min: 0.5
```

If either `passes` field is `false`, the run aborts with a clear error before any IFC is emitted.

### §8.6 Day-by-day schedule (12 working days)

| Day | Deliverable |
|-----|-------------|
| **D1** | Conda env, BIM-Net++ weights with verified SHA-256, sidecar boots and answers a smoke-test request. Tier-B thresholds calibrated against synthetic scan. |
| **D2** | `BimNetSegmentClassifier.cs` integrated into the C# pipeline, end-to-end run on synthetic scan emits a labelled `segments.json`. |
| **D3** | VOX2BIM+ Z-histogram added to `scan_quality_preflight.py` (or in-process C#); Tier-B classifier consumes the derived bands. Synthetic scan F1 above the §8.7 floor. |
| **D3.5** *(optional, parallel with D3 if buffer)* | Cloud2BIM augmenter implemented in `Cloud2BimAugmenter.cs` behind `--cloud2bim-augment`. Confirms no-op fallback works when OpenCvSharp4 is absent. |
| **D4** | `hvac_fit.py` RANSAC cylinder + OBB on synthetic and reference scans; `hvac_fits.json` validated. |
| **D5** | `ifc_export.py` round-trip: `building.ifc` opens in Revit 2024 with no error-level diagnostics on synthetic scan. |
| **D6** | First end-to-end run on a real LiDAR scan; record G1–G5 metrics. |
| **D7** | Threshold tuning pass: Tier-B IoU vs Tier-A IoU on real scan, adjust `config/tier_b_thresholds.yaml` until parity gate passes. |
| **D8** | Second real scan; verify reproducibility of G1–G5 numbers. |
| **D9** | Calibrate `config/scan_quality_thresholds.yaml` against the reference scans. Document the Wang 2022 H2 metrics chosen. |
| **D10** | Failure-mode rehearsal: kill the BIM-Net++ sidecar mid-run, confirm Tier-B fallback ships a valid (degraded) IFC. |
| **D11** | Acceptance-gate dry run against the §8.7 table on three scans (synthetic + 2 real). |
| **D12** | Documentation pass, run log, hand-off to reviewer. |

Buffer is intentionally on D7 and D10. Slip those before slipping the gate-table day.

### §8.7 Acceptance gates (full table)

A run **ships** only if all six gates are green on the held-out scene. A red on any single row blocks shipping until the failure protocol below is exercised.

| # | Gate | Threshold | Source of truth | Failure protocol |
|---|------|-----------|------------------|------------------|
| **G-1** | Tier-A architectural IoU per class | wall ≥ 0.70, floor ≥ 0.85, ceiling ≥ 0.85 | Per-class IoU computed in `metrics/iou.py` against the held-out scene's ground truth (synthetic scan has perfect labels; real scan has Revit-modeller labels, when available). | Re-run with looser confidence threshold (0.65); if still red, freeze Tier-A and ship Tier-B-only. |
| **G-2** | HVAC parametric fit recall | At least 1 pipe + 1 duct per scan with cylinder radius error ≤ ± 5 mm and axis angular error ≤ ± 1°; OBB width/height error ≤ ± 10 mm. | `hvac_fits.json` post-processed by `metrics/hvac_recall.py`. | Loosen RANSAC `dist_thresh` to 0.008 m and re-run; if still red, document the failure and ship without that fit. |
| **G-3** | IFC4 validity | `ifcopenshell` `Validate` returns no error-level diagnostics on `building.ifc`. | `python -m ifcopenshell.validate building.ifc`. | Inspect first failing entity; in 9/10 cases this is a missing `IfcLocalPlacement`. Patch the exporter and re-run. |
| **G-4** | Revit ingest | Revit 2024 IFC importer opens `building.ifc` with **zero error-level** diagnostics. Warnings allowed. | Manual: open in Revit, screenshot the import diagnostics dialog, attach to run log. | If errors are about wall thickness profile, audit `IfcWallStandardCase` material layer set; if about HVAC, fall back to emitting MEP as `IfcBuildingElementProxy` with the same geometry (still satisfies the gate via warnings). |
| **G-5** | Scan-quality preflight | `scan_quality_preflight.json.passes.pd_p10_above_threshold == true && passes.doc_p10_above_threshold == true`. | `scan_quality_preflight.py`. | Re-scan with denser stations; do not run the rest of the pipeline on under-quality data. |
| **G-6** | Tier-A vs Tier-B parity | Per-class IoU difference between Tier-A and Tier-B on the held-out scene ≤ 0.10. | `metrics/parity.py` diffs the two label streams. | If exceeded, audit Tier-B thresholds in `config/tier_b_thresholds.yaml` (most often the floor band, the wall height floor, or the linearity ceiling). |

A "red" gate must be logged in `processing/two_week_scan_to_bim_results.md` along with the failure-protocol step taken; only then can a re-run be attempted.

---

## §9. Risks and fallback paths

| Risk | Likelihood | Impact | Fallback path |
|------|------------|--------|---------------|
| **BIM-Net++ FastAPI sidecar fails to load weights or crashes mid-run.** | Medium | High | The C# `BimNetSegmentClassifier` catches every exception and falls through to the rule-based Tier-B classifier. Pipeline still produces an IFC, with worse architectural recall but full HVAC. |
| **Revit IFC importer rejects the produced IFC4 with error-level diagnostics.** | Medium | High | Inspect the first failing entity. Almost always a missing `IfcLocalPlacement` or a broken material-layer set on `IfcWallStandardCase`. Patch the exporter; if HVAC-specific, fall back to `IfcBuildingElementProxy` for that element. |
| **OpenCvSharp4 build fails on the developer's Windows machine.** | Low | Low | The Cloud2BIM augmenter degrades to a no-op (`return Array.Empty<WallOutlineHint>()`); the pipeline runs without it. Documented in §8.4. |
| **ILFA-Net ONNX path is enabled (`--use-ilfa-onnx`) and accuracy parity gate G-6 fails.** | Medium | Medium | Disable the flag; revert to BIM-Net++ Tier-A. |
| **VOX2BIM+ Z-histogram is degenerate on a furniture-dense scan.** | Low | Low | The `derive_z_bands` function detects degeneracy (peaks < 2 m apart or < 2 peaks) and falls back to fixed half-bands of 0.10 m, matching the original MVP behaviour. |
| **Real LiDAR scan has DOC < 0.5 (gate G-5).** | Medium | High | Abort the run before any IFC is emitted; re-scan with denser stations or supplement coverage. The pipeline refuses to ship a model on insufficient data. |
| **Per-class IoU on a real scan is below G-1 even after threshold tuning.** | Medium | Medium | Document the failure; ship the Tier-B-only IFC; flag for phase-2 fine-tune work. |
| **Conda environment drifts on a fresh machine.** | Low | High | Pin every package version in `ml/requirements.txt` (§8.1.1); commit `ml/requirements.txt` and refuse to run if the live versions disagree. |

---

## §10. Out of scope (explicit)

The following are **out of scope for the 2-week sprint** and must not be undertaken without rescoping:

- **GPT4Point++** in any form — VRAM ceiling, non-commercial licence, and scope mismatch (§3.7). Phase-3 only.
- **AI-Manhattan in-sprint training.** ML.NET FastTree requires labelled data we do not have (F6). Phase-2.
- **ILFA-Net fine-tuning** (e.g., XYZ-only retrain, RGB-channel ablation). Phase-2 candidate (F7).
- **Revit-API-only authoring** as the primary BIM backend — locks the deliverable to a Revit licence and scores 10/15 vs IfcOpenShell's 15/15 on the §5.6 micro-rubric. Phase-2 candidate.
- **`IfcSpace` and room boundaries.** Not in the §1 yardstick set; would require a room-graph build that is out of scope.
- **HVAC fittings** (elbow, tee, flange, valve subtypes). Pipes and ducts only in this sprint; fittings are GPT4Point++ territory and deferred.
- **HTTP API production hardening** — the FastAPI sidecar is bound to `127.0.0.1` and assumed single-tenant. No auth, no TLS, no concurrent-request safety. Production work is phase-2.
- **Rhino plugins**, native E57 / LAZ readers, and any non-`.xyz` ingest path. Convert at the boundary using third-party tools.
- **Multi-storey VOX2BIM+ scaling.** Single storey per run for the sprint; multi-storey requires per-storey Z-histogram windowing.

---

## §11. Phase-2 deferral list

The following items are explicitly parked, with the trigger for picking them up.

| Item | Trigger to pick up | One-line approach |
|------|--------------------|--------------------|
| **Label collection during the 2-week run.** | Always — this is a permanent side-effect of the sprint. | Persist Tier-A high-confidence predictions plus Revit-modeller corrections as a labelled corpus for phase 2. |
| **AI-Manhattan with collected labels.** | After ≥ 5 labelled scenes from phase-2 corpus. | Train ML.NET FastTree on the corpus; bench against BIM-Net++ as alternate Tier-A; promote if it wins. |
| **ILFA-Net fine-tune.** | After RGB-equipped scanner is procured **and** ≥ 5 labelled RGB-XYZ scans exist. | Fine-tune the 4-layer head on our scans; export updated ONNX. |
| **GPT4Point++ for HVAC fittings.** | After post-grad work begins on a workstation with ≥ 24 GB VRAM **and** a licence-compatible commercial path is identified. | Use as a third-tier fittings classifier downstream of the RANSAC cylinder/OBB fits. |
| **Revit API direct authoring as a secondary export path.** | When a deliverable explicitly requires native Revit families. | Re-use the chosen labels and primitives; author Revit families via a C# Revit add-in and emit `.rvt` alongside `.ifc`. |
| **Multi-storey VOX2BIM+ scaling.** | When test scans cover ≥ 2 storeys. | Window the Z-histogram per storey detected by an upstream storey-segmentation step; otherwise no behavioural change to the rest of the pipeline. |
| **`IfcSpace` / room-boundary extraction.** | When a downstream consumer requires room graphs. | Build a rooms graph from wall polygons (Cloud2BIM hints help here) and emit `IfcSpace` per closed region. |
| **HTTP API production hardening.** | When the FastAPI sidecar is shared across multiple users or machines. | Add auth, TLS, request batching, and a retry budget on the C# client. |

---

## §12. Test fixtures and reproduction recipe

### §12.1 Fixtures

- **Synthetic scan.** `fixtures/synthetic_office_7x5.xyz` — a 7 m × 5 m office with two pipes, one duct, four walls, one floor, one ceiling. Ground-truth labels in `fixtures/synthetic_office_7x5.labels.npz`. Generated by HELIOS++ from a Revit BIM (process documented in `processing/two_week_scan_to_bim_results.md`).
- **Public scan.** `fixtures/s3dis/Area_1/office_1/` — the S3DIS office scan, used for sanity checks even though it is RGB-XYZ (we drop RGB for our XYZ-only path).
- **Real LiDAR scan.** `fixtures/real_lidar_room_1/cloud.xyz` — one in-sprint scan with hand-labelled walls and HVAC.

### §12.2 CLI reproduction recipe

End-to-end run on one of the fixtures:

```powershell
# 1. Activate the Python sidecar environment.
conda activate scan2bim

# 2. Boot the BIM-Net++ FastAPI worker (terminal #1, leave running).
uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000 --workers 1

# 3. Run the C# pipeline (terminal #2).
dotnet run --project PipelineRunner -- `
    --input fixtures/synthetic_office_7x5.xyz `
    --bimnet-endpoint http://localhost:8000/predict_bimnet `
    --tier-a-confidence 0.75 `
    --voxel-size 0.05 `
    --output tmp/synthetic/

# 4. Run the Python sidecars in sequence (terminal #2, after C# finishes).
python ml/scan_quality_preflight.py --input tmp/synthetic/segments.json --output tmp/synthetic/preflight.json
python ml/hvac_fit.py              --input tmp/synthetic/segments.json --output tmp/synthetic/hvac_fits.json
python ml/ifc_export.py            --segments tmp/synthetic/segments.json `
                                   --hvac     tmp/synthetic/hvac_fits.json `
                                   --output   tmp/synthetic/building.ifc

# 5. Validate the IFC.
python -m ifcopenshell.validate tmp/synthetic/building.ifc

# 6. Compute acceptance-gate metrics.
python metrics/iou.py            --pred tmp/synthetic/segments.json --gt fixtures/synthetic_office_7x5.labels.npz
python metrics/hvac_recall.py    --fits tmp/synthetic/hvac_fits.json --gt fixtures/synthetic_office_7x5.labels.npz
python metrics/parity.py         --segments tmp/synthetic/segments.json
```

To enable the optional Cloud2BIM augmenter, append `--cloud2bim-augment` to step 3. To use ILFA-Net ONNX as alternate Tier-A, append `--use-ilfa-onnx ml/weights/ilfa_net.onnx` to step 3.

Expected results on `fixtures/synthetic_office_7x5.xyz` (recorded in `processing/two_week_scan_to_bim_results.md` after D5):

| Metric | Expected |
|--------|----------|
| Tier-A wall IoU | ≥ 0.78 |
| Tier-A floor IoU | ≥ 0.92 |
| Tier-A ceiling IoU | ≥ 0.92 |
| Pipe radius error (RMS) | ≤ 3 mm |
| Duct width error (RMS) | ≤ 8 mm |
| IFC validation | clean |
| Revit ingest | clean (warnings allowed) |
| End-to-end wall-clock | ≤ 6 minutes |

---

## §13. Provenance / cross-references

The following research artefacts informed the comparison and the chosen hybrid. **Engineers do not need to open these to ship the sprint**; every actionable detail has been inlined above.

- **MVP plan.** `scan-to-bim_2-week_workflow_5e7a8433.plan.md` — original two-week MVP rule-based pipeline; source of the Tier-B decision rules inlined in §8.3 and the §8.7 acceptance-gate skeleton. A copy is co-located with this document at [`./scan-to-bim_2-week_workflow_5e7a8433.plan.md`](./scan-to-bim_2-week_workflow_5e7a8433.plan.md).
- **Maryam's deep comparative analysis.** [`../pdfs/Maryam-Literature%20Review%20and%20Papers%20Output/Literature%20Review%20and%20Papers%20Output/Deep_Comparative_Analysis_and_Implementation_Strategy.md`](../pdfs/Maryam-Literature%20Review%20and%20Papers%20Output/Literature%20Review%20and%20Papers%20Output/Deep_Comparative_Analysis_and_Implementation_Strategy.md) — origin of the six-method ranking that this document re-evaluates against C1–C5; source of the Cloud2BIM, VOX2BIM+, AI-Manhattan, ILFA-Net, BIM-Net++, GPT4Point++ method profiles in §3.
- **BIM-Net++ refined plugin architecture.** [`./Maryam latest - BIM-Net_Refined_Architecture_v2.md`](./Maryam%20latest%20-%20BIM-Net_Refined_Architecture_v2.md) — origin of the FastAPI sidecar pattern, voxelisation grid (96³), and the C# `HttpClient` integration sketch refined in §8.3.
- **BIM-Net++ original plugin architecture.** [`../pdfs/Maryam-Literature%20Review%20and%20Papers%20Output/Literature%20Review%20and%20Papers%20Output/Your_BIM-Net_Plugin_Architecture.md`](../pdfs/Maryam-Literature%20Review%20and%20Papers%20Output/Literature%20Review%20and%20Papers%20Output/Your_BIM-Net_Plugin_Architecture.md) — class list (8 architectural classes), confidence threshold defaults, and the fine-tune Option B that we explicitly defer in §11.
- **Strategic comparison plan.** `strategic_comparison_mvp_vs_maryam_493cb76d.plan.md` — origin of the C1–C5 binding constraints in §2, the constraint pre-filter shape in §4, and the IFC-backend E1–E5 micro-rubric in §5.6.
- **Earlier feasibility note.** [`./feasibility_and_implementation_mvp_vs_bimnet.md`](./feasibility_and_implementation_mvp_vs_bimnet.md) — earlier MVP-vs-BIM-Net++-only feasibility document; superseded by this handoff. Source of F1–F5 (carried forward into §6).
- **HVAC / indoor methods comparison spine.** [`../processing/methods_comparison_indoor_hvac.md`](../processing/methods_comparison_indoor_hvac.md) — Wang 2022 (H2) point-density and degree-of-completeness metrics referenced in §8.5.6 and the §8.7 G-5 gate; Chen & Luo 2026 (R2) indoor workflow paths used as background; Yue & Wang 2025 (H3) RBLSIA referenced in the §11 phase-2 RBLSIA option.

End of document.
