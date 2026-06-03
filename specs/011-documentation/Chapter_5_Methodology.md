# 5. Methodology

## 5.1 Overview

The methodology of this project was not limited to software implementation
alone. Instead, it combined literature-driven investigation, comparative method
selection, branch-based engineering iteration, stage-wise pipeline refinement,
and evidence-oriented validation. This combined approach was necessary because
the project addressed a complex scan-to-BIM problem that could not be solved
credibly by selecting a single technique and applying it without adaptation.

The final workflow therefore emerged through a research-and-engineering
methodology rather than through one isolated implementation decision. The team
first explored the problem domain broadly, then narrowed the solution through
comparison and experimentation, and finally concentrated development effort on
the parts of the system that could be implemented, validated, and documented
most effectively within the project’s practical constraints.

This chapter explains that methodology in four parts: the research methodology,
the engineering methodology, the architectural decision process, and the
validation methodology that guided refinement.

## 5.2 Research Methodology

The first methodological layer of the project was literature-driven exploration.
Before finalizing the implementation direction, the team conducted a structured
review of scan-to-BIM workflows, point-cloud processing strategies, deterministic
geometric methods, semantic segmentation models, weakly supervised alternatives,
and HVAC/MEP-oriented research. This review did not serve only as a formal
background section; it acted as a working knowledge base that directly informed
design choices throughout the project <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014;
Wang and Kim, 2019; Martens and Blankenbach, 2023; Hu et al., 2020;
Zbirovský and Nežerka, 2025)</span>.

The literature review was organized around functional questions rather than only
around paper summaries. The team investigated questions such as:

- how raw point clouds should be cleaned and reduced
- how segmentation should be structured
- whether semantic reasoning should be deterministic, learned, or hybrid
- how scene-level context affects classification quality
- how BIM-oriented workflows differ from pure semantic segmentation pipelines
- why HVAC/MEP tasks are harder than architectural surface interpretation

This question-driven structure helped convert the literature into an
implementation aid rather than a disconnected reading list. It also made it
possible to compare methods by role rather than by popularity. For example, one
paper could be useful for floor/ceiling band reasoning, another for wall
topology, another for learned semantic context, and another for future HVAC
thinking. This methodological flexibility strongly shaped the hybrid nature of
the final project.

## 5.3 Comparative Method Selection

Following the research phase, the project used a comparative methodology to
evaluate candidate approaches against practical implementation constraints. This
was necessary because the literature contains many methods that are strong in
theory but difficult to adopt directly under limited time, dataset, hardware,
and environment conditions.

The comparison process did not ask only which method was most advanced. Instead,
it asked which methods were most appropriate for the current project context.
Important factors included:

- compatibility with available point-cloud inputs
- ability to run in the local Windows environment
- fit with available hardware resources
- need for training data or manual labeling
- level of interpretability
- ease of integration into a staged pipeline
- suitability for architectural versus HVAC-oriented targets

This methodology explains why the final project did not adopt a single
literature method wholesale. Some deterministic methods were attractive because
they were interpretable and training-free. Some learned methods were attractive
because they offered stronger semantic context. Some HVAC-oriented ideas were
valuable conceptually but too difficult to validate fully within the project
window. The final architecture is therefore the outcome of comparative selection
rather than single-method commitment <span style="color:#4F81BD">(Martens and Blankenbach, 2023; Hu et al.,
2020; Zbirovský and Nežerka, 2025)</span>.

## 5.4 Engineering Methodology

Once the research and comparison phases established a direction, the project
shifted into a branch-based engineering methodology. This approach organized the
development process into focused implementation tracks, each addressing a
specific part of the overall workflow. Rather than building the entire system in
one unstructured code stream, the team used branch-specific feature work to
investigate and refine separate semantic and architectural ideas.

This method had several advantages. It allowed competing or evolving directions
to be explored without destabilizing the entire repository. It also created a
clear history of technical decision-making that can now be used in the final
documentation. Finally, it aligned well with the project’s iterative nature,
since branches could represent experimental stages such as early BIM-Net
handoff, dense semantic block reasoning, geometric rule classification, RandLA
integration, and later semantic refinements.

In practical terms, this methodology created a development record that is itself
part of the project evidence. The final report can reconstruct the journey from
branch-based implementation, which makes the process more transparent than if
all decisions had been mixed together in one continuous unstructured evolution.

## 5.5 Stage-Oriented Pipeline Construction

A core engineering methodology of the project was stage-oriented pipeline
construction. Rather than writing independent utilities and attempting to
connect them loosely afterward, the team built the system as a formal sequence
of stages with explicit data flow and reusable stage logic.

This methodology aligns strongly with the problem domain. Scan-to-BIM and
point-cloud interpretation are inherently sequential in practice: input data
must be read, cleaned, structurally analyzed, segmented, described, and only
then interpreted semantically. By constructing the system as a stage-oriented
pipeline, the project was able to preserve this logic directly in the software
architecture.

This approach also enabled modular testing and refinement. If an issue appeared
in semantic outputs, it could often be traced backward to segmentation, feature
quality, or learned evidence integration rather than being hidden inside a
monolithic routine. As a result, the methodology supported both better
engineering and better validation.

## 5.6 Deterministic-First with Bounded Learned Integration

Another major methodological principle was the decision to prioritize a
deterministic geometric backbone and then integrate learned semantics in a
bounded way. This principle did not emerge from ideology alone; it emerged from
the comparative review and from practical engineering constraints <span style="color:#4F81BD">(Hu et al.,
2020; Martens and Blankenbach, 2023; Zbirovský and Nežerka, 2025)</span>.

The team recognized that a fully model-driven workflow would be difficult to
control, validate, and explain under the available conditions. At the same time,
the literature clearly showed that learned semantic models can contribute
valuable scene-level information. The chosen methodology therefore did not
reject machine learning, but constrained it. Learned evidence was allowed to
augment the pipeline only where it could be integrated into explicit contracts,
validated against geometry, and rejected when it failed to meet quality
conditions.

This methodological choice explains many features of the final branch:

- the existence of a strong rule-based Tier-B path
- the emphasis on scene-level learned export rather than arbitrary model calls
- the use of aggregation and plausibility checks
- the importance of fallback behavior
- the emphasis on provenance and reviewability

In this sense, the final semantic workflow is not just a technical result; it is
also a direct consequence of the project’s methodological design.

## 5.7 Artifact-Oriented Development

The project also followed an artifact-oriented methodology. Intermediate and
final outputs were treated as important engineering evidence rather than as
temporary files. This was especially useful in a point-cloud workflow, where
correctness often cannot be judged from code execution alone.

By preserving filtered clouds, semantic XYZ outputs, classification summaries,
scene bundles, and structured provenance artifacts, the team was able to inspect
the pipeline at multiple levels. This supported debugging, semantic reasoning
refinement, learned-integration review, and later documentation work. It also
helped connect implementation decisions to visible evidence, which is especially
important in a project where spatial interpretation matters as much as numerical
output.

This methodology also improved the project’s communication quality. Because
artifacts were preserved, later documentation does not need to rely only on
verbal explanation; it can be supported with direct output evidence.

## 5.8 Iterative Semantic Refinement

A major part of the methodology was iterative refinement based on observed
behavior. The project did not assume that the first rule set, segmentation
strategy, or learned integration path would be sufficient. Instead, semantic
logic was refined repeatedly in response to observed output issues and branch-
specific goals.

This is particularly visible in categories such as finish surfaces, windows,
doors, mixed-orientation segments, and learned-vs-geometric disagreements.
Rather than treating misclassifications as isolated bugs, the project used them
as signals that the semantic reasoning model needed more structure. This led to
the introduction of more careful review states, context-aware recovery logic,
window-instance handling, and geometry plausibility gates.

This iterative approach is an important methodological strength because it
reflects real engineering adaptation. The team did not force the pipeline to fit
initial assumptions indefinitely. It allowed the behavior of the data and the
artifacts to reshape the classification logic over time.

## 5.9 Validation-Driven Adjustment

The methodology also included a validation-driven adjustment loop. The project
did not separate implementation and evaluation into isolated phases. Instead,
inspection of outputs, learned-path compatibility checks, runtime behavior, and
representative smoke runs repeatedly informed the next round of pipeline
refinement.

This means validation was not only a final reporting stage, but also an active
driver of development. If a geometric category appeared unstable, if a learned
path produced weak or implausible evidence, or if a scene bundle did not
support proper aggregation, these observations fed back into implementation
changes. In this way, the methodology linked testing and design tightly
together.

This is especially valuable in a project where many issues are not visible in
traditional scalar correctness checks alone. Spatial behavior, semantic
coherence, and artifact plausibility all required a methodology that responded
to observed outputs, not just compile-time correctness.

## 5.10 Scope Control as Methodology

One of the most important methodological choices in the project was scope
control. As the work progressed, the team had to decide which parts of the
broader scan-to-BIM vision could be implemented and defended well, and which
parts should remain future work. This was not a passive consequence of running
out of time; it was an active methodological decision.

In practice, scope control meant preferring a stronger delivered core over a
broader but weaker collection of claims. The project therefore concentrated on
what could be made coherent, namely preprocessing, segmentation, semantic
reasoning, learned-evidence fusion, and traceable outputs, while being more
cautious about claiming completed HVAC and downstream BIM-production behavior
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

This methodological discipline is a major reason the final report can remain
honest without sounding incomplete. The project’s scope was refined in a way
that preserved engineering value rather than merely reducing ambition.

## 5.11 Role of Documentation in the Methodology

Documentation itself was part of the methodology, not just a final reporting
task. Because the project evolved through multiple research directions and
branch-based refinements, keeping a record of assumptions, specifications,
comparisons, and architecture changes was necessary for maintaining coherence.

The repository’s specification packages, architecture notes, traceability
inventories, and literature syntheses show that the team repeatedly documented
not only what was built, but also why it was built and how it changed. This
matters because the final value of the project lies partly in the clarity of its
engineering journey. Without documentation, the sequence of semantic shifts from
BIM-Net-oriented exploration to geometric strengthening to RandLA scene-level
integration would be much harder to interpret <span style="color:#4F81BD">(Hu et al., 2020; Chen and Luo,
2026)</span>.

In this sense, documentation served as both memory and structure. It preserved
the reasoning needed to understand the current branch and made it possible to
convert a complex project history into a final coherent technical narrative.

## 5.12 Summary

In summary, the methodology of the project combined literature-driven inquiry,
comparative method selection, branch-based engineering iteration, stage-oriented
pipeline construction, deterministic-first semantic design, artifact-oriented
development, validation-driven refinement, and disciplined scope control. This
combination is one of the defining strengths of the project.

Rather than moving directly from an idea to a fixed implementation, the team
used an iterative and evidence-based methodology that allowed the project to
evolve while remaining coherent. The final result is therefore not just a set of
code modules, but the outcome of a structured process that connected research,
engineering, validation, and documentation into one continuous workflow.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) *A Review of Options for Storage and Access of Point Cloud Data in the Cloud*.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
