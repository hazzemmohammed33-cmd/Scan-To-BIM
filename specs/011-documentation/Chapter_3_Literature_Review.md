# 3. Literature Review

## 3.1 Overview

The literature review for this project was not conducted as a purely academic
background exercise. Instead, it functioned as an active decision-making layer
for the engineering process. Because scan-to-BIM spans geometry processing,
semantic segmentation, object interpretation, and BIM-oriented representation,
the team needed to investigate multiple categories of methods before committing
to a final implementation direction. As a result, the literature review served
two purposes at once: first, to understand the current state of scan-to-BIM and
point-cloud interpretation research; second, to compare candidate methods
against the practical constraints of the project environment.

This review therefore covers more than one class of source. It includes
high-level scan-to-BIM surveys, point-cloud preprocessing and segmentation
methods, deterministic geometry-based workflows, deep-learning-based semantic
approaches, weakly supervised and label-efficient strategies, and HVAC/MEP-
oriented research. Together, these sources explain why the final project took a
hybrid path instead of adopting a single literature method unchanged.

The review also helps clarify one of the central themes of the project: the
distance between what is attractive in theory and what is implementable in a
bounded local workflow. Many methods in the literature are strong in one
dimension, such as semantic accuracy, formal BIM object generation, or richly
labeled training behavior, but become difficult to reproduce under real project
constraints such as XYZ-only scans, limited hardware, absent labeling budgets,
and the need for explainable intermediate outputs. This tension shaped the
project significantly and is one of the reasons the literature review is tightly
connected to the final architecture.

## 3.2 Scan-to-BIM as a Multi-Stage Workflow

The first major lesson from the literature is that scan-to-BIM is best treated
as a workflow rather than as a single algorithmic task. Survey and review papers
consistently describe the process as a sequence of stages that begins with data
acquisition and cleaning, passes through registration and segmentation, and
eventually aims at object recognition, structural interpretation, and BIM
generation. This view appears repeatedly in the collected reading materials and
strongly influenced the way the project was organized <span style="color:#4F81BD">(Volk, Stengel and
Schultmann, 2014; Wang and Kim, 2019; Zbirovský and Nežerka, 2025)</span>.

This literature perspective is important because it discourages overly narrow
solutions. A point-cloud classifier on its own is not enough to solve the
broader problem if the input cloud remains noisy, poorly segmented, or
geometrically ambiguous. Likewise, a strong geometric pipeline alone may not
provide adequate semantic detail for all classes of architectural interpretation.
The literature therefore supports the idea that scan-to-BIM requires interaction
between multiple processing layers rather than a one-stage semantic shortcut.

This insight aligns directly with the final project structure. The repository’s
active pipeline reflects a staged philosophy: reading, reduction, preflight,
normal estimation, segmentation, feature extraction, and semantic reasoning are
all treated as explicit steps. In this sense, the project’s architecture is
already one of its most literature-aligned outcomes.

## 3.3 Point-Cloud Preprocessing and Geometric Preparation

Another consistent theme in the literature is the importance of preprocessing.
Before any reliable semantic or object-level interpretation can occur, point
clouds must be cleaned, reduced, and transformed into forms suitable for later
analysis. The collected review materials repeatedly highlight operations such as
noise removal, downsampling, neighborhood analysis, and local feature
construction as critical foundations for all downstream tasks <span style="color:#4F81BD">(Ruan and Liu,
2022; Szutor and Zichar, 2023)</span>.

This is especially relevant in indoor scan-to-BIM settings, where raw scans may
contain clutter, redundant density, occlusions, and varying surface quality.
Literature on point-cloud processing methods emphasizes that computational
efficiency and semantic quality are strongly affected by early preprocessing
decisions. A point cloud that is too dense can make later stages unstable or
needlessly expensive, while a point cloud reduced too aggressively may lose
important structural cues. Similarly, outlier removal and local geometry
estimation are often presented as necessary preconditions for segmentation or
fitting <span style="color:#4F81BD">(Ruan and Liu, 2022; Martens and Blankenbach, 2023)</span>.

The literature on storage and access formats also matters at this stage.
Practical reviews of point-cloud data management show that simple ASCII point
sets such as XYZ or TXT remain attractive when a workflow prioritizes
transparency and easy custom parsing, while richer exchange formats such as
LAS/LAZ and E57 preserve more metadata and interoperability context <span style="color:#4F81BD">(Khalsa,
Pritchard and Veenendaal, 2022)</span>. This distinction is directly relevant to the
current project because the active branch prioritized lightweight XYZ/TXT
ingestion in C# while keeping E57 as an anticipated exchange path for later
extension.

The project’s density-reduction, normal-estimation, and optional noise-removal
stages are strongly aligned with this literature background. Rather than
treating preprocessing as a generic boilerplate step, the final implementation
adopts it as a core part of the architecture. This agreement between literature
and implementation helps justify why so much of the project’s engineering effort
was invested in the early pipeline stages.

## 3.4 Deterministic Geometry-Based Scan-to-BIM Approaches

The literature review also gave strong attention to deterministic or
geometry-first methods. This category includes workflows such as Cloud2BIM,
VOX2BIM+, and related approaches that depend on explicit structural assumptions,
geometric segmentation, plane or line extraction, histogram reasoning, and
layout reconstruction. These methods are particularly attractive in contexts
where interpretability, low data dependence, and engineering control are more
important than purely benchmark-driven model performance <span style="color:#4F81BD">(Martens and
Blankenbach, 2023; Zbirovský and Nežerka, 2025)</span>.

Cloud2BIM-inspired literature emphasizes the value of structural assumptions and
layout reasoning, especially in indoor architectural environments. By relying on
height-banded analysis, wall extraction, opening reasoning, and architectural
topology, such approaches can provide interpretable intermediate results that
are easier to audit than black-box semantic predictions. VOX2BIM+-style logic
adds complementary value through Z-histogram-based floor and ceiling reasoning
and through geometric organization of large indoor spaces. AI-Manhattan and
related geometry-plus-optimization ideas contribute another perspective by
showing how deterministic or lightly learned structure can be reconstructed when
the environment fits strong architectural assumptions.

These methods were particularly influential for the project because they matched
several practical needs: they can operate without requiring large labeled
training sets, they align with the project’s emphasis on structured geometry,
and they are more naturally explainable than purely end-to-end learned systems.
This does not mean the literature suggested that deterministic methods are
sufficient for every semantic challenge. Rather, it showed that geometry-first
reasoning provides a strong baseline and often an essential backbone for any
more advanced scan-to-BIM workflow <span style="color:#4F81BD">(Martens and Blankenbach, 2023; Zbirovský
and Nežerka, 2025)</span>.

That lesson clearly appears in the final branch. The implemented pipeline is
fundamentally geometric at its core, even where learned evidence is later
introduced.

## 3.5 Segment-Level Feature Reasoning and Rule-Based Classification

The literature and project-specific analysis also highlighted the importance of
segment-level features. Once a scene is segmented into coherent regions, those
regions can be described by shape, orientation, extent, and distribution-based
descriptors that support higher-level semantic interpretation. In the context of
deterministic workflows, this often means PCA-derived properties, bounding
geometry, axis behavior, and local context signals <span style="color:#4F81BD">(Ruan and Liu, 2022;
Martens and Blankenbach, 2023)</span>.

This family of methods is particularly relevant for indoor architecture because
many target categories can be distinguished through geometric tendencies before
they can be confirmed semantically. Floors, ceilings, wall-like spans, clutter
residuals, and service-like elongated candidates all exhibit structural traits
that can be encoded through segment-level features. The literature does not
suggest that this solves the entire scan-to-BIM problem, but it supports the
idea that feature-driven rule systems remain valuable when designed carefully.

This insight strongly influenced the project’s rule-based Tier-B path. The final
semantic backbone relies on segment features not merely as intermediate data,
but as interpretable evidence for classification and review-state routing. The
project’s emphasis on finish surfaces, candidate states, and geometry plausibility
can all be understood as an extension of this literature-backed feature-centric
reasoning tradition.

## 3.6 Deep Learning for Point-Cloud Semantics

A major portion of the literature review focused on deep learning approaches to
point-cloud semantic segmentation. These methods are appealing because they can
learn complex spatial patterns and semantic distinctions that are difficult to
encode manually. Architectures discussed in the project’s collected materials
include Scan2BIM-Net, BIMNet++-style voxel workflows, RandLA-Net, and broader
families of point-cloud neural models that operate on points, voxels, or
derived local representations <span style="color:#4F81BD">(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Hu et al., 2020; Chen and Luo, 2026)</span>.

The literature makes clear that deep learning can provide stronger semantic
recognition than many purely deterministic methods, especially when sufficient
training data and model-task alignment are available. However, the review also
reveals important practical issues. Many models depend on specific input
modalities, such as RGB information, dense voxel assumptions, or benchmark-
specific label spaces. Others require large training pipelines, substantial
runtime dependencies, or narrower task framing than what the project needed.

For the current project, the deep-learning literature was therefore influential
but not adopted blindly. It encouraged semantic experimentation while also
highlighting that model choice must respect input modality, hardware, data
availability, and integration complexity. This is one reason the final system
did not become a model-only workflow. Instead, it used deep-learning ideas as
bounded semantic layers on top of a deterministic processing base.

## 3.7 BIM-Net-Oriented Architectural Segmentation

Within the deep-learning literature, BIM-Net-oriented paths were especially
important in earlier project phases. These methods suggested a route for
architectural semantic classification based on voxelized representations and a
structured class vocabulary relevant to indoor building elements. The appeal of
this direction lay in its ability to inject semantic intelligence into the
pipeline without requiring the team to train a completely new model from
scratch <span style="color:#4F81BD">(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Chen and Luo, 2026)</span>.

However, the literature-informed evaluation also exposed limitations. A learned
path that treats each segment or block independently may lose broader scene
context. Voxel-based methods can also create tension between architectural
semantic richness and geometric fidelity, especially when segments are too small
or when room-scale structure is compressed into a limited fixed-resolution
representation. These limitations do not make BIM-Net-related work irrelevant;
they explain why the project’s early learned directions gradually evolved
toward more context-aware alternatives <span style="color:#4F81BD">(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Hu et al., 2020)</span>.

This literature-driven tension is visible in the branch progression. Early
BIM-Net-oriented semantic handoff and dense block experimentation were not dead
ends; they were part of the comparative process through which the project
learned what kind of learned evidence path was more appropriate for the current
pipeline <span style="color:#4F81BD">(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Hu et al., 2020; Chen and Luo, 2026)</span>.

## 3.8 RandLA-Net and Scene-Level Learned Evidence

RandLA-Net and related scene-level point-cloud semantic models became
particularly significant in the later literature and implementation phases of
the project. The attraction of this direction lies in its ability to operate on
point-wise scene semantics rather than only on isolated segment or voxel blocks.
This better matches the idea that indoor semantic interpretation often depends
on room-level context rather than on local fragments alone <span style="color:#4F81BD">(Hu et al., 2020)</span>.

The literature around RandLA-style methods supports several ideas that aligned
well with the project’s evolution. First, point-wise scene-level inference can
capture broader contextual structure than per-segment semantic calls. Second,
learned predictions can still be useful even when the project’s final unit of
interpretation is not the point, but a segment or candidate structure. Third,
scene-level semantic models can be integrated as evidence sources rather than as
the sole authority over final labels.

This last point became especially important for the project. The literature did
not simply encourage switching to RandLA as a replacement for geometry. It
helped motivate a more sophisticated hybrid view: let the learned model operate
where it is naturally strongest, then aggregate its evidence back into the
deterministic segment structure already owned by the pipeline. This is one of
the clearest places where literature insight directly shaped the implemented
architecture <span style="color:#4F81BD">(Hu et al., 2020)</span>.

## 3.9 Weakly Supervised and Label-Efficient Directions

The literature review also covered weakly supervised, label-efficient, and
self-training-based segmentation strategies. These methods are especially
relevant in projects like this one because they address a major practical
constraint: the difficulty of obtaining sufficiently large, well-labeled
point-cloud datasets for domain-specific indoor tasks, particularly those that
go beyond generic architectural classes.

Weakly supervised and label-efficient methods are appealing because they offer a
way to reduce annotation cost while still building stronger semantic models.
However, the literature also suggests that these methods come with their own
complexity. They often require carefully designed training workflows, multi-stage
teacher-student logic, or additional assumptions about interpolated structure
and label propagation. This means they are promising as future research or
phase-two directions, but may be difficult to operationalize quickly in a
bounded implementation cycle.

For the current project, these methods were valuable mainly as future-oriented
guidance. They help explain how the system could later move beyond fully
deterministic logic or fully pretrained reuse if the team acquires the data,
time, and infrastructure needed for a stronger supervised or semi-supervised
semantic path.

## 3.10 HVAC and MEP-Specific Literature

A particularly important part of the review focused on HVAC/MEP-related research.
This was necessary because the broader project ambition included not only
architectural surfaces, but also service elements such as ducts and pipes.
Compared with architectural floor/wall/ceiling interpretation, MEP-related
scan-to-BIM tasks are more specialized and often more difficult. They demand
more specific geometry fitting, better domain data, and more careful separation
from architectural clutter or structural elements.

The collected literature suggests that HVAC/MEP workflows often rely on a
combination of geometric fitting, domain-specific priors, and specialized
semantic logic. They are less likely to be solved robustly by simple generic
architectural classifiers alone. This was one of the most important findings of
the review because it demonstrated that HVAC could not be treated as a trivial
extension of wall/floor/ceiling classification <span style="color:#4F81BD">(Dimitrov and Golparvar-Fard,
2015; Wang et al., 2021; Chen and Luo, 2026)</span>.

The literature also highlighted a data problem: compared with general indoor
semantic segmentation, relevant HVAC datasets and reproducible validation paths
are harder to obtain or less aligned with the project’s immediate environment.
This became one of the major reasons why HVAC remained more mature as a research
direction than as a fully delivered subsystem in the final branch.

## 3.11 What the Literature Suggested About Hybrid Design

When viewed together, the literature does not point toward one perfect solution.
Instead, it suggests that a hybrid design is often the most practical and
defensible route for scan-to-BIM under constrained conditions. Deterministic
geometry provides transparency, structured surface reasoning, and physical
consistency. Learned models provide semantic context and the possibility of
recovering meaning that rules alone may miss. Workflow literature shows that
preprocessing, segmentation, and representation choices remain critical no
matter which semantic strategy is used.

This hybrid lesson strongly shaped the final project. The implemented system is
not a direct reproduction of one paper, but a synthesis: deterministic geometry
owns the core pipeline, rule-based semantics provide a transparent baseline,
learned scene-level evidence contributes where it is useful, and provenance
artifacts preserve the interpretability of the whole process. In this sense, the
literature review did not merely inspire the project; it justified its final
architecture <span style="color:#4F81BD">(Hu et al., 2020; Martens and Blankenbach, 2023; Zbirovsky and
Nezerka, 2025; Chen and Luo, 2026)</span>.

## 3.12 Research Gaps and Relevance to the Current Project

The reviewed literature also reveals several research and engineering gaps that
are directly relevant to this project.

First, many methods are strong at either geometry or semantics, but fewer are
strong at integrating both in a reviewable workflow. Second, methods that appear
promising in research settings are often sensitive to assumptions about data
modality, labels, hardware, or environment setup. Third, HVAC and MEP
interpretation remains less mature and less easily integrated than more general
architectural segmentation. Fourth, the transition from semantic interpretation
to stable BIM-authoring output remains a major engineering step rather than a
trivial final export.

These gaps explain the final value of the current project. The project’s
contribution is not that it solved every gap completely. Its contribution is
that it built a realistic and technically coherent pipeline foundation inside
these constraints, while preserving a traceable path toward future expansion.

## 3.13 Summary

In summary, the literature review showed that scan-to-BIM is a multi-stage
problem that cannot be reduced to one semantic model or one geometric routine.
The collected sources emphasized the importance of preprocessing, segmentation,
structured geometry, semantic enrichment, and careful workflow integration. They
also showed that deterministic methods, deep-learning approaches, and hybrid
strategies each have distinct strengths and limitations.

For this project, the review ultimately supported a hybrid interpretation of the
problem: use deterministic geometry as the core processing backbone, add learned
semantic evidence in a bounded and reviewable way, and preserve architectural
and semantic outputs through explicit artifacts and provenance. This literature-
grounded direction is what led to the final architecture and pipeline described
in the following chapters.

## Chapter References

- Campagnolo, D., Camuffo, E., Michieli, U., Borin, P., Milani, S. and Giordano, A. (2023) 'Fully automated scan-to-BIM via point cloud instance segmentation', in *IEEE International Conference on Image Processing (ICIP 2023)*, pp. 291-295. doi: 10.1109/ICIP49359.2023.10222064.
- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) *A Review of Options for Storage and Access of Point Cloud Data in the Cloud*.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Noichl, F. and Collins, F.C. (2024) 'Enhancing point cloud semantic segmentation in the data-scarce domain of industrial plants through synthetic data', *Computer-Aided Civil and Infrastructure Engineering*.
- Perez-Perez, Y., Golparvar-Fard, M. and El-Rayes, K. (2021) 'Scan2BIM-Net: Deep learning method for segmentation of point clouds for scan-to-BIM', *Journal of Construction Engineering and Management*, 147(9), 04021107. doi: 10.1061/(ASCE)CO.1943-7862.0002132.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Szutor, P. and Zichar, M. (2023) 'Fast Radius Outlier Filter Variant for Large Point Clouds', *Data*, 8(10), 149. doi: 10.3390/data8100149.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
