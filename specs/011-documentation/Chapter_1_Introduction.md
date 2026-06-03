# 1. Introduction

## 1.1 Background

The growing use of laser scanning and point-cloud capture in the architecture,
engineering, and construction domain has created a strong need for workflows
that can transform raw spatial data into structured building information. Point
clouds provide dense geometric descriptions of real environments, but by
themselves they do not directly offer the semantic and object-level structure
required for Building Information Modeling (BIM). In practical workflows, this
means that large amounts of scan data often remain difficult to use without
substantial manual interpretation, cleaning, segmentation, and remodeling
<span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)</span>.

This gap has made scan-to-BIM one of the most important problems in digital
construction and building informatics. The central promise of scan-to-BIM is
that a captured environment can be processed into architectural knowledge such
as walls, floors, ceilings, openings, and service elements, then represented in
a form that supports analysis, renovation, documentation, and facility
management. However, this promise is difficult to realize in practice. Real
point clouds are noisy, incomplete, irregularly sampled, and often crowded with
mixed materials, occlusions, furniture, and ambiguous structural boundaries
<span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)</span>.

As a result, scan-to-BIM is not simply a classification problem. It is a
multi-stage interpretation problem that requires reliable preprocessing,
geometry-aware reasoning, segmentation, semantic inference, and a disciplined
handoff from raw data to structured representation. This broader perspective is
what shaped the foundation of the current project.

## 1.2 Problem Statement

The core problem addressed by this project is the difficulty of converting raw
indoor point-cloud data into structured, reviewable semantic information that
can support BIM-oriented workflows. Existing approaches in the literature range
from deterministic geometric pipelines to learned semantic segmentation models,
but each comes with tradeoffs. Purely geometric workflows may be explainable and
stable, yet struggle with some fine-grained semantics. Learned workflows may
capture richer contextual patterns, yet they can be difficult to trust,
integrate, or validate under limited data and runtime constraints <span style="color:#4F81BD">(Martens and
Blankenbach, 2023; Hu et al., 2020; Zbirovský and Nežerka, 2025)</span>.

In the context of this project, the problem was further shaped by practical
limitations. The team needed a solution that could operate on the project’s
available point-cloud forms, fit the local development environment, remain
interpretable for engineering review, and still leave room for learned semantic
experimentation. The challenge was therefore not only to produce semantic
outputs, but to design a pipeline in which those outputs could be justified,
traced, and improved.

The project also began with a broader ambition that included HVAC/MEP-aware
modeling and stronger BIM-oriented end goals. This enlarged the problem beyond
architectural surface interpretation alone and forced the team to think in terms
of platform design rather than a single narrow algorithm. Over time, that
ambition was refined, but it remained an important part of the project’s
decision-making context.

## 1.3 Motivation

The motivation behind this project is both practical and technical. From a
practical perspective, scan-to-BIM remains highly relevant because manual
conversion of scanned spaces into structured models is time-consuming,
specialized, and difficult to scale. A workflow that can automate even part of
the interpretation process has value in renovation, digital documentation, BIM
updating, facility analysis, and future automation pipelines <span style="color:#4F81BD">(Volk, Stengel and
Schultmann, 2014; Wang and Kim, 2019)</span>.

From a technical perspective, the problem is compelling because it lies at the
intersection of geometry processing, semantic reasoning, machine learning, and
software architecture. Solving it requires more than applying a pretrained
model. It requires a full data-processing workflow in which local geometry,
structural context, semantic evidence, and runtime reliability all work
together.

The project is also motivated by the observation that many technically ambitious
pipelines are difficult to review or defend because they either over-rely on
black-box semantic outputs or under-document how decisions are made. A major
motivation of this work was therefore to build a pipeline that remains
reviewable: one in which deterministic logic, learned evidence, fallback
behavior, and artifact generation all contribute to a clearer engineering
story.

## 1.4 Project Aim

The overall aim of this project is to develop a research-driven scan-to-BIM
platform prototype that processes indoor point-cloud data through a deterministic
geometric backbone and optional learned semantic integration in order to produce
reviewable architectural interpretation outputs.

At the beginning of the project, this aim was framed more broadly. The team
explored the possibility of covering both architectural structure and HVAC/MEP
elements within a larger end-to-end scan-to-BIM workflow. As implementation and
validation progressed, the aim was refined toward a more defensible delivered
scope: building a strong processing and semantic interpretation foundation first,
while preserving HVAC and richer BIM handoff as future extension paths.

Thus, the final aim of the project is not to claim complete industrial BIM
automation in its current branch, but to deliver a technically serious and
well-documented platform foundation that can interpret raw point-cloud scenes,
produce semantically meaningful artifacts, and support future BIM-oriented
development.

## 1.5 Objectives

To achieve this aim, the project pursued the following objectives:

1. Build a structured point-cloud processing pipeline for indoor scene
   interpretation.
2. Implement deterministic geometric stages for preprocessing, segmentation, and
   segment-level reasoning.
3. Investigate and compare multiple semantic strategies from the literature,
   including deterministic and learned approaches.
4. Integrate a learned semantic path in a bounded and reviewable way rather than
   as an unverified replacement for the full workflow.
5. Produce reviewer-facing artifacts and provenance outputs that explain how
   semantic decisions are reached.
6. Document the engineering journey, including scope changes, explored methods,
   and final implementation boundaries.
7. Establish a practical foundation for future HVAC/MEP and BIM handoff
   expansion.

These objectives reflect both the technical and documentation-oriented goals of
the project. They show that the work was concerned not only with implementation,
but also with creating a defensible and traceable development process.

## 1.6 Scope

The scope of the final implemented project centers on indoor point-cloud
preprocessing, segmentation, semantic interpretation, learned evidence
integration, and reviewable artifact generation. More specifically, the active
branch delivers:

- point-cloud ingestion and preparation
- density reduction and optional denoising
- scan-quality preflight
- normal estimation
- region-growing segmentation
- PCA-based segment feature extraction
- deterministic rule-based semantic reasoning
- optional scene-level RandLA evidence aggregation and fusion
- reviewer-facing semantic and provenance artifacts

At the same time, several areas remain outside the fully completed delivered
scope. These include:

- a fully validated end-to-end HVAC/MEP reconstruction workflow
- fully productionized BIM/IFC/Revit authoring and downstream export
- large-scale benchmark validation across broad real-world datasets
- a polished end-user-facing interface layer

It is important to emphasize that these out-of-scope or partially completed
areas were not ignored. Many of them were actively researched, planned, or
architecturally anticipated during the project. However, the final branch does
not present them as equally mature implemented outcomes.

## 1.7 Significance of the Project

This project is significant for three main reasons.

First, it addresses a real and difficult problem in BIM automation. Indoor
point-cloud interpretation is technically demanding and practically relevant,
especially when the goal is to move from raw scan geometry toward meaningful
building understanding <span style="color:#4F81BD">(Volk, Stengel and Schultmann, 2014; Wang and Kim,
2019)</span>.

Second, the project contributes a balanced engineering approach. Rather than
choosing between pure deterministic geometry and pure learned inference, it
builds a workflow in which both can interact under explicit control. This
produces a more trustworthy semantic architecture than either extreme alone
<span style="color:#4F81BD">(Hu et al., 2020; Martens and Blankenbach, 2023; Zbirovský and Nežerka, 2025)</span>.

Third, the project is significant as a documented engineering journey. The final
value of the work lies not only in the code that exists, but also in the way the
team investigated alternatives, refined scope, preserved traceability, and
arrived at a coherent delivered core. This makes the project valuable not only
as a prototype, but also as a case study in disciplined technical decision
making.

## 1.8 Report Organization

The remainder of this report is organized as follows.

Chapter 2 discusses the business relevance and broader practical need behind the
project. Chapter 3 presents the literature review and the main methodological
directions that informed the work. Chapter 4 explains the evolution of the
project and the technical decisions that shaped the final scope. Chapter 5
describes the methodology used to investigate, compare, and implement the
system.

Chapter 6 presents the final system architecture, while Chapter 7 details the
implemented pipeline stage by stage. Chapter 8 explains the classification
strategy and semantic reasoning logic that distinguish the project’s final
workflow. Chapter 9 focuses on implementation highlights and important system
modules. Chapter 10 documents the testing and validation strategy, and Chapter
11 discusses the resulting outcomes and their meaning.

Finally, Chapter 12 presents the limitations of the current implementation, and
Chapter 13 outlines future work directions that build on the present
foundation.

## 1.9 Summary

In summary, this project addresses the challenge of transforming raw indoor
point-cloud data into structured and reviewable semantic information for
scan-to-BIM-oriented workflows. It approaches this challenge through a
deterministic geometric backbone, bounded learned semantic integration, and a
strong emphasis on explainability, artifact generation, and scope discipline.

The following chapters show how this approach was researched, implemented,
validated, and refined into a coherent final platform prototype that, although
not yet a complete industrial BIM solution, provides a strong and credible
foundation for continued development.

## Chapter References

- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', *Automation in Construction*, 38, pp. 109-127.
- Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', *Advanced Engineering Informatics*, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
