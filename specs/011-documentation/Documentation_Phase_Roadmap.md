# Documentation Phase Roadmap

## Purpose

This file is the working roadmap for the final documentation phase of the
`011-Documentation` branch. It is grounded in the current repository state,
the literature folder under this spec, and the examiner evaluation sheet.

The goal is not only to describe the final result, but to document the full
engineering journey: the ideas we explored, the pivots we made, what we
implemented, what we intentionally excluded, and why.

## 1. Repo-Grounded Truth We Should Present

### 1.1 What the project is today

The current implemented core is:

- a C# point-cloud pipeline in `PointCloudEngine`
- a CLI runner in `PipelineRunner`
- an API wrapper in `PointCloudPipeline.Api`
- a local Python learned-model boundary under `ml/`
- reviewer-facing semantic and provenance artifacts

The active pipeline described in
`plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md` and
`PipelineRunner/Program.cs` is:

1. Read point cloud
2. Density reduction
3. Scan-quality preflight when needed
4. Normal estimation
5. Optional DBSCAN noise filtering
6. Region-growing segmentation
7. PCA feature extraction
8. Segment classification using geometric rules with optional RandLA evidence

### 1.2 What is actually implemented vs researched

Implemented and demonstrable now:

- deterministic preprocessing and segmentation
- scan-quality preflight
- geometric rule-based classification
- RandLA scene-level integration path
- fusion/fallback provenance artifacts
- door/window/finish-surface reasoning
- API job submission wrapper

Researched, planned, or only partially scaffolded:

- full HVAC modeling and fitting as a finished product
- final IFC/Revit handoff as a delivered production path
- polished end-user application UI
- fully automated BIM authoring from the current branch

### 1.3 The HVAC truth we should say clearly

We should explicitly document this project evolution:

- The original vision included architectural elements and HVAC/MEP modeling.
- The literature review and planning phases explored HVAC datasets, methods,
  fitting strategies, and BIM handoff ideas extensively.
- During execution, the team prioritized the architectural/semantic pipeline
  and reviewable classification workflow because of time limits, hardware
  limits, data availability, and model-integration complexity.
- The current pipeline still contains HVAC candidate concepts and research
  traces, but HVAC is not a finalized end-to-end delivered modeling path in
  the active workflow.

This is not a weakness if we present it well. It shows responsible scope
management.

### 1.4 The BIM export truth we should say clearly

The codebase includes export modes, artifact schemas, and planned BIM handoff
contracts, but the active runner is still centered on segmentation,
classification, learned/geometric arbitration, and review artifacts.

So the safest claim is:

- the project is a scan-to-BIM platform/prototype with a strong
  preprocessing-segmentation-semantic-review backbone
- BIM handoff/export is part of the architecture and research direction
- not every planned BIM-authoring stage is fully productionized in the current
  branch

### 1.5 The UI truth we should say clearly

The repository contains a CLI runner and an API project, not a polished
frontend product. If we show an "interface", it should be one of:

- pipeline output visualizations
- artifact viewers
- API/runner workflow visuals
- any separate team-made mockup or prototype only if we label it honestly

Do not imply that a full commercial-style application UI exists in this branch
unless we have a real build for it.

## 2. Literature Assets We Should Reuse

### 2.1 Core traceability docs

Use these as the backbone:

- `MASTER_PIPELINE_TRACEABILITY_DOSSIER.md`
- `PIPELINE_TRACEABILITY_INVENTORY.md`

Role:

- distinguish implemented vs planned vs researched
- support the "process we followed" chapter
- help us avoid overclaiming

### 2.2 Literature files and where to use them

- `scan_to_bim_reviews.md`
  Use in the literature review and problem framing.
- `Scan-to-BIM Workflow.md`
  Use as a high-level workflow reference.
- `Literature Classification.md`
  Use to structure the literature review section.
- `Point_Cloud_Processing_Methods_Comparison_and_Workflow_Recommendations.md`
  Use for preprocessing/segmentation/background.
- `Cloud2Bim_Technical_Breakdown.md`
  Use when discussing deterministic geometric workflows.
- `VOXBIM_Plus_Approach.md`
  Use for floor/ceiling and structural workflow references.
- `AI_Manhattan_Technical_Breakdown.md`
  Use in the "alternatives considered" section.
- `BIM-Net_Refined_Architecture_v2.md`
  Use in the historical learned-model path section.
- `ILFA_Net_Technical_Breakdown.md`
  Use as a learned-model comparison reference.
- `Label-Efficient_Segmentation_Technical_Breakdown.md`
  Use in future work or weak-supervision discussion.
- `Weakly_Supervised_Segmentation_2020_Technical_Breakdown.md`
  Use in future work or data-scarcity discussion.
- `GPT4Point_Analysis.md`
  Use only in future work / excluded options / why not chosen.
- `Deep_Comparative_Analysis_and_Implementation_Strategy.md`
  Use in methodology and decision-making narrative.
- `mini_research_paper.md`
  Use as raw material for the abstract and intro, but revise it so it matches
  the actual final scope.

## 3. Examiner Criteria We Must Satisfy

From the examiner sheet:

- Business Domain
  - originality: 5
  - complexity: 5
  - business need: 5
- Technical Approach
  - innovation: 5
  - complexity: 5
  - tools and technologies: 5
- Implementation (Work Done)
  - product completeness: 15
  - product testing: 15
  - product usability: 15
- Documentation
  - project management documents: 5
  - technical manuals: 5
  - user manuals: 5
- Oral Presentation
  - overall presentation quality
  - visual aids
  - poster/publicity materials
  - total oral presentation category: 10

### 3.1 What this means strategically

To score well, our documentation must make these points easy to see:

- the problem is real and valuable
- the technical path is ambitious and well-reasoned
- the implementation work is substantial even where scope changed
- testing and validation were thoughtful
- documentation is structured, not improvised
- visuals are part of the evaluation, not decoration

## 4. Master Narrative We Should Use

Recommended project story:

1. We started from the broader scan-to-BIM challenge with architectural and
   HVAC ambitions.
2. We conducted structured literature review and method comparison rather than
   jumping directly into one model.
3. We built a deterministic C# point-cloud pipeline to own preprocessing,
   segmentation, and explainable geometry.
4. We experimented with learned semantic paths, first around BIM-Net-related
   ideas, then moved toward RandLA scene-level integration.
5. We discovered that full HVAC automation and full BIM-authoring would require
   more data, validation, and implementation time than the project window
   allowed.
6. We therefore narrowed the delivered scope to a stronger, more defensible
   result: a reviewable scan-processing and semantic-classification pipeline
   with explicit provenance and future BIM/HVAC extension points.

This narrative makes the team look disciplined, research-driven, and honest.

## 5. Main Deliverables We Need

### 5.1 Academic-style final report (Word)

Purpose:

- the full story from start to finish
- formal references
- technical detail
- methodology, decisions, implementation, validation, limitations

### 5.2 Presentation deck (PPT)

Purpose:

- persuasive summary
- clear visuals
- easy oral delivery
- emphasize contribution, pipeline, results, and decisions

### 5.3 Poster / abstract sheet

Purpose:

- one-page conference-style summary
- visually strong
- consistent with the report abstract

### 5.4 Supporting documentation pack

Purpose:

- project management docs
- technical manual
- user manual
- appendix/evidence tables

## 6. Recommended Final Report Structure

### 6.1 Front matter

1. Title page
2. Abstract
3. Keywords
4. Acknowledgment if needed
5. Table of contents
6. List of figures
7. List of tables

### 6.2 Core chapters

1. Introduction
   - problem statement
   - motivation
   - project context
   - objectives
   - scope

2. Business Need and Industry Relevance
   - why scan-to-BIM matters
   - value to BIM workflows
   - why automation is hard

3. Literature Review
   - scan-to-BIM workflow literature
   - point-cloud preprocessing and segmentation
   - learned models for semantic segmentation
   - BIM handoff literature
   - HVAC/MEP-specific research

4. Project Evolution and Decision Journey
   - original broad vision
   - early assumptions
   - candidate methods considered
   - why some directions were excluded
   - why HVAC became future work rather than delivered scope

5. Methodology
   - research process
   - branch-by-branch development process
   - experimentation logic
   - evaluation strategy

6. System Architecture
   - repository structure
   - C# engine
   - Python learned-model boundary
   - CLI/API surfaces
   - artifact flow

7. Final Implemented Pipeline
   - read
   - density reduction
   - preflight
   - normal estimation
   - DBSCAN
   - segmentation
   - PCA features
   - classification/fusion

8. Classification Strategy and Semantic Logic
   - rule-based Tier-B
   - RandLA experimental path
   - fusion and fallback
   - provenance and reviewability

9. Implementation Highlights
   - important classes/modules
   - output artifacts
   - configuration
   - API capabilities

10. Testing and Validation
   - what was tested
   - office scenes / smoke runs
   - qualitative and quantitative checks
   - known issues and mitigations

11. Results and Discussion
   - what worked well
   - what remained unstable
   - why the current scope is still valuable

12. Limitations
   - no finished HVAC modeling pipeline
   - no full production BIM authoring
   - limited validation set
   - limited UI/productization

13. Future Work
   - HVAC/MEP completion
   - IFC/Revit productionization
   - stronger benchmarks
   - broader UI/product layer
   - improved learned model path

14. Conclusion

15. References

16. Appendices
   - architecture diagrams
   - criteria mapping
   - branch timeline
   - artifact examples
   - config excerpts

### 6.3 Sections that will make us stand out

These are the most important differentiators:

- a real "Project Evolution and Decision Journey" chapter
- a clear implemented-vs-researched-vs-planned table
- a branch/timeline diagram from `003` to `009`
- an honest HVAC scope-change explanation
- a provenance-first explanation of why our pipeline is reviewable

## 7. Presentation Deck Structure

Recommended 12-slide structure:

1. Title + one-sentence value proposition
2. Problem and motivation
3. Why scan-to-BIM is difficult
4. Original project vision
5. Research and decision journey
6. Final architecture
7. Final pipeline flow
8. Geometric rules + RandLA integration
9. Key outputs and artifacts
10. What we achieved vs what we deferred
11. Testing, lessons learned, and limitations
12. Future work + closing impact statement

### 7.1 Slides we must not skip

- the pivot slide: from broad scan-to-BIM + HVAC ambition to the final
  deliverable
- the architecture slide
- the process/timeline slide
- the limitations/future-work slide

## 8. Poster / Abstract Page Structure

Recommended poster blocks:

1. Title
2. Team + supervisor
3. Abstract paragraph
4. Problem statement
5. Method summary
6. Final pipeline diagram
7. Key contributions
8. Main outputs/results
9. Limitations and future work
10. QR code or repo/demo reference if allowed

### 8.1 Poster visuals to prioritize

- one clean architecture/pipeline diagram
- one semantic output visualization
- one geometric segmentation or classification artifact visualization
- one compact timeline or branch evolution graphic
- team member strip if required by faculty style

### 8.2 Poster visuals to avoid unless verified

- fake polished UI screens
- BIM/Revit screenshots that imply a finished end-to-end export if that was not
  actually validated
- HVAC diagrams that imply completed automated MEP modeling

## 9. Project Management, Technical Manual, and User Manual

To satisfy the documentation criteria, split the support docs clearly:

### 9.1 Project management docs

Include:

- charter / project idea
- scope and vision
- objectives
- timeline / milestones
- branch evolution or implementation roadmap
- risks and scope changes

### 9.2 Technical manual

Include:

- architecture
- environment setup
- solution structure
- pipeline stages
- configuration files
- model/runtime dependencies
- artifact formats
- testing procedure

### 9.3 User manual

Include:

- how to run the CLI
- how to run the API
- required inputs
- expected outputs
- common errors
- how to interpret artifacts

## 10. What We Should and Should Not Claim

### Safe claims

- deterministic point-cloud preprocessing and segmentation pipeline
- research-driven scan-to-BIM workflow development
- rule-based semantic classification plus learned-model experimentation
- provenance-rich artifacts and explainable fallback behavior
- strong documentation and traceability across phases

### Claims to phrase carefully

- "BIM handoff" should be described as designed/scaffolded/prototyped unless we
  present confirmed final export evidence
- "HVAC automation" should be described as researched and partially prepared,
  not finalized end-to-end
- "application UI" should only be described if we show a real implemented UI

### Claims to avoid

- full automated BIM generation in production-ready form
- complete HVAC modeling delivery
- full Revit automation as a finished feature
- production-grade commercial product language

## 11. Documentation Workflow We Should Follow

### Phase A - Freeze the truth

1. Finalize the project scope statement.
2. Decide the exact final claims.
3. Freeze the implemented-vs-planned table.

### Phase B - Build the source-of-truth writing pack

1. Use `MASTER_PIPELINE_TRACEABILITY_DOSSIER.md` for implemented truth.
2. Use `PIPELINE_TRACEABILITY_INVENTORY.md` for evidence and appendix tables.
3. Use the literature folder for the related-work and decision sections.

### Phase C - Write the full report first

1. Draft the abstract last, not first.
2. Write introduction, methodology, architecture, and implementation first.
3. Then write results, limitations, and future work.
4. Generate the final abstract from the completed report.

### Phase D - Distill the presentation from the report

1. Turn each major report chapter into one slide idea.
2. Remove dense detail.
3. Keep visuals heavier than text.

### Phase E - Build the poster from the abstract + pipeline visual

1. Reuse the report abstract in compressed form.
2. Use only 3 to 4 strongest visuals.
3. Keep the poster skimmable from a distance.

## 12. Immediate Next Steps

1. Write a one-page scope statement for the final documentation phase.
2. Build an "Implemented vs Planned vs Researched" table.
3. Draft the final report chapter outline in Word.
4. Collect the visuals we can safely use:
   - pipeline diagram
   - semantic artifact screenshots
   - architecture sketch
   - branch/timeline figure
5. Draft the presentation slide titles before writing slide text.
6. Draft the poster wireframe before designing it.

## 13. Recommended Positioning Sentence

Use this as the working positioning statement:

`PointCloudPipeline` is a research-driven scan-to-BIM platform prototype that
combines deterministic geometric processing with experimental learned semantic
evidence to produce reviewable architectural classification artifacts from
point-cloud scenes, while documenting HVAC and BIM handoff as important but not
fully finalized extension paths.
