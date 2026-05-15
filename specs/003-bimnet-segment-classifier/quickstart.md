# Quickstart: Tier-A Segment Classification Handoff

Run from repository root on branch `003-bimnet-segment-classifier`.

## 1. Build

```powershell
dotnet build
```

Expected: build succeeds with updated classification-stage wiring and contracts.

## 2. Sidecar available path (Tier-A + Tier-B routing)

Start sidecar:

```powershell
conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
```

Run pipeline with classification:

```powershell
dotnet run --project PipelineRunner -- .\room.xyz --run-segment-classification --output-dir .\.tmp\t3\tiera_on
```

Expected:
- Pipeline completes successfully.
- Classification records include `source` and `confidence`.
- At least one eligible segment may use `tier_a` when confidence >= 0.75.
- Unsupported door/window/stair outputs appear as `Clutter`.

## 3. Sidecar unavailable path (Tier-B only)

Do not run sidecar (or stop it), then:

```powershell
dotnet run --project PipelineRunner -- .\room.xyz --run-segment-classification --output-dir .\.tmp\t3\tiera_off
```

Expected:
- Pipeline completes successfully.
- No crash when sidecar is unavailable.
- All final segment records come from `tier_b` with `confidence=0`.

## 4. Timeout and circuit-breaker behavior

Use an intentionally non-responsive endpoint:

```powershell
dotnet run --project PipelineRunner -- .\room.xyz --run-segment-classification --bimnet-endpoint http://127.0.0.1:65530/predict_bimnet --output-dir .\.tmp\t3\timeout
```

Expected:
- Tier-A attempts time out at 5 seconds per eligible segment.
- After 3 consecutive Tier-A failures/timeouts, Tier-A is disabled for the rest of the run.
- Pipeline continues with Tier-B and completes.

## 5. Preflight artifact path policy

- Configure an invalid preflight artifact path: run must fail fast with clear configuration error.
- Leave preflight artifact path unconfigured: run continues without preflight artifact context.

## 5a. Tier-B thresholds loading validation (FR-015)

- Run with a valid thresholds file and confirm classification starts.
- Run with an invalid `--tier-b-thresholds` path and confirm the stage fails with a clear configuration/file error before predictions.

## 6. Unknown Tier-A class handling

Using a mocked/forced unknown `label_id` from sidecar:

Expected:
- Unknown class ID is treated as Tier-A rejection.
- Segment is classified through Tier-B.
- No unsupported downstream label is emitted.

## 6a. HVAC bypass validation

Run classification on a scan containing segments that satisfy HVAC candidate traits (linearity/sphericity or duct-like planarity/aspect):

Expected:
- HVAC-candidate segments are not sent through Tier-A.
- HVAC-candidate segments are emitted as Tier-B (`source=tier_b`) regardless of sidecar availability.

## 7. Active classifier path validation (FR-016, SC-006)

Run:

```powershell
dotnet run --project PipelineRunner -- .\room.xyz --run-segment-classification --output-dir .\.tmp\t3\classifier_path
```

Expected:
- Console output includes `Active classifier path: Tier-A sidecar + Tier-B deterministic fallback (Placeholder disabled)`.
- No normal run path logs or emits predictions from `PlaceholderSegmentClassifier`.
