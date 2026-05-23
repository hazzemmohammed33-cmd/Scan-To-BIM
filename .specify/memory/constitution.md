<!--
Sync Impact Report
Version change: 1.1.0 -> 1.2.0
Modified principles:
- None
Added sections:
- VI. Runtime Source-of-Truth for Defaults
Removed sections:
- None
Templates requiring updates:
- ✅ .specify/templates/plan-template.md
- ✅ .specify/templates/tasks-template.md
- ✅ .specify/templates/spec-template.md
- ⚠ .specify/templates/commands/ not present in this repository; no command files to update
Follow-up TODOs:
- Cursor rule `.cursor/rules/pointcloud-pipeline-docs.mdc` may still mention old paths; update it if present in a later editor-rule cleanup.
-->
# PointCloudPipeline Constitution

## Core Principles

### I. Deterministic Execution Boundaries

Pipeline business logic MUST live in deterministic C# stages, deterministic Python scripts, or explicit sidecar contracts. Agent reasoning MAY orchestrate, route, diagnose, and improve directives, but MUST NOT replace repeatable execution logic with manual ad hoc steps. New scripts or stages MUST define inputs, outputs, errors, and validation commands before they are treated as implementation-complete.

Rationale: The scan-to-BIM workflow depends on repeatable geometry and artifact generation. Reliability comes from bounded tools that can be rerun, tested, and debugged.

### II. Versioned Handoff Contracts

Any artifact consumed across process, language, or stage boundaries MUST have an explicit schema or documented contract before implementation depends on it. JSON artifacts MUST include `schema_version` when they are intended as durable handoff files. Config files MUST document defaults, validation rules, and precedence. Compatibility-affecting changes MUST be reflected in specs, contracts, tasks, and canonical docs.

Rationale: `segments.json`, `preflight.json`, threshold YAML, and sidecar APIs are the glue between C#, Python, IFC, and future Revit paths. Silent contract drift breaks downstream consumers.

### III. Fail-Fast Quality Gates

The pipeline MUST stop before emitting misleading BIM/model output when required input quality, schema validation, configuration validation, or geometry sanity checks fail. Failure modes MUST return clear diagnostics and non-zero process exits when invoked from scripts or the runner. Degraded operation is allowed only when explicitly specified, such as Tier-B classification when Tier-A is offline.

Rationale: A bad scan-to-BIM deliverable is worse than an early actionable failure. Operators need to know when to re-scan, fix config, or rerun with valid artifacts.

### IV. Canonical Documentation in One Folder

Any change to pipeline behavior, defaults, CLI flags, API job options, stages, artifacts, or project layout MUST update the canonical architecture document in the same change:

- `plans/Scan-to-BIM_Pipeline_—_Master_Architecture.md`

All active architecture, stage, config, artifact, and handoff intent documentation MUST live under `plans/`. Older docs moved under `plans/legacy/` are historical references only and MUST NOT be used as active guidance unless a user explicitly asks for historical context. New top-level documentation MUST NOT be added unless explicitly requested. Existing canonical docs SHOULD be extended instead. Spec Kit plans and tasks MUST include canonical-doc updates whenever implementation changes trigger this rule.

Rationale: This project has accumulated overlapping handoff notes. A single canonical documentation folder reduces conflicting guidance and keeps future implementation, Revit/MCP work, and AI-agent work aligned.

### V. Local, Offline-Safe Pipeline Operation

The core pipeline MUST remain runnable on the target Windows workstation without cloud services or paid tokens. Learned sidecars MAY enhance output, but deterministic fallback behavior MUST preserve a shippable path when the sidecar is unavailable. Local binary artifacts, temporary files, credentials, and generated intermediates MUST remain ignored unless a tracked metadata file is explicitly required.

Rationale: The MVP target is a local RTX 4060 Laptop / 16 GB RAM workstation with Revit available separately. The pipeline must survive sidecar failures and keep generated clutter out of version control.

### VI. Runtime Source-of-Truth for Defaults

Any change or documentation that affects defaults, thresholds, CLI examples, config precedence, artifact density, geometry resolution, label routing, or validation behavior MUST be reconciled against the runtime source of truth before it is treated as active guidance. The source-of-truth check MUST compare the relevant code defaults, checked-in config, CLI examples, contract documentation, and generated artifact reports or smoke output when available. A documented example MUST NOT silently override a runtime default unless the change states why the override is intentional and records the expected artifact impact.

Rationale: Scan-to-BIM accuracy depends on small numeric defaults such as voxel size, distance thresholds, and label gates. A plausible-looking documentation or smoke-command value can materially change downstream geometry, classification, and BIM handoff quality.

## Engineering Constraints

- Target runtime is the existing mixed C#/.NET pipeline plus Python sidecars unless a spec justifies otherwise.
- CLI values MUST override checked-in config files, and config files MUST override built-in defaults when runtime precedence applies.
- Default-affecting changes MUST identify the runtime owner, config owner, CLI override behavior, documentation locations, and at least one validation artifact or report that proves the effective value.
- `.tmp/` and equivalent generated smoke-test artifacts MUST be disposable and untracked.
- New dependencies MUST be justified in `plan.md`, added to the appropriate project or requirements file, and validated by the quickstart or tasks.
- Changes touching `*.cs`, `*.csproj`, `ml/`, `config/`, or pipeline contracts MUST include build or smoke-test validation tasks.

## Development Workflow and Quality Gates

- Specs MUST state user value, acceptance criteria, edge cases, and measurable success criteria before planning.
- Plans MUST include a Constitution Check that maps this constitution to concrete implementation gates.
- Tasks MUST be grouped by user story, include exact file paths, and include validation tasks for build, smoke tests, contracts, and canonical-doc updates.
- Analysis findings with HIGH or CRITICAL severity MUST be resolved or explicitly deferred before implementation starts.
- Commits SHOULD be scoped to the current Spec Kit phase or implementation slice and MUST NOT stage unrelated untracked files.

## Governance

This constitution supersedes informal project habits when planning or implementing features in this repository. Amendments require an explicit Spec Kit constitution update, a Sync Impact Report, and review of dependent templates and active feature artifacts. Versioning follows semantic versioning:

- MAJOR for removing or redefining principles in a way that changes prior compliance expectations.
- MINOR for adding principles, sections, or materially expanding governance.
- PATCH for wording clarifications that do not change compliance.

Every `/speckit-plan`, `/speckit-tasks`, and `/speckit-analyze` pass MUST treat this constitution as binding. If a feature needs an exception, the exception MUST be documented in `plan.md` Complexity Tracking with rationale and a simpler alternative considered.

**Version**: 1.2.0 | **Ratified**: 2026-05-14 | **Last Amended**: 2026-05-23
