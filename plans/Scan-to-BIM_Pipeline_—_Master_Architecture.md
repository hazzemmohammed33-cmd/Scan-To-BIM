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

After a worker passes health validation, classification requests use the exact
checkpoint-area identifier reported by that worker. This keeps equivalent local
folder spellings such as `Area1` and `Area_1` compatible with workers that were
started before checkpoint-area normalization was added, avoiding a request-time
`409 Conflict` followed by silent geometry-only fallback.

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

The Studio processing popup presents the active job as eight user-facing
milestones: Pre-processing, Preflight, Geometric Segmentation, RandLA
Classification, Handoff to LLM, LLM Orchestration Layer, Validation and
Hydration Layer, and Artifact Production. Completed milestones are marked green
with check icons. The API currently exposes coarse job phases, so the UI maps
pipeline progress across the detailed milestones and treats `revitreview` as
the start of LLM orchestration; a succeeded job completes every milestone.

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
`X-Scan-Source`. Selecting a raw scan in the left room tree opens
`/workspace/{roomId}`, preserving the selected room while showing its raw point
cloud preview beside the Workspace AI panel. The RAW viewer tab and local raw
upload redirect use the same room-specific Workspace route. For uploaded rooms
with a known backend job id, including job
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
The same read-only scan-storage route exposes the current Revit handoff chain
when those files exist beside the integrated run:
`ai_revit_review.json`, `ai_revit_action_plan.json`,
`revit_execution_preview.json`, and `revit_execution_result.json`. The Studio
inspector may summarize the execution preview, but it does not generate,
rewrite, approve, or execute an action plan.
Saving Review BIM decisions calls the authenticated review-confirm endpoint,
which writes `*_ai_revit_action_plan_reviewed.json`,
`*_ai_revit_review_reviewed.json`,
`*_normalized_room_shell_plan_reviewed.json`, and
`*_revit_execution_preview_reviewed.json` under the job output directory.
Approved actions that were previously review-only are hydrated from their
candidate metadata and promoted to creatable Revit actions before unresolved
review counts are computed. `draw_eligible` is true when the latest reviewed
AI action plan contains at least one concrete `create_*` action, the reviewed
normalized room-shell plan exists, and the reviewed execution preview exists.
Remaining non-executable `review` actions stay visible for operator follow-up
but do not keep the Draw button disabled; the native executor creates from the
reviewed normalized room-shell plan.
When normalized room-shell preview preparation encounters missing project
coordinates with local demo placement disabled, `revit_execution_preview.json`
is still written. Executable normalized actions are reported as
`local_placement_forbidden` rejections so the Studio can display the completed
processing outputs and explain that Revit drawing is blocked until a project
transform is configured. This preview behavior does not relax the Revit
execution gate; the command bridge and executor must still consume only a
validated action plan with an allowed coordinate status.
Studio upload jobs send explicit integrated-mode intent instead of relying on
API-only defaults: `ClassificationMode=integration`,
`RunSegmentClassification=true`, `WriteFeatureCsv=true`, `Force=true`,
`ExportMode=revit`, `ProjectContextPath=config/project_context.json`,
`NormalK=14`, `SegmentK=18`, `SegmentAngleDegrees=2`,
`SegmentMinSize=30`, `CurvatureThreshold=0.03`,
`SegmentPlaneBoundary=true`, `SegmentPlaneOffsetThreshold=0.03`,
`ScanQualityThresholdsPath=config/scan_quality_thresholds_evaluation.yaml`, and
the active RandLA endpoint/gates (`RandLaEndpoint`, `RandLaMinCoverage`,
`RandLaMinVote=0.65`, `RandLaMinConfidence`). Chat-initiated constrained jobs also
send `UserDirectiveOriginalInstruction`, `UserDirectiveExcludedElements`, and
`UserDirectiveIsFullScene`, and the optional
`UserDirectivePreferredPlanningModel`. The workspace AI model selector is
captured per processing job and applies to the Ollama Revit action-planning
stage; it does not replace the deterministic geometry stages or the RandLA
semantic classifier. `Process entire scene` always sends an empty
exclusion list and is treated as the default unconstrained run. User exclusions
are deterministic job metadata, not prompt-only hints; for example
`structural elements` maps to `Column` and `Beam` for action-plan and Review BIM
filtering. TXT uploads are preserved as `.txt` and
submitted with `InputFormat=txt`; XYZ uploads are preserved as `.xyz` and may use
auto format detection. The upload API accepts `.txt` and `.xyz`, and `Force=true`
clears the room's `IntegratedMode/` output before writing the new job input.
For E57 preview flows, the Studio keeps a scan-input loader attached so the raw
viewer can poll the API for the converted `.xyz` once it is written.
The API performs that preview conversion from a short-lived temp copy in a
background retry loop so a freshly uploaded E57 can still produce the preview
XYZ without blocking job creation or surfacing transient Windows mapping-lock
failures to the user. The preview writer preserves true RGB when the scan has
meaningful color. If the E57 lacks RGB, the preview can still fall back to
neutral grayscale intensity so the raw geometry remains readable without
inventing false hues. E57 point-color channels are interleaved explicitly by
the pipeline reader because the current third-party `ComputeColors()` helper
overwrites adjacent channels instead of producing point-major RGB order.
`CreateJobRequest.ToPipelineConfig` maps those form fields through the same
`PipelineConfig.FromArgs` path used by CLI runs, so
`config/pipeline_runtime.yaml` remains the runtime source of truth when a Studio
field is omitted and explicit Studio values behave like CLI overrides. API
job creation also resolves `ApiJobs:PythonExecutable` against
`ApiJobs:ScriptsRootDirectory` and passes the resulting executable into the
pipeline configuration. Python-backed stages such as scan-quality preflight
therefore use the configured environment even when the API was launched by
Revit and its inherited `PATH` does not contain Python. API
artifact preparation resolves configured Revit handoff paths such as
`config/project_context.json` relative to the repository/script root, not the
`PointCloudPipeline.Api` process directory. API upload jobs also run the same
local RandLA sidecar availability flow as `PipelineRunner`: reuse a compatible
worker when present, probe the predict route, auto-launch the configured
loopback worker when absent, and mark learned inference degraded only after that
startup/polling flow fails. The runtime YAML loader accepts the checked-in
`randla_*` key names for endpoint and learned acceptance gates.
Job status exposes `randLaStatus` and `randLaDetail` independently of overall
job success. The Studio processing panel uses that outcome for the RandLA
milestone: successful inference shows a check, degraded geometry fallback shows
a red X, and the failure detail is added as a persistent Activity / Issues error.
At terminal success the Studio reconciles a missing or non-terminal RandLA job
status against `quality_status.learned_inference_degraded` in the published
`*_ai_revit_review.json`, so confirmed learned inference cannot remain visually
pending because of a missed transient status update.
The same reconciliation runs when a completed processing screen is reopened
from persisted Studio state, repairing older gray RandLA milestones without
requiring the point-cloud job to be rerun.
Studio job polling uses a 1-second interval with a 15-minute elapsed-time
deadline. The job status response owns `progressPercent` and `progressStage`;
progress advances from completed pipeline stages, Revit artifact preparation,
and artifact publication rather than elapsed polling time. The Studio animates
between backend updates but does not invent intermediate completion values.
Only backend `succeeded` and `failed` states are terminal. Reaching the Studio
polling deadline reports that the job is still active and may complete later,
rather than misreporting a backend failure. Operators should check the existing
job before starting another run.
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
The main Review BIM table shows only actionable classification rows: literal
`ReviewRequired` labels and non-`Clutter` labels whose confidence is below the
85% low-confidence threshold. High-confidence non-`ReviewRequired` rows are
hidden even if legacy promotion or fusion metadata says `review_only`.
Low-confidence concrete-label rows include an accept-current-label checkbox and
a relabel dropdown. Literal `ReviewRequired` rows do not include that checkbox
and require manual classification; `ReviewRequired` is not a relabel target.
When the active job has user exclusions, the Review BIM table suppresses
matching low-confidence or review-required rows and the Review BIM viewport
filters out points for excluded segment IDs derived from
`segment_classifications.csv`. This filtering applies only to the constrained
review presentation; normal full-scene processing and default classified views
remain unconstrained.
The classified viewport fills the available Studio panel width instead of using
a fixed maximum width cap.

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
React Studio surface. Native creation from the Studio Review BIM button is
implemented only through the Revit WebView2 host bridge described below; the
browser UI never modifies a Revit document directly.

The backend also publishes `ai_revit_review.json` for local AI/Revit add-in
handoff. This artifact is intentionally different from `bim_handoff.json`: it is
compact, project-aware, and action-plan-oriented. It contains Revit-ready
candidates, bounded allowed actions, coordinate-transform status, AI policy,
candidate rule status, inferred-geometry placeholders, and skipped summaries
instead of a raw list of every skipped segment.
The optional local AI planning bridge is `ml/ollama_revit_sidecar.py`, served
with `python -m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port
8765`. It exposes `GET /health` and `POST /ai/plan-from-compact`, uses local
Ollama at `OLLAMA_URL` (default `http://127.0.0.1:11434`). The default planning
chain is `gemma4:12b-it-qat` primary, `qwen3:8b` fallback, then `qwen3:1.7b`
as the final fallback without a VRAM threshold. The sidecar retries the complete
bounded planning pass with each subsequent model when the preceding model is
unavailable, times out, or returns an invalid plan; `planning_model` records the
model that actually produced the result. `OLLAMA_REVIT_MODEL` and
`OLLAMA_REVIT_FALLBACK_MODEL` are explicit operator overrides. The workspace
chat sends its selected model per message and resolves it through
the VRAM-aware chain `gemma4:26b-a4b-it-qat` → `gemma4:12b-it-qat` →
`qwen3:8b` → `qwen3:1.7b`. The streamed status event reports the model that
actually runs and names the originally selected model when a fallback occurs.
The packaged UI sends `preferredModel` to the Pipeline API while direct
developer-sidecar requests send `preferred_model`; the selected combobox value
is persisted across panel remounts. Model eligibility uses total
dedicated VRAM rather than momentary free VRAM so a resident model does not
disqualify itself; Ollama is allowed to unload/swap resident models. Chat
generation disables model thinking output, parses Ollama JSON Lines by line,
and retries the next eligible model only after a real generation failure.
Chat requests are serialized and unload other resident chat models before a
model switch, keeping one chat model resident at a time and avoiding VRAM
eviction races.
`GET /health` reports the complete
model chain, Python version, loaded module path, and SHA-256 source
fingerprint so stale processes fail startup validation. The sidecar returns only
a validated action plan containing `schema_version`, `artifact_type`,
`message_to_user`, `needs_user_confirmation`, and bounded actions. The model
returns decision-only JSON without Revit metadata, geometry, or projection
payloads. The model-visible candidate summary (`_model_handoff_view`) exposes:
`candidate_id`, `source_ids`, `category`, `rule_status`, `confidence`,
`has_executable_geometry`, `has_inferred_geometry`, `point_count` (LiDAR
point count from `evidence.point_count`), `area_m2` (surface area from
`evidence.area_m2`), `classification_source` (the pipeline-provided source,
including `randla`, `tier_b`, `fusion`, `geometry`, or `unclassified`, from
`evidence.source`), `review_subtype`, and `approximate_dimension_m` (wall
`length_m` or floor/ceiling `area_m2` from `geometry_for_revit`; null for
other categories). The output token budget is `DEFAULT_MAX_OUTPUT_TOKENS =
8192`. Before model planning, candidates below the documented spatial sanity
thresholds are deterministically routed to `ignore`; tiny opening and structural
fragments use `evidence.area_m2 < 0.5` or `point_count < 50`, while plausible
openings and structural candidates remain `review`. Remaining model-visible
Wall/Floor/Ceiling candidates are processed in bounded batches of at most 8
under one shared 60-second deadline (`PLANNING_TIMEOUT_SECONDS = 60`).
Successful batch decisions are retained; candidates in timed-out, invalid, or
truncated batches are retried individually within the remaining deadline before
falling back to `review`. The parser accepts valid decision-only
JSON wrapped in Markdown fences or explanatory text and retains individually
valid actions when another action is malformed. Completeness is verified for
every batch, so omitted candidates receive a `review` fallback action.
The sidecar preserves strong wall/floor/ceiling candidates as deterministic
creates. It also accepts an LLM `create_wall`, `create_floor`, or
`create_ceiling` decision for a non-strong candidate only when the category
matches, deterministic executable geometry exists, and model confidence is at
least `0.8` (`0.9` for inferred geometry). Revit parameters remain hydrated
only from the deterministic handoff. Unknown or duplicate source IDs remain
bounded by source quarantine and conflict resolution: invalid source references
are discarded and only the affected candidate is retried or routed to review,
without replacing valid decisions for the room. If Ollama is unreachable or all
returned decision JSON is unusable, the API must not block processing:
it invokes `execution/revit_action_plan_fallback.py` to write a deterministic
`*_ai_revit_action_plan.json` from the current `*_ai_revit_review.json`.
That fallback plan preserves strong deterministic wall/floor/ceiling create
candidates, routes ambiguous or unsupported candidates to review/ignore,
preserves source IDs and coordinate status, requires user confirmation, and
records `planning_model: "deterministic_fallback"` plus the degraded reason.
The API copies `planning_model` and `planning_degraded_reason` into job status
as `planningMode` and `planningDetail`.
Both the Ollama sidecar and deterministic fallback accept user instructions and
excluded categories. Excluded categories are removed from the model-visible
handoff, are not preserved as strong deterministic candidates, and cannot be
hydrated into the final action plan if the model mentions them anyway.
The Studio UI must surface the AI-unavailable state before processing by
replacing chat input with a warning while keeping fallback processing
available; chat requests remain API/sidecar-only and never route to WPF.
For repeatable local handoff runs, `POST /ai/plan-file` accepts an
`input_path` pointing at `*_ai_revit_review.json` and writes
`*_ai_revit_action_plan.json` beside it when `output_path` is omitted.
`execution/revit_execution_preview.py` validates a saved action plan, enforces
coordinate and inferred-geometry policy, projects wall centerlines and
floor/ceiling profiles, and writes `*_revit_execution_preview.json` without
opening Revit. It accepts `*_normalized_room_shell_plan.json` and
`*_continuity_resolved_plan.json`, reports room blocking, pending approvals,
approved openings, deferred hosted families, continuity summary counts,
superseded actions, hosted remaps, and non-merge reasons while preserving the
legacy preview contract. The native execution snapshot treats explicit
`rejected` approval states as rejected, but pending optional door, window,
column, and beam actions remain executable after user draw confirmation; only
unresolved required closure walls block the room.

`execution/room_shell_topology.py` is the deterministic normalization stage
between the hydrated action plan and native Revit execution. It requires both
the action plan and its compact review handoff, records exact SHA-256 source
identities, selects dominant floor/ceiling evidence, derives one shared
orthogonal floor/ceiling envelope, and emits the required room boundary walls
spanning the dominant floor-to-ceiling range. Simple rectangular rooms remain
four corner-connected walls, but observed stepped/notched boundary evidence can
replace a straight side with multiple `profile_shell_wall` segments using
unique host keys such as `wall:north:02`. The normalized shell uses the
scanner-visible room-side faces as the authoritative geometry: the floor
elevation is the observed top face, the ceiling elevation is the observed lower
face, and shell wall paths are the interior finish faces ordered clockwise
around the room.
Wall actions therefore carry `location_line: finish_face_interior`,
`observed_face: interior_finish`, and an `interior_face_normal`; native Revit
creation offsets those face paths outward by half the wall thickness before
calling Revit's centerline-based wall API, then records the wall location line
as Finish Face: Interior when Revit exposes the parameter. Observed wall
geometry remains in the artifact for audit while executable geometry is
normalized. When a boundary wall segment is missing but a parallel beam spans
that same room edge near the floor/ceiling footprint, the beam's room-facing
side may anchor that missing wall as `beam_supported_shell_wall`; beams that are
internal, too short, non-parallel, or too far from the edge cannot move the room
shell. Missing boundary walls without wall or beam support and valid inferred
door/window openings are per-item approval gated. Invalid,
ambiguous, or overlapping observations remain visible in the topology review
as read-only evidence and cannot become executable through approval. Before the
compact handoff is written, door resolution samples the reduced cloud against
each completed room-shell wall on a configurable occupancy grid. A gap is
accepted only when its low-occupancy region is floor-connected, falls inside the
configured door width and height ranges, and has measured support on both jambs
and the lintel. The resolver then writes the measured `host_gap_bounds`, host
side, confidence metrics, supporting segment IDs, and `opening_provenance` into
the Door evidence. Door host selection and placement use this measured wall gap,
not the displaced centroid of an open leaf. A parallel leaf may confirm the gap
span; a perpendicular leaf may identify its hinge/swing side only when that
direction wins by the configured confidence margin. Ambiguous swing direction
remains review-only and cannot fall back to centroid placement.

A strong wall gap without a Door semantic label is emitted as a synthetic,
review-only `wall_gap_negative_space` Door candidate. It may become executable
only through the normal per-item approval gate; the detector never silently
draws it. The detector is geometry-only so missing RGB or unavailable learned
inference does not suppress gap evidence, while the handoff records degraded
learned-inference status explicitly. Weak gaps, corner-adjacent gaps, spans
outside the configured door range, and gaps without both jamb and lintel support
remain diagnostics rather than executable openings. Active defaults live under
`revit.topology_tolerances` in `config/project_context.json`: a `0.05 m` grid,
`0.12 m` wall-plane band, `0.60–1.40 m` width range, `1.80–2.40 m` height
range, maximum interior occupancy ratio `0.20`, minimum jamb coverage `0.45`,
minimum lintel coverage `0.50`, and directional score/margin thresholds of
`0.55`/`0.08`. Door-to-beam coordination expands each detected beam footprint
by `door_beam_plan_clearance_m: 0.10` and requires
`door_beam_head_clearance_m: 0.015` below the lowest overlapping beam soffit.
Related same-kind door/window fragments on the same completed host are grouped
before sizing. Width is measured along the host direction; height and sill are
measured vertically from the resolved floor. Door opening span prefers the host
wall axis; when a perpendicular open leaf has too little wall-axis thickness to
draw, the leaf's major span is used as a fallback so detected doors still produce
one hosted family on the host wall. Fragment bounds are evidence only, not final
Revit dimensions. The grouped estimate remains immutable audit
evidence while target window dimensions are rounded to `0.05 m` and target door
opening dimensions are rounded to `0.10 m`. Windows then pass through an
architectural normalization step before Revit actions are written: executable
windows align to the average observed sill of the valid windows in the current
normalized plan, rounded by `window_sill_rounding_m: 0.05`, with
`window_preferred_sill_m` used only as fallback when no valid observed sill is
available. The continuity queue applies the same idea again across all queued
rooms, so windows such as `1.45 m`, `1.50 m`, and `1.55 m` resolve to a shared
`1.50 m` sill in the final continuity-resolved draw plan. The upper head follows
the observed point-cloud window head after that sill shift, with no artificial
ceiling clearance injected by topology. This preserves tall/transom window
evidence instead of collapsing it to a fixed low target or creating a visible
gap that was not present in the scan. The normalized opening carries the
original estimated sill/height for audit plus
`maximum_allowed_height_m`, `head_clearance_m`, `sill_alignment_status`, and
`height_constraint_status`; the hosted window `family_match` carries the same
scan-preserved height ceiling so Revit cannot reuse an over-height type.
Existing window types use a strict `0.05 m` dimension tolerance; if no loaded
type matches, a writable source type is duplicated to the normalized target
instead of accepting a mismatched window type. For doors, the hosted-family target
width is the rounded measured opening span itself; no frame allowance is added
to the Revit family target width, so the placed door does not grow wider than
the scan evidence. The legacy `door_frame_width_allowance_m` tolerance remains
readable for compatibility but is not applied to hosted-door sizing. The
measured opening geometry and raw fallback remain unchanged. Revit family
matching first reuses a
matching `ScanToBIM_*` generated type, then accepts the nearest compatible
loaded type, and otherwise duplicates the nearest resizable type, writes the
rounded dimensions, regenerates, and verifies the result within `5 mm`.
For a door below an overlapping structural beam, the normalized plan carries
`maximum_allowed_height_m`, the controlling beam source IDs, and the required
head clearance into `family_match`. Door target height is rounded downward and
must not exceed that maximum. Existing door types use a strict `0.025 m`
dimension tolerance and an over-height type is never accepted as a nearest
match; a writable source type is duplicated to the safe target instead. Revit
checks the realized type height again before placing the instance. If the
measured opening itself intersects the beam clearance envelope, or if no target
of at least `1.80 m` fits, both the hosted family and raw opening remain
review-only with a `door-beam` diagnostic. The pipeline never moves the scanned
door, cuts the structural beam, or silently reduces an existing project type.
Existing project types are never resized in place. Approval of the physical
door/window candidate authorizes this ordered family realization and one
grouped-evidence raw opening fallback after family attempts fail; the candidate
is realized at most once. Door observations must also contain credible floor contact, full-height
evidence, and at least a plausible leaf-width span. After host-corner clearance
is applied, final drawable opening dimensions must still satisfy the same
door/window sanity thresholds as the native Revit validator; candidates that
shrink below those thresholds are retained as review-only diagnostics instead
of executable openings. Tiny learned-label fragments are never inflated to
default doorway dimensions.
Window host selection is orientation-aware at room corners: when a nearby
fragment has a clear dominant plan span, the completed wall parallel to that
span is preferred over a closer perpendicular wall endpoint. This keeps thin
header or transom fragments with the main window group so their vertical extent
contributes to the final grouped height.

Schema `1.1` also promotes supported `Column` and `Beam` evidence into native
actions. Column fragments group only when their footprints overlap or are
within `0.10 m` and their vertical spans overlap by at least 60% of the shorter
span. Beam fragments group by compatible direction, elevation, collinearity,
proximity, and interval continuity. Beam candidates below the configured
minimum point-count threshold are ignored regardless of whether the beam label
comes from geometric rules, integrated RandLA fusion, or model-only inference,
so dust-like speckles do not render as thin structural members. As a final
classification invariant before artifacts are written, any remaining `Beam`
label below the threshold is rewritten to `Clutter` with fusion outcome
`beam_removed_below_minimum_point_count`; the learned Beam vote remains only as
provenance evidence. The active default is
`classification.beam.min_point_count: 200` in `config/geometric_rules.yaml`.
Rectangular structural sections are rounded
to `0.05 m`; the Revit layer applies the same generated-type reuse,
duplicate/resize, regenerate, and verify lifecycle before placing native column
or structural-framing `FamilyInstance` elements. Columns prefer the
architectural `M_Rectangular Column` family in `OST_Columns`; structural-column
families are fallback content. Column base elevation follows the observed scan
base unless the active `project_context` explicitly provides a finish-floor
thickness, in which case the column base drops below the floor finish by that
configured thickness. Beam-supported missing shell sides anchor to the beam's
room-face coordinate rather than inventing an offset from a non-existent wall.
Beam vertical geometry follows a deterministic
soffit-to-ceiling rule: the lowest observed beam elevation is the soffit, the
dominant ceiling elevation is the section top, and the physical section center
is halfway between them. Revit structural-framing families use an offset
placement/reference line, so the exported line is raised from the physical
section center by half the rounded depth (`z += depth / 2`) and lands at the
ceiling elevation. This keeps the modeled beam bottom on the detected soffit
instead of placing the family reference line there. This applies both to thin
horizontal soffit evidence and to beam segments that already include a vertical
face, so all accepted beams terminate at the ceiling base. The observed width
and soffit remain audit evidence, while the ceiling-connected depth is rounded to
`0.05 m` for family matching. The rounded section top remains anchored to the
ceiling base, so rounding may adjust the modeled soffit by at most `0.025 m`.
A beam whose soffit is at or above the ceiling, or whose width/depth rounds to
a non-positive dimension, remains review-only. The legacy
`beam_unobserved_depth_m` tolerance remains readable for schema compatibility
but no longer controls beam depth.
After the four normalized shell walls and structural actions are built, a
deterministic relationship cleanup pass uses only the normalized shell walls as
face targets. For interior-finish shell walls, the scanned interior face path is
never moved during cleanup; outer-face coordinates are derived from the interior
face normal and wall thickness for relationships only. Corner columns snap their
footprint bounds to two perpendicular wall outer faces when both targets are
unambiguous. Beams snap their
centerline endpoints to the outer faces of two perpendicular shell walls when
both endpoint relationships are unambiguous. Ambiguous or incomplete
relationships do not block the room shell; they remain unchanged and are emitted
as review-only diagnostics. The pass records optional
`relationship_adjustment` provenance with the rule, target faces, and original
geometry.

After one or more normalized room-shell plans are reviewed, the primary
multi-room draw workflow is queue based. The review dialog exposes `Add to Draw
Queue` beside the normal review confirmation action; the React Review BIM
WebView exposes `Save Review Decisions`, `Add to Draw Queue`,
and `Resolve and Draw Queue`. Choosing Add writes the reviewed in-memory
decisions to a stable reviewed normalized-plan JSON artifact and adds that artifact to
the scan-folder-level `project_continuity_draw_queue.json` instead of drawing
immediately. For integrated Studio outputs this queue sits beside the room
folders, not inside one room's `IntegratedMode` folder, so adding office_1,
office_2, and office_3 accumulates one shared project queue. The queue records
source paths, exact source identities, room IDs, review completion, and
coordinate-frame metadata. The queue is unique by `room_id`; adding the same
reviewed room again replaces its existing queue entry instead of adding a
duplicate. When the user resolves the queue, the project-level continuity layer
`execution/element_continuity.py` consumes the queued normalized actions in a
shared project coordinate frame and writes `*_continuity_resolved_plan.json`.
This artifact contains executable `canonical_actions[]`, including remapped
openings and hosted family placements, audit-only `superseded_actions[]`,
`continuity_groups[]`, `hosted_dependency_remaps[]`, `non_merge_reasons[]`, and
aggregate summary counts for queued rooms, original candidates, canonical
actions, merged groups, superseded actions, stale/blocked queue entries, and
non-merge reasons. It is deterministic and local/offline: no learned model or
Revit document merge command decides continuity.

Continuity v1 resolves proposed wall, floor, ceiling, column, and beam actions
only before native creation. Columns merge when footprint gap, vertical
overlap, section, level, and type checks pass; beam actions use direction,
axis drift, elevation, section, and interval continuity; floor and ceiling
slabs use elevation and boundary proximity; walls use direction, axis drift,
span continuity, elevation, thickness, level, and type. Linear wall/beam/slab
chains may merge through connected adjacency, so three room fragments can form
one canonical element even when the first and third fragments are not directly
adjacent. If same-kind linear candidates are slightly shifted and neither
candidate has clearly stronger evidence, the canonical axis is centered between
them; otherwise the stronger-evidence axis is retained. Evidence strength is deterministic: explicit action confidence is
used first, then normalized support signals such as source point count,
observed span/area/height coverage, and inferred-geometry flags. Values within
`evidence_strength_tie_delta` are treated as tied. Effective continuity
tolerances are owned by `config/project_context.json` and
`PointCloudEngine/Bim/RevitProjectContext.cs`, reported in the continuity
artifact, and resolve with precedence `CLI > project context > built-in`.

Automatic queued continuity fails fast on stale source identities, incomplete
required review decisions, missing, inconsistent, or invalid project transforms,
or invalid tolerance profiles. Missing reviewed source files, such as rooms the
user deleted after queueing, are pruned by the add-in before resolve and skipped
by the resolver when at least one valid reviewed room remains; if every queued
source is missing, resolution stops with a clear empty-queue error. Demo/local
placement is accepted for queued continuity only when the normalized plan still
carries a valid 16-value `local_to_project` transform and queued entries share
the same transform identity. Mere
contact at an endpoint, face, corner, or adjacent room boundary is not
sufficient to merge. Duplicate native elements are never created and then
destructively merged; native Revit creation consumes canonical actions only,
while superseded actions remain provenance. Dependent openings and hosted
families are copied into canonical actions with room-qualified action IDs and
their `host_key` / `opening_action_id` references rewritten to the canonical
wall/opening. Native execution treats continuity-resolved plans as shell-like
execution snapshots so walls are created before openings, hosted families bind
to remapped openings, structural elements are placed before ceilings, and
openings are never routed through the generic wall/floor/ceiling creator.
Canonical column and beam actions route through structural family type
realization and placement rather than the generic wall/floor/ceiling element
creator.

The effective local-to-project transform is derived automatically from
authoritative point-cloud metadata. Origin/orientation/scale metadata and
explicit matrices normalize to one finite, invertible, row-major 4x4 matrix
stored in project context and the normalized artifact. Preview and Revit
projection use the same matrix before unit conversion. A configured identity
matrix reports `identity`; missing metadata blocks non-demo execution. Project
context loading accepts `local_to_project` as `"identity"`, a flat 16-value
matrix, or a nested 4x4 JSON matrix, and relative context paths are resolved
from the active working directory or repository ancestors. During topology
normalization, a configured project-context transform overrides stale upstream
`missing` coordinate placeholders so API-produced Revit artifacts do not block
execution after a valid context is supplied. TXT inputs under the S3DIS
`*_Aligned_Version/Area_*` layout declare their existing XYZ values as the
authoritative shared Area frame, so identity preserves multi-room relative
placement instead of resetting rooms to a local origin.

The Revit add-in workspace at
`D:\ITI\PCO project\PointCloudPipeline\ScanToBIM-Studio` provides native Load,
Topology Review, and Confirm/Create ribbon commands for Revit 2024. Legacy
plans retain the count-only preview. Normalized plans open a modal WPF table
showing only actionable inferred walls and openings with provenance, evidence,
host, confidence, and an independent approve/reject decision. Non-actionable
diagnostics are omitted from the main table and may be shown in collapsed
details. The review header summarizes walls, floors, ceilings, doors, windows,
columns, beams, generated/reused family types, approved fallback openings,
pending approvals, review-only items, and coordinate status from the current
action-plan contract. Once all required review decisions are resolved, the user
may either confirm the room for the existing `Create Approved` path or add the
reviewed room to the continuity draw queue for later project-level resolution.
Rejecting a
required closure wall blocks the room; rejecting an optional opening does not.
Pending optional openings, hosted families, columns, and beams are still drawn
when their geometry and dependencies are executable; explicit rejection is the
only approval state that suppresses them.
The final confirmation reports concise category, approval, generated-type,
fallback, consolidation, deferral, and coordinate counts without rendering a
detailed warning dump.
The integrated Studio ribbon command opens one reusable modeless WPF window
hosting the packaged React UI through WebView2. `StudioHostSettings.json`
selects packaged versus developer UI origin, Pipeline API endpoint, Ollama
sidecar endpoint, explicit service auto-start commands, service health
timeouts, and jobs-root overrides; environment variables may override local
developer endpoints without changing pipeline defaults. The source-tree Studio
default Pipeline API endpoint remains `http://localhost:5055`. The Revit 2024
deployment publishes `PointCloudPipeline.Api` beside the add-in under
`ScanToBIMStudio/Backend`, rewrites the deployed endpoint to
`http://127.0.0.1:5055`, and enables API auto-start with the repository root as
the working/scripts directory. Before publishing or replacing backend files,
the deployment script stops only Pipeline API processes whose executable path
matches either this repository's publish output or the installed Revit backend;
the Studio starts the refreshed backend again when it opens. This prevents a
previous local API instance from locking the publish/deployment DLLs while
leaving unrelated Pipeline API installations untouched. This keeps the packaged Studio processing path
available without requiring an operator to run a separate backend command,
while preserving access to the checked-in configuration, Python execution
tools, and disposable `.tmp` jobs root. For source-tree operation,
`scripts/start-studio-services.ps1 -NoOllama -NoSidecar` starts or reuses the
Pipeline API independently; API readiness is not gated on Ollama discovery or
the FastAPI packages used only by the AI sidecar. Pipeline stages that actually
invoke Python still report their own runtime failures when Python is missing.
When the WPF host publishes service
readiness, the web client must treat the published Pipeline API endpoint as the
active upload/review endpoint instead of retaining a stale build-time default.
The WPF host probes and may start only configured local services, publishes
service readiness to the web UI, blocks navigation outside the approved origin,
and stops only processes it owns on shutdown. The web UI
handles point-cloud upload/drop, progress, preview, review, AI-unavailable
warning, fallback processing, and confirmation. It never
receives direct Revit document-modification authority: Draw is a controlled
host message. The web client posts only v1 host envelopes with
`schema_version`, `request_id`, `job_id`, and
`payload.action_plan_path` pointing at the latest
`*_normalized_room_shell_plan_reviewed.json`. Supported message types are
`add_to_draw_queue` for queueing the reviewed room and
`resolve_draw_queue` for resolving the room queue and enqueueing the resulting
continuity-resolved plan for native creation. The native host still recognizes
`draw_action_plan` for compatibility, but the React Review BIM surface uses the
queue workflow. The reviewed AI action plan
remains the user-visible decision artifact and source input for topology
normalization, but the native WebView draw source is the reviewed normalized
room-shell plan. WPF accepts that message only from the configured packaged or
developer Studio origin, rejects reviewed AI action-plan and unreviewed paths,
requires the reviewed normalized shell file to stay inside the jobs root,
requires it to be the newest reviewed normalized shell file in its output
folder, queues one draw request at a time, and raises `ExternalEvent`.
The `ExternalEvent` handler revalidates the active document, exact reviewed
bytes, schema, unresolved approvals, coordinate/preflight gates, and duplicate
ledger before executing through the shared native action-plan executor. WebView
draw requests skip the general creation confirmation because approval already
happened in Review BIM. If the same execution identity was created previously,
the shared executor opens a native redraw confirmation; confirming creates
another copy and cancelling leaves the document unchanged. Other rejection or
failure details still return through host notifications. Host notifications report queued,
executing, succeeded, rejected, or failed draw state back to the web UI,
including the execution-result path after success. Arbitrary browser geometry
editing remains out of scope.

The Studio has three distinct review signals. The main `REVIEW REQUIRED` queue
comes from `GET /v1/jobs/{id}/review-queue` and contains only normalized actions
whose approval is required and pending; these are the decisions that block a
reviewed draw plan. Selecting one of these main queue rows focuses and
highlights the source segment referenced by the action's `source_ids` in the
classified point-cloud viewer. Low-confidence rows from `*_segment_classifications.csv`
remain in a collapsed classification diagnostics/editor panel. Read-only
opening, structural, relationship, and partition diagnostics from
`*_normalized_room_shell_plan.json` remain visible in a separate non-blocking
panel. Saving main-queue decisions posts action IDs plus the exact normalized
source identity, writes `*_normalized_room_shell_plan_reviewed.json` through
`execution/revit_action_plan_review.py`, and regenerates the reviewed preview.
Optional rejected actions are resolved and skipped; pending actions and rejected
closure-required walls remain blocking.

The add-in computes a SHA-256 identity from the exact saved action-plan bytes
plus canonical approval states for normalized plans,
binds loaded state to the active document, verifies that the file has not
changed, and resolves all required Revit levels and types. WebView draw
requests temporarily target every level-bound create/place action to the
lowest available Revit level before preflight and transaction execution so
reviewed plans that still say `Level 1` do not fail in projects whose lowest
level has a different name. If the execution identity already exists in the
active document, ribbon and WebView users may cancel or explicitly confirm
drawing another copy. After explicit redraw confirmation and
immediately before transaction start, it recomputes the SHA-256 identity from
the current exact file bytes, approval states, consolidation provenance, and
the same transform identity used at load time; it rejects a mismatch with the loaded identity, and
repeats duplicate detection. Normalized execution creates the shared floor,
four host walls, executable hosted doors/windows, columns, beams, approved fallback
openings, and the ceiling in dependency order. Floor and ceiling profiles use the same normalized
footprint, and both receive an explicit height-above-level parameter; wall
bases use the same resolved level and floor offset. An executable opening is
realized at most once through the ordered existing/reused/generated family
policy; raw grouped-evidence fallback still requires explicit fallback approval
or candidate approval authorization. All required shell creation,
coordinate projection, metadata, and the successful execution-ledger record
share one outer manual transaction; any required failure rolls back the entire
run. Each optional door, window, column, or beam realization uses a
`SubTransaction`. If all permitted attempts fail, that subtransaction rolls
back without residue and the item is reported deferred while otherwise valid
required shell work remains eligible to commit.
The v1 action-plan aliases `Basic Wall`, `Generic Floor`, and
`Generic Ceiling` resolve explicitly to the active document's default
compatible category type. Other type names require an exact project match,
and ribbon-created levels never use a fallback.
Legacy created elements store authoritative structured audit data in Revit
Extensible Storage schema `efc17d67-574d-4a1d-96fe-5262c9088edc`. Normalized
schema `1.0` room-shell elements use `ScanToBimElementAuditV3`, schema
`3f3f5974-a2f4-40d8-91c9-a89e6fcb7784`. Schema `1.1` elements use
`ScanToBimElementAuditV4`, schema
`a60d59ea-4f01-4ff0-b290-6eb7cf6659c1`, adding transform identity, canonical
and superseded action IDs, type realization, and original/rounded/actual
dimension audit fields. V2 and V3 remain readable and are never mutated. The built-in
Comments carries a best-effort concise readable summary when the created Revit
element exposes a writable instance Comments parameter. Extensible Storage is
the canonical required audit record; missing or read-only Comments on element
classes such as raw wall openings produces an execution warning rather than a
rollback. An Extensible Storage write failure remains transactional. The schema stores confidence as invariant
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
invokes the AI planning sidecar, generates
`*_normalized_room_shell_plan.json` from the action plan plus compact review
handoff, and writes the deterministic preview from that normalized artifact.
The sidecar remains running between invocations. Its file-planning endpoint
reuses an existing action plan when a SHA-256 identity of the model-relevant
handoff view and configured Ollama model matches; `-Force` bypasses that cache.
The entry point exposes the same segmentation-tuning knobs used by the runner
for single-room experiments, including exact output-directory override, voxel
size, normal K, segment K, segment angle, segment minimum size, curvature
threshold, plane-boundary enablement, plane-offset threshold, and RandLA minimum
winning-vote ratio.
Strong wall/floor/ceiling candidates are resolved deterministically and omitted
from the model prompt. Ollama reviews only the remaining ambiguous candidates,
with a bounded output-token budget to prevent non-terminating JSON generation.
If the local model returns empty, truncated, schema-invalid JSON, or references
unknown candidate/source IDs, the sidecar falls back to a deterministic
confirmation-safe plan: strong create candidates are preserved and ambiguous
model-reviewed candidates are routed to review.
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
- winning vote ratio: `0.65`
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
`abs(dot(neighbor - current, current_normal))` is at or below `0.03 m`, after the
normal-angle gate has also passed. This prevents touching or nearly touching
surfaces on different planes from becoming one geo segment before RandLA coverage,
vote, and confidence are aggregated. The plane gate can be disabled with
`--segment-plane-boundary false`, or tuned with
`--segment-plane-offset-threshold`.
The integrated segmentation profile also defaults to normal K `14`, segment K
`18`, normal-angle threshold `2 degrees`, minimum cluster size `30`, and
curvature threshold `0.03`. These values are shared by direct runner use, API
jobs, Revit Studio uploads, and checked-in orchestration scripts.

For priority model labels (`Door`, `Beam`, `Column`, `Wall`, and `Window`), the configured
coverage, vote, and confidence thresholds decide whether the model label can
relabel the whole geometry segment. Geometry plausibility remains audit metadata
for accepted priority labels. Rejected or missing learned evidence falls back to
`RuleBasedSegmentClassifier`.
Column recovery accepts shorter or more fragmented vertical support evidence by
default: column candidates require `1.40 m` minimum height, `0.55` minimum room
span ratio, `0.70` final promotion span ratio, `0.65 m` maximum compact-section
thickness, at least one nearby wall or room-boundary support, and support within
`0.75 m`.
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
single-segment structural claims. A post-fusion column-fragment recovery pass may
promote adjacent compact vertical fragments back to `Column` when they form a
small shared footprint and either include a `Column` anchor or all members have
strong linear vertical evidence. The pass accepts mixed `Column`/`Wall`/
`ReviewRequired` fragments such as split column faces, but excludes door/window
opening-review candidates so jambs and window edges do not become structural
columns. Recovered records carry
`fusion_outcome = column_fragment_recovery_from_adjacent_vertical_segments` and
`method_id = classify.column_fragment_recovery`.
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
Accepted room-shell surface evidence (`Floor` or `Ceiling`) is excluded from
this occluded-window review fallback, so a near-window ceiling/floor candidate
remains available for room-shell topology instead of being reclassified as a
window review span.
Small coplanar bridge fragments between two nearby window segments now have an
explicit Tier-B and final-fusion promotion path: if a segment stays below the
configured bridge point-count threshold, remains close to two window anchors,
and lies on the same vertical plane between them, the classifier promotes it to
`Window`. The final pass runs after learned-label fusion, so an accepted RandLA
`Wall` or `Clutter` label can be overridden only when two final window segments
geometrically sandwich the small segment. The active defaults are
`WindowSecondaryBridgeMaxPointCount = 500` and
`WindowSecondaryBridgeMaxDistanceM = 0.30 m`.

After ordinary RandLA/Tier-B fusion, integration also runs an order-independent
segment-wise vertical rectangle completion pass. Within each overlapping
wall-plane anchor cluster, the largest strong learned `Window` segment starts
the lower seed corridor. Before searching upward, the corridor may merge
whole lower co-planar `Window` members that overlap the seed's vertical band
and are horizontally connected within the existing bridge distance. Merged
members may carry learned `Window` evidence, be existing small bridge
promotions, or be final geometry-retained windows from the
`geometry_window_near_learned_window` path. They still must pass the same
co-planar, vertical-fragment, and vertical-overlap gates before they can widen
the seed.
The pass then searches upward by at most `50%` of the merged lower seed height
for final `Window` or `opening_review` cap fragments on the same plane. Each
cap must place at least `80%` of its own horizontal span inside the merged
seed span, and cap fragments at a compatible elevation must jointly cover at
least `50%` of the merged seed width. The highest qualifying cap band closes
the rectangle; upper cap evidence never widens the lower seed corridor.

A whole segment becomes `Window` with `fusion_outcome =
window_vertical_rectangle_completion` only when it is on the same wall plane,
passes the existing vertical-orientation and window-fragment thickness gates,
has at least `80%` of its own horizontal span inside the corridor, and has full
vertical bounds inside the merged-seed-bottom-to-cap-top rectangle with `0.05 m`
tolerance. This path may override any prior semantic label, including accepted
learned clutter, because the decision is segment-wise geometric containment;
segments are never clipped. Provenance records the anchor ID, cap IDs,
merged seed member IDs, containment ratio, original label/outcome, rectangle
bounds, and method ID `classify.window_vertical_rectangle_completion`. The
active defaults live under `classification.door_window_review` in
`config/geometric_rules.yaml`:

When a rectangle is proven, an earlier small-bridge promotion is retained only
if the whole segment lies inside at least one proven corridor. An outside
bridge is restored to its Tier-B label with `fusion_outcome =
window_bridge_excluded_by_vertical_rectangle`; ordinary bridge behavior is
unchanged when no vertical rectangle is proven.

The AI Revit review handoff also emits a synthetic `Window` candidate for each
proven vertical completion rectangle. Its source ID is
`window_rectangle_segment_<anchor>` and its bounds come from the completed
rectangle provenance, so downstream topology can draw one full hosted window
opening even when some interior scan fragments keep their original semantic
labels. Room-shell topology may use `relationship_face_snap_m` for window host
assignment, allowing exterior-offset scan evidence to attach to the normalized
shell face while keeping door host checks on the stricter opening tolerance.

- `window_vertical_completion_horizontal_containment_ratio: 0.80`
- `window_vertical_completion_max_gap_height_ratio: 0.50`
- `window_vertical_completion_cap_coverage_ratio: 0.50`
- `window_vertical_completion_containment_tolerance_m: 0.05`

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

The integrated `*_semantic_labels.xyz` inspection artifact normally colors the
points from each geometry segment with that segment's final fused label.
Point-level RandLA colors are reserved for model-mode inspection artifacts and
must not create blotchy integrated boundaries. The one integrated exception is
a proven window vertical-completion rectangle: non-floor and non-ceiling points
inside the completed rectangle may be rendered with the `Window` preview color
even when their whole source segment keeps a different authoritative label.
The writer also appends non-duplicated reduced-cloud residual points inside the
same rectangle when they have high-confidence dark window evidence
(`RGB` luminance <= `70`). This keeps the reviewer-facing point preview
consistent with the completed window opening, including residual points missed
by region growing, without clipping or changing segment-level classification
contracts.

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
- `--normal-k`
- `--segment-k`
- `--segment-angle`
- `--segment-min-size`
- `--curvature-threshold`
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
- `*_ai_revit_action_plan.json`
- `*_revit_execution_preview.json`
- `*_revit_execution_result.json`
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
door/window review boxes with explicit opening evidence,
target Revit category/type/level defaults, rule status, source segment IDs,
AI policy flags, and a compact skipped summary. Local AI should review this file
and return a bounded action plan (`create_wall`, `create_floor`,
`create_ceiling`, `merge_wall_fragments`, `ignore`, or `review`) rather than
attempting to create Revit elements directly. The deterministic Revit layer is
the only owner of model creation after user confirmation.
If an approved wall, floor, or ceiling type is not loaded, execution duplicates
a compatible default/generic system type under the requested name and adjusts
its compound-structure thickness from `geometry.thickness_m`, falling back to a
metric thickness embedded in the type name. Doors, windows, columns, and beams
follow the same intent through family-type realization: a compatible loaded
generic symbol is duplicated and its writable dimensions are set to the
approved target dimensions. Exact loaded type matches are reused unchanged.
For local Ollama planning, run `ml.ollama_revit_sidecar` and post this compact
artifact to `/ai/plan-from-compact`. The sidecar constrains Qwen/Ollama output
with the action-plan schema and rejects unknown actions, unknown source IDs, or
plans that do not require user confirmation.
The sidecar applies deterministic v1 action policy after a valid model review:
`strong_wall_candidate` becomes `create_wall`, `strong_floor_candidate` becomes
`create_floor`, and `strong_ceiling_candidate` becomes `create_ceiling`.
Ambiguous, tiny, low-confidence, or unsupported candidates remain review/ignore
territory. Create actions carry the Revit metadata, geometry intent, and a
projection policy so the execution preview and Revit layer project wall paths
onto their wall/base planes, including interior finish-face paths for normalized
room shells, and floor/ceiling profiles onto horizontal element planes before
drawing native elements. Invalid model output never triggers a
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
`*_door_completion.xyz`. Door/window observations in the compact review handoff
are converted by room-shell normalization into either approval-gated
rectangular host-wall openings or visible read-only review items when geometry
is invalid or ambiguous. The Revit layer then places one compatible hosted family or
creates one explicit opening when family content is unavailable. Classification
never mutates or invents scan points to complete an opening.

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
The batch runner forwards the tuned normal/segment neighborhood, angle, minimum
size, curvature, and plane-boundary controls to the pipeline runner for all
three modes.
By default, the batch mode runner requests `--export-mode revit`, so mode runs
emit the AI Revit review artifact and do not emit the compatibility
`*_bim_handoff.json` / `*_building.ifc` pair unless an operator explicitly uses
`-ExportMode ifc` or `-ExportMode both`.
For real executions, the script stops existing TCP listeners/connections on the
configured learned endpoint port before the first learned mode. This keeps the
`8002` model-only validation workflow from accidentally reusing a stale worker;
`-KeepExistingRandLaWorker` is the explicit opt-out. When that opt-out is used,
the runner reports the retained process age and warns after 12 hours because
long-lived workers have demonstrated materially slower inference despite
unchanged point count, checkpoint, and selected block count.
Batch failures are scoped to the current room by default: a failed mode records
`status: "failed"` in `classification_modes_summary.json`, skips any remaining
modes for that room, records them as `skipped_after_room_failure`, and continues
with the next room. `-ContinueOnError` tries the remaining modes in the same room
after a mode failure, while `-StopOnError` restores fail-fast behavior for the
whole batch. Reruns skip any mode folder that already has a non-empty primary
review artifact or legacy semantic XYZ output; raw `*_segmented.xyz` is accepted
as complete only for geometry mode because it is an intermediate when a learned
mode fails before semantic classification. Pass `-Force` to regenerate existing
mode artifacts. Learned runs default to a 180-second RandLA request timeout,
configurable with `-RandLaRequestTimeoutSeconds`; the classifier disables
`HttpClient`'s shorter built-in timeout so this pipeline setting is authoritative.
The batch runner forwards the same checkpoint, maximum-points, coverage, vote,
confidence, and project-context controls used by the Revit-integrated runner.
For a single S3DIS room-file input, the checkpoint area is inferred from the
room folder's parent (for example `Area_1`) and can be overridden with
`-CheckpointArea`.
An existing integration artifact is regenerated when its classification
provenance reports unavailable learned inference, preventing a stale
geometry-fallback result from being presented beside a newer successful
model-only run.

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
