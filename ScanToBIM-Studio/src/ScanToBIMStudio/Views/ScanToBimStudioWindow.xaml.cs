using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using ScanToBIMStudio.Bridge;
using ScanToBIMStudio.Services;

namespace ScanToBIMStudio.Views
{
    public partial class ScanToBimStudioWindow : Window, IStudioWindow
    {
        private const int WebViewInitTimeoutSeconds = 20;

        private readonly StudioHostSettings _settings;
        private readonly StudioUiLocator _locator;
        private readonly LocalServiceSupervisor _serviceSupervisor;
        private readonly StudioHostMessageRouter? _hostMessageRouter;
        private readonly DrawActionPlanExternalEventHandler? _drawHandler;
        private Task? _initializationTask;
        private bool _initializationStarted;
        private int _initializationAttemptCount;
        private string _webViewUserDataFolder = string.Empty;
        private string _webViewRuntimeVersion = string.Empty;
        private string _currentStartupStage = string.Empty;
        private bool _bootstrapNavigationPending;
        private bool _initialNavigationReloaded;
        private UiSourceResolution? _uiSourceResolution;

        public ScanToBimStudioWindow()
            : this(StudioHostSettings.Load())
        {
        }

        public ScanToBimStudioWindow(StudioHostSettings settings)
            : this(settings, null, null)
        {
        }

        public ScanToBimStudioWindow(
            StudioHostSettings settings,
            StudioHostMessageRouter? hostMessageRouter,
            DrawActionPlanExternalEventHandler? drawHandler)
        {
            _settings = settings;
            _locator = new StudioUiLocator(settings);
            _serviceSupervisor = new LocalServiceSupervisor(settings);
            _hostMessageRouter = hostMessageRouter;
            _drawHandler = drawHandler;
            InitializeComponent();
            Loaded += OnLoaded;
            if (_drawHandler != null)
            {
                _drawHandler.NotificationReady += OnDrawNotificationReady;
            }

            Closed += (_, _) =>
            {
                if (_drawHandler != null)
                {
                    _drawHandler.NotificationReady -= OnDrawNotificationReady;
                }

                _serviceSupervisor.StopOwnedProcesses();
            };
        }

        void IStudioWindow.Show() => Show();

        void IStudioWindow.Activate() => Activate();

        void IStudioWindow.Close() => Close();

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            await StartInitializationAsync();
        }

        private async Task StartInitializationAsync()
        {
            if (_initializationStarted)
            {
                TraceStartup("Initialize ignored because initialization already started.");
                if (_initializationTask != null)
                {
                    await _initializationTask;
                }

                return;
            }

            _initializationStarted = true;
            _initializationTask = InitializeStudioAsync();
            await _initializationTask;
        }

        private async Task InitializeStudioAsync()
        {
            _initializationAttemptCount++;
            try
            {
                TraceStartup("InitializeStudioAsync entered. Dispatcher.CheckAccess=" + Dispatcher.CheckAccess());

                await SetStartupStageAsync("Resolving Studio UI source...");
                _uiSourceResolution = _locator.ResolveUiSource();

                await SetStartupStageAsync("Creating WebView2 profile folder...");
                _webViewUserDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ScanToBIMStudio",
                    "WebView2");
                Directory.CreateDirectory(_webViewUserDataFolder);
                LogStartupResolution(_uiSourceResolution);

                await SetStartupStageAsync("Checking WebView2 runtime...");
                _webViewRuntimeVersion = CheckWebViewRuntime();
                TraceStartup("WebView2 runtime version: " + _webViewRuntimeVersion);

                await SetStartupStageAsync("Creating CoreWebView2Environment...");
                TraceStartup("Create CoreWebView2Environment start");
                CoreWebView2Environment environment = await WithTimeoutAsync(
                    CoreWebView2Environment.CreateAsync(
                        browserExecutableFolder: null,
                        userDataFolder: _webViewUserDataFolder),
                    TimeSpan.FromSeconds(WebViewInitTimeoutSeconds),
                    "WebView2 environment creation timed out.");
                TraceStartup("Create CoreWebView2Environment end");

                await SetStartupStageAsync("Initializing WebView2 control...");
                TraceControlDiagnostics();
                TraceStartup("EnsureCoreWebView2Async start");
                await WithTimeoutAsync(
                    StudioWebView.EnsureCoreWebView2Async(environment),
                    TimeSpan.FromSeconds(WebViewInitTimeoutSeconds),
                    "WebView2 initialization timed out.");
                TraceStartup("EnsureCoreWebView2Async end");

                ConfigureWebView();
                SubscribeWebViewEvents();

                await SetStartupStageAsync("Navigating to minimal WebView2 test page...");
                _bootstrapNavigationPending = true;
                StudioWebView.CoreWebView2.NavigateToString(
                    "<!doctype html><html><head><meta charset='utf-8'></head><body><h1>WebView2 works</h1></body></html>");
            }
            catch (TimeoutException ex)
            {
                ShowRecovery("WebView2 initialization timed out.", ex);
            }
            catch (Exception ex)
            {
                ShowRecovery("Could not load the Studio UI.", ex);
            }
            finally
            {
                TraceStartup("Initialization method exited.");
            }
        }

        private async Task SetStartupStageAsync(string stage)
        {
            _currentStartupStage = stage;
            StatusText.Text = "Starting Scan-to-BIM Studio...";
            StartupStageText.Text = stage;
            UserDataFolderText.Text = string.IsNullOrWhiteSpace(_webViewUserDataFolder)
                ? string.Empty
                : $"WebView2 profile folder: {_webViewUserDataFolder}";
            ErrorDetailsText.Text = string.Empty;
            RetryButton.Visibility = Visibility.Collapsed;
            RecoveryPanel.Visibility = Visibility.Visible;
            await Dispatcher.Yield(DispatcherPriority.Background);
        }

        private static async Task<T> WithTimeoutAsync<T>(Task<T> task, TimeSpan timeout, string timeoutMessage)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(timeout));
            if (completed != task)
            {
                throw new TimeoutException(timeoutMessage);
            }

            return await task;
        }

        private static async Task WithTimeoutAsync(Task task, TimeSpan timeout, string timeoutMessage)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(timeout));
            if (completed != task)
            {
                throw new TimeoutException(timeoutMessage);
            }

            await task;
        }

        private void ConfigureWebView()
        {
            CoreWebView2Settings webSettings = StudioWebView.CoreWebView2.Settings;
            webSettings.IsStatusBarEnabled = false;

            if (_uiSourceResolution?.SourceMode != "dev_server")
            {
                webSettings.AreDevToolsEnabled = false;
                webSettings.AreDefaultContextMenusEnabled = false;
                webSettings.AreBrowserAcceleratorKeysEnabled = false;
            }
        }

        private void SubscribeWebViewEvents()
        {
            StudioWebView.CoreWebView2.NavigationStarting -= CoreWebView2_NavigationStarting;
            StudioWebView.CoreWebView2.NavigationCompleted -= CoreWebView2_NavigationCompleted;
            StudioWebView.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            StudioWebView.CoreWebView2.NavigationStarting += CoreWebView2_NavigationStarting;
            StudioWebView.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
            StudioWebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
        }

        private void CoreWebView2_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
        {
            TraceStartup("Navigation start: " + args.Uri);
            if (!IsAllowedNavigation(args.Uri))
            {
                args.Cancel = true;
                ShowRecovery("Blocked navigation outside the approved Studio origin.");
            }
        }

        private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            TraceStartup("Navigation completed. IsSuccess=" + args.IsSuccess);
            if (!args.IsSuccess)
            {
                return;
            }

            if (_bootstrapNavigationPending)
            {
                _bootstrapNavigationPending = false;
                await SetStartupStageAsync("Minimal WebView2 test loaded.");
                TraceStartup("Minimal WebView2 test loaded.");

                if (_uiSourceResolution?.SourceMode == "packaged")
                {
                    StudioWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                        _locator.VirtualHostName,
                        _uiSourceResolution.PackagedRootPath,
                        CoreWebView2HostResourceAccessKind.Allow);
                    TraceStartup("Mapped packaged UI root to virtual host: " + _locator.VirtualHostName);
                }

                await SetStartupStageAsync("Navigating to Studio UI...");
                StudioWebView.CoreWebView2.Navigate(_uiSourceResolution?.SourceUri.ToString() ?? "about:blank");
                return;
            }

            if (!_initialNavigationReloaded)
            {
                _initialNavigationReloaded = true;
                TraceStartup("Initial Studio UI navigation completed; checking for blank first paint.");
                await Task.Delay(2000);
                bool blank = await IsDocumentAppearsBlankAsync();
                TraceStartup("Initial Studio UI blank check: " + blank);
                if (blank)
                {
                    TraceStartup("Performing one-time startup reload.");
                    StudioWebView.CoreWebView2.Reload();
                    return;
                }

                // Additional wait and secondary check for hydration issues
                await Task.Delay(1000);
                blank = await IsDocumentAppearsBlankAsync();
                if (blank)
                {
                    TraceStartup("Secondary blank check still blank; reloading again.");
                    StudioWebView.CoreWebView2.Reload();
                    return;
                }

                TraceStartup("Startup reload not needed; Studio UI already painted.");
                return;
            }

            TraceStartup("Startup reload completed.");
            await SetStartupStageAsync("Loaded");
            RecoveryPanel.Visibility = Visibility.Collapsed;
            await PublishServiceStateAsync();
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            TraceStartup("WebView2 message: " + args.WebMessageAsJson);
            if (_hostMessageRouter == null)
            {
                _ = PostHostNotificationAsync(HostNotifications.DrawState(
                    string.Empty,
                    "rejected",
                    "bridge_unavailable",
                    "The Revit draw bridge is unavailable."));
                return;
            }

            HostNotification notification =
                _hostMessageRouter.Route(args.WebMessageAsJson, args.Source);
            _ = PostHostNotificationAsync(notification);
        }

        private async Task<bool> IsDocumentAppearsBlankAsync()
        {
            if (StudioWebView.CoreWebView2 == null)
            {
                return true;
            }

            try
            {
                string script =
                    "(function(){const body=document.body;const root=document.getElementById('root');return {text:body?body.innerText.trim():'',rootChildren:root?root.children.length:0,bodyChildren:body?body.children.length:0};})()";
                string response = await StudioWebView.CoreWebView2.ExecuteScriptAsync(script);
                using JsonDocument document = JsonDocument.Parse(response);
                JsonElement root = document.RootElement;
                string text = root.TryGetProperty("text", out JsonElement textElement)
                    ? textElement.GetString() ?? string.Empty
                    : string.Empty;
                int rootChildren = root.TryGetProperty("rootChildren", out JsonElement rootChildrenElement)
                    ? rootChildrenElement.GetInt32()
                    : 0;
                int bodyChildren = root.TryGetProperty("bodyChildren", out JsonElement bodyChildrenElement)
                    ? bodyChildrenElement.GetInt32()
                    : 0;
                return string.IsNullOrWhiteSpace(text) && rootChildren == 0 && bodyChildren <= 1;
            }
            catch (Exception ex)
            {
                TraceStartup("Blank-page probe failed: " + ex.Message);
                return true;
            }
        }

        private bool IsAllowedNavigation(string uriText)
        {
            if (!Uri.TryCreate(uriText, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            if (_bootstrapNavigationPending && string.Equals(uri.Scheme, "about", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (_uiSourceResolution?.SourceMode == "dev_server")
            {
                return string.Equals(
                    uri.GetLeftPart(UriPartial.Authority),
                    new Uri(_settings.StudioUi.DeveloperServerUrl).GetLeftPart(UriPartial.Authority),
                    StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(uri.Host, _locator.VirtualHostName, StringComparison.OrdinalIgnoreCase);
        }

private async Task PublishServiceStateAsync()
        {
            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                
                // Resolve working directory for sidecar auto-start
                string assemblyDir = Path.GetDirectoryName(GetType().Assembly.Location) ?? Environment.CurrentDirectory;
                string repoRoot = ResolveRepoRoot(assemblyDir);
                var sidecarSettings = _settings.Services.OllamaRevitSidecar;
                if (string.IsNullOrWhiteSpace(sidecarSettings.WorkingDirectory))
                {
                    sidecarSettings.WorkingDirectory = repoRoot;
                }
                
                LocalServiceInstance pipelineApi = await _serviceSupervisor.EnsurePipelineApiAsync(cancellation.Token);
                LocalServiceInstance ollamaSidecar = await _serviceSupervisor.EnsureOllamaSidecarAsync(cancellation.Token);
                await PostHostNotificationAsync("services_changed", new[] { pipelineApi, ollamaSidecar });
            }
            catch (Exception ex)
            {
                await PostHostNotificationAsync(
                    "services_changed",
                    new[]
                    {
                        new LocalServiceInstance
                        {
                            Service = "ollama_revit_sidecar",
                            Endpoint = new Uri(_settings.Services.OllamaRevitSidecar.Endpoint),
                            State = StudioServiceState.Degraded,
                            Detail = "Native service probe failed: " + ex.Message
                        }
                    });
            }
        }

        private static string ResolveRepoRoot(string startDir)
        {
            string current = startDir;
            while (!string.IsNullOrWhiteSpace(current))
            {
                string slnxPath = Path.Combine(current, "PointCloudPipeline.slnx");
                string slnPath = Path.Combine(current, "PointCloudPipeline.sln");
                if (File.Exists(slnxPath) || File.Exists(slnPath))
                {
                    return current;
                }

                string? parent = Directory.GetParent(current)?.FullName;
                if (string.IsNullOrWhiteSpace(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                current = parent;
            }

            return Environment.CurrentDirectory;
        }

        private async Task PostHostNotificationAsync(string type, IReadOnlyCollection<LocalServiceInstance> services)
        {
            if (StudioWebView.CoreWebView2 == null)
            {
                return;
            }

            var notification = new
            {
                schema_version = "1.0",
                type,
                payload = new
                {
                    services = BuildServicePayload(services)
                }
            };
            string json = JsonSerializer.Serialize(notification);
            string script =
                "window.dispatchEvent(new CustomEvent('scanToBimHostNotification', { detail: " +
                json +
                " }));";
            await StudioWebView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private async void OnDrawNotificationReady(HostNotification notification)
        {
            await Dispatcher.InvokeAsync(
                () => { _ = PostHostNotificationAsync(notification); },
                DispatcherPriority.Background);
        }

        private async Task PostHostNotificationAsync(HostNotification notification)
        {
            if (StudioWebView.CoreWebView2 == null)
            {
                return;
            }

            string json = JsonSerializer.Serialize(notification);
            string script =
                "window.dispatchEvent(new CustomEvent('scanToBimHostNotification', { detail: " +
                json +
                " }));";
            await StudioWebView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private static IEnumerable<object> BuildServicePayload(IEnumerable<LocalServiceInstance> services)
        {
            foreach (LocalServiceInstance service in services)
            {
                yield return new
                {
                    service = service.Service,
                    endpoint = service.Endpoint?.ToString() ?? string.Empty,
                    state = ToHostState(service.State),
                    detail = service.Detail
                };
            }
        }

        private static string ToHostState(StudioServiceState state)
        {
            return state switch
            {
                StudioServiceState.Starting => "starting",
                StudioServiceState.Ready => "ready",
                StudioServiceState.Degraded => "degraded",
                StudioServiceState.Failed => "failed",
                _ => "stopped"
            };
        }

        private string CheckWebViewRuntime()
        {
            try
            {
                string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
                if (string.IsNullOrWhiteSpace(version))
                {
                    throw new InvalidOperationException("WebView2 Runtime missing.");
                }

                return version;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("WebView2 Runtime missing.", ex);
            }
        }

        private void ShowRecovery(string message, Exception? exception = null)
        {
            RecoveryPanel.Visibility = Visibility.Visible;
            RetryButton.Visibility = Visibility.Visible;
            StatusText.Text = message;
            StartupStageText.Text = string.IsNullOrWhiteSpace(_currentStartupStage)
                ? string.Empty
                : $"Last stage: {_currentStartupStage}";
            UserDataFolderText.Text = string.IsNullOrWhiteSpace(_webViewUserDataFolder)
                ? "WebView2 profile folder: unavailable"
                : $"WebView2 profile folder: {_webViewUserDataFolder}";
            ErrorDetailsText.Text = BuildErrorText(exception);
        }

        private string BuildErrorText(Exception? exception)
        {
            var lines = new List<string>();
            if (_uiSourceResolution != null)
            {
                lines.Add($"Selected UI mode: {_uiSourceResolution.SourceMode}");
                lines.Add($"Selected UI source: {_uiSourceResolution.SelectedPath}");
            }
            else
            {
                lines.Add("Selected UI mode: unknown");
            }

            lines.Add(string.IsNullOrWhiteSpace(_webViewUserDataFolder)
                ? "userDataFolder: unavailable"
                : $"userDataFolder: {_webViewUserDataFolder}");
            lines.Add(string.IsNullOrWhiteSpace(_currentStartupStage)
                ? "current startup stage: unavailable"
                : $"current startup stage: {_currentStartupStage}");
            lines.Add(string.IsNullOrWhiteSpace(_webViewRuntimeVersion)
                ? "WebView2 runtime version: unavailable"
                : $"WebView2 runtime version: {_webViewRuntimeVersion}");
            lines.Add($"Dispatcher.CheckAccess: {Dispatcher.CheckAccess()}");
            lines.Add($"WebView2 control IsLoaded: {StudioWebView.IsLoaded}");
            lines.Add($"WebView2 in visual tree: {PresentationSource.FromVisual(StudioWebView) != null}");
            lines.Add($"Initialization attempts: {_initializationAttemptCount}");
            lines.Add("Close this Studio window, reopen it from the Revit ribbon, and if the same timeout remains, close Revit and delete the profile folder.");

            if (_uiSourceResolution?.CheckedPaths != null && _uiSourceResolution.CheckedPaths.Count > 0)
            {
                lines.Add("Checked packaged UI paths:");
                foreach (string path in _uiSourceResolution.CheckedPaths)
                {
                    lines.Add(path);
                }
            }

            if (exception != null)
            {
                lines.Add(exception.ToString());
            }

            return string.Join(Environment.NewLine, lines);
        }

        private void LogStartupResolution(UiSourceResolution resolution)
        {
            TraceStartup("UI source mode: " + resolution.SourceMode);
            TraceStartup("UI source: " + resolution.SelectedPath);
            TraceStartup("userDataFolder: " + _webViewUserDataFolder);
            if (resolution.CheckedPaths.Count > 0)
            {
                TraceStartup("checked packaged UI paths:");
                foreach (string path in resolution.CheckedPaths)
                {
                    TraceStartup("  " + path);
                }
            }
        }

        private void TraceControlDiagnostics()
        {
            TraceStartup("Dispatcher.CheckAccess: " + Dispatcher.CheckAccess());
            TraceStartup("WebView2 control IsLoaded: " + StudioWebView.IsLoaded);
            TraceStartup("WebView2 in visual tree: " + (PresentationSource.FromVisual(StudioWebView) != null));
            TraceStartup("Initialization attempts: " + _initializationAttemptCount);
        }

        private void TraceStartup(string message)
        {
            Debug.WriteLine($"{DateTimeOffset.Now:O} ScanToBIM Studio startup: {message}");
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            if (StudioWebView.CoreWebView2 != null)
            {
                StudioWebView.CoreWebView2.Reload();
            }
            else
            {
                Close();
            }
        }
    }
}
