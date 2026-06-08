using System.IO;

namespace ScanToBim.Studio.Desktop.Services;

public sealed class StudioUiLocator
{
    public const string VirtualHostName = "scan-to-bim-studio.local";

    public string ResolveStudioRootPath()
    {
        string packagedRoot = Path.Combine(AppContext.BaseDirectory, "StudioUi");
        string packagedIndex = Path.Combine(packagedRoot, "index.html");
        if (File.Exists(packagedIndex))
        {
            return packagedRoot;
        }

        string repoRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ScanToBim.Studio.Ui", "dist"));
        string repoIndex = Path.Combine(repoRoot, "index.html");

        if (File.Exists(repoIndex))
        {
            return repoRoot;
        }

        throw new FileNotFoundException(
            "ScanToBim.Studio.Ui/dist/index.html was not found. Run npm run build in ScanToBim.Studio.Ui first.",
            packagedIndex);
    }

    public Uri ResolveDesktopEntryUri()
    {
        return new Uri($"https://{VirtualHostName}/index.html?desktop=1#/workspace");
    }

    public Uri ResolveHelpUri()
    {
        string helpPath = Path.Combine(ResolveStudioRootPath(), "help", "index.html");
        if (File.Exists(helpPath))
        {
            return new Uri(helpPath);
        }

        throw new FileNotFoundException(
            "ScanToBim.Studio.Ui/dist/help/index.html was not found. Run npm run build in ScanToBim.Studio.Ui first.",
            helpPath);
    }
}
