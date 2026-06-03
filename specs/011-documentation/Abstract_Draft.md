# Abstract Draft

This project investigates a practical scan-to-BIM workflow for converting
indoor point-cloud scenes into reviewable semantic building information. The
work began from a broader objective that included both architectural elements
and HVAC-oriented interpretation. However, after literature review, comparative
method analysis, branch-based experimentation, and implementation validation,
the final delivered scope was refined toward a stronger and more defensible
architectural semantic-processing core. The implemented system is built around a
deterministic C# pipeline that performs point-cloud ingestion, density
reduction, scan-quality preflight checks, normal estimation, optional noise
filtering, region-growing segmentation, and segment-level feature extraction.
Semantic interpretation is then performed through a hybrid strategy that
combines explicit rule-based geometric reasoning with scene-level learned
predictions from RandLA-Net (Random Sampling and Local Feature Aggregation for
large-scale point clouds; Hu et al., 2020), which is a deep learning model for semantic
segmentation of large-scale point clouds. Rather than replacing geometric reasoning with a
black-box model, the workflow aggregates learned predictions back to segments
and evaluates them through confidence checks, geometric consistency, fallback
logic, and provenance-aware decision handling. This makes the system easier to
understand, verify, and inspect, instead of producing labels that cannot be
easily explained. In its final phase, the project also
introduced a desktop studio interface for scan import, local preview,
processing orchestration, artifact review, and export access, together with an
initial IFC handoff stage that generates `building.ifc` and `bim_handoff.json`
artifacts for selected high-confidence architectural elements. The resulting
system provides a coherent scan-to-BIM platform prototype that links geometric
processing, semantic interpretation, user-facing workflow interaction, and
early-stage BIM handoff within one traceable pipeline. The main contribution of
the project is therefore the design and implementation of a research-driven,
reviewable, and extensible workflow that transforms raw indoor point clouds
into structured architectural information suitable for further BIM-oriented
refinement and downstream integration.

## Keywords

Scan-to-BIM, point cloud segmentation, semantic classification, indoor point
clouds, building information modeling, IFC export, rule-based geometric
reasoning, hybrid semantic segmentation, RandLA-Net, BIMNet

