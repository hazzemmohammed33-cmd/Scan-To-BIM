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
Semantic interpretation is then performed through an explicit rule-based
classifier, with optional scene-level learned evidence integrated through a
bounded RandLA-assisted path. Rather than treating deep learning as an
uncontrolled end-to-end replacement for geometric reasoning, the project uses
learned predictions as supportive evidence subject to aggregation, plausibility
checks, fallback behavior, and provenance-aware output handling. The system
therefore emphasizes explainability, traceability, and reviewability in
addition to semantic output generation. The final result is not presented as a
fully productionized BIM authoring solution or a completed HVAC automation
pipeline. Instead, it is a research-driven platform prototype that establishes
a strong preprocessing, segmentation, and semantic-classification backbone
while preserving clear extension paths toward HVAC/MEP interpretation, broader
benchmarking, and downstream BIM handoff. This combination of implemented
engineering, disciplined scope refinement, and full process documentation forms
the main contribution of the project.

## Keywords

Scan-to-BIM, point cloud processing, semantic segmentation, geometric
classification, RandLA-Net, indoor scene understanding, building information
modeling, point-cloud pipeline
