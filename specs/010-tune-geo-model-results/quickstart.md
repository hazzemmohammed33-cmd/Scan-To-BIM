# Quickstart: Tune Geo-Model Integration Results

## Prerequisites

- Branch: `010-tune-geo-model-results`
- Feature directory: `specs/010-tune-geo-model-results`
- Local .NET SDK available for the existing solution
- Optional Area 1 source data and local learned worker available for smoke validation

## Focused Test Loop

Run focused fusion tests after adding each policy slice:

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests
```

Expected result after implementation:

- geometry-only door false positives do not become final doors
- model doors, beams, walls, and windows survive geometry disagreement when their segment-level votes pass configured coverage, vote, and confidence thresholds
- integration-mode XYZ keeps geometry segment boundaries and colors each segment from the final classification; point-level model labels remain model-mode inspection only
- floors from either source are preserved
- occluded windows attempt completion first when indentation or non-color boundary evidence suggests a wider span
- final provenance explains source policy, fallback, or review

Expected focused provenance:

- geometry-only door rejected by model wall: `fusion_outcome = learned_door_rejects_geometry_door`
- geometry-only window rejected by model wall: `fusion_outcome = learned_window_rejects_geometry_window`
- model door/beam priority: `fusion_outcome = learned_door_priority_override` or `learned_beam_priority_override`
- model floor preservation: `fusion_outcome = learned_floor_priority_preserved`
- strong boundary-supported occluded window continuation: `fusion_outcome = randla_window_anchor_geometry_completion`
- weak/no-boundary occluded window continuation: `fusion_outcome = occluded_window_span_review_required`, `fallback_reason = occluded_window_span_uncertain`

## Build Validation

```powershell
dotnet build .\PipelineRunner\PipelineRunner.csproj
```

## Optional Evidence Smoke

Run only when local Area 1 data and the learned worker are available:

```powershell
.\execution\run_classification_modes.ps1 -Area Area_1 -Rooms conferenceRoom_1,conferenceRoom_2,hallway_1,hallway_2,hallway_4,hallway_5,office_1,office_10
```

Inspect the mode outputs using the screenshot convention from the spec:

```text
bottom right: real scan
bottom left: model classification
top left: geometry classification
top right: integrated classification
```

Expected evidence outcomes:

- EC-001, EC-003, EC-007: geometry-only door false positives are absent from integration.
- EC-001, EC-005, EC-008: model doors/beams are retained in integration.
- Door rectification: successful integration runs with final `Door` labels write `*_door_completion.json` and `*_door_completion.xyz` as separate review/BIM aids; the batch runner does not append synthetic rectangle points into `*-integrationMode.xyz`.
- EC-004: floor remains floor in integration.
- EC-006: model wall is not demoted to review.
- EC-009: geometry-only false window does not override model wall.
- EC-002: blind-covered window span attempts completion when indentation/boundary evidence is present; review is reserved for absent or unusable boundary evidence.

If this optional smoke cannot run, record `not run: local data/worker unavailable` in the implementation summary instead of blocking the focused test/build validation.

## Priority Policy Check

Before accepting the change, verify code/config/docs agree that priority model labels use the configured segment vote gates while retaining audit metadata:

```powershell
rg -n "priority_override|learned_door_priority_override|learned_beam_priority_override|geometry_door_without_model_support|MinimumCoverageRatio|MinimumWinningVoteRatio|MinimumMeanConfidence" PointCloudEngine config specs plans
```

Confirm code/config/docs agree on:

- final fusion is the runtime owner
- coverage, vote, and confidence defaults control whether model `Door`, `Beam`, `Wall`, or `Window` labels can relabel geo segments
- integration semantic XYZ uses geo segment boundaries, not point-level RandLA priority coloring
- artifact impact includes source, fusion outcome, fallback reason, evidence status, geometry plausibility status, and evidence summary
- optional smoke artifact path is recorded, or `not run: local data/worker unavailable`

## Git Hygiene

Before committing:

```powershell
git status --short
```

Do not stage generated `.tmp/` outputs, nested RandLA checkouts, checkpoint binaries, TensorBoard logs, or unrelated user changes.
