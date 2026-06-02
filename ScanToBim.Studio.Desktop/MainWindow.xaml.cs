using System.Windows;
using Microsoft.Web.WebView2.Core;
using ScanToBim.Studio.Desktop.Models;
using ScanToBim.Studio.Desktop.Services;
using ScanToBim.Studio.Desktop.ViewModels;

namespace ScanToBim.Studio.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel(new StudioUiLocator(), new WpfWindowController());
        Loaded += OnLoaded;
        StateChanged += OnStateChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await StudioWebView.EnsureCoreWebView2Async();
        StudioWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
        StudioWebView.CoreWebView2.Settings.AreDevToolsEnabled = true;
        StudioWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;

        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (viewModel.ShellStatus == DesktopShellStatus.Ready)
        {
            StudioWebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                StudioUiLocator.VirtualHostName,
                viewModel.StudioRootPath,
                CoreWebView2HostResourceAccessKind.Allow);
        }

        StudioWebView.CoreWebView2.Navigate(viewModel.StudioUri.ToString());
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.IsWindowMaximized = WindowState == WindowState.Maximized;
        }
    }
}
