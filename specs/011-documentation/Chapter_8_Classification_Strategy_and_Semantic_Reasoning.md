# 8. Classification Strategy and Semantic Reasoning

## 8.1 Overview

The classification layer is one of the most distinctive parts of the final
project. It is the point where low-level geometric processing is converted into
interpretable semantic meaning, and it is also where the project’s larger
architectural philosophy becomes most visible. Instead of relying on a single
classification source, the system uses a layered semantic strategy that
combines deterministic geometric reasoning with optional learned model evidence.
This design makes the project both stronger technically and easier to defend in
documentation, because semantic outputs can be traced back to explicit evidence
rather than treated as unexplained model predictions.

This hybrid position is well supported by the literature that shaped the final
branch, especially work on deterministic indoor reconstruction pipelines and
efficient scene-level point-cloud semantics <span style="color:#4F81BD">(Hu et al., 2020; Martens and
Blankenbach, 2023; Zbirovský and Nežerka, 2025)</span>.

In practical terms, the classification stage is responsible for answering the
question: what does each segmented region most plausibly represent? However, the
project does not treat this as a naive label-assignment problem. It recognizes
that indoor point-cloud semantics are inherently ambiguous. The same region may
look wall-like under one viewpoint, clutter-like under another, and uncertain in
the presence of occlusion, over-segmentation, or incomplete scan evidence.
Therefore, the classification system was designed not only to emit labels, but
also to preserve reviewability, fallback behavior, and semantic caution.

This chapter explains that strategy in detail. It covers the deterministic
rule-based Tier-B logic, the learned RandLA evidence path, the fusion layer that
decides how both sources interact, and the more specialized semantic reasoning
applied to windows, doors, finish surfaces, and review-oriented cases.

## 8.2 Deterministic Geometric Classification

At the foundation of the final semantic workflow is the deterministic geometric
classifier. This classifier operates over segment-level features derived from the
geometric pipeline and uses explicit reasoning about shape, orientation,
position, and contextual evidence to assign semantic labels. It is one of the
most important architectural decisions in the project because it ensures that
the pipeline remains meaningful and executable even when learned inference is
unavailable, weak, or intentionally disabled.

This deterministic-first posture is consistent with geometry-led indoor
reconstruction literature, where segmentation, structural context, and
interpretable thresholds remain central to reliable reviewable outputs <span style="color:#4F81BD">(Ruan and
Liu, 2022; Martens and Blankenbach, 2023; Zbirovský and Nežerka, 2025)</span>.

The deterministic path is not merely an emergency fallback. It is an active
semantic interpretation layer in its own right. It uses scan-derived Z-bands,
segment extents, PCA-related descriptors, orientation cues, contextual recovery
rules, and category-specific thresholds to interpret scene structure. This makes
the classifier transparent and tunable. Every rule may not be perfect in every
scene, but the system can explain why a segment was treated as floor-like,
finish-like, clutter-like, review-required, or semantically uncertain.

This approach proved especially valuable in a project environment where full
dataset-backed supervised generalization could not be guaranteed. By grounding
classification in explicit geometry, the team created a workflow that could be
iteratively improved through observation, threshold refinement, and artifact
inspection. This is one of the reasons why the project’s semantic layer is more
defensible than a model-only approach under limited time and validation data.

## 8.3 Tier-B Rule Logic

The rule-based classifier builds its decisions from segment-level geometry and
context rather than from a pretrained semantic ontology alone. Its overall goal
is not to force every segment into a confident class, but to make a reasonable,
review-safe decision based on physically interpretable evidence.

At a broad level, the classifier distinguishes among categories such as floor,
ceiling, finish surfaces, windows, doors, clutter, review-required regions, and
other candidate-level outputs. Earlier labels such as wall, beam, column, or
HVAC-related candidates appear in the semantic vocabulary and in some planning
or legacy contexts, but the active behavior of the final branch is more careful
and review-oriented than a simple rigid taxonomy might suggest. The classifier
frequently prefers a cautious promotion state or review state over an
overconfident final claim when evidence is incomplete or conflicting.

This logic is important because it reflects a key maturity point in the
project’s evolution. Rather than maximizing the number of final labels at any
cost, the pipeline increasingly prioritized semantic honesty. A region that is
plausibly part of a finish surface, opening, or mixed structure may remain
reviewable instead of being promoted prematurely. This design decision supports
both debugging and documentation quality because it makes the output closer to
the real certainty level of the pipeline.

## 8.4 Structural Context and Recovery Behavior

A major strength of the deterministic semantic path is that it does not treat
each segment in isolation. Earlier forms of semantic reasoning are often harmed
by over-segmentation, fragment boundaries, and mixed-orientation regions. The
final project responded to this by investing in structural context and recovery
logic rather than relying only on one-pass category rules.

This means classification is influenced not only by a segment’s local PCA values
or axis-aligned dimensions, but also by its relationship to larger structural
patterns. Ceiling-like spans, floor bands, finish-plane continuity, opening
context, and neighboring evidence all matter. The classifier attempts to recover
architectural meaning from fragmented observations instead of treating every
small disconnected segment as an independent object with equal confidence.

This context-aware behavior is particularly valuable for indoor scenes with
window interruptions, occlusions, mixed finish surfaces, noisy segmentation
boundaries, and large room-scale planar structures. In such cases, a purely
local classifier would often fragment semantics into clutter. The final project
instead tries to preserve higher-level architectural interpretation wherever the
evidence is sufficient.

## 8.5 Finish Surface Reasoning

One of the most meaningful refinements in the semantic workflow is the treatment
of finish surfaces. This became especially important during the geometric-rule
phase of the project, where it became clear that many real indoor architectural
regions do not behave like ideal textbook walls, ceilings, or floor slabs under
raw segmentation. Instead, they often appear as fragmented, partially occluded,
or thin vertical spans that are still architecturally meaningful but not easily
captured by a simplistic wall-or-clutter dichotomy.

The final project addressed this by introducing finish-surface-oriented
reasoning. Rather than forcing such regions into rigid structural categories, it
allowed the classifier to preserve them as `FinishSurface` or
`FinishSurfaceCandidate` when the available evidence supported architectural
surface interpretation but was not yet strong enough for a more assertive final
mapping. This is an important design contribution because it gives the pipeline
a semantically meaningful middle ground between overclaiming and discarding.

Finish-surface handling also supports architectural recovery around windows,
doors, boards, and other interruptions. Where segmentation may split a larger
surface into multiple pieces, the classifier attempts to keep those pieces tied
to a coherent architectural reading rather than allowing them to collapse into
generic clutter. This behavior improves the practical usefulness of the output
and aligns better with how a human reviewer would interpret such regions.

## 8.6 Window and Door Reasoning

Window and door reasoning is another area where the project demonstrates
specialized semantic handling beyond a simple classifier cascade. In indoor
point-cloud interpretation, windows and doors are difficult because they often
appear as partial, occluded, mixed-material, or color-distinct fragments
embedded in larger wall or finish structures. As a result, they are easy to miss
with purely geometric rules and easy to misclassify when learned predictions
bleed across neighboring surfaces.
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Chen and Luo, 2026)</span>.

The final pipeline addresses this by combining geometry, contextual reasoning,
and, where available, learned evidence. Door- and window-like regions are not
promoted based on one signal alone. Instead, the system considers factors such
as vertical surface association, plausible opening geometry, color or contrast
behavior, neighborhood consistency, and the distinction between architectural
surface fragments and actual opening evidence. This makes the logic more
specific than a generic "vertical planar region" rule and more trustworthy than
a raw learned prediction without boundary control.

A particularly valuable refinement is that window behavior is handled with
instance-aware caution. The project eventually moved toward reasoning about
primary and secondary fragments of a physical window rather than blindly
counting every yellow-labeled fragment as a separate semantic instance. This
shows a deeper level of semantic modeling and is one of the strongest examples
of how the classifier evolved from simple label assignment toward more
meaningful architectural interpretation.

## 8.7 HVAC Candidate Logic and Its Final Role

HVAC-related reasoning occupies a special position in the semantic strategy. It
was clearly part of the broader research scope and remains visible in the
classification vocabulary, rule thresholds, and planning artifacts. However, its
role in the final active branch must be presented carefully.

The deterministic rule system includes logic for identifying HVAC-like or
service-like candidate geometry, especially through shape constraints, extent
behavior, and contextual exclusion against more plausible architectural
surfaces. This indicates that the team did not abandon HVAC conceptually. On the
contrary, the semantic infrastructure preserves the idea that elongated,
cross-section-limited, service-band-consistent regions may deserve special
treatment.

Nevertheless, HVAC should not be presented as a fully completed semantic and BIM
delivery subsystem in the final pipeline. In the current report, the strongest
position is to describe HVAC candidate logic as evidence of broader scope and
future extension readiness, while acknowledging that the project’s most mature
implemented semantic results are in architectural classification and reviewable
surface interpretation rather than in a completed MEP reconstruction path
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

## 8.8 Learned RandLA Evidence Path

The learned semantic layer in the final project is centered on RandLA-style
scene-level evidence. This is a significant architectural and semantic shift
from earlier BIM-Net-oriented exploration because it changes both the level at
which the model sees the scene and the way in which learned outputs are used.

Instead of applying learned classification directly to isolated segments as the
primary semantic path, the system exports a reduced scene and treats the learned
worker as a scene-level point predictor. The worker returns per-point semantic
evidence for the reduced cloud, and the pipeline then maps those predictions
back onto the existing segmentation structure. This design preserves the
geometric organization already established by the pipeline while still allowing
learned context to contribute to semantic interpretation.

This scene-level design matters because it aligns better with the natural
strengths of point-cloud semantic models. Architectural semantics often depend
on room-scale spatial context, not only on isolated local geometry. By using
scene-level predictions and then aggregating them onto segments, the project
avoids one of the major weaknesses of earlier segment-only learned paths.

This makes the final learned path more faithful to the original strengths of
RandLA-Net, which was designed for large-scale point-wise semantic segmentation
rather than isolated block-by-block decisions <span style="color:#4F81BD">(Hu et al., 2020)</span>.

## 8.9 Segment-Level Learned Evidence Aggregation

Once RandLA point-wise predictions are available, the system does not directly
convert them into final labels. Instead, it aggregates the learned evidence onto
the existing geometric segments. Each segment receives a learned evidence record
that summarizes the mapped semantic information available for the points assigned
to that segment.

This aggregation step is crucial because it acts as the bridge between learned
scene understanding and the project’s existing segment-oriented workflow.
Without it, the system would have two incompatible semantic worlds: point-wise
learned predictions and segment-level deterministic reasoning. Aggregation makes
those worlds comparable and allows semantic decisions to be made at the same
unit of interpretation.

The evidence record is not just a label. It includes information such as
coverage, winning vote behavior, confidence-related measures, and competing
class evidence. This makes the learned path reviewable rather than opaque. It
also reinforces one of the project’s central design commitments: semantic
evidence should be inspectable before it is trusted.

## 8.10 Fusion Strategy

The fusion layer decides how deterministic and learned semantics interact. This
is one of the most important intellectual and engineering contributions of the
project because it rejects two weak extremes: pure rule-only rigidity and pure
model-only trust. Instead, it builds a controlled decision process in which
learned evidence may strengthen or correct geometric interpretation, but only
under explicit conditions.

The fusion logic asks several questions before accepting learned control:

- Was learned evidence actually available for this segment?
- Did the learned coverage over the segment reach a meaningful level?
- Was the dominant vote sufficiently strong?
- Was the confidence acceptable?
- Did the predicted label map into the project vocabulary?
- Is the learned proposal geometrically plausible for this segment?

Only when these questions are answered positively can learned evidence influence
the final label. Otherwise, the deterministic result remains authoritative or
the segment is routed into a review-safe state.

This makes the fusion strategy particularly valuable in documentation. It shows
that the project did not use machine learning as a rhetorical shortcut. Learned
inference had to earn its place inside the pipeline.

## 8.11 Geometry Plausibility as a Semantic Gate

One of the strongest safeguards in the classification workflow is geometry
plausibility checking. Even if a learned model proposes a label with seemingly
good confidence, the system still verifies whether the proposal makes sense in
relation to the segment’s geometric reality. This is especially important in
indoor scenes where class bleed, partial evidence, or scene-level ambiguity may
cause a model to propose semantically attractive but physically implausible
results.

The plausibility gate is particularly useful for categories such as windows,
structural surfaces, and review-prone mixed segments. It allows the project to
use learned semantics as helpful evidence while preserving the geometric
discipline built earlier in the pipeline. This is a key reason why the final
semantic architecture is more trustworthy than a raw model output stream.

In a broader sense, the plausibility gate demonstrates the project’s philosophy
of constrained intelligence. The model is not asked to be infallible. Instead,
it is asked to contribute within a controlled, physically informed framework.

## 8.12 Fallback and Degraded Operation

Another major strength of the semantic architecture is that failure modes are
handled explicitly. The project does not assume that a learned worker will
always be healthy, aligned, or useful. If the worker is unavailable, if the
predictions are incomplete, if the schema is incompatible, if the vote is weak,
or if the geometry check fails, the pipeline does not collapse. Instead, it
degrades gracefully to deterministic interpretation.

This behavior is essential for both engineering quality and project credibility.
It means the pipeline can still produce meaningful outputs even when the learned
experiment is not active. It also allows the documentation to make a stronger
claim: the system is resilient by design, not only successful under ideal model
conditions <span style="color:#4F81BD">(Hu et al., 2020; Chen and Luo, 2026)</span>.

Fallback handling also contributes to reproducibility. Because fallback reasons
are recorded in reviewer-facing artifacts, future developers and examiners can
understand whether a result came from accepted learned evidence, geometric
authority, or degraded operation. This level of semantic transparency is one of
the project’s distinguishing qualities.

## 8.13 Provenance and Reviewability

The final semantic system does not stop at choosing labels. It also records the
decision context behind those labels. Provenance information such as source,
confidence-related measures, learned evidence status, fallback reasons, and
related semantic traces makes the final output significantly more valuable than
a plain label file.

This provenance layer is particularly important in an academic and prototype
setting. Since the project investigates multiple semantic strategies, the
ability to explain why the system chose one label over another becomes part of
the technical contribution. Provenance transforms the classification output from
a black-box result into a structured engineering artifact.

In practical terms, this means the pipeline supports semantic review rather than
blind trust. Reviewers can inspect whether a label came from geometry, from
accepted RandLA evidence, from a special completion path, or from a fallback
decision. This is one of the strongest arguments for the maturity of the
project’s semantic layer.

## 8.14 Why This Classification Strategy Matters

The classification strategy matters because it is where the project’s broader
methodological choices become concrete. Many scan-to-BIM pipelines can claim to
segment or classify point clouds. Fewer can show a semantic architecture that
balances deterministic reasoning, learned evidence, geometric plausibility,
fallback safety, and provenance transparency in one coherent workflow.

This project’s approach is valuable precisely because it does not reduce
semantic interpretation to one mechanism. It accepts that deterministic geometry
and learned semantics each have strengths and weaknesses. Geometry is structured
and explainable but may struggle with some semantic nuance. Learned models may
capture richer scene context but can misalign with physical boundaries or
produce uncertain results. The final strategy deliberately uses both while
forcing each to operate within appropriate limits.

This balance is one of the clearest ways in which the project stands out. It
shows that the team’s goal was not merely to attach a model to a point-cloud
pipeline, but to build a semantic interpretation framework that is technically
serious, inspectable, and extensible.

## 8.15 Summary

In summary, the final classification strategy is a layered semantic reasoning
system built on top of the geometric pipeline. Deterministic rule-based logic
provides the core semantic backbone, contextual recovery improves the treatment
of fragmented architectural evidence, and the learned RandLA path contributes
scene-level evidence that is carefully aggregated, checked, and either accepted
or rejected. Windows, doors, finish surfaces, review states, and candidate-level
cases are all handled with more nuance than a simple one-pass classifier.

The result is a semantic workflow that is stronger than either a purely
deterministic cascade or a purely learned black box. It is also especially well
suited to the final project narrative because it demonstrates technical
depth, engineering caution, and a clear awareness of what the system can and
cannot safely claim.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
