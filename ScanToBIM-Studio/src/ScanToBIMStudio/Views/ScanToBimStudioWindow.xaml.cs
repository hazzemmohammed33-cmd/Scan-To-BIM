using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ScanToBIMStudio.Services;

namespace ScanToBIMStudio.Views
{
    public partial class ScanToBimStudioWindow : Window, IStudioWindow
    {
        private readonly StudioHostSettings _settings;
        private readonly StudioUiLocator _locator;
        private readonly LocalServiceSupervisor _serviceSupervisor;
        private WebView2? _studioWebView;
        private bool _isInitializing;
        private string _webViewUserDataFolder = string.Empty;
        private UiSourceResolution? _uiSourceResolution;

        public ScanToBimStudioWindow()
            : this(StudioHostSettings.Load())
        {
        }

        public ScanToBimStudioWindow(StudioHostSettings settings)
        {
            _settings = settings;
            _locator = new StudioUiLocator(settings);
            _serviceSupervisor = new LocalServiceSupervisor(settings);
            InitializeComponent();
            Loaded += async (_, _) => await InitializeStudioAsync();
            Closed += (_, _) => _serviceSupervisor.StopOwnedProcesses();
        }

        void IStudioWindow.Show() => Show();

        void IStudioWindow.Activate() => Activate();

        void IStudioWindow.Close() => Close();

        private async Task InitializeStudioAsync()
        {
            if (_isInitializing)
            {
                return;
            }

            _isInitializing = true;
            try
            {
                _uiSourceResolution = _locator.ResolveUiSource();
                LogStartupResolution(_uiSourceResolution);

                _webViewUserDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ScanToBIMStudio",
                    "WebView2");
                Directory.CreateDirectory(_webViewUserDataFolder);

                StatusText.Text = "Initializing WebView2 profile...";
                UserDataFolderText.Text = $"WebView2 profile folder: {_webViewUserDataFolder}";
                ErrorDetailsText.Text = string.Empty;
                RetryButton.Visibility = Visibility.Collapsed;
                RecoveryPanel.Visibility = Visibility.Visible;

                ResetWebViewHost();

                Debug.WriteLine($"ScanToBIM Studio WebView2 userDataFolder: {_webViewUserDataFolder}");

                CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: _webViewUserDataFolder);
                await _studioWebView!.EnsureCoreWebView2Async(environment);

                ConfigureWebView();
                SubscribeWebViewEvents();

                if (_uiSourceResolution.SourceMode == "packaged")
                {
                    _studioWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                        _locator.VirtualHostName,
                        _uiSourceResolution.PackagedRootPath,
                        CoreWebView2HostResourceAccessKind.DenyCors);
                }

                _studioWebView.Source = _uiSourceResolution.SourceUri;
                _studioWebView.Visibility = Visibility.Visible;
                WebViewHost.Visibility = Visibility.Visible;
                RecoveryPanel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                ShowRecovery("Could not load the Studio UI.", ex);
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void ResetWebViewHost()
        {
            if (_studioWebView != null)
            {
                WebViewHost.Content = null;
                try
                {
                    _studioWebView.Dispose();
                }
                catch
                {
                    // Best-effort disposal only.
                }
            }

            _studioWebView = new WebView2
            {
                Visibility = Visibility.Collapsed
            };
            WebViewHost.Content = _studioWebView;
        }

        private void SubscribeWebViewEvents()
        {
            if (_studioWebView?.CoreWebView2 == null)
            {
                return;
            }

            _studioWebView.CoreWebView2.NavigationStarting -= CoreWebView2_NavigationStarting;
            _studioWebView.CoreWebView2.NavigationCompleted -= CoreWebView2_NavigationCompleted;
            _studioWebView.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            _studioWebView.CoreWebView2.NavigationStarting += CoreWebView2_NavigationStarting;
            _studioWebView.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
            _studioWebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
        }

        private void CoreWebView2_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs args)
        {
            if (!IsAllowedNavigation(args.Uri))
            {
                args.Cancel = true;
                ShowRecovery("Blocked navigation outside the approved Studio origin.");
            }
        }

        private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (args.IsSuccess)
            {
                await PublishServiceStateAsync();
            }
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            Debug.WriteLine("ScanToBIM Studio WebView2 message: " + args.WebMessageAsJson);
        }

        private async Task PublishServiceStateAsync()
        {
            try
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(45));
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
                            Service = "pipeline_api",
                            Endpoint = _serviceSupervisor.PipelineApiHealthUri,
                            State = StudioServiceState.Degraded,
                            Detail = "Native service probe failed: " + ex.Message
                        }
                    });
            }
        }

        private async Task PostHostNotificationAsync(
            string type,
            IReadOnlyCollection<LocalServiceInstance> services)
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
            await _studioWebView.CoreWebView2.ExecuteScriptAsync(script);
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

        private void ConfigureWebView()
        {
            if (_studioWebView?.CoreWebView2 == null)
            {
                return;
            }

            CoreWebView2Settings webSettings = _studioWebView.CoreWebView2.Settings;
            webSettings.IsStatusBarEnabled = false;

            if (_uiSourceResolution?.SourceMode != "dev_server")
            {
                webSettings.AreDevToolsEnabled = false;
                webSettings.AreDefaultContextMenusEnabled = false;
                webSettings.AreBrowserAcceleratorKeysEnabled = false;
            }
        }

        private bool IsAllowedNavigation(string uriText)
        {
            if (!Uri.TryCreate(uriText, UriKind.Absolute, out Uri? uri))
            {
                return false;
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

        private void ShowRecovery(string message, Exception? exception = null)
        {
            if (_studioWebView != null)
            {
                _studioWebView.Visibility = Visibility.Collapsed;
            }

            WebViewHost.Visibility = Visibility.Collapsed;
            RecoveryPanel.Visibility = Visibility.Visible;
            RetryButton.Visibility = Visibility.Visible;
            StatusText.Text = message;
            UserDataFolderText.Text = string.IsNullOrWhiteSpace(_webViewUserDataFolder)
                ? "WebView2 profile folder: unavailable"
                : $"WebView2 profile folder: {_webViewUserDataFolder}";
            ErrorDetailsText.Text = BuildErrorText(exception);
        }

        private string BuildErrorText(Exception? exception)
        {
            if (exception == null)
            {
                return _uiSourceResolution == null
                    ? string.Empty
                    : "Selected UI mode: " + _uiSourceResolution.SourceMode;
            }

            var lines = new List<string>
            {
                $"Selected UI mode: {_uiSourceResolution?.SourceMode ?? "unknown"}",
                $"Selected UI source: {_uiSourceResolution?.SelectedPath ?? "unknown"}"
            };

            if (_uiSourceResolution?.CheckedPaths != null && _uiSourceResolution.CheckedPaths.Count > 0)
            {
                lines.Add("Checked packaged UI paths:");
                foreach (string path in _uiSourceResolution.CheckedPaths)
                {
                    lines.Add(path);
                }
            }

            lines.Add(exception.ToString());
            return string.Join(Environment.NewLine, lines);
        }

        private void LogStartupResolution(UiSourceResolution resolution)
        {
            Debug.WriteLine("ScanToBIM Studio UI source mode: " + resolution.SourceMode);
            Debug.WriteLine("ScanToBIM Studio UI source: " + resolution.SelectedPath);
            if (resolution.CheckedPaths.Count > 0)
            {
                Debug.WriteLine("ScanToBIM Studio checked packaged UI paths:");
                foreach (string path in resolution.CheckedPaths)
                {
                    Debug.WriteLine("  " + path);
                }
            }
        }

        private async void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            await InitializeStudioAsync();
        }
    }
}
