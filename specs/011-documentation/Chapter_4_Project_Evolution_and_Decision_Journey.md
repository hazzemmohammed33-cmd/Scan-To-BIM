# 4. Project Evolution and Decision Journey

## 4.1 Initial Vision

The project began with a broad scan-to-BIM ambition: to transform raw indoor
point-cloud data into semantically meaningful building information that could
support both architectural interpretation and, eventually, HVAC/MEP-oriented
modeling. At the earliest stage, the team did not approach the problem as a
single-model implementation task, but rather as a full workflow challenge that
spanned preprocessing, segmentation, semantic reasoning, geometric fitting, and
future BIM handoff. This early direction was important because it framed the
project as more than a classifier. The intended outcome was a platform-like
pipeline capable of interpreting noisy scanned environments and moving them
toward BIM-ready structure <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Chen and Luo, 2026)</span>.

From the beginning, HVAC was considered an important part of that vision.
Architectural elements such as walls, floors, ceilings, doors, and windows were
not the only target; the project also sought to investigate whether service
elements such as ducts and pipes could be identified and represented. This made
the problem significantly more ambitious, because HVAC reconstruction introduces
additional difficulties related to data scarcity, geometric ambiguity, limited
benchmark suitability, and the need for more specialized fitting and semantic
logic than standard architectural labeling <span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

However, the team did not treat this broad ambition as a fixed promise. Instead,
it served as the starting research scope. As implementation progressed, the
project evolved through several technical branches and comparative experiments.
That evolution ultimately shaped a more focused and defensible final scope.

## 4.2 Research and Comparison Phase

Before settling on a stable implementation path, the project passed through an
intensive comparative and exploratory phase. This stage was critical to the
quality of the final work because it prevented the team from committing too
early to a single method without understanding its fit to the available data,
hardware, and timeline. The documentation and literature assets collected during
this phase show that the team surveyed not only general scan-to-BIM workflows,
but also deterministic geometric approaches, deep-learning-based segmentation
methods, weakly supervised alternatives, and workflow-level BIM integration
strategies <span style="color:#4F81BD">(Wang and Kim, 2019; Chen and Luo, 2026)</span>.

Several research directions were examined in detail. Deterministic geometric
approaches such as Cloud2BIM, VOX2BIM+, and AI-oriented Manhattan-world
pipelines were studied for their explainability, portability, and potential to
operate under limited data conditions <span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Martens and Blankenbach, 2023; Mehranfar, Braun and Borrmann, 2024)</span>. At the same time, learned semantic approaches such as
BIM-Net/BIM-Net++-style voxel models, RandLA-Net, and data-driven semantic
segmentation approaches designed for limited or costly annotation were reviewed
to understand how semantic enrichment could improve architectural
classification quality <span style="color:#4F81BD">(Hu et al., 2020; Noichl and Collins, 2024; Chen and Luo, 2026)</span>. Additional reading was dedicated to
point-cloud processing fundamentals, scan-to-BIM pipeline design,
MEP/HVAC-specific literature, and hybrid knowledge-based workflows
<span style="color:#4F81BD">(Khalsa, Pritchard and Veenendaal, 2022; Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

The eventual preference for point-cloud reading, density reduction,
scan-quality preflight checks, normal estimation, optional DBSCAN-style noise
filtering, region-growing segmentation, PCA-based feature extraction, and
deterministic classification strengthened by learned RandLA evidence was also a
literature-driven choice rather than an accidental implementation sequence.
Across the reviewed work, recurring challenges such as variable point density,
noise, clutter, occlusion, incomplete surfaces, and annotation scarcity
consistently motivated staged preprocessing and explicit geometric reasoning
before higher-level semantic interpretation <span style="color:#4F81BD">(Khalsa, Pritchard and Veenendaal, 2022; Dimitrov and Golparvar-Fard, 2015; Ruan and Liu, 2022; Szutor and Zichar, 2023; Hu et al., 2020; Noichl and Collins, 2024; Chen and Luo, 2026)</span>.

This phase established one of the key intellectual contributions of the
project: the final solution was not the result of arbitrary preference, but of
progressive comparison and elimination. The team repeatedly evaluated candidate
methods against practical constraints such as XYZ-only point-cloud inputs, local
Windows execution, limited hardware, development time, incomplete datasets, and
the need for explainable intermediate outputs. As a result, the project
increasingly favored a deterministic geometric backbone, while treating learned
semantic models as bounded, reviewable augmentation layers rather than as a
black-box replacement for the whole workflow <span style="color:#4F81BD">(Khalsa, Pritchard and Veenendaal, 2022; Martens and Blankenbach, 2023; Zbirovsky and Nezerka, 2025; Hu et al., 2020; Chen and Luo, 2026)</span>.

## 4.3 Branch-by-Branch Development Journey

The technical evolution of the project can be clearly traced through the
feature-branch progression that led to the final documentation branch. These
branches do not merely represent isolated coding tasks; collectively, they show
how the team refined its understanding of the problem and gradually shifted from
broader experimental ideas toward a stronger implemented core.

### 4.3.1 Early Learned Handoff Exploration

The branch `003-bimnet-segment-classifier` represents an early attempt to bring
learned semantics into the pipeline through a BIM-Net-based handoff path. At
this stage, the idea was to use a learned classifier alongside the geometric
pipeline, while preserving deterministic fallback behavior. The work emphasized
classification provenance, sidecar communication, and the distinction between a
learned Tier-A path and a deterministic Tier-B path. This branch shows an
important early design instinct that remained valuable throughout later phases:
the system should never depend entirely on a learned model without fallback and
without traceable reasoning <span style="color:#4F81BD">(Chen and Luo, 2026)</span>.

The next branch, `004-dense-bimnet-blocks`, pushed this direction further by
evaluating a denser BIM-Net strategy based on fixed-resolution blocks rather
than isolated region-growing segments. This represented an attempt to improve
context for architectural prediction and to reduce the limitations of
segment-by-segment learned inference. Conceptually, it was a meaningful
improvement over the simpler Tier-A handoff, because it recognized that
architectural semantics often require larger spatial context than a single
segment can provide. At the same time, the branch also made clear that learned
architectural priors still required careful residual routing, deterministic
fallback, and special handling for out-of-scope or low-confidence cases
<span style="color:#4F81BD">(Chen and Luo, 2026)</span>.

### 4.3.2 Shift Toward Geometric Primacy

A major turning point appears in `005-geometric-rule-classifier`. This branch
marks the moment when the project strengthened its deterministic identity. Here,
the classification logic was expanded around explicit geometric rules,
architectural context, candidate recovery, review-safe outputs, and richer
semantic distinctions such as finish surfaces, windows, doors, ceilings, and
review-required cases. Instead of expecting learned inference to dominate the
workflow, this phase invested heavily in explainable reasoning built directly on
segmentation, PCA-derived features, geometry-aware thresholds, contextual
recovery, and artifact-oriented review outputs <span style="color:#4F81BD">(Ruan and Liu, 2022; Martens and Blankenbach, 2023; Chen and Luo, 2026)</span>.

This branch is especially important in the final report because it demonstrates
substantial engineering depth independent of any trained model. It also shows
how the team responded to practical pipeline behavior such as over-segmentation,
misclassification, and ambiguous indoor geometry. Rather than hiding those
issues, the project addressed them by refining deterministic logic, introducing
more careful rule ordering, and preserving review states where evidence was not
strong enough for safe promotion. This is one of the clearest places where the
project matured from a broad concept into a technically grounded workflow
<span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Chen and Luo, 2026)</span>.

### 4.3.3 RandLA as the Active Learned Experiment

After the geometric branch established a stronger deterministic foundation, the
learned-model direction was revisited through RandLA-Net. This transition is
captured in `006-randla-net-review`, where the project moved away from the
earlier BIM-Net-centered semantic path and toward a scene-level learned
workflow. The shift was not superficial. RandLA-Net was treated not as another
drop-in model, but as a different category of learned evidence: one that works
at point-cloud scene level rather than by collapsing voxelized segment inputs
<span style="color:#4F81BD">(Hu et al., 2020; Chen and Luo, 2026)</span>.

This branch is significant because it aligned the learned path more closely
with the geometry of the problem. Instead of forcing architectural semantics
through a per-segment learned request format, the project exported a reduced
scene bundle, invoked a learned worker once per scene, and then reattached the
point-wise predictions back to deterministic segments. That design choice
preserved the existing segmentation workflow while making the learned model more
compatible with its natural input modality <span style="color:#4F81BD">(Hu et al., 2020)</span>.

The next step, `007-randla-geometric-fusion`, focused on how learned evidence
and deterministic geometry should interact. This branch did not assume that the
learned model should always win. Instead, it formalized the idea that learned
predictions must be aggregated to segments, checked against plausibility rules,
and preserved with clear provenance. In other words, scene-level semantics could
improve architectural interpretation, but only within a controlled fusion policy
that retained deterministic authority where the learned signal was weak,
invalid, or geometrically inconsistent <span style="color:#4F81BD">(Hu et al., 2020; Noichl and Collins, 2024; Chen and Luo, 2026)</span>.

The branch `008-integrate-randla-runtime` then focused on making the corrected
RandLA runtime behavior operational and repeatable. This stage is important
because it reflects the difference between a technically promising experiment
and a maintainable workflow. Runtime defaults, learned-point coverage, worker
compatibility, and operational integration all became part of the engineering
concern. Finally, `009-window-anchor-completion` refined more detailed semantic
behavior, especially around window interpretation and completion logic, showing
that later work concentrated on improving semantic precision in a narrower but
more stable architectural scope.

### 4.3.4 Final Product and IFC Handoff Phase

The late phase of the project added an important layer that was not captured by
the earlier documentation focus alone. The latest remote state of
`009-window-anchor-completion` introduced a real application surface through
`ScanToBim.Studio.Desktop` and `ScanToBim.Studio.Ui`. This work moved the
project beyond a CLI-and-API-only workflow by adding a WPF/WebView2-hosted
desktop shell and a React/TypeScript interface for scan import, local XYZ
preview, API-backed processing, artifact browsing, review screens, mapping
views, and export-oriented interaction.

This phase is important because it changes how the final deliverable should be
described. The project no longer ends only at backend pipeline execution. It
also includes a user-facing studio interface that demonstrates how the pipeline
can be operated and inspected in a more platform-like way. At the same time,
the interface should still be described honestly: some screens remain more
refined than others, and the Revit bridge view is still a visual or workflow
boundary rather than a finished native authoring plugin.

The branch `010-ifc-export` then extended this final phase by implementing an
initial downstream BIM handoff path. This branch added a real `BimExportStage`,
an IFC STEP writer, and structured handoff artifact generation. Instead of
leaving export as a conceptual placeholder, the pipeline now produces
`building.ifc` and `bim_handoff.json` artifacts for selected high-confidence
architectural classes such as walls, floors, ceilings, and columns. These
artifacts are also surfaced through the API and connected into the studio
export flow <span style="color:#4F81BD">(Zbirovsky and Nezerka, 2025; Martens and Blankenbach, 2023)</span>.

This work should be framed as a major final-phase achievement, but with careful
scope wording. It is accurate to say that the project now includes an
implemented desktop interface and an initial IFC handoff layer. It would be
less accurate to say that it already delivers full Revit-native authoring or
fully mature BIM reconstruction for all semantic classes. The correct
interpretation is that the project ended with a stronger product layer and a
working BIM export baseline, both of which still benefit from further
refinement.

### 4.3.5 Documentation as a Final Engineering Phase

The branch `011-Documentation` is not merely an administrative branch. It marks
the point where the team began consolidating the technical, research, and
process narratives into a coherent final deliverable. By this stage, the
project already contained multiple technical directions, decision artifacts,
specification packages, and literature analyses. The documentation branch
therefore serves as the phase in which those separate efforts are turned into a
single defensible project story. That consolidation is necessary because the
project’s value lies not only in what it currently executes, but also in how
systematically it was explored, redirected, and matured.

## 4.4 Scope Refinement and Strategic Exclusion

One of the most important aspects of the project evolution is the deliberate
reduction of scope. Initially, the vision suggested a wider scan-to-BIM
pipeline that could potentially cover architectural understanding, HVAC/MEP
reconstruction, and BIM-oriented handoff in a more complete end-to-end manner.
As research and implementation advanced, it became clear that achieving all of
these goals at production-like quality within the available project window would
require more than model integration. It would require stronger datasets, more
room-level validation, more robust fitting logic, broader benchmarking, and
additional time for export and productization layers.

HVAC is the clearest example of this refinement. The team did not simply ignore
HVAC; on the contrary, it was explored extensively in the literature, method
comparison, and planning stages. Dataset availability, MEP-specific segmentation
challenges, deterministic fitting strategies, and semantic alternatives were all
considered. The codebase still retains traces of this direction through
candidate labels, artifact schema placeholders, and planning contracts. However,
the active final pipeline does not deliver a fully validated, end-to-end HVAC
modeling path. Presenting HVAC honestly as an investigated but not fully
finalized direction is therefore more accurate and more academically credible
than overstating it as a completed subsystem <span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

A similar refinement occurred for BIM handoff. The later branches did implement
an initial IFC export path and connected it to the application and API
surfaces, which is an important completed step. However, the strongest and most
mature contribution of the project still lies in the broader processing chain:
preprocessing, segmentation, semantic interpretation, fusion, reviewable
artifacts, and then a first BIM handoff layer built on top of that core. The
team’s final scope therefore centers on a scan-processing and
semantic-classification platform rather than on claiming a finished production
BIM authoring solution <span style="color:#4F81BD">(Martens and Blankenbach, 2023; Zbirovsky and Nezerka, 2025)</span>.

More precisely, the final project should now be described as a scan-processing
and semantic-classification platform that also includes a real desktop studio
interface and an initial IFC handoff layer. What remains unfinished is not BIM
handoff in general, but the deeper refinement required for broader class
coverage, richer geometric reconstruction, and more mature downstream
authoring behavior.

This scope reduction should not be read as a loss of value. Instead, it reflects
responsible engineering judgment. The team chose to deliver a smaller but
stronger and more defensible pipeline rather than a larger but weakly validated
system. In technical project work, especially under time and resource
constraints, this is often a sign of maturity rather than compromise.

## 4.5 Lessons Learned from the Evolution

Several lessons emerge from this development journey. First, a deterministic
geometric backbone proved essential. It provided interpretability, modularity,
and a reliable fallback path that allowed experimentation with learned semantics
without losing control over the workflow. Second, learned models were most
valuable when treated as bounded semantic evidence rather than universal
decision-makers. The move from early BIM-Net-oriented handoffs to scene-level
RandLA integration reflects a deeper understanding of how learned predictions
should be positioned inside a larger engineering system <span style="color:#4F81BD">(Hu et al., 2020; Noichl and Collins, 2024; Chen and Luo, 2026)</span>.

Third, documentation and traceability turned out to be part of the engineering
solution itself. Because the project explored multiple directions, the final
value of the work depends heavily on explaining what was implemented, what was
only researched, what changed over time, and why. The existence of branch-wise
specification packages, traceability inventories, literature syntheses, and
architecture documents makes it possible to present this evolution rigorously
instead of reducing it to a simplified success-only narrative.

Finally, the journey demonstrates that scope refinement is a technical skill.
The strongest final contribution of the project is not a claim that every
initial ambition was completed, but rather that the team built a meaningful,
research-driven, reviewable scan-to-BIM pipeline foundation while making
explicit, defensible decisions about what had to remain future work. That
combination of technical implementation, comparative reasoning, and disciplined
scope control is one of the project’s clearest distinguishing strengths
<span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Chen and Luo, 2026)</span>.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) *A Review of Options for Storage and Access of Point Cloud Data in the Cloud*.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Mehranfar, M., Braun, A. and Borrmann, A. (2024) 'From dense point clouds to semantic digital models: End-to-end AI-based automation procedure for Manhattan-world structures', *Automation in Construction*, 162, 105392. doi: 10.1016/j.autcon.2024.105392.
- Noichl, F. and Collins, F.C. (2024) 'Enhancing point cloud semantic segmentation in the data-scarce domain of industrial plants through synthetic data', *Computer-Aided Civil and Infrastructure Engineering*.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Szutor, P. and Zichar, M. (2023) 'Fast Radius Outlier Filter Variant for Large Point Clouds', *Data*, 8(10), 149. doi: 10.3390/data8100149.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
