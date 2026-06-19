using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ScanToBIMStudio.Bridge;
using ScanToBIMStudio.Ribbon;
using ScanToBIMStudio.Services;

namespace ScanToBIMStudio.Views
{
    public partial class ScanToBimStudioWindow : Window, IStudioWindow
    {
        private const int WebViewInitTimeoutSeconds = 20;
        private const int WaitForVisibleTimeoutMs = 3000;
        private const int MinimumLoadingScreenDurationMs = 3000;
        private const int PostReadySettleDelayMs = 350;
        private const int UiReadyFallbackTimeoutMs = 2500;
        private const int WmGetMinMaxInfo = 0x0024;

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
        private bool _startupFinalized;
        private UiSourceResolution? _uiSourceResolution;
        private string _pendingThemeName = "light";
        private readonly string _startupLogPath;
        private HwndSource? _hwndSource;
        private WebView2? _studioWebView;
        private DateTimeOffset _loadingScreenShownAtUtc;
        private bool _studioUiNavigationCompleted;
        private bool _studioUiReadySignalReceived;
        private bool _startupFinalizationStarted;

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
            _startupLogPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ScanToBIMStudio",
                "Logs",
                "startup.log");
            InitializeComponent();
            _loadingScreenShownAtUtc = DateTimeOffset.UtcNow;
            ApplyTitleBarTheme(_pendingThemeName);
            Loaded += OnLoaded;
            SourceInitialized += OnSourceInitialized;
            StateChanged += OnWindowStateChanged;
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

                SourceInitialized -= OnSourceInitialized;
                StateChanged -= OnWindowStateChanged;
                if (_hwndSource != null)
                {
                    _hwndSource.RemoveHook(WndProc);
                    _hwndSource = null;
                }

                _studioWebView?.Dispose();
                _studioWebView = null;
                _serviceSupervisor.StopOwnedProcesses();
            };

            UpdateMaximizeGlyph();
        }

        void IStudioWindow.Show() => Show();

        void IStudioWindow.Activate() => Activate();

        void IStudioWindow.Close() => Close();

        public void NotifyThemeChanged(string themeName)
        {
            _pendingThemeName = string.Equals(themeName, "dark", StringComparison.OrdinalIgnoreCase)
                ? "dark"
                : "light";

            ApplyTitleBarTheme(_pendingThemeName);

            if (_studioWebView?.CoreWebView2 != null && _startupFinalized)
            {
                _ = Dispatcher.InvokeAsync(() => PostThemeNotificationAsync(_pendingThemeName), DispatcherPriority.Background);
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ToggleWindowState();
                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // Ignore drag failures caused by rapid click timing.
            }
        }

        private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void ToggleMaximizeWindow_Click(object sender, RoutedEventArgs e)
        {
            ToggleWindowState();
        }

        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void ToggleWindowState()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private void OnWindowStateChanged(object? sender, EventArgs e)
        {
            UpdateMaximizeGlyph();
            UpdateWindowFrameForState();
        }

        private void UpdateMaximizeGlyph()
        {
            if (MaximizeGlyph == null)
            {
                return;
            }

            MaximizeGlyph.Text = WindowState == WindowState.Maximized
                ? "\uE923"
                : "\uE922";
        }

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            SourceInitialized -= OnSourceInitialized;
            _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
            _hwndSource?.AddHook(WndProc);
            UpdateWindowFrameForState();
        }

        private void UpdateWindowFrameForState()
        {
            if (WindowFrameBorder == null)
            {
                return;
            }

            WindowFrameBorder.Margin = new Thickness(0);
            WindowFrameBorder.BorderThickness = new Thickness(2);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmGetMinMaxInfo)
            {
                UpdateMinMaxInfo(hwnd, lParam);
            }

            return IntPtr.Zero;
        }

        private static void UpdateMinMaxInfo(IntPtr hwnd, IntPtr lParam)
        {
            IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero)
            {
                return;
            }

            var monitorInfo = new MonitorInfo();
            monitorInfo.Size = Marshal.SizeOf(typeof(MonitorInfo));
            if (!GetMonitorInfo(monitor, ref monitorInfo))
            {
                return;
            }

            MinMaxInfo minMaxInfo = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            Rect workArea = monitorInfo.WorkArea;
            Rect monitorArea = monitorInfo.MonitorArea;

            minMaxInfo.MaxPosition.X = workArea.Left - monitorArea.Left;
            minMaxInfo.MaxPosition.Y = workArea.Top - monitorArea.Top;
            minMaxInfo.MaxSize.X = workArea.Right - workArea.Left;
            minMaxInfo.MaxSize.Y = workArea.Bottom - workArea.Top;

            Marshal.StructureToPtr(minMaxInfo, lParam, true);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            TraceStartup("Window OnLoaded fired. Waiting for visibility...");

            await WaitForWindowVisibilityAsync();
            await StartInitializationAsync();
        }

        private async Task WaitForWindowVisibilityAsync()
        {
            // Wait until the window is truly visible and rendered
            const int maxWaitMs = 5000;
            int waited = 0;
            while (!IsVisible && waited < maxWaitMs)
            {
                await Dispatcher.Yield(DispatcherPriority.Background);
                await Task.Delay(50);
                waited += 50;
            }
            TraceStartup($"WaitForWindowVisibilityAsync completed. IsVisible={IsVisible}, waitedMs={waited}");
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
            EnsureWebViewControlCreated();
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
                _pendingThemeName = UIThemeManager.CurrentTheme == UITheme.Dark ? "dark" : "light";
                ApplyTitleBarTheme(_pendingThemeName);

                await SetStartupStageAsync("Creating CoreWebView2Environment...");
                TraceStartup("Create CoreWebView2Environment start");
                var environmentOptions = new CoreWebView2EnvironmentOptions
                {
                    // Keep this rendering workaround scoped to the embedded Studio browser only.
                    AdditionalBrowserArguments = "--disable-gpu"
                };
                CoreWebView2Environment environment = await WithTimeoutAsync(
                    CoreWebView2Environment.CreateAsync(
                        browserExecutableFolder: null,
                        userDataFolder: _webViewUserDataFolder,
                        options: environmentOptions),
                    TimeSpan.FromSeconds(WebViewInitTimeoutSeconds),
                    "WebView2 environment creation timed out.");
                TraceStartup("Create CoreWebView2Environment end");

                await SetStartupStageAsync("Initializing WebView2 control...");
                TraceControlDiagnostics();
                TraceStartup("EnsureCoreWebView2Async start");
                await WithTimeoutAsync(
                    GetStudioWebView().EnsureCoreWebView2Async(environment),
                    TimeSpan.FromSeconds(WebViewInitTimeoutSeconds),
                    "WebView2 initialization timed out.");
                TraceStartup("EnsureCoreWebView2Async end");

                ConfigureWebView();
                SubscribeWebViewEvents();

                // Validate that the UI source is reachable before navigating
                if (_uiSourceResolution?.SourceMode != "dev_server")
                {
                    await SetStartupStageAsync("Validating packaged UI accessibility...");
                    ValidatePackagedIndexFile(_uiSourceResolution);
                }
                else
                {
                    await SetStartupStageAsync("Validating developer server accessibility...");
                    await ValidateDeveloperServerAsync(_uiSourceResolution.SourceUri);
                }

                await SetStartupStageAsync("Navigating to WebView2 bootstrap page...");
                _bootstrapNavigationPending = true;
                GetStudioWebView().CoreWebView2.Navigate("about:blank");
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
            StatusText.Text = "Starting Scan-To-BIM Studio...";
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
            CoreWebView2Settings webSettings = GetStudioWebView().CoreWebView2.Settings;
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
            CoreWebView2 coreWebView = GetStudioWebView().CoreWebView2;
            coreWebView.NavigationStarting -= CoreWebView2_NavigationStarting;
            coreWebView.NavigationCompleted -= CoreWebView2_NavigationCompleted;
            coreWebView.DOMContentLoaded -= CoreWebView2_DOMContentLoaded;
            coreWebView.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            coreWebView.NavigationStarting += CoreWebView2_NavigationStarting;
            coreWebView.NavigationCompleted += CoreWebView2_NavigationCompleted;
            coreWebView.DOMContentLoaded += CoreWebView2_DOMContentLoaded;
            coreWebView.WebMessageReceived += CoreWebView2_WebMessageReceived;
        }

        private void CoreWebView2_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
        {
            TraceStartup("NavigationStarting: " + args.Uri);
            if (!IsAllowedNavigation(args.Uri))
            {
                args.Cancel = true;
                ShowRecovery("Blocked navigation outside the approved Studio origin.");
            }
        }

        private void CoreWebView2_DOMContentLoaded(object? sender, CoreWebView2DOMContentLoadedEventArgs args)
        {
            // DOM content loaded - the document has finished parsing but scripts/stylesheets may still load
            TraceStartup("DOMContentLoaded: source=" + (sender as CoreWebView2)?.Source);
        }

        private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            CoreWebView2? webView = sender as CoreWebView2;
            string currentSource = webView?.Source ?? "(null)";
            TraceStartup($"NavigationCompleted: Source={currentSource}, IsSuccess={args.IsSuccess}, WebErrorStatus={args.WebErrorStatus}");
            
            if (!args.IsSuccess)
            {
                ShowRecovery("Navigation failed.", new Exception($"WebErrorStatus: {args.WebErrorStatus} for {currentSource}"));
                return;
            }

            if (_bootstrapNavigationPending)
            {
                _bootstrapNavigationPending = false;
                await SetStartupStageAsync("WebView2 bootstrap page loaded.");
                TraceStartup("WebView2 bootstrap page loaded. Proceeding to navigate to Studio UI.");

                if (_uiSourceResolution?.SourceMode == "packaged")
                {
                    GetStudioWebView().CoreWebView2.SetVirtualHostNameToFolderMapping(
                        _locator.VirtualHostName,
                        _uiSourceResolution.PackagedRootPath,
                        CoreWebView2HostResourceAccessKind.Allow);
                    TraceStartup("Mapped packaged UI root to virtual host: " + _locator.VirtualHostName);
                }

                // Navigate only after ensuring window is visible
                await EnsureVisibleBeforeNavigationAsync();
                
                await SetStartupStageAsync("Navigating to Studio UI...");
                string targetUri = BuildStudioTargetUri();
                _ = Dispatcher.BeginInvoke(
                    new Action(() =>
                    {
                        TraceStartup("Deferred Studio UI navigation dispatched: " + targetUri);
                        GetStudioWebView().CoreWebView2.Navigate(targetUri);
                    }),
                    DispatcherPriority.Background);
                return;
            }

            _studioUiNavigationCompleted = true;
            await SetStartupStageAsync("Rendering Studio workspace...");
            TraceStartup("Studio UI navigation completed. Waiting for visual ready signal before hiding the loading screen.");
            _ = WaitForStudioUiReadyFallbackAsync();
            await TryFinalizeStartupAsync("navigation_completed");
        }

        private string BuildStudioTargetUri()
        {
            string targetUri = _uiSourceResolution?.SourceUri.ToString() ?? "about:blank";
            if (_uiSourceResolution?.SourceMode != "packaged" || string.IsNullOrWhiteSpace(_uiSourceResolution.SelectedPath))
            {
                return targetUri;
            }

            try
            {
                long version = File.GetLastWriteTimeUtc(_uiSourceResolution.SelectedPath).Ticks;
                string[] hashParts = targetUri.Split(new[] { '#' }, 2);
                string baseUri = hashParts[0];
                string hash = hashParts.Length > 1 ? "#" + hashParts[1] : string.Empty;
                string separator = baseUri.Contains("?", StringComparison.Ordinal) ? "&" : "?";
                return $"{baseUri}{separator}v={version}{hash}";
            }
            catch
            {
                return targetUri;
            }
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            TraceStartup("WebView2 message: " + args.WebMessageAsJson);
            if (TryHandleStudioLifecycleMessage(args.WebMessageAsJson, args.Source))
            {
                return;
            }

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

        private bool TryHandleStudioLifecycleMessage(string webMessageAsJson, string source)
        {
            if (!IsTrustedStudioSource(source))
            {
                return false;
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(webMessageAsJson);
                JsonElement root = document.RootElement;
                string? schemaVersion = root.TryGetProperty("schema_version", out JsonElement schemaElement)
                    ? schemaElement.GetString()
                    : null;
                string? messageType = root.TryGetProperty("type", out JsonElement typeElement)
                    ? typeElement.GetString()
                    : null;

                if (!string.Equals(schemaVersion, "1.0", StringComparison.Ordinal) ||
                    !string.Equals(messageType, "studio_shell_ready", StringComparison.Ordinal))
                {
                    return false;
                }

                _studioUiReadySignalReceived = true;
                TraceStartup("Studio UI reported visual readiness.");
                _ = Dispatcher.InvokeAsync(
                    () => TryFinalizeStartupAsync("studio_shell_ready"),
                    DispatcherPriority.Background);
                return true;
            }
            catch (JsonException)
            {
                return false;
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

        private bool IsTrustedStudioSource(string sourceText)
        {
            if (!Uri.TryCreate(sourceText, UriKind.Absolute, out Uri? source))
            {
                return false;
            }

            if (_uiSourceResolution?.SourceMode == "dev_server")
            {
                return string.Equals(
                    source.GetLeftPart(UriPartial.Authority),
                    new Uri(_settings.StudioUi.DeveloperServerUrl).GetLeftPart(UriPartial.Authority),
                    StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(source.Host, _locator.VirtualHostName, StringComparison.OrdinalIgnoreCase);
        }

        private async Task WaitForStudioUiReadyFallbackAsync()
        {
            if (_studioUiReadySignalReceived || _startupFinalized)
            {
                return;
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            while (!_studioUiReadySignalReceived &&
                   !_startupFinalized &&
                   stopwatch.ElapsedMilliseconds < UiReadyFallbackTimeoutMs)
            {
                await Task.Delay(100);
                if (await IsStudioUiVisualTreeReadyAsync())
                {
                    _studioUiReadySignalReceived = true;
                    TraceStartup("Studio UI visual readiness detected via DOM fallback.");
                    await TryFinalizeStartupAsync("dom_fallback");
                    return;
                }
            }
        }

        private async Task<bool> IsStudioUiVisualTreeReadyAsync()
        {
            if (_studioWebView?.CoreWebView2 == null || !_studioUiNavigationCompleted)
            {
                return false;
            }

            const string script =
                "(() => {" +
                " const root = document.getElementById('root');" +
                " if (!root || root.childElementCount === 0) return false;" +
                " const rect = root.getBoundingClientRect();" +
                " return rect.width > 0 && rect.height > 0;" +
                "})()";

            try
            {
                string result = await GetStudioWebView().CoreWebView2.ExecuteScriptAsync(script);
                return string.Equals(result, "true", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private async Task TryFinalizeStartupAsync(string reason)
        {
            if (_startupFinalized ||
                _startupFinalizationStarted ||
                !_studioUiNavigationCompleted ||
                !_studioUiReadySignalReceived)
            {
                return;
            }

            _startupFinalizationStarted = true;

            TimeSpan remaining = TimeSpan.FromMilliseconds(MinimumLoadingScreenDurationMs) -
                                 (DateTimeOffset.UtcNow - _loadingScreenShownAtUtc);
            if (remaining > TimeSpan.Zero)
            {
                TraceStartup($"Keeping branded loading screen visible for {remaining.TotalMilliseconds:F0} ms more before showing the Studio UI.");
                await Task.Delay(remaining);
            }

            await Task.Delay(PostReadySettleDelayMs);

            if (_startupFinalized)
            {
                return;
            }

            _startupFinalized = true;
            if (_studioWebView != null)
            {
                _studioWebView.Visibility = Visibility.Visible;
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            }

            TraceStartup("Hiding branded loading screen after Studio UI became visually ready. Trigger: " + reason);
            await SetStartupStageAsync("Loaded");
            RecoveryPanel.Visibility = Visibility.Collapsed;
            await PostThemeNotificationAsync(_pendingThemeName);
            await PublishServiceStateAsync();
        }

        private void ValidatePackagedIndexFile(UiSourceResolution? resolution)
        {
            if (resolution?.SourceMode != "packaged")
            {
                return;
            }

            if (!File.Exists(resolution.SelectedPath))
            {
                throw new FileNotFoundException(
                    "Packaged index.html not found at expected path.", 
                    resolution.SelectedPath);
            }

            TraceStartup($"Packaged index.html validated at: {resolution.SelectedPath}");
        }

        private async Task ValidateDeveloperServerAsync(Uri sourceUri)
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(1500) };
                using var response = await client.GetAsync(sourceUri, HttpCompletionOption.ResponseHeadersRead);
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Developer server returned status {response.StatusCode}: {sourceUri}");
                }
                TraceStartup($"Developer server validated: {sourceUri}");
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Developer server not reachable: {sourceUri}", ex);
            }
        }

        private async Task EnsureVisibleBeforeNavigationAsync()
        {
            // Ensure the window is actually visible before navigating to the main UI
            int waited = 0;
            while (!IsVisible && waited < WaitForVisibleTimeoutMs)
            {
                await Dispatcher.Yield(DispatcherPriority.Background);
                await Task.Delay(50);
                waited += 50;
            }
            TraceStartup($"EnsureVisibleBeforeNavigationAsync: IsVisible={IsVisible}, waitedMs={waited}");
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

                current = parent!;
            }

            return Environment.CurrentDirectory;
        }

        private async Task PostThemeNotificationAsync(string theme)
        {
            if (_studioWebView?.CoreWebView2 == null)
            {
                return;
            }

            var notification = new
            {
                schema_version = "1.0",
                type = "theme_changed",
                payload = new
                {
                    theme
                }
            };
            string json = JsonSerializer.Serialize(notification);
            string script =
                "window.dispatchEvent(new CustomEvent('scanToBimHostNotification', { detail: " +
                json +
                " }));";
            await GetStudioWebView().CoreWebView2.ExecuteScriptAsync(script);
        }

        private void ApplyTitleBarTheme(string themeName)
        {
            bool isDark = string.Equals(themeName, "dark", StringComparison.OrdinalIgnoreCase);
            UITheme uiTheme = isDark ? UITheme.Dark : UITheme.Light;

            string windowBackground = isDark ? "#222933" : "#D9D9D9";
            string frameBorder = isDark ? "#4B5564" : "#B4B4B4";
            string titleBarBackground = isDark ? "#222933" : "#D9D9D9";
            string titleBarBorder = isDark ? "#4B5564" : "#B0B0B0";
            string titleText = isDark ? "#F3F5F7" : "#222222";
            string buttonForeground = isDark ? "#F4F6F8" : "#222222";

            Background = CreateBrush(windowBackground);
            WindowFrameBorder.Background = CreateBrush(windowBackground);
            WindowFrameBorder.BorderBrush = CreateBrush(frameBorder);

            TitleBarBorder.Background = CreateBrush(titleBarBackground);
            TitleBarBorder.BorderBrush = CreateBrush(titleBarBorder);
            TitleBarTitleText.Foreground = CreateBrush(titleText);
            MinimizeWindowButton.Foreground = CreateBrush(buttonForeground);
            MaximizeWindowButton.Foreground = CreateBrush(buttonForeground);
            MaximizeGlyph.Foreground = CreateBrush(buttonForeground);
            CloseWindowButton.Foreground = CreateBrush(buttonForeground);
            TitleBarIconBadge.Background = Brushes.Transparent;
            ImageSource studioIcon = RibbonIconFactory.CreateStudioWindowIcon(uiTheme);
            TitleBarIconImage.Source = studioIcon;
            LoadingIconImage.Source = RibbonIconFactory.CreateStudioLoadingIcon(uiTheme);
            Icon = studioIcon;
        }

        private static SolidColorBrush CreateBrush(string hex)
        {
            return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
        }

        private async Task PostHostNotificationAsync(string type, IReadOnlyCollection<LocalServiceInstance> services)
        {
            if (_studioWebView?.CoreWebView2 == null)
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
            await GetStudioWebView().CoreWebView2.ExecuteScriptAsync(script);
        }

        private async void OnDrawNotificationReady(HostNotification notification)
        {
            await Dispatcher.InvokeAsync(
                () => { _ = PostHostNotificationAsync(notification); },
                DispatcherPriority.Background);
        }

        private async Task PostHostNotificationAsync(HostNotification notification)
        {
            if (_studioWebView?.CoreWebView2 == null)
            {
                return;
            }

            string json = JsonSerializer.Serialize(notification);
            string script =
                "window.dispatchEvent(new CustomEvent('scanToBimHostNotification', { detail: " +
                json +
                " }));";
            await GetStudioWebView().CoreWebView2.ExecuteScriptAsync(script);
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
            lines.Add($"WebView2 control IsLoaded: {_studioWebView?.IsLoaded ?? false}");
            lines.Add($"WebView2 in visual tree: {(_studioWebView != null && PresentationSource.FromVisual(_studioWebView) != null)}");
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
            TraceStartup("WebView2 control IsLoaded: " + (_studioWebView?.IsLoaded ?? false));
            TraceStartup("WebView2 in visual tree: " + (_studioWebView != null && PresentationSource.FromVisual(_studioWebView) != null));
            TraceStartup("Initialization attempts: " + _initializationAttemptCount);
        }

        private void TraceStartup(string message)
        {
            string line = $"{DateTimeOffset.Now:O} ScanToBIM Studio startup: {message}";
            Debug.WriteLine(line);

            try
            {
                string? directory = Path.GetDirectoryName(_startupLogPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(_startupLogPath, line + Environment.NewLine);
            }
            catch
            {
                // Ignore logging failures so startup diagnostics never block the Studio window.
            }
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            if (_studioWebView?.CoreWebView2 != null)
            {
                GetStudioWebView().CoreWebView2.Reload();
            }
            else
            {
                Close();
            }
        }

        private void EnsureWebViewControlCreated()
        {
            if (_studioWebView != null)
            {
                return;
            }

            _studioWebView = new WebView2
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                DefaultBackgroundColor = System.Drawing.Color.FromArgb(0xF8, 0xFB, 0xFD),
                Visibility = Visibility.Hidden
            };

            StudioWebViewHost.Children.Clear();
            StudioWebViewHost.Children.Add(_studioWebView);
            TraceStartup("Created WebView2 control after the window became visible.");
        }

        private WebView2 GetStudioWebView()
        {
            return _studioWebView
                ?? throw new InvalidOperationException("WebView2 control has not been created yet.");
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

        private const int MonitorDefaultToNearest = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public Point Reserved;
            public Point MaxSize;
            public Point MaxPosition;
            public Point MinTrackSize;
            public Point MaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MonitorInfo
        {
            public int Size;
            public Rect MonitorArea;
            public Rect WorkArea;
            public int Flags;
        }
    }
}
