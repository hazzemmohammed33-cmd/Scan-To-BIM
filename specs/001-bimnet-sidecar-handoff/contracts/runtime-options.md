# Runtime Options Contract

## Resolution Order

Effective runtime options MUST be resolved in this order:

1. Command-line flags
2. `config/pipeline_runtime.yaml`
3. Built-in defaults

## YAML Shape

```yaml
sidecar:
  conda_env: scan2bim
  port: 8000
  health_poll_interval_seconds: 2
  health_poll_timeout_seconds: 30

classification:
  tier_a_confidence_threshold: 0.75
  bimnet_endpoint: http://localhost:8000/predict_bimnet

export:
  mode: ifc
```

## CLI Flags

- `--bimnet-endpoint <absolute-uri>` overrides `classification.bimnet_endpoint`.
- `--conda-env <name>` overrides `sidecar.conda_env`.
- `--export-mode <ifc|revit|both>` overrides `export.mode`.
- `--tier-a-threshold <0..1>` overrides `classification.tier_a_confidence_threshold`; the value is parsed and retained for later Tier-A adapter integration.

## Launch Behavior

- Initial health check timeout: 2 seconds.
- If endpoint host is loopback and health fails, launch `conda run -n <env> uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port <sidecar.port>`.
- `localhost` health polling may be normalized to `127.0.0.1` to match the local bind address.
- `--bimnet-endpoint` changes the URL being polled; it does not change `sidecar.port`.
- Poll `/health` every configured interval until configured timeout.
- If endpoint host is not loopback, do not launch; poll/degrade only.
- If health never succeeds, set sidecar availability false and continue Tier-B-only.
- T1 does not wire a C# classifier adapter or caller-side voxelizer to this endpoint.

## Export Mode Behavior

- `ifc`: active/default mode.
- `revit`: parsed and logged as "Phase-2 stub, skipping".
- `both`: parsed and logged as "Phase-2 stub, skipping" for the Revit portion.
