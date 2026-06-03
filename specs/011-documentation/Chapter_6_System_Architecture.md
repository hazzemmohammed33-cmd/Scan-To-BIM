# 6. System Architecture

## 6.1 Architectural Overview

The final project architecture is best understood as a layered scan-processing
pipeline with a deterministic geometric core and a bounded learned-model
extension path. Rather than treating the system as a monolithic application, the
project was organized around clear responsibilities: point-cloud ingestion and
geometric processing in C#, optional learned semantic inference through a local
Python boundary, structured runtime orchestration through a command-line entry
point, a lightweight API wrapper for job-style execution, and a desktop studio
interface for operator-facing workflow control. This separation of
responsibilities is one of the most important architectural strengths of the
project because it supports traceability, fallback behavior, product-layer
growth, and future extension without requiring the whole pipeline to be
rewritten whenever one experimental path changes.

At a high level, the system starts from raw point-cloud input and passes it
through a sequence of processing stages: reading, density reduction, preflight
quality validation, normal estimation, optional noise filtering, region-growing
segmentation, segment-level feature extraction, and semantic classification.
Semantic classification itself is also architecturally layered. A deterministic
rule-based classifier provides baseline semantic interpretation and fallback,
while the learned path contributes optional scene-level evidence that is fused
back into the existing segment structure. This design allows the system to
benefit from learned semantic information without surrendering control of the
workflow to a model that may be unavailable, weakly aligned, or difficult to
interpret <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Hu et al.,
2020; Zbirovský and Nežerka, 2025)</span>.

The architecture therefore reflects three key project priorities. First, it
prioritizes deterministic ownership of the point-cloud pipeline. Second, it
isolates learned-model behavior behind explicit interfaces and artifacts. Third,
it preserves reviewer-facing outputs and provenance so that the final results
are inspectable rather than opaque. These priorities strongly influenced the
choice of modules, execution boundaries, and artifact contracts throughout the
repository.

## 6.2 Major Architectural Components

The repository is organized around a small number of major components, each of
which owns a distinct part of the workflow. Together, these components form the
practical implementation of the scan-to-BIM processing platform.

### 6.2.1 PointCloudEngine

`PointCloudEngine` is the core of the project. It contains the active
algorithmic implementation for point-cloud processing, segmentation, feature
extraction, classification, artifact writing, and pipeline orchestration. In
architectural terms, it is the domain and execution engine of the system. Most
of the technical logic that defines the project’s actual contribution lives
inside this module.

The internal structure of `PointCloudEngine` reflects the staged nature of the
pipeline. Processing logic is divided across focused subareas such as
`Filters`, `Normals`, `Segmentation`, `Features`, `Classification`, `IO`,
`Models`, and `Pipeline`. This organization is not merely cosmetic. It makes the
pipeline easier to reason about because each category aligns with a distinct
technical responsibility. For example, density reduction and denoising are
grouped under filtering logic, local geometric analysis is grouped under
normal-estimation and feature logic, semantic reasoning is grouped under
classification, and runtime-state movement between stages is handled under the
pipeline layer.

This module is also where the deterministic architectural identity of the
project is strongest. The active codebase contains explicit implementations for
filters, KD-tree neighborhood support, normal estimation, region-growing
segmentation, PCA-based segment descriptors, rule-based classification, and
learned-evidence fusion. In other words, `PointCloudEngine` is not a thin shell
around external tools. It is the actual engine that owns the majority of the
project’s logic.

### 6.2.2 PipelineRunner

`PipelineRunner` acts as the main command-line composition root for the current
workflow. If `PointCloudEngine` is the technical heart of the system, then
`PipelineRunner` is the primary runtime entry point that assembles the active
stages, loads configuration, initializes output paths, coordinates sidecar
availability checks, and executes the pipeline end-to-end.

Architecturally, this separation is important because it keeps the engine
independent of one particular interface surface. The core logic is not buried in
UI code or API-specific plumbing; instead, the runner composes the pipeline from
reusable stage objects. This means the same engine logic can be executed from
different orchestration surfaces without duplicating the full processing logic.

The active runner order visible in `Program.cs` also serves as the most direct
statement of the implemented system architecture. It confirms that the pipeline
currently executes as a staged flow rather than a collection of disconnected
utilities. It also exposes practical runtime concerns such as configuration
printing, sidecar probing, and structured run summaries, all of which support
debuggability and documentation quality.

### 6.2.3 PointCloudPipeline.Api

`PointCloudPipeline.Api` provides a lightweight API surface around the same core
pipeline logic. Its architectural role is not to redefine the engine, but to
wrap it in a job-oriented service interface. This layer exposes health endpoints
and authenticated job submission/status routes, while delegating real
processing work back to the same pipeline concepts used by the CLI flow.

The API layer demonstrates that the project is not limited to a one-off local
script. Even though it is not yet a full product frontend, it shows a movement
toward service-style execution. Jobs are queued, executed in the background, and
associated with output artifacts. Authentication and rate limiting are also
present, which indicates an architectural awareness of controlled access and
runtime safety even in this early API form.

From a documentation perspective, this component is useful because it helps
present the project as a platform rather than a single executable. It shows that
the underlying point-cloud engine can be surfaced through more than one
interface and that its outputs are intended to be consumed in a structured way.

### 6.2.4 Scan-to-BIM Studio Application Layer

The final project architecture also includes a user-facing studio layer built
from two coordinated components: `ScanToBim.Studio.Desktop` and
`ScanToBim.Studio.Ui`. The desktop project is a WPF/WebView2 host, while the UI
project is a React/TypeScript/Vite front end loaded into that host. Together,
they provide a practical operator surface over the same backend pipeline and
artifact ecosystem.

Architecturally, this layer does not replace the CLI or API. Instead, it sits
above them. The studio uses local XYZ preview for immediate visual interaction,
calls the API for processing jobs, polls job status, and loads generated
artifacts such as segmented previews, semantic outputs, and later export
artifacts. This makes the application layer a consumer of the platform rather
than a separate processing engine.

This addition is important because it changes how the final system should be
understood. The project is no longer only a backend workflow exposed through
developer-oriented surfaces. It also includes a real desktop application shell
for import, processing, review, mapping, and export-oriented interaction.
However, the studio should still be described accurately as an evolving product
layer: some views are fully connected to backend behavior, while others remain
boundary or mock-oriented screens for future deeper integration.

### 6.2.5 Python ML Boundary

The `ml/` area of the repository forms the project’s experimental and auxiliary
machine-learning boundary. Architecturally, this boundary is intentionally
separate from the deterministic C# engine. It contains training scripts,
learned-model experiments, conversion tools, validation scripts, worker logic,
and model-specific runtime support. This separation is one of the most
important design decisions in the repository because it keeps research-heavy,
environment-sensitive, or model-specific code from destabilizing the geometric
processing backbone.

This module boundary also reflects the actual development story of the project.
Learned models were explored, compared, integrated, and revised over time, but
they were never allowed to silently replace the rest of the system. By keeping
them in a separate lane, the architecture allows the team to experiment with
different semantic strategies while preserving the stability of the main
pipeline. In practice, this means the pipeline can still execute meaningful work
when a learned worker is unavailable, misconfigured, or underperforming.

The Python boundary therefore represents controlled experimentation rather than
architectural dependence. It is a supporting subsystem, not the owner of the
whole project.

### 6.2.6 Configuration and Artifact Layers

The architecture is also supported by two important cross-cutting layers:
configuration and artifacts.

The configuration layer includes runtime YAML files, rule thresholds, label
mappings, and export-related settings. This allows the team to tune behavior,
switch modes, and revise thresholds without rewriting the core pipeline logic.
It also makes the project easier to document because many important assumptions
are explicit in configuration rather than hidden in code.

The artifact layer is equally important. The system does not only compute
results internally; it emits multiple forms of reviewer-facing output such as
reduced clouds, semantic XYZ files, scene bundles, classification CSV files,
JSON summaries, preflight or provenance reports, and in the final phase an
initial BIM handoff package composed of `bim_handoff.json` and `building.ifc`.
Architecturally, this means the pipeline is designed for inspection and
traceability, not only for silent batch processing. In a project where
explainability matters, this is a major strength.

## 6.3 Active Runtime Flow

The active architecture is best explained through the runtime flow currently
assembled by the pipeline runner. This flow expresses how data moves through the
system and how the architectural pieces cooperate in practice.

The first stage is point-cloud ingestion, where a source file is read into the
system through the point-cloud I/O path. This is followed by density reduction,
which lowers computational cost and prepares a more manageable cloud for later
processing. When semantic processing is enabled, a scan-quality preflight stage
is inserted before deeper interpretation begins. This stage functions as a
quality gate and supports more disciplined learned-path usage.

In the active branch, this ingestion layer is intentionally conservative about
input representation. The deterministic reader currently accepts XYZ-style ASCII
point clouds, including `.xyz` and `.txt`, while treating `.e57` as a preferred
exchange format that is recognized but not yet wired for direct deterministic
reading. This architectural choice aligns with literature that distinguishes
between transparent lightweight point formats and richer exchange formats that
preserve more metadata and interoperability context <span style="color:#4F81BD">(Khalsa, Pritchard and
Veenendaal, 2022)</span>.

After preprocessing, the system computes normals and optionally applies DBSCAN
noise filtering. These stages transform the raw cloud from a simple set of
coordinates into a representation that supports geometry-aware reasoning.
Region-growing segmentation then groups points into coherent segment candidates,
and PCA feature extraction computes descriptors over those segments.

The next stage in the active flow is segment classification. Architecturally,
this stage is especially significant because it shows how deterministic and
learned processing coexist. The system can run in geometry-only mode,
model-oriented inspection mode, or integrated mode, where learned RandLA
evidence is exported, invoked at scene level, reattached to reduced-scene point
assignments, aggregated onto segments, checked for plausibility, and either
accepted or rejected in favor of deterministic fallback.

After semantic interpretation, the final architecture can also execute a BIM
handoff stage when the export mode includes IFC. This stage converts selected
high-confidence semantic segments into export candidates, writes a structured
handoff JSON artifact, and generates an IFC4 STEP model for the currently
supported architectural categories. In parallel, the API and studio layers can
surface these outputs back to the user for download or inspection.

This runtime arrangement is what turns the repository into a coherent pipeline
rather than a collection of experiments. Each stage consumes the output of the
previous stage, and the architecture ensures that the data contracts between
stages remain explicit.

## 6.4 Deterministic Core and Learned Boundary

One of the defining architectural ideas in the final project is the distinction
between the deterministic core and the learned boundary. This distinction
captures how the team resolved a major design tension: the desire to benefit
from learned semantic segmentation while preserving control, explainability, and
graceful degradation.

The deterministic core consists of the stages that remain inside the C# engine:
ingestion, preprocessing, geometric analysis, segmentation, feature extraction,
and rule-based semantic reasoning. These stages are owned entirely by the
project and run without depending on an external ML worker. As a result, they
provide a stable foundation for both execution and interpretation.

The learned boundary is treated differently. Learned inference is not allowed to
define the whole pipeline structure. Instead, it is invoked through a local
worker contract, supplied with a scene bundle, and then evaluated through
explicit acceptance criteria. This means the learned subsystem contributes
evidence rather than absolute authority. If the evidence is missing, weak, or
geometrically implausible, the deterministic system remains in control.

This boundary is central to the project’s credibility. It lets the report claim
that learned integration was implemented and explored in a technically serious
way, while also demonstrating that the architecture was not reduced to an
unverifiable model dependency.

## 6.5 Data and Artifact Flow

Another useful way to understand the system architecture is through data flow.
The project does not simply transform one point cloud into one final label file.
Instead, it produces a chain of intermediate and final artifacts that reflect
the state of the pipeline at multiple levels.

Raw input enters the system as a point-cloud file. After reduction and
preprocessing, the cloud may be written out again in filtered or reduced form.
Normal estimation and segmentation support the creation of semantic inspection
outputs, while feature extraction creates structured segment-level descriptors.
When learned inference is active, a scene bundle is exported as an explicit
intermediate artifact for the local worker. The worker response is then folded
back into the pipeline and ultimately represented in classification and semantic
output files. When BIM export is enabled, those semantic results also feed a
later handoff layer that emits `bim_handoff.json` and `building.ifc`, which can
then be served by the API and consumed by the studio interface.

This artifact-oriented architecture has two benefits. First, it improves
debuggability because the team can inspect the state of the pipeline at
different stages rather than guessing where errors occurred. Second, it
strengthens documentation and presentation quality because the pipeline naturally
produces evidence that can be shown in figures, reports, validation examples,
and reviewer-facing summaries.

## 6.6 Architectural Design Strengths

Several strengths emerge from the final architecture.

First, the architecture is modular. Major responsibilities are separated across
engine logic, runtime orchestration, API wrapping, ML experimentation, and
artifact generation. This makes the project easier to maintain and easier to
explain.

Second, the architecture is explainable. Deterministic stages and structured
artifacts make it possible to understand what the system is doing at each major
step, which is especially valuable in an academic project that must defend its
technical decisions.

Third, the architecture is resilient. Because learned inference is bounded and
fallback-aware, the pipeline can continue operating meaningfully even when the
model path fails or is disabled.

Fourth, the architecture is future-extensible. Although HVAC completion,
fuller BIM handoff maturity, and deeper product-layer refinement are not fully
finalized in the active branch, the system is already organized in a way that
leaves room for these additions. Configuration layers, artifact schemas,
modular stage boundaries, and the separation between engine, API, and studio
surfaces all make future extension more practical than it would be in a tightly
coupled design.

## 6.7 Architectural Limitations

The architecture also has limitations, and these should be stated clearly.

The current system is strongest as a processing and semantic interpretation
platform with an evolving application surface rather than as a fully finished
commercial product. The presence of a CLI, API, and desktop studio shows real
productization progress, but the interface layer is still maturing and some
screens remain workflow or mock boundaries rather than deeply integrated final
tools. In addition, while learned-model integration is architecturally
well-bounded, it still introduces environment complexity and runtime
dependencies that require careful configuration and validation.

Similarly, the architecture now includes a real initial IFC export path, but it
is not yet a fully completed end-to-end BIM authoring system. The IFC layer is
best understood as a first handoff implementation built on semantic segments,
not as the final stage of mature object reconstruction across every class. In
other words, the architecture is rich and forward-looking, and the strongest
delivered path in the current project remains the scan-processing,
segmentation, semantic classification, review-artifact workflow, studio
operation layer, and initial IFC handoff.

## 6.8 Summary

In summary, the final system architecture combines a deterministic C#
point-cloud-processing engine, a command-line orchestration layer, a
lightweight API surface, a desktop studio application layer, a bounded Python
learned-model lane, an initial IFC handoff stage, and a strong artifact-
oriented review flow. This structure reflects the teamâ€™s broader project
philosophy: build a transparent and extensible processing foundation first,
then integrate more experimental semantic capabilities, user-facing workflow
surfaces, and BIM handoff layers in a controlled and reviewable way.
review flow. This structure reflects the team’s broader project philosophy:
build a transparent and extensible processing foundation first, then integrate
more experimental semantic capabilities in a controlled and reviewable way.

This architectural balance is one of the project’s main strengths. It explains
how the system was able to evolve across multiple experimental branches without
losing coherence, and it provides the structural foundation for the final
implemented pipeline described in the next chapter.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) *A Review of Options for Storage and Access of Point Cloud Data in the Cloud*.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
