# 10. Testing and Validation

## 10.1 Overview

Testing and validation are essential to the credibility of this project because
the system is not a single isolated algorithm. It is a multi-stage pipeline that
combines preprocessing, geometric reasoning, segmentation, feature extraction,
semantic classification, optional learned-model interaction, and structured
artifact generation. In such a system, correctness is not determined only by
whether code executes without crashing. Instead, validation must also address
whether the produced outputs are meaningful, whether stage interactions are
consistent, whether semantic decisions are explainable, and whether degraded
conditions are handled safely.

For this reason, the project’s testing strategy evolved beyond a narrow
"unit-test only" view. The final workflow reflects a broader validation mindset:
stage-level correctness, representative smoke runs, artifact inspection, learned
vs geometric comparison, runtime checks, and explicit documentation of known
limitations. This approach fits the nature of the project more closely than a
purely synthetic test harness would, because the system ultimately operates on
complex spatial data where visual and structural correctness matter as much as
boolean pass/fail conditions <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Chen and
Luo, 2026)</span>.

The goal of this chapter is therefore to document how confidence in the current
pipeline was built, what kinds of evidence support its current claims, and where
the validation boundary still remains incomplete.

## 10.2 Validation Philosophy

The project adopted a validation philosophy based on three principles:

1. deterministic stages should be inspectable and reproducible
2. learned behavior should be bounded and reviewable rather than blindly trusted
3. limitations should be recorded explicitly rather than hidden behind a single
   success example

This philosophy is especially important in a scan-to-BIM workflow because many
failure modes are not obvious at the code level alone. A pipeline may technically
run to completion while still producing weak segmentation, implausible semantic
labels, poor learned-point coverage, or misleading architectural interpretation.
As a result, the project needed validation practices that reflect how the system
behaves on actual point-cloud scenes, not only whether functions compile and
return values.

The documentation and branch history suggest that validation was treated as an
iterative engineering process. When problematic outputs appeared, such as
fragmented architectural regions, over-aggressive HVAC-like detection, or weak
learned boundary behavior, those observations fed directly into later
refinements. In this sense, testing was not an isolated final-stage activity; it
was embedded in the project’s development cycle.

## 10.3 What Was Tested

The final project includes several layers of testing and validation evidence.
These do not all belong to the same formal category, but together they build a
useful picture of the system’s reliability.

First, there is stage-level validation of the active pipeline. This concerns
whether major stages such as reading, density reduction, normal estimation,
region-growing segmentation, PCA feature extraction, and classification
execution behave consistently and produce the artifacts expected by later
stages.

Second, there is semantic validation of classification behavior. This includes
inspection of whether geometric rule outputs align with plausible indoor
structure, whether mixed or uncertain regions are handled conservatively, and
whether refined logic for finish surfaces, openings, or window continuity
behaves as intended.

Third, there is learned-path validation. This concerns whether the RandLA worker
returns usable scene-level predictions, whether those predictions align with the
reduced-scene point order, whether they can be aggregated onto segments
correctly, and whether fallback behavior activates when learned evidence is
insufficient or unavailable.

Fourth, there is runtime and artifact validation. This includes health checks,
configuration-driven behavior, structured run summaries, and reviewer-facing
artifact generation such as semantic XYZ outputs, scene bundles, and
classification records.

Taken together, these validation layers support a defensible claim: the project
does not simply contain code for a scan-processing pipeline, but includes
evidence-oriented checks that help verify the behavior of that pipeline under
real execution conditions.

## 10.4 Deterministic Pipeline Validation

The deterministic geometric backbone of the project was validated primarily
through stage consistency and output inspection. Since the active pipeline is
organized as a sequence of dependent stages, one of the first forms of
validation is ensuring that each stage produces coherent inputs for the next.

For example, the reduced point cloud must remain structurally meaningful after
density reduction; normal estimation must produce orientation information
sufficient for segmentation; segmentation must preserve segment identities and
reduced-point assignment structure; and feature extraction must generate
descriptive records usable by the rule-based classifier. Any instability at one
of these stages would compromise later semantic reasoning.

The staged execution summaries and artifact-oriented workflow support this kind
of validation well. By preserving intermediate outputs and reporting stage
metrics, the system allows reviewers and developers to inspect not only the end
state, but also the transformation history of the input cloud. This is one of
the reasons why the deterministic part of the pipeline is comparatively strong:
its behavior is visible and traceable.

## 10.5 Segmentation Validation

Segmentation quality is one of the most important determinants of downstream
semantic performance. If region-growing segmentation is unstable, too coarse, or
too fragmented, then even a strong classifier may operate on poor geometric
units. The project’s later semantic refinements show that segmentation behavior
was treated as a central concern during validation rather than as a fixed given.

In practical terms, segmentation validation focused on whether the system was
producing geometrically coherent regions and whether those regions aligned with
meaningful architectural surfaces. Over-segmentation, mixed-orientation shells,
window-adjacent fragments, and room-scale planar discontinuities were especially
important diagnostic cases. These were not just visual inconveniences; they
directly affected semantic decisions, leading to changes in context-aware
recovery logic, finish-surface handling, and review-state routing.

This makes segmentation validation one of the clearest examples of how testing
and implementation evolved together in the project. The team did not assume the
first segmentation result was adequate. Instead, semantic failure patterns were
used as indirect evidence that segmentation behavior itself needed careful
inspection and, where possible, compensatory logic.

## 10.6 Rule-Based Semantic Validation

The deterministic classifier was validated by comparing semantic outputs against
plausible architectural interpretation and by checking whether special-case logic
behaved consistently across representative scenes. Since the classifier is based
on explicit rules and thresholds, validation was not limited to overall output
counts. It also involved asking whether the reasons behind those outputs made
sense in the context of the scanned room.

This kind of validation is especially visible in the project’s handling of
finish surfaces, clutter, review states, windows, and mixed-orientation regions.
The project repeatedly refined logic where outputs were semantically suspicious,
such as false HVAC-like regions in office scenes without real HVAC structure,
wall-adjacent fragments that should remain finish-related, or large mixed shells
that should not be promoted to ceiling labels. In other words, the rule-based
classifier was validated by observing how well it respected architectural
plausibility rather than by simply counting how many labels were produced.

This is an important strength from a reporting standpoint. Because the semantic
logic is explicit, it can be debugged and justified. Validation can therefore
refer not only to whether the output was right or wrong, but also to which rule
or context dependency likely caused the result.

## 10.7 Validation of Window and Door Semantics

Window and door behavior became a particularly important validation area because
these categories are both semantically meaningful and structurally difficult.
They often appear in mixed wall regions, fragmented panes, color-distinct but
geometrically thin areas, or partially occluded architectural spans. As a
result, they form a useful stress test for both segmentation quality and
classification quality.

The final pipeline’s window and door handling appears to have been validated
through iterative smoke-run reasoning over representative office scenes. The
goal was not only to detect such categories when they were plausible, but also
to avoid inventing them when the evidence was weak. This distinction matters
because false opening labels can be more misleading than conservative review
states in a scan-to-BIM context.

Validation in this area also supported more sophisticated logic, such as window
instance grouping, primary and secondary fragment distinction, and the use of
learned window anchors without allowing arbitrary neighborhood bleed. These are
strong signs that semantic validation moved beyond basic label presence into
structural correctness and interpretation quality.

## 10.8 Learned Path Validation

The learned semantic path required its own validation strategy because the
correctness of a learned-model integration is not determined only by model
availability. Even when a worker responds successfully, the pipeline still needs
to verify that the returned predictions are compatible with the current
processing flow and meaningful at the segment level.

Validation of the learned path therefore involved several checks. First, the
scene bundle export had to preserve deterministic reduced-point order. Second,
the worker had to return predictions aligned with that order. Third, those
predictions had to be aggregated correctly onto existing segments. Fourth, the
aggregated evidence had to be assessed for coverage, vote strength, confidence,
and plausibility before it could influence final labels.

This is a stronger validation model than simply checking whether the worker
returns a JSON response. It reflects the project’s insistence that learned
inference must fit the geometric pipeline rather than sit beside it as an
independent opaque subsystem. In documentation terms, this also gives the report
a better technical story: the project did not merely "run RandLA"; it validated
whether learned evidence could be meaningfully used inside the current
architectural interpretation process <span style="color:#4F81BD">(Hu et al., 2020; Chen and Luo, 2026)</span>.

## 10.9 Fallback and Degraded-Mode Validation

One of the most valuable aspects of the final validation strategy is the
explicit testing of degraded or fallback behavior. The project architecture does
not assume ideal learned-model conditions, so it is not enough to validate only
successful integrated runs. The system also needs to show that it behaves
sensibly when learned inference is unavailable, invalid, or incomplete.

This means validation must include scenarios in which the semantic worker is
skipped, unhealthy, incompatible, or insufficiently trustworthy. Under such
conditions, the pipeline should still produce deterministic outputs rather than
failing silently or emitting misleading learned provenance. The branch evolution
and architecture documentation strongly suggest that this degraded-mode
behavior was treated as an important requirement, not as an afterthought.

From the perspective of final project quality, this is one of the strongest
engineering indicators in the repository. A system that only works in its best
demo case is fragile. A system that continues to operate meaningfully under
partial failure is more credible, more maintainable, and easier to justify.

## 10.10 Artifact-Based Validation

A central part of the project’s validation approach is the use of generated
artifacts as evidence. Instead of treating intermediate and final outputs as
temporary side effects, the pipeline uses them as part of the validation story.

These artifacts include reduced and semantic point-cloud views, scene bundles,
classification tables, preflight outputs, and structured run summaries. In
learned-enabled runs, they also include source and evidence details that help
distinguish between accepted learned results, geometric fallback decisions, and
review-oriented outputs. This artifact-based approach gives the team a practical
way to validate not just code execution, but semantic behavior.

Artifact-based validation is especially useful in point-cloud projects because
visual and structural correctness often matters more than raw scalar output. By
inspecting semantic XYZ outputs, classification summaries, and staged
artifacts, the team can see whether the pipeline’s interpretation aligns with
architectural intuition and whether later fixes genuinely improved the workflow.

This is also highly beneficial for the final report and presentation, since the
same artifacts used for validation can become figures and evidence in the
documentation itself.

## 10.11 API and Runtime Validation

The project also includes a lightweight API layer, and this introduces another
validation dimension: service behavior. Since the API wraps the same pipeline
logic through job submission and background processing, it must be validated for
health behavior, authenticated access, job creation, and artifact availability.

Even though the API is not yet a polished end-user product, its presence in the
architecture means it must still be described as part of the tested system.
Health endpoints, authorization behavior, rate-limited access, and job-status
queries all contribute to this runtime-level validation picture. This supports a
stronger claim that the project can be run as a structured platform workflow,
not only as a local one-off script.

## 10.12 Known Validation Limits

Although the project has meaningful validation evidence, it also has clear
limits that should be stated openly.

First, validation was not performed over a large industrial benchmark suite with
broad statistical coverage. Much of the practical testing appears to be based on
representative room scenes, smoke-run style inspection, and targeted branch
refinement. This is appropriate for the project stage, but it is not equivalent
to a large-scale production benchmark campaign.

Second, some planned paths such as HVAC completion, final BIM export, and richer
user-facing product layers remain less validated than the geometric and semantic
processing core. The strongest evidence in the current project supports the scan
processing, segmentation, semantic reasoning, and learned-fallback workflow, not
every originally envisioned downstream path.

Third, learned-model validation remains sensitive to runtime environment and
checkpoint compatibility. Even though the project includes explicit safeguards,
these dependencies introduce a level of operational complexity that should be
acknowledged in the report.

These limits do not weaken the value of the project if they are presented
honestly. On the contrary, they help distinguish the most mature implemented
contributions from the parts that remain future extension work.

## 10.13 Why the Validation Strategy Matters

The validation strategy matters because it shows how the project should be
judged. The value of the work does not come only from having many modules or
many ideas. It comes from the fact that those ideas were repeatedly checked
against real execution behavior, semantic plausibility, artifact evidence, and
graceful degradation requirements.

This is especially important for an examiner audience. A technically ambitious
project can appear stronger when it makes fewer claims but validates them well.
In this project, the most credible claims are about deterministic scan
processing, segmentation, semantic reasoning, scene-level learned evidence
integration, and provenance-aware fallback behavior. The testing and validation
story supports exactly those claims.

In that sense, validation is not just a supporting chapter. It is one of the
main reasons the final documentation can confidently present the project as a
serious engineering effort rather than a collection of disconnected experiments.

## 10.14 Summary

In summary, the project’s testing and validation strategy was built around
staged execution checks, semantic output inspection, learned-path compatibility
verification, fallback behavior, and artifact-oriented review. This approach is
well matched to the nature of the system, which is a multi-stage spatial
pipeline rather than a single isolated algorithm.

The validation evidence is strongest for the deterministic geometric backbone,
the semantic classification workflow, the RandLA integration boundary, and the
pipeline’s ability to preserve reviewability under both normal and degraded
conditions. Larger-scale benchmarking, HVAC completion, and final downstream BIM
productionization remain areas for future strengthening, but the current
validation story already supports the project’s most important implemented
contributions in a credible and well-documented way.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
