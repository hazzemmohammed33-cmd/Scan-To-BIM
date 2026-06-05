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
- model doors, beams, columns, walls, and windows survive geometry disagreement when their segment-level non-clutter votes pass configured coverage, vote, and confidence thresholds
- integration-mode XYZ keeps geometry segment boundaries and colors each segment from the final classification; point-level model labels remain model-mode inspection only
- region growing separates clearly horizontal and vertical surfaces by default so beam/soffit bands are not absorbed into wall segments before fusion
- region growing separates adjacent non-coplanar surfaces that exceed either the `5 deg` normal-angle default or the `0.05 m` plane-offset default before RandLA votes are aggregated
- floors from either source are preserved
- occluded windows attempt completion first when indentation or non-color boundary evidence suggests a wider span
- final provenance explains source policy, fallback, or review

Expected focused provenance:

- geometry-only door rejected by model wall: `fusion_outcome = learned_door_rejects_geometry_door`
- geometry-only window rejected by model wall: `fusion_outcome = learned_window_rejects_geometry_window`
- model door/beam/column priority: `fusion_outcome = learned_door_priority_override`, `learned_beam_priority_override`, or `learned_column_priority_override`
- model floor preservation: `fusion_outcome = learned_floor_priority_preserved`
- strong boundary-supported occluded window continuation: `fusion_outcome = randla_window_anchor_geometry_completion`
- weak/no-boundary occluded window continuation: `fusion_outcome = occluded_window_span_review_required`, `fallback_reason = occluded_window_span_uncertain`

## Build Validation

```powershell
dotnet build .\PipelineRunner\PipelineRunner.csproj
```

## Studio/API Integrated-Mode Parity

After reconnecting Studio job creation to the current runtime, run backend and UI checks:

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests"
```

If API request/config tests are added in a separate API test project, run that project too:

```powershell
dotnet test .\tests\PointCloudPipeline.Api.Tests\PointCloudPipeline.Api.Tests.csproj
```

Run Studio unit tests:

```powershell
Push-Location .\ScanToBim.Studio.Ui
npm test
npm run build
Pop-Location
```

Expected parity checks:

- Studio upload requests send `ClassificationMode=integration`.
- Studio/API upload jobs use the same RandLA endpoint and gates as the runtime source of truth, unless the request intentionally overrides them.
- Studio/API upload jobs use the intended scan-quality threshold profile and preserve fail-fast preflight behavior.
- Backend job failure due to scan quality does not mark the API itself as offline.
- The classified preview uses `semantic_candidates.xyz` for integrated final labels; `model_semantic_labels.xyz` remains inspection-only.

## Studio Evidence Diagnostics

Use a completed integrated job with `segment_classifications.csv` available. Confirm the UI/parser can summarize:

```text
source
fusion_outcome
learned_evidence_status
learned_coverage_ratio
learned_winning_vote_ratio
learned_mean_confidence
learned_winning_raw_class_name
learned_mapped_label
geometry_plausibility_status
fallback_reason
evidence_summary
```

Expected beam evidence behavior:

- Accepted model beam or column is shown as model/RandLA-supported priority, with `fusion_outcome = learned_beam_priority_override` or `learned_column_priority_override`.
- Geometry-only structural beam/column fallback is shown as review/fallback, not as an accepted model beam.
- Below-threshold learned beam evidence is shown as below threshold with coverage/vote/confidence details.

## Preflight Failure Check

For a scan that fails the density/DOC gate, verify the backend job fails but Studio reports gate details instead of only saying the backend is unavailable:

```text
Backend job status: failed/review
Preflight metrics: pd_pts_per_m3_p10, pd_pts_per_m3_p10_min, doc_p10, doc_p10_min
Artifact hint: output folder contains *_preflight.json when available
```

Do not bypass preflight to make the UI appear successful. If the evaluation threshold profile is intentionally selected, record the profile path and the observed metrics in the implementation summary.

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
- EC-001 beam/soffit bands remain separate geo segments when their normals are clearly horizontal against vertical wall faces.
- Adjacent but offset wall/soffit or wall/beam-like surfaces remain separate geo segment IDs when they exceed the default plane compatibility gates.
- Door evidence: successful integration runs with final `Door` labels retain those labels in semantic artifacts, but post-fusion `*_door_completion.json` / `*_door_completion.xyz` artifacts are retired. Door family placement belongs in the AI Revit review/action-plan path, not classification-side synthetic point generation.
- EC-004: floor remains floor in integration.
- EC-006: model wall is not demoted to review.
- EC-009: geometry-only false window does not override model wall.
- EC-002: blind-covered window span attempts completion when indentation/boundary evidence is present; review is reserved for absent or unusable boundary evidence.

If this optional smoke cannot run, record `not run: local data/worker unavailable` in the implementation summary instead of blocking the focused test/build validation.

Implementation note 2026-06-05: Area 1 evidence smoke was not run; local source data and RandLA worker availability are operator-dependent. Focused segmentation, fusion, API, artifact, and Studio validations passed instead.

## Priority Policy Check

Before accepting the change, verify code/config/docs agree that priority model labels use the configured segment vote gates while retaining audit metadata:

```powershell
rg -n "priority_override|learned_door_priority_override|learned_beam_priority_override|learned_column_priority_override|geometry_door_without_model_support|MinimumCoverageRatio|MinimumWinningVoteRatio|MinimumMeanConfidence|PlaneOffset|plane offset|segment-plane" PointCloudEngine config specs plans
```

Confirm code/config/docs agree on:

- final fusion is the runtime owner
- coverage, vote, and confidence defaults control whether model `Door`, `Beam`, `Wall`, or `Window` labels can relabel geo segments
- integration semantic XYZ uses geo segment boundaries, not point-level RandLA priority coloring
- region growing orientation-boundary defaults are documented and can be tuned with `--segment-orientation-boundary`, `--segment-horizontal-normal-z-min`, and `--segment-vertical-normal-z-max`
- region growing plane-compatibility defaults are documented, validated, logged, and can be tuned or disabled through the implementation's configured CLI/config surface; checked-in defaults are normal angle `5 deg` and plane offset `0.05 m`
- artifact impact includes source, fusion outcome, fallback reason, evidence status, geometry plausibility status, and evidence summary
- optional smoke artifact path is recorded, or `not run: local data/worker unavailable`

## Git Hygiene

Before committing:

```powershell
git status --short
```

Do not stage generated `.tmp/` outputs, nested RandLA checkouts, checkpoint binaries, TensorBoard logs, or unrelated user changes.

## Implementation Validation 2026-06-05

- `dotnet build .\PipelineRunner\PipelineRunner.csproj`: passed with 0 warnings and 0 errors.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests"`: passed 30 tests.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests`: passed 23 tests.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "ApiCreateJobRequestTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationArtifactWriterTests|PipelineRunnerSummaryTests"`: passed 31 tests.
- `dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter "RegionGrowingSegmenterTests|PipelineConfigTests|AreaRunnerCommandTests|SegmentClassificationStageFusionTests|ApiCreateJobRequestTests|SegmentClassificationArtifactWriterTests|PipelineRunnerSummaryTests"`: passed 58 tests.
- `npm test -- --run` in `ScanToBim.Studio.Ui`: passed 5 files and 16 tests.
- `npm run build` in `ScanToBim.Studio.Ui`: passed; Vite reported a non-blocking large chunk warning.
- Optional Area 1 smoke: not run; local data/worker unavailable or not confirmed in this implementation pass.
