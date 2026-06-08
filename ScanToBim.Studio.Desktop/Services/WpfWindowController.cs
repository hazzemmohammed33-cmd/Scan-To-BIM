using System.Diagnostics;
using System.Windows;

namespace ScanToBim.Studio.Desktop.Services;

public sealed class WpfWindowController : IWindowController
{
    public void Minimize(Window window)
    {
        window.WindowState = WindowState.Minimized;
    }

    public void ToggleMaximize(Window window)
    {
        window.WindowState = window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    public void OpenExternal(Uri uri)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = uri.ToString(),
            UseShellExecute = true
        });
    }

    public void Close(Window window)
    {
        window.Close();
    }
}
