# Research: Integrate Corrected RandLA Runtime

## Decision: Use corrected 006 branch state including `8e7d228` as the migration baseline

**Rationale**: The user selected this explicitly during clarification. It includes the known corrected runtime/default behavior and keeps the migration auditable.

**Alternatives considered**:

- Port only `8e7d228`: too narrow; risks missing prerequisite 006 state.
- Manually inspect all 006/007 differences during planning before choosing: safer for unknown branches, but slower and less aligned with the user-selected source.

## Decision: Compare and port selected behavior instead of broad-merging 006

**Rationale**: 007 contains geometric fusion work that must remain authoritative. A broad merge could reintroduce stale assumptions, retired BIM-Net wording, or old runtime behavior.

**Alternatives considered**:

- Merge 006 into 008: higher conflict and regression risk.
- Cherry-pick all late 006 commits: still too broad without separating behavior from documentation and generated artifacts.

## Decision: Reduced-scene semantic output remains the primary review artifact

**Rationale**: The user observed that full-room projection makes visual results blurrier. The reduced-scene output best represents the actual segment-level classification being reviewed.

**Alternatives considered**:

- Project by default to full-room output: visually smoother coverage but can smear labels across surfaces.
- Remove projection support entirely: too aggressive; projection remains useful as an optional diagnostic or presentation artifact.

## Decision: Full coverage is a learned prediction contract, not a license to override geometry

**Rationale**: Corrected runtime behavior should improve learned evidence availability. It should not change the 007 authority model where geometric segments, plausibility gates, and fallback rules choose final labels.

**Alternatives considered**:

- Let full-coverage model output directly color the scene: faster to visualize but bypasses fusion contracts.
- Lower coverage thresholds to avoid fallback: hides invalid learned behavior and makes provenance misleading.

## Decision: Area runner validation is dry-run first

**Rationale**: The goal is to ensure command generation and default propagation are correct before spending time on full Area_1 execution. Dry-run catches the PowerShell continuation/default problems the user has been hitting.

**Alternatives considered**:

- Run all Area_1 rooms immediately: expensive and noisy before defaults are reconciled.
- Skip batch validation: misses the reason the branch was checked out.

## Decision: Nested RandLA checkout is diagnose/document-only

**Rationale**: The user selected non-destructive handling. The nested checkout likely contains reference/runtime files that should not be cleaned or deinitialized automatically.

**Alternatives considered**:

- Clean generated child files automatically: could delete useful reference artifacts.
- Remove/deinitialize nested checkout: too destructive without an explicit request.
