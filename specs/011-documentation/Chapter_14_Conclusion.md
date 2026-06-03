# 14. Conclusion

This project addressed a difficult and highly relevant challenge in the
architecture, engineering, and construction domain: transforming raw indoor
point clouds into structured, reviewable information that can support
scan-to-BIM workflows. From the beginning, the ambition was broad. The project
set out to explore not only architectural element interpretation, but also the
possibility of including HVAC-oriented reasoning and future BIM handoff. As the
work progressed, however, the team recognized that the most responsible final
result would come from refining scope around the parts of the workflow that
could be implemented, inspected, and defended with confidence.

The final contribution of the project is therefore not a claim of fully
automated end-to-end BIM generation. Instead, it is a research-driven
scan-to-BIM platform prototype built around a deterministic point-cloud
processing backbone, a stage-oriented software architecture, explicit semantic
reasoning, bounded learned-model integration, and artifact-rich review support.
Within the active branch, the system performs point-cloud ingestion, density
reduction, preflight checks, normal estimation, optional noise handling,
region-growing segmentation, PCA-based feature extraction, and semantic
classification through geometric rules with optional scene-level RandLA
evidence <span style="color:#4F81BD">(Ruan and Liu, 2022; Hu et al., 2020; Chen and Luo, 2026)</span>.

One of the strongest outcomes of the project is the way it combines technical
implementation with engineering judgment. The work did not proceed as a single
fixed solution from the start. Instead, it evolved through literature review,
comparative method selection, branch-based experimentation, semantic refinement,
and repeated validation of intermediate artifacts. This process is an important
part of the contribution. It shows that the final pipeline was not chosen
arbitrarily, but emerged through structured reasoning about feasibility,
interpretability, data limitations, and the realities of project scope.

Another major strength is the decision to treat learned semantics as supportive
evidence rather than as an uncontrolled replacement for geometry. By preserving
a deterministic core and constraining learned integration through explicit
contracts, aggregation, plausibility checks, and fallback behavior, the project
achieved a more reviewable and defensible result. This is especially valuable
for scan-to-BIM applications, where semantic outputs need to be interpretable
and spatially plausible rather than only numerically impressive <span style="color:#4F81BD">(Hu et al.,
2020; Martens and Blankenbach, 2023; Zbirovsky and Nezerka, 2025)</span>.

At the same time, the project remained honest about its limits. HVAC and MEP
automation were part of the original goal and remain important future
directions, but they were not completed as a fully validated end-to-end
workflow in the current branch. Likewise, downstream BIM productionization,
such as fully mature IFC or Revit authoring, was not presented as a finished
deliverable. These boundaries do not weaken the value of the work. On the
contrary, they show disciplined scope control and strengthen the credibility of
the final report <span style="color:#4F81BD">(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen
and Luo, 2026)</span>.

In conclusion, the project delivers a meaningful and well-grounded contribution
to the scan-to-BIM problem space. It demonstrates that a hybrid
deterministic-plus-learned approach can produce a coherent, reviewable, and
extensible semantic-processing pipeline for indoor point-cloud scenes. Just as
importantly, it documents the full technical journey that led to that result.
This combination of implementation, traceability, and honest scope refinement
is what gives the project its strongest academic and practical value.

## Chapter References

- Chen, Y. and Luo, X. (2026) *Indoor scan-to-BIM workflows: Progress, challenges, and future directions*. *Automation in Construction*.
- Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', *Automation in Construction*, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.
- Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', *Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR)*, pp. 11108-11117.
- Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A Fast and Robust Approach for Automated Indoor Point Cloud Segmentation and Building Model Generation', *PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science*, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.
- Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', *Automation in Construction*, 138, 104250. doi: 10.1016/j.autcon.2022.104250.
- Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', *Automation in Construction*, 125, 103615. doi: 10.1016/j.autcon.2021.103615.
- Zbirovsky, S. and Nezerka, V. (2025) 'Open-source automatic pipeline for efficient conversion of large-scale point clouds to IFC format', *Automation in Construction*, 177, 106303. doi: 10.1016/j.autcon.2025.106303.
