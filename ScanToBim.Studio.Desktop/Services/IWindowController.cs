using System.Windows;

namespace ScanToBim.Studio.Desktop.Services;

public interface IWindowController
{
    void Minimize(Window window);

    void ToggleMaximize(Window window);

    void OpenExternal(Uri uri);

    void Close(Window window);
}
