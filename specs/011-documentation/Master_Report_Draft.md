# Master Report Draft

## Title

Scan to BIM: A Platform for Turning Point Clouds into Building Information Models

## Purpose

This file is the compact master draft for the final report. It keeps the report
structure in one place without becoming too long. Each chapter below includes:

- its role in the report
- a short summary of what it says
- a link to the full drafted chapter file

Use this file as the main editing spine, then expand from the linked chapter
drafts when moving into Word.

---

## Front Matter

Include in Word:

- Title page
- Abstract
- Keywords
- Table of contents
- List of figures
- List of tables

Draft status:

- Abstract: drafted
- Keywords: drafted

---

# Chapter 1. Introduction

Role:

- introduces the scan-to-BIM problem
- sets up the original broad vision and the final refined scope
- frames the whole report

Summary:

The introduction explains why raw indoor point clouds are difficult to convert
into structured BIM-oriented information, why this matters in practice, and why
the project uses a deterministic geometric backbone with bounded learned
integration. It also clarifies that the project began with a broader
architectural plus HVAC ambition, then narrowed toward a stronger and more
defensible semantic-processing core.

Full draft:

[Chapter_1_Introduction.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_1_Introduction.md>)

---

# Chapter 2. Business Need and Project Relevance

Role:

- answers why the project matters
- aligns the report with the examiner rubric
- shows originality, need, and domain complexity

Summary:

This chapter explains the practical need for scan-to-BIM automation, the gap
between raw scans and usable BIM-oriented information, and the value of a
platform approach rather than a single isolated model. It also explains why the
project remains relevant even after scope refinement, because it addresses a
real bottleneck in architectural interpretation workflows.

Full draft:

[Chapter_2_Business_Need_and_Project_Relevance.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_2_Business_Need_and_Project_Relevance.md>)

---

# Chapter 3. Literature Review

Role:

- gives the academic foundation
- explains why the final solution became hybrid
- supports later design decisions

Summary:

This chapter reviews scan-to-BIM workflow literature, point-cloud preprocessing
methods, deterministic geometric approaches, learned semantic segmentation
paths, weakly supervised ideas, and HVAC/MEP-related research. Its main purpose
is to show that the final project architecture is not arbitrary: it emerged from
comparing the strengths and constraints of multiple approaches.

Full draft:

[Chapter_3_Literature_Review.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_3_Literature_Review.md>)

---

# Chapter 4. Project Evolution and Decision Journey

Role:

- tells the process story
- explains branch evolution and scope changes
- shows disciplined engineering judgment

Summary:

This chapter traces the project from its original broader scan-to-BIM and HVAC
vision through the branch-by-branch journey: early BIM-Net exploration,
geometric-rule strengthening, RandLA scene-level integration, later semantic
refinement, and final documentation consolidation. It is one of the strongest
chapters for showing maturity because it frames scope reduction as a responsible
technical decision rather than a weakness.

Full draft:

[Chapter_4_Project_Evolution_and_Decision_Journey.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_4_Project_Evolution_and_Decision_Journey.md>)

---

# Chapter 5. Methodology

Role:

- explains how the team worked
- connects literature, engineering, testing, and documentation
- makes the project feel systematic

Summary:

This chapter describes the project methodology as a combination of
literature-driven inquiry, comparative method selection, branch-based
engineering, stage-oriented pipeline construction, artifact-oriented
development, validation-driven refinement, and disciplined scope control. It is
the bridge between the academic review and the implemented system.

Full draft:

[Chapter_5_Methodology.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_5_Methodology.md>)

---

# Chapter 6. System Architecture

Role:

- explains the major system parts
- shows how the C# core and Python learned boundary relate
- defines the active runtime flow

Summary:

This chapter presents the high-level architecture built around `PointCloudEngine`,
`PipelineRunner`, `PointCloudPipeline.Api`, the `ml/` boundary, and the
configuration/artifact layers. It shows that the system is modular, deterministic
at its core, and extensible through bounded learned-model integration rather
than tightly coupled experimentation.

Full draft:

[Chapter_6_System_Architecture.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_6_System_Architecture.md>)

---

# Chapter 7. Final Implemented Pipeline

Role:

- explains what the active system actually does
- stage-by-stage technical walkthrough
- defines the delivered core scope

Summary:

This chapter walks through the active runtime pipeline: point-cloud ingestion,
density reduction, scan-quality preflight, normal estimation, optional DBSCAN,
region-growing segmentation, PCA feature extraction, and semantic
classification. It is the clearest “implemented system” chapter and should be
used heavily in both the report and presentation.

Full draft:

[Chapter_7_Final_Implemented_Pipeline.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_7_Final_Implemented_Pipeline.md>)

---

# Chapter 8. Classification Strategy and Semantic Reasoning

Role:

- explains what makes the project technically distinctive
- covers rule-based logic, RandLA evidence, fusion, fallback, and provenance

Summary:

This chapter describes the semantic heart of the project. It explains the
deterministic rule-based classifier, finish-surface reasoning, window/door
handling, HVAC candidate caution, scene-level RandLA evidence, segment-level
aggregation, geometry plausibility gates, fallback logic, and provenance-aware
output behavior.

Full draft:

[Chapter_8_Classification_Strategy_and_Semantic_Reasoning.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_8_Classification_Strategy_and_Semantic_Reasoning.md>)

---

# Chapter 9. Implementation Highlights

Role:

- summarizes important classes, modules, configs, and artifacts
- serves as a lighter engineering chapter after architecture and pipeline

Summary:

This chapter highlights the most important practical engineering work in the
repository: the pipeline orchestration layer, the stage-oriented engine design,
the geometric backbone, the rule-based classifier, the bounded learned-model
integration path, the artifact/provenance system, the configuration model, and
the API wrapper. It works as a focused "how the implementation shows up in real
code" chapter.

Full draft:

[Chapter_9_Implementation_Highlights.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_9_Implementation_Highlights.md>)

---

# Chapter 10. Testing and Validation

Role:

- proves the project is credible
- explains how the system was checked, not just built

Summary:

This chapter describes deterministic stage validation, segmentation inspection,
rule-based semantic validation, learned-path validation, degraded-mode checks,
artifact-based review, and runtime/API checks. It also explains the limits of
the current validation depth, which helps the report stay honest without looking
weak.

Full draft:

[Chapter_10_Testing_and_Validation.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_10_Testing_and_Validation.md>)

---

# Chapter 11. Results and Discussion

Role:

- interprets what the project achieved
- explains why the final scope still matters
- connects outcomes back to the examiner criteria

Summary:

This chapter presents the strongest final results: a coherent processing
pipeline, a strong deterministic backbone, a layered semantic architecture,
bounded scene-level learned integration, and rich artifact/provenance support.
It also discusses what worked well, what remained difficult, and why the final
refined scope is still a meaningful scan-to-BIM contribution.

Full draft:

[Chapter_11_Results_and_Discussion.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_11_Results_and_Discussion.md>)

---

# Chapter 12. Limitations

Role:

- states the boundaries of the current implementation clearly
- protects the report from overclaiming

Summary:

This chapter explains the limits of the current system in scope, HVAC maturity,
BIM/IFC/Revit productionization, validation scale, learned-model dependency,
product/UI polish, and evolving documentation history. It frames these as
implementation boundaries, not as evidence that the core contribution is weak.

Full draft:

[Chapter_12_Limitations.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_12_Limitations.md>)

---

# Chapter 13. Future Work

Role:

- turns limitations into a forward roadmap
- shows that the project has a realistic path to growth

Summary:

This chapter identifies the main next directions: HVAC/MEP completion, BIM/IFC/
Revit productionization, broader benchmarking, stronger learned-model
experimentation, improved segmentation recovery, richer reviewer tooling, and a
future user-facing product layer. It positions the current project as a strong
foundation rather than a dead-end prototype.

Full draft:

[Chapter_13_Future_Work.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_13_Future_Work.md>)

---

# Chapter 14. Conclusion

Role:

- closes the report cleanly
- restates the final contribution
- ends on confidence and clarity

Summary:

This chapter closes the report by restating the scan-to-BIM challenge, the
project's research-driven and hybrid semantic-processing contribution, the
refined final scope, and the value of the result as a reviewable and extensible
platform prototype rather than an overclaimed end-to-end automation product.

Status:

- drafted

Draft file:

- [Chapter_14_Conclusion.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Chapter_14_Conclusion.md>)
- restate the project’s hybrid deterministic-plus-learned contribution

---

# References

Status:

- starter file assembled

Suggested citation style:

- IEEE

Starter file:

[References_Starter.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/References_Starter.md>)

---

# Abstract

Status:

- drafted

Draft file:

[Abstract_Draft.md](</e:/ITI 5 Month Program/ITI/Graduation Project/Project/Project-SecondStage/PointCloudPipeline/specs/011-documentation/Abstract_Draft.md>)

---

# Appendices

Suggested appendices:

- branch evolution timeline
- implemented vs researched vs planned matrix
- artifact examples
- key configuration files
- selected testing examples

---

## Next Best Steps

1. Move the abstract and chapter headings into Word
2. Add figures, tables, and captions chapter by chapter
3. Normalize references into one IEEE bibliography
4. Add in-text citations while copying sections into Word
5. Prepare appendices and documentation support materials
