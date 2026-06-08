# Contract: Local Service Supervision

## Settings

Effective precedence:

```text
environment/developer override
> deployed Studio host settings
> built-in loopback defaults
```

Settings include:

- packaged UI folder and virtual origin
- optional developer UI URL
- API endpoint, executable/project, working directory, and readiness URL
- Ollama sidecar endpoint, Python executable/environment, module, and readiness URL
- startup timeout and poll interval
- configured Ollama model
- configured jobs root used for native path validation

## Ownership

For each service:

1. Probe the configured health endpoint.
2. Verify compatibility, not only port reachability.
3. Reuse a compatible healthy process and mark ownership `external`.
4. If unavailable and loopback launch is configured, start one hidden process,
   drain stdout/stderr to bounded logs, and mark ownership `studio`.
5. Poll until ready, degraded, failed, or timeout.

The Studio stops only `studio`-owned processes. It never kills an unknown
process merely because it owns the configured port.

## Service Boundaries

- WPF supervises `PointCloudPipeline.Api`.
- WPF supervises `ml.ollama_revit_sidecar`.
- The API continues to supervise RandLA through
  `ApiRandLaSidecarManager`; WPF does not launch RandLA.
- The web UI receives service state but has no process-launch capability.

## Health Compatibility

API readiness must report the expected API contract version and jobs root.
AI sidecar readiness must report sidecar live state, Ollama reachability,
configured model, and model availability.

States:

- `starting`: process launched or endpoint being polled
- `ready`: required contract and model are compatible
- `degraded`: UI/API usable but optional AI refinement unavailable
- `failed`: required API unavailable or incompatible
- `stopped`: not running after shutdown

Draw remains unavailable when the API cannot resolve and validate the reviewed
artifact. AI degradation disables chat but does not invalidate an already
validated deterministic reviewed plan.

When the API is ready and AI is degraded, processing remains available through
the deterministic fallback action-plan path. The web UI must show an
AI-unavailable warning in the chat area before processing starts.
