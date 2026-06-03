# 7. Final Implemented Pipeline

## 7.1 Overview of the Active Pipeline

The final implemented pipeline is the clearest expression of the project’s
delivered scope. While the broader project vision included additional ambitions
such as fuller HVAC handling and downstream BIM-authoring maturity, the active
pipeline in the current branch centers on a strong and reviewable sequence of
point-cloud processing, geometric analysis, segmentation, feature extraction,
and semantic interpretation. In practical terms, it is this staged workflow
that transforms raw indoor point-cloud data into structured intermediate and
final artifacts that can be inspected, compared, and extended.

The active runtime flow is assembled in the command-line runner and documented in
the canonical architecture references. It currently follows this order:

1. Point-cloud reading
2. Density reduction
3. Scan-quality preflight when classification is requested
4. Normal estimation
5. Optional DBSCAN noise filtering
6. Region-growing segmentation
7. PCA feature extraction
8. Segment classification through deterministic rules with optional learned
   RandLA evidence

This structure is important for two reasons. First, it reflects a disciplined
data-transformation sequence in which each stage produces information required
by later stages. Second, it demonstrates that the project’s main contribution is
not isolated classification logic, but a complete processing chain that moves
from raw scan input to reviewable semantic outputs.

This staged view is consistent with workflow-oriented scan-to-BIM literature,
which repeatedly frames the problem as a chained process rather than a single
prediction step <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019;
Zbirovský and Nežerka, 2025)</span>.

## 7.2 Stage 1: Point-Cloud Ingestion

The first stage of the active pipeline is point-cloud ingestion. At this stage,
the system reads the source point-cloud file and converts it into an internal
representation suitable for later processing. The current workflow is primarily
oriented around XYZ-style point-cloud input, which is consistent with the
project’s practical constraints and with the architectural decisions documented
earlier in the report.

In implementation terms, the active reader accepts `.xyz` and `.txt` ASCII
point files, while `.e57` is recognized as an intended exchange format but
remains a planned direct-reader extension rather than a completed deterministic
input path. This choice aligns with literature that distinguishes between
simple transparent text-based point formats and richer but more complex
exchange formats such as LAS/LAZ and E57 <span style="color:#4F81BD">(Khalsa, Pritchard and Veenendaal,
2022)</span>.

This ingestion stage is more important than it may appear. It defines the
foundation for the entire workflow by establishing the raw point set, metadata,
and coordinate handling on which every later geometric and semantic operation
depends. If the input is malformed, incomplete, or poorly normalized, every
subsequent stage inherits that weakness. For this reason, ingestion is not
treated as a trivial file-read operation, but as the formal entry point into the
pipeline.

Architecturally, this stage also reinforces one of the practical realities of
the project: the pipeline was designed to work from the data that the team could
actually process in the current environment, not from an idealized or
dataset-specific multimodal input structure. This is one reason why the final
workflow is more defensible: it is grounded in the actual form of point-cloud
data available to the project.

## 7.3 Stage 2: Density Reduction

Once the input cloud is loaded, the pipeline performs density reduction. The
purpose of this stage is to lower the computational burden of later geometric
and semantic processing while preserving the structural information required for
segmentation and classification. Raw point clouds can contain far more points
than are necessary for the level of geometric reasoning used in the current
workflow, and processing them naively would increase runtime, memory cost, and
noise sensitivity without proportionate benefit.

The implemented system supports a density-reduction strategy centered on voxel
or hybrid reduction. This is a practical engineering decision rather than a
cosmetic optimization. By reducing redundant spatial density early, the pipeline
creates a more manageable cloud for normal estimation, segmentation, and learned
scene export. The reduced cloud becomes one of the central data forms used by
subsequent stages.

This reflects the same practical tradeoff emphasized by recent deterministic
indoor pipelines, where voxel or hybrid representations are used to preserve
structure while reducing computational cost <span style="color:#4F81BD">(Martens and Blankenbach, 2023;
Zbirovský and Nežerka, 2025)</span>.

This stage also connects directly to the overall philosophy of the project.
Rather than treating point-count maximization as inherently beneficial, the
pipeline recognizes that meaningful geometric interpretation often requires a
balanced representation that preserves shape while avoiding unnecessary density.
That balance is particularly important when later stages depend on neighborhood
searches, PCA-based descriptors, or scene-level inference.

## 7.4 Stage 3: Scan-Quality Preflight

When semantic classification is requested, the active pipeline inserts a
scan-quality preflight stage after density reduction. This stage acts as a
quality-aware checkpoint before deeper interpretation proceeds. Its role is to
evaluate whether the reduced cloud meets the assumptions needed for later
classification and learned-model interaction.

The inclusion of preflight logic is one of the more mature aspects of the final
pipeline. Many experimental pipelines move directly from preprocessing to
segmentation and classification without an explicit quality gate. In contrast,
this project introduced a stage specifically concerned with runtime
trustworthiness. That design reflects an important lesson learned during the
project journey: semantic interpretation is only as meaningful as the quality of
the scan evidence being fed into it.

From a documentation perspective, this stage is valuable because it shows that
the project does not merely produce outputs, but also reasons about whether
those outputs should be trusted under current conditions. It supports a more
defensible workflow, especially when learned inference is involved.

## 7.5 Stage 4: Normal Estimation

After the reduced cloud has passed through the preprocessing and optional
preflight stage, the system computes local surface normals. This stage is
essential because many of the later geometric operations rely not only on point
positions, but on local surface orientation and curvature behavior.

The project estimates normals using local neighborhood structure, which allows
the pipeline to infer whether points belong to flat planes, vertical surfaces,
horizontal spans, corners, or more irregular residual geometry. This information
is foundational for region growing, feature extraction, and later semantic rule
evaluation. Without reliable normals, segmentation quality degrades and
higher-level interpretation becomes significantly less stable.

This stage also illustrates the project’s geometric-first identity. The
pipeline does not rush toward semantic labels before understanding the local
shape structure of the point cloud. Instead, it first enriches the cloud with
the geometric descriptors needed to make later processing more physically
grounded.

## 7.6 Stage 5: Optional DBSCAN Noise Filtering

The active pipeline includes an optional DBSCAN-based noise removal stage after
normal estimation. This stage is not mandatory for every run, which is why it
is treated as optional in the architecture. Its purpose is to remove isolated or
weakly supported noise points that may interfere with segmentation or later
semantic interpretation.

DBSCAN is well suited to this role because it can separate dense point
structures from sparse outliers without requiring a fixed number of clusters.
Within the context of this project, the goal is not generic clustering for its
own sake, but targeted cleanup of point sets that would otherwise create small
false fragments or destabilize geometric reasoning.
<span style="color:#4F81BD">(Szutor and Zichar, 2023)</span>.

The optional nature of this stage is also a sign of architectural caution. The
team recognized that not every point cloud benefits equally from the same level
of noise filtering, and overly aggressive cleanup can sometimes remove useful
detail. Therefore, the stage remains configurable rather than hard-enforced,
which supports more flexible experimentation across different scenes.

## 7.7 Stage 6: Region-Growing Segmentation

Region-growing segmentation is one of the most central stages in the final
pipeline. At this point, the system uses the geometric information accumulated
so far, especially point positions and estimated normals, to group points into
coherent segments that represent local surface structures. These segments become
the primary units of later deterministic classification and learned-evidence
aggregation.

This role of segmentation as the bridge between raw geometry and higher-level
reasoning is strongly aligned with region-growing literature for large point
clouds <span style="color:#4F81BD">(Ruan and Liu, 2022)</span>.

This stage is especially important because it defines the structural backbone of
the final project. The project does not classify each point independently in the
active semantic workflow. Instead, it uses segmentation to create geometrically
meaningful units that can be described, reasoned about, and reviewed more
effectively than raw per-point predictions alone. Even when learned evidence is
introduced later, it is ultimately mapped back onto this segment structure.

The emphasis on segmentation also reflects a broader engineering insight: in
indoor scan interpretation, object- or surface-level reasoning is often more
useful than isolated point labeling. Walls, ceilings, finish surfaces, window
regions, and candidate artifacts are better understood as structured geometric
regions than as unrelated point-wise outputs. Region growing therefore serves as
the bridge between low-level geometry and higher-level semantic reasoning.

## 7.8 Stage 7: PCA Feature Extraction

Once segments are formed, the pipeline computes segment-level PCA-derived
features. This feature-extraction stage transforms each segment from a purely
geometric cluster into a structured descriptive record. Such records contain the
information needed by the deterministic classification logic and also support
analysis, export, and debugging.

The importance of this stage lies in its role as the main semantic handoff
within the deterministic pipeline. Segment-level descriptors such as shape
behavior, extent, orientation tendencies, and derived geometric measurements
allow the rule-based classifier to distinguish between plausible floors,
ceilings, finish-like surfaces, clutter, review-required candidates, and other
semantic categories. In earlier and simpler workflows, one might attempt to
classify directly from raw segments. The final project instead formalizes the
segment description layer, which results in a clearer and more explainable
classification process.

This stage also contributes to documentation quality because it gives the team a
concrete point at which deterministic evidence becomes inspectable. Segment
feature rows can be exported, reviewed, and compared, making the classification
logic easier to justify in the final report.

## 7.9 Stage 8: Segment Classification

The final active stage of the implemented pipeline is segment classification.
Architecturally and conceptually, this is the most layered part of the workflow
because it combines deterministic reasoning, optional learned-model evidence,
fusion logic, and fallback behavior into a single semantic decision stage.

At its base, the stage always has access to deterministic rule-based
classification. This rule-based path uses scan-derived context and PCA-informed
segment properties to assign semantic labels or review states. The deterministic
classifier is not treated as a temporary backup; it is a core semantic component
of the pipeline and remains essential even when learned inference is enabled.

When the runtime conditions allow it, the stage can also attempt a learned
RandLA-based path. Importantly, the project does not call the learned model on
isolated segments as the final active strategy. Instead, it exports a reduced
scene bundle, invokes a local scene-level learned worker, and receives per-point
predictions for the reduced cloud. These predictions are then reattached to the
already existing segment assignments. In this way, the learned model contributes
scene-aware semantic evidence without replacing the segment structure that the
geometric pipeline already established.

This scene-level-to-segment-level pattern is consistent with the strengths of
RandLA-Net, which was designed for efficient large-scale point-wise semantic
segmentation rather than isolated per-segment prediction <span style="color:#4F81BD">(Hu et al., 2020)</span>.

The classification stage then evaluates whether learned evidence should be
accepted. Coverage, vote ratio, confidence, class mapping, and geometry
plausibility all matter. If learned evidence passes the configured checks, it
can influence the final segment label. If it fails, the stage falls back to the
deterministic result. This makes the pipeline both flexible and trustworthy:
learned evidence can improve interpretation, but only under explicit and
reviewable conditions.

## 7.10 Classification Modes

The implemented pipeline does not operate in only one semantic mode. Instead, it
supports multiple classification modes that reflect different purposes of use.

In geometry-only mode, the system performs deterministic segmentation and
rule-based semantic interpretation without attempting learned inference. This is
useful when the operator wants a stable local baseline, when the learned worker
is unavailable, or when the focus is on deterministic review behavior.

In model-oriented or learned inspection mode, the pipeline still performs the
geometric preparation needed to create a scene bundle, but it uses the learned
path primarily to inspect model behavior rather than to apply the full
deterministic-fallback semantics as final authority. This mode is valuable for
analysis and observation.

In integrated mode, the full intended semantic workflow is active: deterministic
geometry remains the backbone, learned RandLA evidence is imported at scene
level, mapped back onto segments, checked for plausibility, and either accepted
or rejected with explicit provenance. This integrated mode best represents the
current final semantic architecture of the project.

## 7.11 Output Artifacts of the Final Pipeline

The implemented pipeline does not end with an internal semantic decision. It
produces multiple reviewer-facing artifacts that reflect the state of the
workflow and make the results inspectable.

These outputs include reduced or filtered point-cloud views, semantic XYZ
artifacts, segment classification tables, scene bundles for learned inference,
preflight outputs, and structured runtime summaries. In learned-enabled runs,
the project also preserves provenance-oriented information such as label-source
status, confidence, learned evidence state, fallback reasons, and checkpoint
identity. This is a particularly strong aspect of the final implementation
because it ensures that the pipeline’s outputs can be examined and defended
rather than merely accepted.

From a project-quality perspective, artifact generation is one of the major
reasons the final pipeline is stronger than a simple prototype script. It
supports debugging, validation, documentation, and future extension in a way
that many narrower experimental pipelines do not.

## 7.12 What the Final Pipeline Delivers

It is important to state clearly what the final implemented pipeline delivers
today. The strongest delivered capability is a reviewable indoor point-cloud
processing workflow that reads raw scan data, prepares it geometrically,
segments it, computes descriptive features, and produces semantic
classification-oriented outputs using deterministic logic with optional
scene-level learned evidence.

This means the pipeline currently delivers meaningful architectural processing
and semantic interpretation support. It does not yet claim to deliver a fully
completed production BIM-authoring workflow or a fully validated end-to-end HVAC
reconstruction subsystem. Those ambitions remain part of the broader project
trajectory, but the current implemented pipeline’s value lies in the quality and
clarity of the processing chain it already provides.

This distinction matters because it allows the final report to describe the
system accurately. The project should not be presented merely as an idea with
future potential, because a substantial implemented pipeline already exists. At
the same time, it should not overstate unfinished parts of the workflow. The
most defensible position is that the project now delivers a strong processing
and semantic-review foundation for scan-to-BIM, with further BIM and HVAC
expansion left as structured future work.

## 7.13 Summary

The final implemented pipeline is a staged, geometry-centered workflow that
transforms raw indoor point-cloud input into structured semantic artifacts
through a sequence of preprocessing, geometric reasoning, segmentation, feature
extraction, and classification stages. Each stage contributes a necessary layer
of understanding, and together they form the practical core of the project.

What makes this pipeline especially valuable is not only the presence of
individual stages, but the way they work together. Deterministic geometry owns
the backbone of the workflow, learned evidence is integrated in a bounded and
reviewable manner, and the output artifacts preserve both semantic results and
their decision context. This makes the final implemented pipeline one of the
strongest and most defensible contributions of the entire project.

## 7.14 Final-Phase Addendum

The final phase of the project extended this pipeline beyond internal semantic
processing alone. The same workflow is now surfaced through a real desktop
studio interface for scan import, local preview, processing orchestration,
artifact review, and export-oriented interaction.

In addition, the pipeline now includes an initial IFC handoff path. This path
publishes `bim_handoff.json` metadata and a `building.ifc` artifact for
selected high-confidence architectural categories. It should be described as a
real delivered BIM handoff baseline, while still being presented honestly as an
initial v1 export layer rather than a fully mature BIM authoring solution.
<span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)</span>.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) *A Review of Options for Storage and Access of Point Cloud Data in the Cloud*.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Szutor, P. and Zichar, M. (2023) 'Fast Radius Outlier Filter Variant for Large Point Clouds', *Data*, 8(10), 149. doi: 10.3390/data8100149.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
