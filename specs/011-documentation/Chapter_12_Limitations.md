# 12. Limitations

## 12.1 Overview

Every meaningful engineering project operates under constraints, and this
project is no exception. The final system delivers a substantial and technically
coherent scan-processing and semantic interpretation workflow, but it does not
solve every dimension of the broader scan-to-BIM problem. Stating these limits
explicitly is important for two reasons. First, it ensures that the final report
remains accurate and academically credible. Second, it clarifies where the
strongest completed contribution ends and where future work must begin.

In this project, limitations emerge from several sources: scope refinement,
dataset and validation constraints, runtime and integration complexity, and the
difference between a strong research prototype and a fully productionized
industry-ready platform. None of these limitations erase the value of the work.
Instead, they define the boundary of what can be claimed responsibly from the
current branch and implementation state.

## 12.2 Scope Limitations

The most important limitation is scope. The project began from a broad
scan-to-BIM ambition that included architectural interpretation, HVAC/MEP
reasoning, and downstream BIM-oriented handoff thinking. Over time, the team
intentionally narrowed the delivered scope to the parts of the workflow that
could be made most coherent, explainable, and defensible within the available
project window.

As a result, the final branch is strongest in point-cloud preprocessing,
geometric segmentation, semantic interpretation, learned-evidence integration,
and reviewer-facing artifact generation. It is not strongest as a completed
end-to-end automatic BIM authoring product. This means the project should not be
presented as having fully finalized every originally imagined subsystem. It has
produced a strong architectural-semantic processing core, but not the entire
industrial scan-to-BIM lifecycle at equal maturity.

This limitation should be viewed as a boundary of delivery rather than a flaw in
the central contribution. The current implementation is meaningful precisely
because scope was narrowed in a disciplined way rather than left overly broad
and weakly validated.

## 12.3 HVAC and MEP Limitations

HVAC is the clearest example of a major limitation in the final delivered scope.
The project invested substantial effort in understanding HVAC-related literature,
MEP data scarcity, candidate logic, and possible geometric fitting directions.
The repository also retains traces of this effort in the semantic vocabulary,
threshold logic, planning documents, and broader architecture thinking.

However, the active final pipeline does not yet provide a fully validated,
end-to-end HVAC reconstruction and BIM-delivery workflow. In the current branch,
HVAC is better described as a researched and partially prepared extension path
than as a finished subsystem. While some HVAC-like candidate reasoning exists,
the project does not yet justify strong claims of completed automated pipe/duct
recognition, robust MEP semantic disambiguation, or production-ready MEP export.
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

This limitation is significant because HVAC was part of the project’s original
ambition and remains central to the broader scan-to-BIM vision. At the same
time, stating this clearly strengthens the report. It shows that the team
understood the difference between exploring a direction and fully delivering it.

## 12.4 BIM / IFC / Revit Productionization Limitations

A related limitation concerns downstream BIM handoff. The project architecture
and documentation show serious attention to export concepts, IFC-oriented
thinking, and future Revit-compatible workflows. Yet the most mature
implemented contribution in the current repository lies before full BIM
authoring: it lies in segmentation, semantic interpretation, fusion logic, and
reviewable processing artifacts.

This means that while the project can discuss BIM handoff as part of its
architectural direction, it should not imply that the active branch already
constitutes a fully productionized BIM generation solution. Full BIM export
requires more than semantic classification alone. It also requires stronger
geometric object finalization, schema-stable export validation, coordinate and
placement guarantees, downstream tool verification, and more extensive import
testing than the current branch can claim as a mature delivered capability.

Therefore, the project’s current contribution is more accurately framed as a
platform that prepares and interprets building geometry for future BIM-oriented
handoff rather than as a fully closed BIM authoring system.

## 12.5 Validation and Benchmarking Limitations

Another important limitation concerns validation breadth. The project has a real
testing and validation story, but it is not the same as a large-scale benchmark
campaign over a wide and statistically representative set of real-world
buildings. Much of the available evidence appears to come from representative
room-level testing, smoke runs, artifact inspection, branch-by-branch
refinement, and focused scenario reasoning.

This style of validation is entirely appropriate for a project prototype of this
type, especially one built under time and resource constraints. However, it does
limit the kinds of claims that should be made. The report can confidently claim
that the implemented workflow was tested, inspected, and iteratively improved.
It should not claim that the system has already been proven robust across a
large and diverse real-world deployment population.

This limitation is especially relevant for semantic generalization. Indoor
point-cloud conditions vary widely across lighting assumptions, clutter density,
occlusion, scan quality, room structure, and domain-specific object patterns.
Broader benchmarking would be required before claiming strong general
applicability at production scale.

## 12.6 Learned-Model Integration Limitations

Although the project made meaningful progress in integrating scene-level learned
evidence through RandLA, the learned path still introduces limitations that do
not apply to the purely deterministic geometric backbone.

First, learned inference depends on runtime environment alignment, worker
availability, model compatibility, and correct point-order mapping. Even when
the system includes safeguards for these issues, they remain sources of
operational complexity. Second, learned predictions are not inherently
self-justifying. They must be filtered through coverage, confidence, vote, and
geometry plausibility logic before they can be trusted. This means the learned
path is powerful, but also inherently conditional.

Third, the learned path remains vulnerable to dataset and model-scope mismatch.
A model trained under one semantic label space or spatial assumption may not
transfer perfectly to all point-cloud conditions encountered by the current
project. The final architecture reduces this risk through bounded integration
and fallback logic, but it cannot eliminate the underlying model limitation
entirely.

For these reasons, the learned integration should be described as a strong
experimental semantic layer rather than as a universally reliable automatic
truth source.

## 12.7 Segmentation and Semantic Ambiguity Limitations

The project also faces intrinsic limitations associated with indoor point-cloud
interpretation itself. Even with a strong geometric backbone, many architectural
and scene elements remain difficult to separate cleanly. Over-segmentation,
mixed-orientation surfaces, occlusions, fragmented finishes, window-adjacent
artifacts, and furniture interference all complicate semantic interpretation.

The final workflow addresses many of these issues more carefully than earlier
branches, especially through finish-surface reasoning, review states, and
window-specific logic. Nevertheless, these refinements do not eliminate the core
difficulty of the problem. Some semantic ambiguity remains unavoidable when scan
evidence is incomplete or structurally mixed.

This limitation is especially important because it reminds the reader that even
good engineering cannot fully remove the ambiguity inherent in indoor spatial
data. In some cases, preserving reviewable uncertainty is a more responsible
result than forcing a confident but potentially misleading final label.

## 12.8 Product and Interface Limitations

The current repository also has productization limitations. Although the system
contains a CLI runner and an API wrapper, it does not yet present a polished,
complete end-user application interface in the way a commercial or fully
finished platform would. This affects usability claims and should be addressed
carefully in the report.

The project can still discuss runtime surfaces, API behavior, and workflow
entry points, but it should not imply that the branch already contains a
complete user-facing software product with mature onboarding, visualization,
interaction, and deployment packaging. The current implementation is strongest
as an engineering workflow and platform prototype rather than as a finished
consumer-facing application.

This limitation matters especially for presentation and poster design, because
visuals should be chosen to represent the real strengths of the project, such as
pipeline artifacts and architecture flow, rather than implying a polished UI
layer that does not yet exist in the active branch.

## 12.9 Documentation Consistency and Evolution Limitations

Because the project evolved through multiple research and implementation phases,
another limitation is documentation consistency across time. Some repository
materials reflect earlier ambitions, methods, or architectural directions that
were later refined, replaced, or reduced in importance. This is natural in an
iterative research-driven project, but it means that not every historical note
should be treated as equally authoritative about the current final state.

This limitation is precisely why the final documentation phase is important. A
central task of the current branch is to distinguish between what was planned,
what was explored, and what is actually implemented. Without that clarification,
older documents could cause confusion about the active scope, especially in
areas such as HVAC, BIM export maturity, or earlier learned-model paths.

In this sense, the limitation is not that the team documented too much. Rather,
it is that a rich exploratory history must now be synthesized carefully to
produce a clean final narrative.

## 12.10 Resource and Time Limitations

Like most graduation projects, this work was shaped by non-technical limits as
well. Time, hardware, dataset access, and team bandwidth all influenced the
final depth of implementation. These limits are especially relevant in areas
that would otherwise require prolonged iterative tuning, larger-scale
benchmarking, or more extensive model/data preparation, such as HVAC completion
and fully mature BIM handoff.

The report should acknowledge these limits without using them as an excuse. The
more important point is that the team used the available resources to build the
strongest possible core contribution. Resource limits explain why some future
directions remain unfinished, but they do not undermine the significance of the
delivered work.

## 12.11 Why These Limitations Do Not Undermine the Core Contribution

It is important to emphasize that these limitations do not invalidate the
project’s main achievements. The final system still provides a meaningful,
research-driven, and technically grounded scan-processing and semantic-review
platform. Its geometric backbone is real, its semantic reasoning is substantial,
its learned integration is carefully bounded, and its artifacts support
inspection and explanation.

In fact, the willingness to state limitations clearly is part of what makes the
project stronger. It demonstrates that the team understands the boundaries of
its own implementation and is able to separate delivered engineering results
from aspirational or future-facing directions. For a graduation project, this is
often more valuable than exaggerated completeness claims.

## 12.12 Summary

In summary, the main limitations of the current project concern scope breadth,
HVAC completion, BIM productionization, validation scale, learned-model
dependencies, product-interface maturity, and the need to reconcile an evolving
documentation history into one final authoritative narrative.

These limitations define the boundary of the current implementation, but they do
not weaken its central contribution. The project remains a strong prototype
foundation for scan-to-BIM processing and semantic interpretation. Its limits
simply indicate where future work must continue if the broader original vision
is to be fully realized.

## 12.13 Final-Phase Addendum

Two clarifications are important so that the limitations chapter stays accurate.
First, the project is no longer limited to CLI and API surfaces only. A real
studio application interface now exists, but it should still be described as an
evolving product layer rather than a fully polished commercial-grade user
experience.

Second, downstream BIM handoff is no longer purely conceptual. An initial IFC
export path now exists and produces `bim_handoff.json` and `building.ifc`.
However, this does not remove the core limitation discussed in this chapter:
the current export is still an early handoff layer rather than a fully mature,
richly reconstructed, broad-coverage BIM authoring solution.
<span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)</span>.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
