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
- accepted model doors, beams, walls, and windows survive geometry disagreement
- floors from either source are preserved
- occluded window uncertainty defaults to review unless strong non-color boundary evidence supports completion
- final provenance explains source policy, fallback, or review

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
- EC-004: floor remains floor in integration.
- EC-006: model wall is not demoted to review.
- EC-009: geometry-only false window does not override model wall.
- EC-002: blind-covered window span is either strongly supported completion or review with occlusion reason.

## Source-of-Truth Check

Before accepting any threshold or loosened-gate change, verify:

```powershell
rg -n "MinimumCoverageRatio|MinimumWinningVoteRatio|MinimumMeanConfidence|Accepted|RandLa" PointCloudEngine config specs plans
```

Confirm code/config/docs agree on:

- runtime owner
- default values
- config/CLI precedence, if affected
- artifact impact and validation evidence

## Git Hygiene

Before committing:

```powershell
git status --short
```

Do not stage generated `.tmp/` outputs, nested RandLA checkouts, checkpoint binaries, TensorBoard logs, or unrelated user changes.
