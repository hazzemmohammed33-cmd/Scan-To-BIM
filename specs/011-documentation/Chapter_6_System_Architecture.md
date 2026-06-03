# 6. System Architecture

## 6.1 Architectural Overview

The final project architecture is best understood as a layered scan-processing
pipeline with a deterministic geometric core and a bounded learned-model
extension path. Rather than treating the system as a monolithic application, the
project was organized around clear responsibilities: point-cloud ingestion and
geometric processing in C#, optional learned semantic inference through a local
Python boundary, structured runtime orchestration through a command-line entry
point, and a lightweight API wrapper for job-style execution. This separation of
responsibilities is one of the most important architectural strengths of the
project because it supports traceability, fallback behavior, and future
extension without requiring the whole pipeline to be rewritten whenever one
experimental path changes.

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
interpret.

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

### 6.2.4 Python ML Boundary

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

### 6.2.5 Configuration and Artifact Layers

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
JSON summaries, and preflight or provenance reports. Architecturally, this means
the pipeline is designed for inspection and traceability, not only for silent
batch processing. In a project where explainability matters, this is a major
strength.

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

After preprocessing, the system computes normals and optionally applies DBSCAN
noise filtering. These stages transform the raw cloud from a simple set of
coordinates into a representation that supports geometry-aware reasoning.
Region-growing segmentation then groups points into coherent segment candidates,
and PCA feature extraction computes descriptors over those segments.

The final stage in the active flow is segment classification. Architecturally,
this stage is especially significant because it shows how deterministic and
learned processing coexist. The system can run in geometry-only mode,
model-oriented inspection mode, or integrated mode, where learned RandLA
evidence is exported, invoked at scene level, reattached to reduced-scene point
assignments, aggregated onto segments, checked for plausibility, and either
accepted or rejected in favor of deterministic fallback.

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
output files.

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
production BIM handoff, and more advanced user-facing interfaces are not fully
finalized in the active branch, the system is already organized in a way that
leaves room for these additions. Configuration layers, artifact schemas, and
modular stage boundaries all make future extension more practical than it would
be in a tightly coupled design.

## 6.7 Architectural Limitations

The architecture also has limitations, and these should be stated clearly.

The current system is strongest as a processing and semantic interpretation
platform rather than as a full end-user product. The presence of a CLI and a
lightweight API does not yet amount to a polished production interface. In
addition, while learned-model integration is architecturally well-bounded, it
still introduces environment complexity and runtime dependencies that require
careful configuration and validation.

Similarly, the architecture contains scaffolding and planning traces for HVAC,
IFC, and Revit-oriented workflows, but the active final branch is not yet a
fully completed end-to-end BIM authoring system. In other words, the
architecture is rich and forward-looking, but the strongest delivered path in
the current project remains the scan-processing, segmentation, semantic
classification, and review-artifact workflow.

## 6.8 Summary

In summary, the final system architecture combines a deterministic C# point
cloud-processing engine, a command-line orchestration layer, a lightweight API
surface, a bounded Python learned-model lane, and a strong artifact-oriented
review flow. This structure reflects the team’s broader project philosophy:
build a transparent and extensible processing foundation first, then integrate
more experimental semantic capabilities in a controlled and reviewable way.

This architectural balance is one of the project’s main strengths. It explains
how the system was able to evolve across multiple experimental branches without
losing coherence, and it provides the structural foundation for the final
implemented pipeline described in the next chapter.
