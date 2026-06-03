# Scan-to-BIM Review & Survey Papers — Curated Reading List

> [!TIP]
> Papers are sorted **newest → oldest** within each category. Start with the ⭐ starred entries — they are the most directly relevant to your PCO project.

---

## 1 — Scan-to-BIM Pipeline Reviews

These cover the **end-to-end workflow**: data acquisition → registration → segmentation → object recognition → BIM model creation.

| # | Year | Title | Authors | Journal | Notes |
|---|------|-------|---------|---------|-------|
| ⭐1 | **2026** | **Automated scan-to-BIM for construction digital transformation: Conceptual framework, processing methods and best-practice guidelines** | You, K., Chen, K., & Xue, F. | *Automation in Construction*, 182, 106755 | Reviews 58 case studies; proposes 4-step practitioner framework; covers shift from rule-based → AI. [DOI](https://doi.org/10.1016/j.autcon.2025.106755) |
| ⭐2 | **2026** | **Indoor scan-to-BIM workflows: Progress, challenges, and future directions (2014–2024)** | Chen, Y. & Luo, X. | *Automation in Construction*, 181 | Surveys **109 publications** over a decade; focuses on indoor environments; maps technical gaps. |
| 3 | **2022** | **Scan-to-BIM: A systematic literature review and network analysis** | Adekunle, A., Aigbavboa, C., & Ejohwomu, O. | ResearchGate / Conference | Bibliometric mapping of the Scan-to-BIM research landscape. |
| 4 | **2022** | **Laser scanning for BIM** | Valero, E., Bosché, F., & Bueno, M. | *Journal of IT in Construction (ITcon)*, 27, 486–495 | Practical guidelines for data acquisition & processing for Scan-to-BIM and Scan-vs-BIM. |
| 5 | **2019** | **Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018** | Wang, Q., Tan, Y., & Mei, Z. | *Advanced Engineering Informatics*, 39, 306–319 | *(Your reference paper)* — Broad review of point cloud applications in construction. |

---

## 2 — Deep Learning for Point Clouds in Construction

Directly relevant to your **PointCloudPipeline** ML/DL roadmap.

| # | Year | Title | Authors | Journal | Notes |
|---|------|-------|---------|---------|-------|
| ⭐6 | **2024** | **Deep learning applications for point clouds in the construction industry** | Yue, H., Wang, Q., Zhao, H., Zeng, N., & Tan, Y. | *Automation in Construction*, 105769 | Comprehensive DL review: algorithms, datasets, AEC-specific applications. |
| 7 | **2024** | **A Comprehensive Overview of Deep Learning Techniques for 3D Point Cloud Classification and Semantic Segmentation** | Sarker et al. | *arXiv* | Up-to-date taxonomy; covers massive/noisy 3D data challenges. |
| 8 | **2024** | **Deep Learning-Based 3D Instance and Semantic Segmentation: A Review** | Siddiqui et al. | *arXiv* | Strengths & drawbacks of current segmentation pipelines; design mechanisms. |
| 9 | **2024** | **Deep Learning-Based Semantic Segmentation of Three-Dimensional Point Cloud: A Comprehensive Review** | — | *International Journal of Remote Sensing* | Chronological development; benchmarks projection vs. voxel vs. point-based methods. |
| 10 | **2023** | **Deep-Learning-Based Point Cloud Semantic Segmentation: A Survey** | — | *MDPI Electronics* | Systematic outline of problems, mainstream datasets, evaluation metrics. |
| 11 | **2025** | **Evaluating Deep Learning Advances for Point Cloud Semantic Segmentation in Urban Environments** | — | Review paper | In-depth analysis of transformer-based models (Point Transformer V3 etc.) for urban scenes. |

---

## 3 — MEP / HVAC Specific

Directly relevant to your **HVAC element recognition** goal.

| # | Year | Title | Focus | Notes |
|---|------|-------|-------|-------|
| ⭐12 | **2023–24** | **BIM-driven synthetic point cloud generation for MEP semantic segmentation** | Synthetic training data | Ray-based laser scanning simulation on BIM models; improves mIoU for MEP classes. Published at EC³ / EasyChair. |
| 13 | **2023–24** | **Coarse-to-fine semantic segmentation of MEP pipelines** | DBSCAN + PointNeXt/RandLA-Net | Hybrid framework: clustering → DL segmentation; mIoU > 80% in open-ceiling structures. MDPI. |

> [!IMPORTANT]
> MEP/HVAC-specific survey papers are **extremely rare**. Most knowledge is scattered across individual method papers. The two above are the closest to reviews in this niche.

---

## 4 — Foundational / Broader Reviews

Still heavily cited; provide essential background context.

| # | Year | Title | Authors | Journal | Notes |
|---|------|-------|---------|---------|-------|
| 14 | **2022** | **Artificial intelligence and smart vision for building and construction 4.0** | Baduge, S. K. et al. | *Automation in Construction*, 141, 104440 | Broad AI/ML/DL in construction lifecycle; includes point cloud and computer vision. |
| 15 | **2014** | **BIM for existing buildings — Literature review and future needs** | Volk, R., Stengel, J., & Schultmann, F. | *Automation in Construction*, 38, 109–127 | **Seminal paper** (~2800 citations). Defines the challenges of BIM for existing structures. |

---

## 🔎 How to Access These Papers

| Method | Details |
|--------|---------|
| **Sci-Hub** | Paste DOI at `sci-hub.se` |
| **Google Scholar** | Search title → look for `[PDF]` links |
| **ResearchGate** | Request full text from authors |
| **University proxy** | If you have ITI library access |
| **Connected Papers** | Paste any paper → visual graph of related work |

---

## 📌 Recommended Reading Order

```
1. ⭐ You et al. (2026)  — Latest Scan-to-BIM framework review
2. ⭐ Chen & Luo (2026)  — Indoor Scan-to-BIM (109 papers surveyed)  
3. ⭐ Yue et al. (2024)   — DL for point clouds in construction
4.    Your ref paper (2019) — Baseline context you already know
5. ⭐ MEP synthetic data papers — Directly relevant to HVAC pipeline
6.    Volk et al. (2014)   — Foundational understanding
```

> [!NOTE]
> Use **[Connected Papers](https://www.connectedpapers.com/)** — paste any of these papers and it will generate a visual graph of related work. This is the fastest way to snowball into more reviews you might have missed.
