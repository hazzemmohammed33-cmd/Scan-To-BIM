# Phase 9: Agentic RAG & Knowledge Graph Strategy (The Pivot)

> **Goal:** Transition from traditional Deep Learning training (Tier 3) to an "Agentic Reasoning" approach using Retrieval-Augmented Generation (RAG) and Knowledge Graphs (KG). This strategy leverages Large Language Models (LLMs) to classify HVAC elements based on logical rules rather than "black box" training.
>
> **References:** 
> - [Phase 5: Benchmark Methods](./phase_5_benchmark_methods.md) — PCA features (Tier 2) remain the primary input for the Agent.
> - [Phase 6: HVAC Segmentation Research](./phase_6_hvac_segmentation_research.md) — Confirmed geometric primitives (cylinders, boxes) are the foundation of HVAC.
> - [Phase 7: Training Workflow](./phase_7_training_workflow.md) — This Phase 9 acts as a more accessible and interpretable alternative to Tier 3.

---

## 1. Why the Agentic Pivot?

For a graduation project, training deep learning models (PointNet++, etc.) from scratch presents significant risks for beginners (hardware failure, data scarcity, complex WSL2 setups). The "Agentic" approach solves these issues:

| Feature | Deep Learning (Tier 3) | Agentic RAG + KG (Phase 9) |
| :--- | :--- | :--- |
| **Logic** | "Black Box" weights | Transparent, human-readable rules |
| **Effort** | 12+ hours of GPU training | Prompt engineering & Logic design |
| **Debugging** | Extremely difficult | Easy (read the Agent's reasoning) |
| **Flexibility** | Needs retraining for new classes | Just add a rule to the Knowledge Graph |
| **Hardware** | Needs RTX 3090/4090 | Runs on any PC (via Cloud/API) |

---

## 2. Core Concepts for PCO Project

### A. The Knowledge Graph (KG)
Instead of a database, our KG is a **structured set of semantic rules** about how HVAC systems are built.
*   **Nodes:** Component Types (AHU, Pipe, Duct, Valve, Wall).
*   **Properties:** Geometric signatures (linearity, planarity, diameter, height).
*   **Relationships:** Topology (Pipe *connected to* Valve, Duct *parallel to* Ceiling).

### B. Retrieval-Augmented Generation (RAG)
In the context of 3D point clouds, RAG means **retrieving building standards and context** to help classify an ambiguous segment.
*   **Input:** A segment blob with features (e.g., Linearity=0.9).
*   **Retrieval:** The system searches the KG for rules matching "High Linearity."
*   **Augmentation:** The prompt is "augmented" with these rules before being sent to the AI Agent.

### C. The AI Agent
A Large Language Model (like Gemini 1.5 Pro or GPT-4o) acts as the "BIM Engineer" who looks at the data and decides the class.

---

## 3. Implementation Workflow

### Step 1: Feature Extraction (Tier 2 Foundation)
The system must still perform Stage 1-4 of the pipeline and Tier 2 PCA:
1.  **Voxel Downsample**
2.  **Region Growing** → Creates "Segments" (Blobs).
3.  **PCA Analysis** → Calculates Linearity, Planarity, Sphericity for each blob.

### Step 2: Designing the Knowledge Graph (The JSON Brain)
Create a `knowledge_base.json` that defines the building's "DNA":
```json
{
  "classes": {
    "HVAC_Pipe": {
      "linearity": "> 0.8",
      "sphericity": "< 0.2",
      "context": "often found in clusters or near ceilings"
    },
    "Rectangular_Duct": {
      "planarity": "> 0.7",
      "linearity": "< 0.4",
      "context": "large planar surfaces, usually horizontal"
    },
    "Valve_Body": {
      "sphericity": "> 0.6",
      "linearity": "< 0.3",
      "context": "found connected to pipes"
    }
  }
}
```

### Step 3: The Reasoning Prompt (The "Agent")
For every segment, the system generates a text-based query:
```text
SYSTEM PROMPT: You are a BIM Specialist. Classify the following 3D point cloud segment.
KNOWLEDGE BASE: [Insert rules from knowledge_base.json]
SEGMENT DATA: 
 - Linearity: 0.92
 - Planarity: 0.04
 - Elevation: 3.5m (Ceiling level)
 - Neighbors: Connected to Segment_45 (Spherical)

ANALYSIS: Based on the Knowledge Base, provide the best OST_Category and justify your answer.
```

---

## 4. Multi-Modal Extension: "Photo Verification"

One major advantage of this path is the ability to use **photos**.
1.  **Scanner Photo:** Terrestrial laser scanners take 360° photos.
2.  **Visual Grounding:** The Agent can "look" at the photo at the segment's coordinates.
3.  **VLM Classification:** A Vision model (Gemini 1.5 Pro) can confirm: *"The points at this location correspond to a red valve in the photograph."*

---

## 5. Summary & Recommendation

> [!IMPORTANT]
> **Conclusion:** Path B (Agentic RAG + KG) is the **recommended production target** for the PCO project. It avoids the high risk of deep learning failure while providing a highly innovative, explainable, and flexible system that is perfect for a 5-month graduation program.

### Immediate Action Plan:
1.  **Implement PCA features** in the current Python pipeline (Tier 2).
2.  **Draft the first Knowledge Graph** in JSON format.
3.  **Experiment with Zero-Shot Prompts** using an LLM API to classify segments based on the PCA results.
