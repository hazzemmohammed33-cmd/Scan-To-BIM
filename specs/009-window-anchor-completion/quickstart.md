# Quickstart: Window Anchor Completion

## Focused Tests

```powershell
dotnet test .\tests\PointCloudPipeline.Tests\PointCloudPipeline.Tests.csproj --filter SegmentClassificationStageFusionTests
```

Expected result:

- all focused fusion tests pass
- completed fragments use `randla_window_anchor_geometry_completion`
- nearby fragments without vertical overlap stay on the normal fallback path

## Build

```powershell
dotnet build .\PipelineRunner\PipelineRunner.csproj
```

## Optional Conference 1 Validation

Use the existing integration command shape for conference 1 with the local RandLA worker running. Write output to a disposable `.tmp/` folder and compare the resulting semantic artifact against model-only and geometry-only runs.

Expected review points:

- the learned-detected window remains `Window`
- the blind-covered touching continuation becomes `Window` through completion
- completion fragments report `randla_window_anchor_geometry_completion`
- completion fragments report `plausible_window_anchor_completion`
- unrelated nearby wall/finish fragments are not promoted

If the run reports zero learned `Window` anchors, completion is expected not to trigger; inspect model/runtime output before tuning the completion rule.

## Git Hygiene

```powershell
git status --short
```

Generated `.tmp/` artifacts, checkpoints, TensorBoard logs, and nested RandLA checkout artifacts must remain unstaged.
