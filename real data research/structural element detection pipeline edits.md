# Structural Element Detection Pipeline Edits

This document tracks planned edits and enhancements to the base (Tier 1/2) structural element detection pipeline. These methods bridge from basic rule-based extraction to classical machine learning, improving accuracy without requiring a full deep learning (GPU) setup.

---

## 1. Hybrid Density Reduction (Stage 1 Enhancement)
**Goal:** Reduce extreme point cloud density for performance while maintaining crisp geometric boundaries for doors and windows.

*   **Current Pipeline:** Uses simple Voxel Grid filtering. This is fast but blurs sharp edges.
*   **The Planned Edit:** Implement a two-pass hybrid approach:
    1.  **Pass 1 (Voxel Grid):** Run a fast Voxel Grid filter over the entire multi-million point cloud (e.g., at 0.01m / 1cm). This removes extreme bloat efficiently (O(N) complexity).
    2.  **Pass 2 (Minimum Distance / Poisson Disk):** Apply Minimum Distance filtering to the already-thinned cloud, or specifically target regions where edge retention is critical (like wall segment boundaries). This preserves crisp corners and cutouts (like door frames and window openings) necessary for accurate Scan-to-BIM modeling.

## 2. The Region-PCA-RF Stack (Stage 4/5 Enhancement)
**Goal:** Replace basic bounding box heuristics with robust, shape-aware geometric classification.

*   **Current Pipeline:** Relies on Region Growing followed by simplistic bounding box math (e.g., `dz < dx` and `dz < dy` means floor) or basic RANSAC. This struggles heavily with non-planar elements like pipes or complex clutter.
*   **The Planned Edit:** Implement the Classical ML Stack (Tier 2):
    1.  **Region Growing:** Use the existing algorithm to group points into coherent blobs (segments).
    2.  **PCA Feature Extraction:** Calculate PCA eigenvalue ratios for each bounding blob/segment to capture its local geometry. Focus heavily on:
        *   **Linearity** `(λ₁ - λ₂) / λ₁` -> High for pipes and structural beams.
        *   **Planarity** `(λ₂ - λ₃) / λ₁` -> High for walls, floors, and ceilings.
        *   **Sphericity** `λ₃ / λ₁` -> High for complex clutter or corners.
    3.  **Random Forest Classification:** Use a Random Forest classifier (fed by the PCA geometry features, normals, height relative to floor, and color) to output the formal classification (Wall, Floor, Pipe, Clutter) for each segment.

---
*Note: This document is a living record. Add further enhancements as discovered in the research phases.*
