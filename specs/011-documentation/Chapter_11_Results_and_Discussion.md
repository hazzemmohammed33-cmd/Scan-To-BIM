# 11. Results and Discussion

## 11.1 Overview

The results of this project should be understood in relation to its final
implemented scope rather than only its earliest ambitions. The project began
with a broad scan-to-BIM vision that included architectural interpretation,
HVAC/MEP considerations, and downstream BIM-oriented handoff thinking.
Throughout development, however, the team progressively concentrated effort on
the parts of the workflow that could be made technically coherent, inspectable,
and defensible within the available time, data, and integration conditions.

As a result, the strongest final outcomes are not best described as a fully
completed automatic BIM generation product. Instead, the project’s main results
lie in the successful construction of a research-driven point-cloud processing
platform prototype with a deterministic geometric backbone, reviewable semantic
classification logic, scene-level learned evidence integration, and rich
artifact/provenance outputs. These are meaningful engineering results in their
own right, especially because they are documented through a clear architectural
and validation story rather than through isolated demo claims.

This chapter therefore discusses the results under four perspectives: what was
successfully implemented, what appears to have worked well, what remained
challenging, and what these outcomes mean for the final value of the project.

## 11.2 Main Implemented Outcomes

The first major result of the project is the existence of a coherent active
pipeline that transforms raw point-cloud input into segmented, feature-rich, and
semantically interpreted outputs. This is a significant outcome because the
final system is not a single classifier or visualization utility. It is an
end-to-end processing chain with clear stage boundaries, explicit configuration,
runtime summaries, and multiple reviewer-facing artifacts.

A second major result is the strength of the deterministic geometric backbone.
The project successfully established a C#-owned processing flow that includes
point-cloud ingestion, density reduction, scan-quality preflight, normal
estimation, optional noise filtering, region-growing segmentation, PCA feature
extraction, and rule-based semantic reasoning. This backbone gives the system a
stable identity even in the absence of learned inference, and it is one of the
key reasons the project remains technically defensible despite scope changes
<span style="color:#4F81BD">(Ruan and Liu, 2022; Martens and Blankenbach, 2023; Chen and Luo, 2026)</span>.

A third major result is the semantic-layer architecture itself. The final
project did not stop at segmentation and feature extraction; it developed a more
advanced semantic workflow in which deterministic rule-based interpretation
coexists with scene-level learned evidence. This is particularly important
because it shows that the project was able to move beyond a purely geometric
pipeline while still preserving transparency, fallback logic, and bounded model
trust.

A fourth result is the strong artifact and provenance orientation of the
workflow. The project produces outputs that can be inspected and explained,
including semantic point-cloud views, segment classifications, runtime
summaries, learned-evidence traces, and scene bundles. This makes the project
substantially stronger than a pipeline that only emits a final label file with
no decision context.

## 11.3 Results of the Geometric Backbone

One of the clearest successes of the project is the geometric backbone itself.
The final system shows that the team was able to implement and maintain a
meaningful sequence of deterministic spatial-processing stages rather than
depending entirely on third-party semantic models. This matters because the
point-cloud problem addressed by the project is inherently geometric before it
is semantic. Without reliable reduction, local neighborhood analysis, normals,
segmentation, and segment description, later interpretation would lack
structural grounding.

The implemented pipeline demonstrates that the team recognized this dependency
and treated geometry as the foundation rather than as a preprocessing detail.
The existence of a stable region-growing and feature-extraction flow means that
the project can already produce structured scene interpretation artifacts even
without learned inference. In academic and engineering terms, this is a strong
result because it reflects ownership of the actual processing problem rather
than mere orchestration of an external model.

Another important geometric result is that the project did not leave the
pipeline at a generic segmentation stage. It continued refining structural
interpretation through contextual and semantic logic, especially around finish
surfaces, mixed-orientation segments, and architecture-aware review behavior.
This shows that the geometric backbone evolved into a meaningful architectural
interpretation foundation rather than remaining a purely mathematical
segmentation exercise.

## 11.4 Results of the Semantic Classification Strategy

The semantic classification strategy is another major positive result. The
project moved from simpler classification ideas toward a more nuanced and
reviewable semantic architecture. In the final branch, semantic output is not
just a list of labels attached to segments. It is the product of layered
reasoning: rule-based interpretation, structural context, learned evidence
aggregation, geometry plausibility checks, and fallback behavior.

This is significant because semantic classification in indoor point clouds is
often the point at which many pipelines become either oversimplified or
overclaimed. A purely rule-based system may become brittle or shallow, while a
purely learned system may become hard to explain or trust under local failure
conditions. The final project’s layered approach produced a more balanced
result. Learned evidence could help where useful, but deterministic geometry
retained authority where semantic confidence or plausibility was weak.

The project also appears to have produced some of its most refined technical
outcomes in specialized semantic reasoning rather than in generic category
assignment. The handling of finish surfaces, review states, and window/door
behavior is especially important here. These are the kinds of outputs that help
the project stand out because they show not only that classification exists, but
that the team worked on how classification should behave in difficult indoor
conditions.

## 11.5 Results of RandLA Integration

The learned-model side of the project also produced meaningful results, although
they should be interpreted carefully. The strongest result is not that the
project solved all semantic interpretation through RandLA, but that it
successfully integrated scene-level learned evidence into an existing geometric
pipeline in a controlled and reviewable way.

This is an important distinction. Earlier learned paths were more limited in
their structure, particularly when inference concepts were tied too closely to
segment-level handoff assumptions. The later move toward RandLA scene-level
prediction, followed by deterministic aggregation back onto segments, is a
stronger architectural result because it aligns the learned model more naturally
with its intended operating mode while preserving the segment structure already
owned by the deterministic engine.

Another meaningful result is the explicit handling of learned failure and
ambiguity. The project did not simply add a model call and assume that its
predictions were suitable as final truth. Instead, the pipeline checks coverage,
vote dominance, confidence, label-space compatibility, and geometry
plausibility, and it preserves degraded-mode reasoning where learned evidence is
rejected. This significantly increases the credibility of the learned
integration result because it shows the team treated inference quality as a
validation problem, not just as a runtime convenience <span style="color:#4F81BD">(Hu et al., 2020; Chen
and Luo, 2026)</span>.

## 11.6 Results of Artifact and Provenance Design

One of the most practically useful outcomes of the project is the emphasis on
artifacts and provenance. In many experimental pipelines, intermediate logic is
invisible once the final label is produced. In this project, by contrast, the
pipeline preserves structured outputs that make it possible to understand how
and why the system reached a given semantic result.

This has several important consequences. First, it improves debugging and future
development because later contributors can inspect the output state of the
pipeline rather than inferring behavior from code alone. Second, it strengthens
validation because semantic decisions can be checked against their own evidence.
Third, it improves the quality of final documentation and presentation, because
the project naturally generates material that can be used to show stage-level
processing, semantic output, and decision reasoning.

In this sense, provenance is not a side feature. It is one of the reasons the
final project feels more complete and mature than a purely experimental branch.
The project produces outputs that can support technical explanation, which is
especially important for a graduation project intended to be evaluated by others.

## 11.7 What Worked Well

Several aspects of the project appear to have worked particularly well in the
final scope.

First, the modular architecture worked well. The separation between
`PointCloudEngine`, the CLI runner, the API wrapper, and the Python learned
boundary made it possible to evolve the project without collapsing the whole
structure each time a semantic direction changed. This modularity is one of the
reasons the team was able to move from BIM-Net-oriented experiments to RandLA
integration while keeping the project coherent.

Second, the deterministic-first philosophy worked well. It provided a stable
processing and fallback foundation that remained useful regardless of the status
of learned inference. This is especially important in a project with changing
semantic experiments and limited validation time.

Third, the project’s semantic caution worked well. The use of review states,
finish-surface distinctions, fallback rules, and geometry plausibility checks
shows that the team increasingly preferred interpretable and defensible outputs
over overconfident but brittle claims.

Fourth, the documentation and traceability effort itself worked well. The
repository contains enough specifications, architecture notes, research
syntheses, and branch-based evolution evidence to support a convincing final
narrative. This is a major advantage because it allows the project to stand out
not only by implementation, but also by the clarity of its engineering process.

## 11.8 Challenges and Persistent Difficulties

Despite these positive outcomes, the project also encountered several important
challenges. Some were reduced through iteration, while others remain open.

One recurring challenge was the difficulty of converting segmented geometric
regions into stable, semantically trustworthy architectural entities. Over-
segmentation, mixed-orientation surfaces, interrupted finish planes, and
window-adjacent ambiguity all created cases where naive classification was not
sufficient. The later rule refinements show that the team addressed these
problems seriously, but they also confirm that indoor semantic interpretation is
still a difficult problem even under a strong geometric pipeline.

Another challenge was learned-model integration. The project clearly made
substantial progress in this area, especially with scene-level RandLA use, but
the learned path still involves runtime dependencies, environment sensitivity,
and acceptance logic that must be validated carefully. This is not a sign of
failure; rather, it reflects the real complexity of integrating machine learning
into a structured geometry pipeline.

The most significant strategic challenge was scope. The original project vision
included more than the final branch could safely claim. HVAC, richer MEP logic,
and fuller BIM/Revit handoff remained important conceptual directions, but they
could not be brought to the same level of implementation maturity as the
segmentation and semantic-review workflow within the available project window.

## 11.9 Why Scope Reduction Improved the Final Result

An important discussion point is that scope reduction strengthened the final
project rather than weakening it. If the team had tried to maintain every early
ambition at equal depth, the likely outcome would have been a more fragmented
system with weaker validation and less credible final claims. Instead, the team
appears to have concentrated effort where it could produce the strongest
engineering contribution: deterministic processing, semantic reasoning, learned
integration under control, and traceable outputs.

This decision improved the final result in at least three ways. First, it
allowed the team to deepen semantic reasoning rather than spreading effort
thinly across too many unfinished subsystems. Second, it improved documentation
honesty, because the final report can clearly distinguish implemented
contributions from future work. Third, it makes the current system a stronger
foundation for extension, since the core workflow is more coherent than it would
have been under a broader but shallower scope.

For examiner-facing discussion, this is a powerful point. The project should be
presented not as a reduced version of an earlier dream, but as a deliberately
refined final deliverable built through technical judgment.

## 11.10 Interpretation of the Final Contribution

Taken as a whole, the final contribution of the project is best interpreted as a
scan-to-BIM platform prototype with a strong processing and semantic reasoning
core. The project does not yet claim full industrial BIM generation, complete
HVAC automation, or a polished end-user product surface. However, it does
deliver a meaningful and technically serious foundation for those directions.

This contribution has several dimensions. It is algorithmic, because it
implements real geometric and semantic logic. It is architectural, because it
organizes deterministic and learned components into a coherent system. It is
methodological, because it documents how competing strategies were compared and
refined. And it is evidential, because it produces artifacts and provenance that
allow its own decisions to be reviewed.

That combination gives the project a stronger academic identity than a simple
prototype with a narrow one-shot result. The value of the work lies not only in
what it currently classifies, but also in the quality of the system design and
the discipline with which the team navigated a complex problem space.

## 11.11 Discussion in Relation to the Examiner Criteria

The results discussed above align well with several dimensions of the examiner
evaluation framework.

From the business-domain perspective, the project demonstrates originality and
relevance by addressing scan-to-BIM automation through a structured,
multi-method, research-informed workflow. From the technical-approach
perspective, the use of a deterministic geometric core plus bounded learned
integration shows both complexity and innovation. From the implementation
perspective, the strongest evidence lies in the completeness of the active
processing pipeline, the semantic reasoning layer, and the artifact/provenance
workflow. From the documentation perspective, the branch evolution,
traceability, and architecture materials make the project easier to communicate
clearly than many technically similar efforts.

The area that requires the most careful phrasing is product completeness. The
project should not imply that every originally imagined downstream capability was
fully delivered. Instead, it should emphasize that the delivered core is strong,
coherent, and validated in its own scope, while HVAC and deeper BIM production
paths remain structured future work.

## 11.12 Summary

In summary, the project produced a substantial and meaningful set of results. It
implemented a coherent active point-cloud pipeline, established a strong
deterministic geometric foundation, developed a nuanced semantic reasoning
strategy, integrated scene-level learned evidence in a bounded way, and
preserved reviewability through artifact and provenance design.

The final results are strongest when interpreted as a research-driven
scan-processing and semantic-classification platform prototype rather than as a
fully closed industrial BIM product. Within that scope, however, the project is
technically credible, well-structured, and clearly distinguishable by the
quality of both its engineering process and its final semantic workflow.

## 11.13 Final-Phase Addendum

The final discussion should also recognize two concrete late outcomes that were
not emphasized enough in the earlier draft. The first is the delivery of a real
studio application interface. This matters because it gives the system a usable
workflow surface for preview, processing, review, and export access rather than
limiting the project to developer-oriented CLI or API operation.

The second is the delivery of an initial IFC handoff layer. The project now
produces `bim_handoff.json` and `building.ifc` artifacts for selected
high-confidence architectural classes. This should not be overstated as full
BIM productionization, but it should absolutely be counted as a delivered
result. Together, these additions strengthen the final project by showing that
the work progressed beyond backend semantics into both application interaction
and downstream BIM artifact publication.
<span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)</span>.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
