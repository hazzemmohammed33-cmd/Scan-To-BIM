# 13. Future Work

## 13.1 Overview

The current project delivers a strong scan-processing and semantic
interpretation foundation, but it also opens several important directions for
future development. These directions are not arbitrary add-ons. They emerge
naturally from the architecture, literature review, branch evolution, and
limitations discussed in the previous chapters. In other words, future work in
this project is not a generic wish list; it is the next logical engineering
roadmap implied by the current system.

The most meaningful future work can be grouped into five main directions:

1. HVAC and MEP completion
2. BIM/IFC/Revit productionization
3. broader testing and evaluation
4. stronger learned-model integration
5. a more mature user-facing product layer

Each of these directions extends a subsystem that is already visible in the
project, but not yet finalized to the level required for a more complete
scan-to-BIM platform.

## 13.2 HVAC and MEP Completion

The most significant future-work direction is the completion of the HVAC/MEP
path. This is the area where the gap between the original broad project vision
and the final implemented scope is most visible. The current repository already
contains valuable groundwork for this direction, including literature review,
semantic vocabulary traces, candidate-oriented reasoning, and architectural
thinking around how service elements might fit into the broader pipeline.

The next step is to transform that groundwork into a more mature engineering
path. This would involve at least four major tasks. First, the system would need
more reliable candidate generation for ducts, pipes, and related MEP structures
under realistic indoor scenes. Second, it would need stronger fitting and
validation logic to distinguish true service elements from false positives such
as wall strips, clutter fragments, or structural ambiguities. Third, it would
need benchmarkable validation data or carefully curated representative test
scenes to support more confident claims. Fourth, it would need downstream
artifact or export logic that treats HVAC as more than a semantic placeholder.
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

This future-work direction is especially important because it directly connects
to the original identity of the project. A future version that completes this
path would move the work much closer to a fuller scan-to-BIM solution rather
than a strong architectural interpretation platform alone.

## 13.3 BIM / IFC / Revit Productionization

Another major future direction is the productionization of downstream BIM
handoff. The current project already contains architectural awareness of export
concepts, handoff contracts, and BIM-facing intent. However, the strongest
implemented path in the current branch remains the semantic interpretation and
artifact-generation workflow rather than the final BIM-authoring stage.

Future work in this area should focus on moving from "BIM-ready semantic and
geometric evidence" toward "validated BIM object generation." This would require
several additional layers of engineering. Object-level geometry would need to be
stabilized beyond segment-level reasoning. Export contracts would need to be
fully aligned with the chosen downstream representation, whether IFC-centered,
Revit-centered, or a hybrid workflow. Placement, transformation, unit handling,
and provenance-to-object mapping would need to become more explicit and
consistent. Finally, repeated import validation in the target BIM environment
would be necessary to ensure that generated outputs behave reliably outside the
pipeline itself <span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)</span>.

This is one of the most practically valuable future directions because it would
translate the current platform from an interpretation engine into a stronger BIM
delivery tool. It would also make the project easier to demonstrate to both
technical and non-technical evaluators, since the outputs would become more
directly consumable in standard BIM workflows.

## 13.4 Larger-Scale Validation and Benchmarking

The current project already includes meaningful validation practices, but a
future version should strengthen them through broader and more systematic
evaluation. At present, validation is strongest at the level of representative
scenes, smoke runs, artifact inspection, and branch-driven refinement. This is
appropriate for the current development stage, but it leaves room for a more
formal benchmark strategy.

Future work should therefore include a larger evaluation set with more diverse
indoor conditions, room types, clutter levels, scan qualities, and semantic
challenges. Such a benchmark would support more reliable claims about
generalization and robustness. It would also help separate improvements that are
genuinely structural from improvements that are scene-specific.

In addition to broader scene coverage, future benchmarking should include more
formal reporting of stage-level and semantic performance. This could involve
quantitative summaries of segmentation stability, learned-point coverage,
fallback frequency, semantic agreement patterns, and category-specific precision
or recall for selected targets. The exact metric strategy should match the
project’s actual claims, but a stronger benchmark culture would significantly
increase the maturity of the platform.

## 13.5 Expanded Learned-Model Exploration

The current project already demonstrates one of the most important learned-model
directions: scene-level semantic evidence integrated into a deterministic
pipeline. Future work should expand this direction in a careful and research-led
way rather than abandoning the deterministic philosophy that made the current
system coherent.

One natural next step is to strengthen the current RandLA integration through
broader room validation, better default runtime selection, more stable
configuration behavior, and improved understanding of which categories benefit
most from learned authority. This would deepen the current learned path without
changing its architectural role.

Another possible direction is comparative learned-model experimentation.
Alternative semantic backbones or label-efficient strategies discussed in the
literature phase could be revisited under stricter conditions: not as purely
theoretical candidates, but as experimentally bounded modules evaluated against
the same artifact and plausibility framework used for RandLA. This would allow
the project to evolve its semantic layer while preserving its strong emphasis on
controlled integration and reviewability <span style="color:#4F81BD">(Hu et al., 2020; Noichl and Collins,
2024; Chen and Luo, 2026)</span>.

A third direction concerns better category specialization. For example, future
work could investigate whether some categories should remain largely geometric,
while others are better delegated to learned evidence under specific conditions.
This would move the pipeline closer to a role-aware hybrid semantic strategy,
where the learned model is used where it is strongest rather than treated as a
general-purpose replacement.

## 13.6 More Robust Segmentation and Structural Recovery

Although the current segmentation and structural reasoning path is already one
of the strengths of the project, it also remains an active opportunity for
future refinement. Indoor point clouds contain many difficult cases, including
mixed-orientation regions, fragmented finish surfaces, partial openings,
occlusions, and object-to-surface blending. Future work can therefore continue
improving the quality of the segment units on which the rest of the semantic
workflow depends.

Possible directions include stronger region-merging logic, richer
context-sensitive recovery, alternative segmentation boundary cues, and more
systematic handling of mixed surfaces before semantic classification begins.
Because segmentation quality has downstream impact on classification, learned
fusion, and future BIM object generation, improvements in this area would likely
benefit the entire pipeline at once.

This future direction is particularly valuable because it preserves the project’s
deterministic strengths while improving the quality of the data structures
presented to later semantic and BIM-oriented stages.

## 13.7 Enhanced Artifact and Reviewer Tooling

The current artifact-oriented architecture is already a major advantage, but
future work could turn it into an even more powerful reviewer workflow. At
present, the pipeline generates multiple useful artifacts, but their
interpretation still depends partly on developer familiarity with the project.

A future version could introduce stronger reviewer tooling around these outputs.
This might include richer semantic comparison views, more structured summaries
for learned-versus-geometric differences, clearer highlighting of degraded-mode
cases, and easier navigation of classification provenance. Such improvements
would not only benefit developers, but also make the project easier to validate,
demonstrate, and extend collaboratively.

This direction is especially aligned with the existing strengths of the system.
Because the pipeline already produces inspectable artifacts, future work does
not need to invent reviewer support from scratch; it only needs to build better
tools around the evidence the system already emits.

## 13.8 Productization and User Interface

Another valuable future-work direction is the introduction of a more mature
user-facing product layer. The current project includes meaningful runtime entry
points through the CLI and API, but it does not yet provide a polished
end-user-facing experience of the kind one would expect from a complete
platform. As a result, much of the system’s power remains most visible to
developers or technically comfortable users.

Future work in this area could involve building a dedicated interface for job
submission, pipeline configuration, artifact browsing, and semantic result
inspection. Such a layer would significantly improve usability and make the
project more compelling in applied or demonstration settings. It would also
clarify the distinction between the project as an engineering workflow and the
project as a usable platform.

This direction should be approached carefully, however. A future UI should not
be developed merely for appearance. It should be built around the actual
strengths of the current pipeline: stage-aware execution, artifact review,
semantic provenance, and meaningful user control over configuration and mode
selection.

## 13.9 Documentation and Knowledge Consolidation

Because the repository contains a rich history of evolving plans, branches,
research notes, and architecture directions, future work should also include
continued documentation consolidation. Even after the final report is completed,
there is value in preserving a cleaner long-term project knowledge base.

This could involve designating a smaller set of authoritative technical
documents, archiving obsolete or superseded exploratory notes more clearly, and
ensuring that future implementation changes update their associated architecture,
configuration, and artifact documentation together. Since one of the strengths
of the current project is traceability, preserving that strength over time is
itself a worthwhile future task.

## 13.10 Phased Roadmap for Future Work

To make the future-work section more actionable, the next development path can
be viewed in phases.

### Phase 1: Stabilization and Evaluation

- strengthen current validation across more rooms
- refine thresholds and defaults
- improve artifact review workflows
- document the final current pipeline more tightly

### Phase 2: Semantic and Structural Deepening

- strengthen segmentation recovery
- deepen learned-model comparisons
- improve category-specific semantic handling
- expand architectural object consistency

### Phase 3: HVAC and BIM Expansion

- complete HVAC candidate-to-object workflow
- validate fitting strategies
- implement stronger BIM/IFC/Revit object handoff
- test end-to-end downstream consumption

### Phase 4: Product Layer

- build a user-facing platform interface
- streamline operation and visualization
- package the system for broader non-developer use

This phased view is useful because it shows that the project already contains a
logical roadmap for continuation rather than an undefined set of possible next
steps.

## 13.11 Strategic Value of the Current Foundation

An important point in discussing future work is that the project already
contains the right kind of foundation for extension. The deterministic pipeline,
segment-based reasoning, learned-evidence boundary, and artifact-oriented
provenance structure all make future development more practical than it would be
in a more loosely organized codebase.

This means future work is not starting from zero. The geometric core already
exists. The semantic workflow already exists. The learned integration pattern
already exists. The project now needs strengthening, deepening, and
productionization rather than complete reinvention. That is one of the clearest
signs that the current branch achieved something substantial.

## 13.12 Summary

In summary, the most important future-work directions are HVAC completion, BIM
handoff productionization, broader validation, stronger learned semantic
experimentation, improved structural recovery, richer reviewer tooling, and a
more mature user-facing interface. These directions follow naturally from the
current project and are already partially anticipated by its architecture and
documentation.

The final system should therefore be seen not as a closed endpoint, but as a
strong and well-structured foundation for a more complete scan-to-BIM platform.
Its future work is credible precisely because the current implementation has
already established the core processing, semantic, and architectural patterns
needed for that next stage.

## 13.13 Final-Phase Addendum

Because the project now includes a studio application and an initial IFC export
path, the future-work discussion should be framed as refinement and deepening
rather than as greenfield creation in those areas.

For the product layer, future work should focus on maturing the existing studio
experience through stronger job management, richer artifact browsing, clearer
review flows, and tighter export feedback. For BIM handoff, future work should
focus on expanding beyond the current v1 export subset toward broader category
coverage, richer geometry reconstruction, stronger downstream import validation,
and deeper Revit-native authoring integration where appropriate.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Noichl, F. and Collins, F.C. (2024) 'Enhancing point cloud semantic segmentation in the data-scarce domain of industrial plants through synthetic data', *Computer-Aided Civil and Infrastructure Engineering*.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
