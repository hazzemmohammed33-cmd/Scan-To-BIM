# Legacy — Archived Pipeline Components

> **Status:** ARCHIVED — Nothing in this directory is called by the active pipeline.  
> **Preserved for:** reference, audit, and reversibility.  
> **Last archived:** 2026-04-15 (archival/stage5-bim-ransac branch)

---

## What Is Here and Why It Was Archived

### `BimGenerator/`

**What it was:** A Rhino 7 plugin (`.rhp`) proof-of-concept that drew BRep geometry (walls, floors, ceilings) inside Rhino from hard-coded mock data.

**Why archived:**
- It was never connected to the C# pipeline. It consumed `MockDataFactory.GetMockData()` — completely synthetic data, not pipeline output.
- BIM output is a **long-term milestone** (Phase 7 / Milestone M5.4 of the research plan). The current priority is the Tier 2 ML baseline (PCA + Random Forest).
- Future BIM output will use a JSON → Revit path via the MCP server, not a Rhino plugin.

**To restore:** Move `BimGenerator/` back to the project root and re-add this line to `PointCloudPipeline.slnx`:
```xml
<Project Path="BimGenerator/BimGenerator.csproj" />
```

---

### `extract_segments.py`

**What it was:** A standalone Python script that read Stage 4 output (`room_segmented.xyz`) and classified segments using bounding-box heuristics (e.g., `dz < dx` → floor), then emitted a Revit JSON payload.

**Why archived:**
- It uses bounding-box heuristics — the **old and superseded** classification approach.
- The active direction is the Region → PCA eigenvalue features → Random Forest stack (see `structural element detection pipeline edits.md §2`).
- It duplicated classification logic already present in the C# engine, with the wrong algorithm.

**To restore:** Move back to the project root. It reads `room_segmented.xyz` (Stage 4 output), which still exists.

---

## Active Pipeline Direction

The active pipeline (Stages 1–4) lives in `PipelineRunner/` and `PointCloudEngine/`.  
The next active stage (Stage 5) will be implemented as:

```
Region Growing clusters (Stage 4 output)
    → PCA feature extraction (Linearity, Planarity, Sphericity per segment)
    → Random Forest classifier (Wall / Floor / Pipe / Clutter)
```

See: `real data research/structural element detection pipeline edits.md §2 (Region-PCA-RF Stack)`
