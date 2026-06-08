# Research: Revit WebView2 Execution Bridge

## Decision 1: Host the React UI in the net48 Revit add-in

**Decision**: Add the WPF window and WebView2 package directly to
`ScanToBIMStudio.csproj`. Reuse the standalone desktop shell's XAML ideas,
`StudioUiLocator`, and build/copy pattern, but do not reference its net10
assembly.

**Rationale**: Microsoft documents WebView2 support for WPF and WPF .NET
Framework applications. Revit 2024 loads the add-in as net48, so a net10 WPF
executable is not a compatible in-process host.

**Alternatives considered**:

- Keep the standalone window out of process: rejected because it weakens Revit
  window ownership, document binding, and `ExternalEvent` lifecycle.
- Rewrite the web UI in XAML: rejected because the existing React UI is the
  intended user experience and already consumes current preview counts.

## Decision 2: Package production UI behind a virtual HTTPS host

**Decision**: Build `ScanToBim.Studio.Ui/dist` and copy it to
`StudioUi` beside the add-in output. Map it to a reserved host such as
`https://scan-to-bim-studio.example/index.html` using
`SetVirtualHostNameToFolderMapping` with the minimum required resource access.
Disable devtools, default context menus, status bar, downloads, and navigation
outside the allowlist in production. Permit `http://localhost:5173` only when
developer mode is explicitly enabled.

**Rationale**: Virtual-host mapping gives local content a normal HTTPS origin
and supports relative assets and web APIs. Microsoft recommends minimum
cross-origin access and explicit origin checks before native messaging.

**Alternatives considered**:

- `file://` navigation: rejected because origin, CORS, worker, and relative
  resource behavior is less predictable.
- `CoreWebView2HostResourceAccessKind.Allow`: rejected as the production
  default because the UI does not need arbitrary origins to read packaged
  resources.
- Always load Vite localhost: rejected because production would depend on a
  developer server and broaden the trusted origin.

## Decision 3: Use one strict web-to-host request

**Decision**: The only accepted v1 request is `draw_action_plan`. Its payload
contains correlation/job context and the reviewed action-plan path. The host
does not trust web-supplied approval state, identity, element counts, or Revit
parameters; it resolves the canonical path and recomputes exact bytes and
identity.

**Rationale**: Microsoft advises treating web content as untrusted, validating
message data, and checking the sender origin. A narrow command surface is easier
to audit and prevents chat or UI state from becoming execution authority.

**Alternatives considered**:

- Expose native file, process, and Revit operations as generic host commands:
  rejected because it creates arbitrary native authority.
- Send the entire plan in the message: rejected because it bypasses the durable
  reviewed artifact and exact-byte identity checks.

## Decision 4: Raise Revit ExternalEvent and execute later

**Decision**: `WebMessageReceived` validates and queues a request, then calls
`ExternalEvent.Raise()`. Only `IExternalEventHandler.Execute(UIApplication)`
may revalidate the active document and invoke the Revit executor.

**Rationale**: Autodesk's External Events framework is specifically intended
for modeless dialogs. Autodesk also states that document changes require an
active transaction in a supported API workflow; starting transactions from
outside that context fails.

**Alternatives considered**:

- Modify the model inside `WebMessageReceived`: rejected because it runs in a
  modeless UI callback, outside the supported Revit API context.
- Poll from `Idling` without `ExternalEvent`: rejected because it adds global
  polling and less explicit request ownership.

## Decision 5: Extract, do not duplicate, the 014 executor

**Decision**: Move the body of `CreateFromAiPlanCommand` into
`RevitActionPlanExecutionService` with explicit request and result models. The
legacy command and new external-event handler both call this service.

**Rationale**: The command already enforces exact-plan identity, schema,
coordinates, approvals, duplicate ledger, family realization, transaction
rollback, optional deferral, metadata, and result writing. Copying it would
create two safety policies.

**Alternatives considered**:

- Invoke `IExternalCommand.Execute` from the handler: rejected because external
  commands are Revit entry points, not reusable application services.
- Reimplement a smaller WebView executor: rejected because it would lose 014
  behavior and violate the feature's source-of-truth rule.

## Decision 6: Bind Draw to the active document twice

**Decision**: Capture a stable runtime document binding when the reviewed plan
is validated. Disable Draw on document activation/change. Store that binding in
the queued request and compare it again inside `ExternalEvent.Execute` before
opening a transaction.

**Rationale**: A modeless window can outlive or switch between documents, and
the active document can change between `Raise()` and `Execute()`.

**Alternatives considered**:

- Trust the document active when the web message arrives: rejected because it
  can change before the callback.
- Automatically retarget the plan to the new document: rejected because levels,
  families, ledger, coordinates, and prior validation are document-specific.

## Decision 7: API owns review/chat; deterministic code owns mutation

**Decision**: Add authenticated job-bound API routes for approval persistence
and chat. The API validates job/path ownership and source identity. A
deterministic reviewed-plan tool applies allowed operations and regenerates the
preview. The Ollama sidecar returns only a schema-bound patch and explanation.

**Rationale**: This keeps job context and artifact paths in the API, model
reasoning in the sidecar, and repeatable mutation/validation in deterministic
code. The existing 014 artifact schemas remain authoritative.

**Alternatives considered**:

- Let React write JSON files: rejected because browser state must not become
  durable execution authority.
- Let the model rewrite a complete plan: rejected because it could alter
  geometry, source IDs, coordinates, or unsupported actions.
- Send chat through WPF: rejected because chat is not a Revit API operation.

## Decision 7A: AI planner failure uses deterministic fallback planning

**Decision**: When Ollama or the local AI planner is unavailable, times out, or
returns invalid action-plan data, the API invokes
`execution/revit_action_plan_fallback.py` to produce the normal
`*_ai_revit_action_plan.json` from the current `*_ai_revit_review.json`, then
continues topology normalization and execution-preview generation.

**Rationale**: Local/offline operation requires a shippable degraded path. The
fallback script is deterministic, preserves current 014 source identities and
coordinate status, keeps strong wall/floor/ceiling candidates as creates, and
routes ambiguous or unsupported candidates to review/ignore with explicit
degraded metadata.

**Alternatives considered**:

- Block processing until Ollama is ready: rejected because it violates the
  offline-safe degraded operation requirement.
- Let the web UI fabricate a placeholder plan: rejected because browser state
  must not become durable execution authority.
- Revive old 010 handoff/planning logic: rejected because 014 artifacts and
  executor behavior remain the source of truth.

## Decision 8: WPF supervises API and Ollama sidecar only

**Decision**: On Studio startup, probe configured endpoints, reuse compatible
healthy instances, and launch missing API/Ollama-sidecar processes hidden.
Track whether each process is externally owned or Studio-owned and stop only
owned processes at shutdown. Leave RandLA startup to
`ApiRandLaSidecarManager`.

**Rationale**: The API already owns learned-worker configuration and lifecycle
at job execution. A second RandLA supervisor would duplicate policy and race on
ports/configuration.

**Alternatives considered**:

- Let the web UI start processes: rejected because browsers should not receive
  process authority.
- Always kill anything on configured ports: rejected because a compatible
  developer-managed instance may be in use.

## Decision 9: Preserve compatibility commands during rollout

**Decision**: Add the integrated Studio ribbon command and retain `Load and
Review` / `Create Approved` as compatibility paths until the integrated Revit
smoke suite passes. Both creation paths use the shared executor.

**Rationale**: This allows direct comparison and recovery during integration
without retaining separate execution logic.

**Alternatives considered**:

- Remove old commands immediately: rejected because it removes a known-good
  diagnostic path before the WebView bridge is proven.

## Primary References

- Microsoft, [Get started with WebView2 in WPF apps](https://learn.microsoft.com/en-us/microsoft-edge/webview2/get-started/wpf)
- Microsoft, [Using local content in WebView2 apps](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/working-with-local-content)
- Microsoft, [Develop secure WebView2 apps](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security)
- Microsoft, [SetVirtualHostNameToFolderMapping](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2.setvirtualhostnametofoldermapping)
- Autodesk, [External Events](https://help.autodesk.com/cloudhelp/2018/ENU/Revit-API/Revit_API_Developers_Guide/Advanced_Topics/External_Events.html)
- Autodesk, [Transactions](https://help.autodesk.com/cloudhelp/2024/ENU/Revit-API/files/Revit_API_Developers_Guide/Basic_Interaction_with_Revit_Elements/Revit_API_Revit_API_Developers_Guide_Basic_Interaction_with_Revit_Elements_Transactions_html.html)
