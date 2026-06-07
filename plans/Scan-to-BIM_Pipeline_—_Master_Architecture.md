# Scan-to-BIM Pipeline - Master Architecture

## Overview

This document is the canonical architecture reference for the active local
pipeline. The current learned-model seam is a scene-level RandLA-style worker
contract layered on top of the deterministic C# geometry pipeline.

## Active Runtime Flow

1. `ReadPointCloudStage` reads the input `.xyz`.
2. `DensityReductionStage` reduces the cloud and writes `*_filtered.xyz` and `*_reduced.xyz`.
3. `ScanQualityPreflightStage` runs only when classification is requested.
4. `NormalEstimationStage` computes point normals.
5. `DbscanNoiseRemovalStage` remains optional.
6. `RegionGrowingStage` segments the reduced cloud and now preserves the reduced-point-to-segment assignment map. It enforces a default orientation boundary so clearly horizontal surfaces are not grown into clearly vertical surfaces.
7. `PcaFeatureExtractionStage` computes deterministic segment descriptors for Tier-B fallback.
8. `SegmentClassificationStage` runs in one of three explicit modes: `integration`, `geometry`, or `model`. Integration exports one reduced-scene bundle, calls the local RandLA worker once, aggregates point predictions back to existing geometry segments, and applies deterministic fusion policy. Non-clutter model labels for `Door`, `Beam`, `Column`, `Wall`, and `Window` may relabel whole geometry segments only when the segment vote passes configured RandLA coverage, vote, and confidence thresholds. Geometry mode skips RandLA and emits deterministic Tier-B labels only. Model mode emits RandLA-only segment and point-color artifacts without applying Tier-B fallback or geometry plausibility as final label authority.
9. `BimExportStage` creates BIM handoff artifacts for IFC and AI-assisted Revit review. It maps high-confidence structural classifications to coarse axis-aligned solids, writes the compatibility `*_bim_handoff.json` and `*_building.ifc` when export mode includes IFC, and always writes `*_ai_revit_review.json` when BIM candidates can be built. The AI Revit review artifact consumes `config/project_context.json` by default, or the path passed with `--project-context`, so level names, category creation rules, size thresholds, default Revit types, AI merge/inference policy, and coordinate-transform status are explicit project context instead of hardcoded converter assumptions. The v1 mapper supports direct `Wall`, `Floor`, `Ceiling`, and `Column` labels plus the current surface handoff labels `FinishSurface`, `WallCandidate`, `FloorCandidate`, and `CeilingCandidate` when they meet the final export threshold; the AI Revit review v1 output promotes only wall, floor, and ceiling creation candidates and routes unsupported or risky geometry to review/skip summaries.

## Learned-Model Boundary

The active learned-model path is no longer the archived BIM-Net per-segment
voxel loop. The runtime now uses one reduced-scene export and one scene-level
request:

- Export directory: `*_scene_bundle/`
- Required files: `scene.xyz`, `scene.metadata.json`
- Optional file: `scene.rgb.csv`
- Worker endpoint: `POST /predict_randla`

The reduced-cloud row order is the canonical point identity. Region growing keeps
the point-to-segment assignment array so learned point labels can vote back onto
existing `SegmentCluster` instances deterministically.

## RandLA Worker

The worker is local and offline-safe. It exposes:

- `GET /health`
- `POST /predict_randla`

Health is ready only when the configured area-specific checkpoint bundle contains:

- `checkpoint`
- one matching `.meta`
- one matching `.index`
- one matching `.data-*`

The worker reports:

- checkpoint area
- checkpoint snapshot
- checkpoint format
- active backend

`PipelineRunner` also probes `POST /predict_randla` before accepting an
already-running worker. This prevents a stale process that exposes `/health`
but not the active RandLA prediction contract from being treated as usable
learned inference.

### External RandLA Reference

The upstream RandLA-Net implementation is tracked as a Git submodule at:

- `external/RandLA-Net`

Clone or refresh it with:

- `git submodule update --init --recursive`

This path is the project-owned reference location for official RandLA code.
Ignored scratch copies under `tmp/` are disposable and must not be treated as
runtime dependencies.

## Studio UI Surfaces

The repository includes a local inspection UI under `ScanToBim.Studio.Ui/` and
a WPF desktop shell under `ScanToBim.Studio.Desktop/`. The desktop project is
listed in `PointCloudPipeline.slnx`; the React/Vite UI remains a separate npm
workspace that consumes demo artifacts and optional API responses without
changing the pipeline execution path.

When the Studio UI submits a local `.xyz` through the API upload route, the API
runs the same integrated C# stage sequence used by local pipeline execution and
writes outputs under:

```text
.tmp/<AreaName>/<RoomName>/IntegratedMode/
```

The React workspace sends the left-panel folder name as `AreaName` and the scan
display name as `RoomName`, so UI organization is reflected in the disposable
`.tmp/` storage tree. The uploaded source is stored separately under the same
room root in `Input/`. After a refresh, raw preview may reload that uploaded
source through authenticated
`GET /v1/scan-storage/input?areaName=...&roomName=...`, which streams the first
available `.xyz` or `.txt` in `Input/` and exposes its UI source label through
`X-Scan-Source`. For uploaded rooms with a known backend job id, including job
ids restored from persisted Studio workspace state, processed previews first
load the exact API-published job artifact from
`GET /v1/jobs/{id}/artifacts/{kind}/content` so the classified viewer remains
tied to the integrated run that produced the artifact list. Name-based scan
storage reload from
`GET /v1/scan-storage/artifact?areaName=...&roomName=...&kind=...` is a fallback
for refresh/API-restart recovery and demo-style persisted rooms; it maps known
Studio artifact kinds to files under `IntegratedMode/`. The classified color
index is derived from the integrated run's
`segment_classifications.csv` `label,palette_r,palette_g,palette_b` columns.
Studio upload jobs send explicit integrated-mode intent instead of relying on
API-only defaults: `ClassificationMode=integration`,
`RunSegmentClassification=true`, `WriteFeatureCsv=true`,
`ScanQualityThresholdsPath=config/scan_quality_thresholds.yaml`, and the active
RandLA endpoint/gates (`RandLaEndpoint`, `RandLaMinCoverage`,
`RandLaMinVote`, `RandLaMinConfidence`). `CreateJobRequest.ToPipelineConfig`
maps those form fields through the same `PipelineConfig.FromArgs` path used by
CLI runs, so `config/pipeline_runtime.yaml` remains the runtime source of truth
when a Studio field is omitted and explicit Studio values behave like CLI
overrides. API upload jobs also run the same local RandLA sidecar availability
flow as `PipelineRunner`: reuse a compatible worker when present, probe the
predict route, auto-launch the configured loopback worker when absent, and mark
learned inference degraded only after that startup/polling flow fails. The
runtime YAML loader accepts the checked-in `randla_*` key names for endpoint and
learned acceptance gates.
Deleting a scan from the Studio UI calls the authenticated
`DELETE /v1/scan-storage?areaName=...&roomName=...` endpoint, which removes that
room root, including both `Input/` and `IntegratedMode/`, after validating the
resolved path is inside the configured jobs root.
The UI must prefer API-published artifacts for uploaded rooms; segmented and
classified previews must not fall back to static demo XYZ files after a real
upload has been assigned.
For classified views, Studio reads `segment_classifications.csv` as the evidence
source for final integrated behavior. The inspector summarizes source counts,
fusion outcomes, learned evidence status, accepted model-priority counts, and
beam-specific distinctions such as `learned_beam_priority_override`,
`geometry_structural_without_learned_support`, and `below_learned_threshold`.
It must not infer whether a beam is model-supported from RGB colors in
`semantic_candidates.xyz`; point colors show the final label only.

Scan-quality preflight remains a hard gate for integrated UI jobs. The shared
threshold profile in `config/scan_quality_thresholds.yaml` requires
`pd_pts_per_m3_p10_min: 50` and `doc_p10_min: 0.5`; the learned-evaluation
profile keeps the same values under a stable script path. If `*_preflight.json`
reports `pd_p10_above_threshold: false` or `doc_p10_above_threshold: false`, the
job fails before final segmented or classified review artifacts are published.
When the API accepts a job but the job later fails preflight, Studio keeps the
backend status connected and marks the room for review instead of treating the
API as unavailable. If a preflight artifact is available, the inspector exposes
`pd_pts_per_m3_p10`, `doc_p10`, and the pass/fail booleans; threshold values are
shown when present in the artifact and otherwise remain documented by the
selected threshold profile.

IFC export is now published by the backend, not mocked in the Studio export
screen. After a room finishes backend processing, the UI stores the backend job
id and downloads `building.ifc` through
`/v1/jobs/{id}/artifacts/building.ifc/content`. The WPF shell still hosts the
React Studio surface; the Revit Bridge screen remains a visual mock and is not a
deployable Revit add-in.

The backend also publishes `ai_revit_review.json` for local AI/Revit add-in
handoff. This artifact is intentionally different from `bim_handoff.json`: it is
compact, project-aware, and action-plan-oriented. It contains Revit-ready
candidates, bounded allowed actions, coordinate-transform status, AI policy,
candidate rule status, inferred-geometry placeholders, and skipped summaries
instead of a raw list of every skipped segment.
The optional local AI planning bridge is `ml/ollama_revit_sidecar.py`, served
with `python -m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port
8765`. It exposes `GET /health` and `POST /ai/plan-from-compact`, uses local
Ollama at `OLLAMA_URL` (default `http://127.0.0.1:11434`) with
`OLLAMA_REVIT_MODEL` (default `qwen3:8b`), and returns only a validated action
plan containing `schema_version`, `artifact_type`, `message_to_user`,
`needs_user_confirmation`, and bounded actions. The model returns decision-only
JSON without Revit metadata, geometry, or projection payloads. The sidecar
hydrates those fields from the compact handoff, preserves strong
wall/floor/ceiling candidates as create actions, and rejects unknown or
duplicate source IDs. If Ollama is unreachable or returns empty, truncated, or
invalid decision JSON, the request fails visibly and no trusted action plan is
saved. The integrated pipeline keeps `*_ai_revit_review.json` as the
deterministic shippable fallback.
For repeatable local handoff runs, `POST /ai/plan-file` accepts an
`input_path` pointing at `*_ai_revit_review.json` and writes
`*_ai_revit_action_plan.json` beside it when `output_path` is omitted.
`execution/revit_execution_preview.py` validates a saved action plan, enforces
coordinate and inferred-geometry policy, projects wall centerlines and
floor/ceiling profiles, and writes `*_revit_execution_preview.json` without
opening Revit. The Revit add-in workspace at `D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio` provides
native Load and Preview plus Confirm and Create ribbon commands. The first
milestone is read-only: it displays create/review/ignore counts, coordinate
status, and warnings, then permits only confirm or cancel. WebView2, point-cloud
upload, pipeline launch, chat, and action-plan edits remain deferred.
The add-in computes a SHA-256 identity from the exact saved action-plan bytes,
binds loaded state to the active document, verifies that the file has not
changed, resolves all required Revit levels and types, and blocks an identity
already recorded in the active document. After explicit confirmation and
immediately before transaction start, it recomputes the SHA-256 identity from
the current exact file bytes, rejects a mismatch with the loaded identity, and
repeats duplicate detection. All wall, floor, and ceiling creation, element
metadata, and the successful execution-ledger record share one manual
transaction; any creation or required metadata failure rolls back the entire
run.
The v1 action-plan aliases `Basic Wall`, `Generic Floor`, and
`Generic Ceiling` resolve explicitly to the active document's default
compatible category type. Other type names require an exact project match,
and levels never use a fallback.
Created elements store authoritative structured audit data in Revit Extensible
Storage schema `efc17d67-574d-4a1d-96fe-5262c9088edc`, while the built-in
Comments parameter carries a required concise readable summary. A missing,
read-only, or rejected Comments write is a transaction failure, just like an
Extensible Storage write failure. The schema stores confidence as invariant
decimal text because it is dimensionless audit data and must not participate
in Revit 2024's measured-unit conversion rules. Successful runs are stored in a document
`DataStorage` ledger using schema
`a8adab56-31dc-41e2-bf47-e81f35cc54f4`. The add-in writes
`*_revit_execution_result.json` with the execution identity and explicit
`committed` or `rolled_back` transaction status. Rolled-back results use
structured `failed_actions` entries containing `action_id`, `code`, and
`reason`; transaction-level failures use the reserved action ID `$run`. A
result-file write failure after a successful Revit commit is reported
separately and is never described as a model rollback.
`execution/run_room_to_revit.ps1` is the single-room orchestration entry point:
it runs integrated classification, verifies local Ollama/model readiness,
invokes the AI planning sidecar, and writes the deterministic Revit preview.
It intentionally stops before native document modification because Revit
creation requires interactive confirmation in the add-in.

### Current Backend Status

The repository now ships a validated learned RandLA bridge.

- `custom_tf1_xyzrgb_bridge` is the active learned backend when selected
- for the 008 migration gate, it runs the 006-compatible custom TF1 multi-block
  bridge (`ml.randla_multiblock_room_infer`) on the RGB-backed reduced-scene
  bundle, with distance-sorted query blocks (`--query-order distance`), balanced
  profile, coverage target `1.0`, max blocks `64`, center voxel `0.75`, and min
  new points `1`
- the worker runs from the Python 3.7 `randla-tf1` environment; install
  `ml/requirements-randla-tf1-worker.txt` so TensorFlow 1.15 and the FastAPI
  sidecar packages are present in the same runtime; `sidecar.conda_env`
  defaults to `randla-tf1`
- RandLA observation runs may still use S3DIS-style preprocessing for diagnostic
  baselines, but that path is not the first 008 compatibility gate
- `ml/randla_official_s3dis_observe.py` provides a Windows-compatible
  official-style observation path for annotated S3DIS rooms; it uses the
  official `RandLANet.py` graph and S3DIS voting loop with local Python
  fallbacks for the legacy compiled helper modules
- the custom multi-block bridge is the 006 compatibility source of truth until
  006-vs-008 learned output parity is proven
- it requires an RGB-backed scene bundle
- `experimental_geometry_bridge` remains available only as an explicit geometry-based fallback backend

## Segment Aggregation Rules

Each segment computes a learned evidence record from the reduced-cloud points
assigned to it. The reduced point assignment array is the only point-to-segment
source of truth. Learned evidence records are emitted for every segment,
including segments with no matching learned predictions.

The current 008 RandLA runtime migration defaults are:

- coverage ratio: `0.50`
- winning vote ratio: `0.55`
- mean confidence: `0.60`
- RandLA request timeout: `180s`

The runtime worker must return one schema-compatible prediction for every
requested reduced-scene point before learned evidence is considered available
for segment fusion. Partial, duplicate, out-of-range, non-finite, or
schema-incompatible predictions are rejected with explicit degraded/fallback
provenance instead of being accepted as weak learned evidence.

Learned evidence records still compute the configured threshold status:

- learned coverage ratio
- winning vote ratio
- mean confidence
- raw RandLA class maps into the project vocabulary
- deterministic geometry plausibility for the learned label

Region growing also applies an orientation split by default. A neighbor pair is
not allowed to grow into the same segment when one point is clearly horizontal
(`|Nz| >= 0.65`) and the other is clearly vertical (`|Nz| <= 0.45`). This keeps
large wall faces from absorbing horizontal beam/soffit bands before model votes
are aggregated back to geo segments. The split can be disabled with
`--segment-orientation-boundary false`, or tuned with
`--segment-horizontal-normal-z-min` and `--segment-vertical-normal-z-max`.
Region growing also applies a local plane-offset boundary by default. A neighbor
can join a growing region only when the local tangent-plane offset
`abs(dot(neighbor - current, current_normal))` is at or below `0.05 m`, after the
normal-angle gate has also passed. This prevents touching or nearly touching
surfaces on different planes from becoming one geo segment before RandLA coverage,
vote, and confidence are aggregated. The plane gate can be disabled with
`--segment-plane-boundary false`, or tuned with
`--segment-plane-offset-threshold`.

For priority model labels (`Door`, `Beam`, `Column`, `Wall`, and `Window`), the configured
coverage, vote, and confidence thresholds decide whether the model label can
relabel the whole geometry segment. Geometry plausibility remains audit metadata
for accepted priority labels. Rejected or missing learned evidence falls back to
`RuleBasedSegmentClassifier`.
When a priority non-clutter RandLA winner passes coverage and confidence but is
mixed below the strict winning-vote gate, integration keeps that model label as
a soft model-priority result instead of routing the geo segment to
`ReviewRequired`. Accepted RandLA `Clutter` remains fallback evidence only and
must not trigger occluded-window review by proximity to a learned window anchor.
For the active S3DIS 13-class RandLA label space, architectural openings are
first-class project labels: raw `window` maps to `Window`, and raw `door` maps
to `Door`. Furniture and board raw classes remain preserved in learned evidence
columns and observation summaries, while their final project labels stay
`Clutter` or review-oriented until downstream BIM handoff owns those categories.
Beam and column labels from RandLA are authoritative over geometry even when
geometry misses, truncates, relabels, or fails plausibility for the segment;
final extents remain the existing geometric segment boundaries instead of raw
RandLA point bleed. Accepted RandLA `Clutter` votes do not get priority override
authority. Geometry-only `Beam` or `Column` labels are routed to `ReviewRequired`
unless RandLA evidence supports the same structural label, preventing inaccurate
rule-only structural detections from becoming final output. RandLA wall evidence
also rejects geometry-only door or window false positives for the same segment;
those outcomes are recorded as `learned_door_rejects_geometry_door` and
`learned_window_rejects_geometry_window` so reviewers can distinguish false
opening rejection from ordinary learned/geometry agreement. If geometry labels a
door and RandLA has no matching door evidence, final fusion emits
`geometry_door_without_model_support` with `ReviewRequired` instead of preserving
the false geometry door. Raw RandLA `board`
evidence is handled as a special review path: when it is confident and
the segment is a plausible wall-mounted rectangle, geometry records a
`board_completed_for_review` outcome with deterministic extents while keeping
the final label reviewable. Window fusion gives RandLA `window`
evidence priority over wall-like geometric labels (`Wall`, `WallCandidate`,
`FinishSurface`, `FinishSurfaceCandidate`) without using geometry plausibility
as a veto. It also gives geometric window fragments a
neighborhood rule: when learned inference has nearby RandLA window evidence, a
geometric window fragment may remain `Window` even if that fragment's own
learned vote is missing or below threshold. Window evidence includes accepted
`Window` votes and strong soft `Window` votes that pass coverage and
mean-confidence gates while falling slightly below the final winning-vote
threshold; isolated geometry-only windows are routed to `Clutter` when learned
window anchors exist. Non-window wall/finish/clutter/review fragments are not
promoted to `Window` by proximity alone. Occluded-window completion is attempted
for wall-like or review-oriented fragments when nearby RandLA window evidence
anchors the instance and deterministic geometry finds a touching vertical
opening-boundary or indentation continuation in the same plausible window band. Such
fragments are labeled with `fusion_outcome =
randla_window_anchor_geometry_completion` and `geometry_plausibility_status =
plausible_window_anchor_completion`, making completion distinct from direct
RandLA window authority. When a nearby wall-like or review-oriented fragment
does not have enough non-color boundary support for completion, final fusion
uses review fallback instead of quiet Tier-B fallback:
`fusion_outcome = occluded_window_span_review_required`,
`geometry_plausibility_status = occluded_window_boundary_insufficient`, and
`fallback_reason = occluded_window_span_uncertain`.
Final segment records now keep:

- `source`
- `fusion_outcome`
- `learned_evidence_status`
- learned coverage, vote ratio, and mean confidence
- raw RandLA winning class id/name
- top competing learned classes
- geometry plausibility status
- fallback reason
- `randla_label_space`
- `checkpoint_area`
- `checkpoint_snapshot`
- `evidence_summary`

The integrated `*_semantic_labels.xyz` inspection artifact is geometry-segment
bounded: it colors the points from each geometry segment with that segment's
final fused label. Point-level RandLA colors are reserved for model-mode
inspection artifacts and must not create blotchy integrated boundaries.

## Runtime Configuration

The active learned-model settings live in `config/pipeline_runtime.yaml` and
optional local overrides in `config/pipeline_runtime.local.yaml`.

Classification runs are selected with `--classification-mode`:

- `integration`: learned RandLA evidence plus deterministic geometric fusion/fallback; this is the default when `--run-segment-classification` is used without an explicit mode.
- `geometry` / `geo` / `geometrical`: deterministic region-growing segmentation plus Tier-B geometric rule classification only; RandLA health checks and auto-launch are skipped.
- `model` / `randla` / `learned`: pipeline-mediated 006-compatible RandLA-only inspection mode. It still runs the current C# read/reduce/preflight/segmentation stages to create the reduced-scene bundle, then sends that bundle to the RandLA worker. It requires compatible learned evidence and writes `*_model_semantic_labels.xyz` for point-level model visualization, plus the normal classification CSV and segment-colored XYZ using model-only segment votes. The validation workflow uses `http://127.0.0.1:8002/predict_randla` to avoid stale workers on `8000`.

Key settings:

- `sidecar.checkpoint_root`
- `sidecar.checkpoint_area`
- `sidecar.checkpoint_snapshot`
- `classification.randla_endpoint`
- `classification.randla_label_space`
- `classification.randla_request_timeout_seconds`
- `classification.randla_max_points_per_pass`
- `classification.randla_min_coverage_ratio`
- `classification.randla_min_winning_vote_ratio`
- `classification.randla_min_mean_confidence`
- `--segment-orientation-boundary`
- `--segment-horizontal-normal-z-min`
- `--segment-vertical-normal-z-max`
- `--segment-plane-boundary`
- `--segment-plane-offset-threshold`
- `bim_export.project_context_path`
- `--project-context`
- `sidecar.randla_multiblock_profile`
- `sidecar.randla_multiblock_coverage_target`
- `sidecar.randla_multiblock_max_blocks`
- `sidecar.randla_multiblock_center_voxel_size`
- `sidecar.randla_multiblock_min_new_points`

CLI flags override YAML, and YAML overrides built-in defaults.
`classification.tier_a_confidence_threshold` is independent from
`classification.randla_min_mean_confidence`; changing Tier-A does not silently
change the RandLA fusion gate.

## Reviewer-Facing Artifacts

When classification runs, the pipeline writes:

- `*_segment_classifications.csv`
- `*_semantic_labels.xyz`
- `*_scene_bundle/`
- `*_preflight.json`
- `*_bim_handoff.json`
- `*_ai_revit_review.json`
- `*_building.ifc`

The IFC artifact is a v1 geometric handoff. It exports structural segments that
meet `bim_export.final_export_min_confidence` as approximate axis-aligned
solids. Current surface/candidate labels are recorded with promotion warnings
when mapped into IFC. Unsupported labels, review-required labels, and
low-confidence classifications are recorded as skipped segments in
`*_bim_handoff.json`; they are not silently promoted into IFC.

`*_ai_revit_review.json` is the v1 AI handoff for Revit planning. It is built
directly from final segment classifications plus segment feature bounds, not
from the IFC export candidate filter. It combines the active classification
result with `project_context.json`, emitting
wall centerline-from-box candidates, floor/ceiling profile-from-box candidates,
target Revit category/type/level defaults, rule status, source segment IDs,
AI policy flags, and a compact skipped summary. Local AI should review this file
and return a bounded action plan (`create_wall`, `create_floor`,
`create_ceiling`, `merge_wall_fragments`, `ignore`, or `review`) rather than
attempting to create Revit elements directly. The deterministic Revit layer is
the only owner of model creation after user confirmation.
For local Ollama planning, run `ml.ollama_revit_sidecar` and post this compact
artifact to `/ai/plan-from-compact`. The sidecar constrains Qwen/Ollama output
with the action-plan schema and rejects unknown actions, unknown source IDs, or
plans that do not require user confirmation.
The sidecar applies deterministic v1 action policy after a valid model review:
`strong_wall_candidate` becomes `create_wall`, `strong_floor_candidate` becomes
`create_floor`, and `strong_ceiling_candidate` becomes `create_ceiling`.
Ambiguous, tiny, low-confidence, or unsupported candidates remain review/ignore
territory. Create actions carry the Revit metadata, geometry intent, and a
projection policy so the execution preview and Revit layer project wall centerlines
onto their wall/base planes and floor/ceiling profiles onto horizontal element
planes before drawing native elements. Invalid model output never triggers a
model-free trusted action plan; the compact review handoff remains the fallback.

Model-only runs also write:

- `*_model_semantic_labels.xyz`

`*_semantic_labels.xyz` is the primary reviewer-facing semantic artifact for
this reduced-scene fusion path. Full-room projection is optional diagnostic or
presentation output only; if projection blurs labels across surfaces, review the
reduced-scene semantic output and JSON/CSV provenance first.

Post-fusion door-completion artifacts are retired. `Door` remains a semantic
classification label for model/geometry review, but the pipeline no longer
generates synthetic filled door rectangles or `*_door_completion.json` /
`*_door_completion.xyz`. Future door family placement should be owned by the AI
Revit review/action-plan path and the deterministic Revit creation layer, not by
mutating or inventing scan points inside classification.

For side-by-side room batches, use `execution/run_classification_modes.ps1`.
Given an input root containing S3DIS-style room folders, it writes:

```text
<OutputRoot>/<Area>/<Room>/integration run/
<OutputRoot>/<Area>/<Room>/model run/
<OutputRoot>/<Area>/<Room>/geometrical run/
```

Before launching `PipelineRunner`, the mode runner probes Python candidates and
uses the first interpreter that can import NumPy and SciPy for
`ml/scan_quality_preflight.py`. This avoids failing preflight because the active
shell points at a stale or incompatible `.venv`; pass `-PythonExe` to prefer a
specific interpreter, and the script will fall back only if that candidate cannot
run the preflight imports.

Each mode folder receives the pipeline artifacts for that mode, and the script
renames the primary viewable XYZ to `<area>-<room>-<mode>Mode.xyz` when the
run succeeds, for example `area1-conference2-integrationMode.xyz`. The source
semantic-label XYZ is moved rather than copied so the mode folder does not keep
both `*_semantic_labels.xyz` and a second primary view file.
The batch runner forwards the segment plane-boundary controls, including
`-SegmentPlaneBoundary` and `-SegmentPlaneOffsetThreshold`, to the pipeline
runner for all three modes.
By default, the batch mode runner requests `--export-mode revit`, so mode runs
emit the AI Revit review artifact and do not emit the compatibility
`*_bim_handoff.json` / `*_building.ifc` pair unless an operator explicitly uses
`-ExportMode ifc` or `-ExportMode both`.
For real executions, the script stops existing TCP listeners/connections on the
configured learned endpoint port before the first learned mode. This keeps the
`8002` model-only validation workflow from accidentally reusing a stale worker;
`-KeepExistingRandLaWorker` is the explicit opt-out.
Batch failures are scoped to the current room by default: a failed mode records
`status: "failed"` in `classification_modes_summary.json`, skips any remaining
modes for that room, records them as `skipped_after_room_failure`, and continues
with the next room. `-ContinueOnError` tries the remaining modes in the same room
after a mode failure, while `-StopOnError` restores fail-fast behavior for the
whole batch. Reruns skip any mode folder that already has a non-empty primary
review artifact or legacy semantic XYZ output; pass `-Force` to regenerate
existing mode artifacts.

The CSV now includes learned provenance, fusion outcome, geometry plausibility,
fallback reason, and checkpoint identity so another developer can trace whether
each segment used accepted RandLA evidence or Tier-B fallback. RandLA-only
observation outputs remain disposable under `.tmp/` or `ml/artifacts/`; the
official-style observation command records `room_id`, `observation_role`, raw
S3DIS category histograms, mapped project-label histograms, confidence stats,
checkpoint identity, and visual PLY/NPZ output paths.

The dedicated .NET validation project for fusion behavior is:

- `tests/PointCloudPipeline.Tests/PointCloudPipeline.Tests.csproj`

## Archived Components

`PointCloudEngine/Classification/BimNetSegmentClassifier.cs`,
`PointCloudEngine/Classification/BimNetLabelMapper.cs`, and `ml/bimnet_worker.py`
remain in the repository as archived reference implementations. They are no longer
the active learned-model path.
