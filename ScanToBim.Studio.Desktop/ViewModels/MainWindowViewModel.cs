using ScanToBim.Studio.Desktop.Models;
using ScanToBim.Studio.Desktop.Services;
using System.Windows;
using System.Windows.Input;

namespace ScanToBim.Studio.Desktop.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private bool isWindowMaximized;

    public MainWindowViewModel(StudioUiLocator studioUiLocator, IWindowController windowController)
    {
        ProductName = "SCAN-TO-BIM STUDIO";
        WindowTitle = "Scan-to-BIM Studio";
        MinimizeWindowCommand = new RelayCommand(
            parameter => ExecuteWindowCommand(parameter, windowController.Minimize),
            IsWindowParameter);
        ToggleWindowStateCommand = new RelayCommand(
            parameter => ExecuteWindowCommand(parameter, windowController.ToggleMaximize),
            IsWindowParameter);
        CloseWindowCommand = new RelayCommand(
            parameter => ExecuteWindowCommand(parameter, windowController.Close),
            IsWindowParameter);

        try
        {
            StudioRootPath = studioUiLocator.ResolveStudioRootPath();
            StudioUri = studioUiLocator.ResolveDesktopEntryUri();
            ShellStatus = DesktopShellStatus.Ready;
            StatusText = "Desktop shell / local MVVM boundary";
        }
        catch
        {
            StudioRootPath = string.Empty;
            StudioUri = new Uri("about:blank");
            ShellStatus = DesktopShellStatus.MissingStudioBuild;
            StatusText = "Studio UI build missing";
        }
    }

    public string ProductName { get; }

    public string WindowTitle { get; }

    public Uri StudioUri { get; }

    public string StudioRootPath { get; }

    public DesktopShellStatus ShellStatus { get; }

    public string StatusText { get; }

    public ICommand MinimizeWindowCommand { get; }

    public ICommand ToggleWindowStateCommand { get; }

    public ICommand CloseWindowCommand { get; }

    public bool IsWindowMaximized
    {
        get => isWindowMaximized;
        set
        {
            if (isWindowMaximized == value)
            {
                return;
            }

            isWindowMaximized = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MaximizeRestoreLabel));
            OnPropertyChanged(nameof(MaximizeRestoreToolTip));
        }
    }

    public string MaximizeRestoreLabel => IsWindowMaximized ? "][" : "[]";

    public string MaximizeRestoreToolTip => IsWindowMaximized ? "Restore" : "Maximize";

    private static bool IsWindowParameter(object? parameter)
    {
        return parameter is Window;
    }

    private static void ExecuteWindowCommand(object? parameter, Action<Window> execute)
    {
        if (parameter is Window window)
        {
            execute(window);
        }
    }
}
