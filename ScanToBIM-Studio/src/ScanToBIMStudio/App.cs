using System.Reflection;
using System.Windows.Interop;
using Autodesk.Revit.UI;
using ScanToBIMStudio.Services;
using ScanToBIMStudio.Views;

namespace ScanToBIMStudio;

public sealed class App : IExternalApplication
{
    private static readonly StudioWindowManager StudioWindows = new();

    public static void OpenStudioWindow(UIApplication application)
    {
        StudioWindows.ShowOrFocus(
            () =>
            {
                var window = new ScanToBimStudioWindow();
                var helper = new WindowInteropHelper(window);
                helper.Owner = application.MainWindowHandle;
                return window;
            });
    }

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            const string tabName = "ScanToBIM Studio";
            try
            {
                application.CreateRibbonTab(tabName);
            }
            catch (ArgumentException)
            {
                // The tab may already exist when another Studio module is loaded.
            }

            RibbonPanel panel = application.CreateRibbonPanel(tabName, "AI Reconstruction");
            string assemblyPath = Assembly.GetExecutingAssembly().Location;

            var openStudio = new PushButtonData(
                "OpenScanToBimStudio",
                "Scan-to-BIM\nStudio",
                assemblyPath,
                "ScanToBIMStudio.Commands.OpenScanToBimStudioCommand")
            {
                ToolTip = "Open the integrated modeless Scan-to-BIM Studio."
            };
            panel.AddItem(openStudio);

            var loadPlan = new PushButtonData(
                "LoadAiRevitPlan",
                "Load and\nReview",
                assemblyPath,
                "ScanToBIMStudio.Commands.LoadAiPlanCommand")
            {
                ToolTip = "Load a saved action plan; normalized shells open per-item topology review."
            };
            panel.AddItem(loadPlan);

            var createPlan = new PushButtonData(
                "CreateFromAiRevitPlan",
                "Create\nApproved",
                assemblyPath,
                "ScanToBIMStudio.Commands.CreateFromAiPlanCommand")
            {
                ToolTip = "Create the approved room shell atomically, including exclusive opening realization."
            };
            panel.AddItem(createPlan);
        }
        catch (Exception ex)
        {
            TaskDialog.Show("ScanToBIM Studio", "Startup failed: " + ex.Message);
            return Result.Failed;
        }

        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        StudioWindows.Close();
        return Result.Succeeded;
    }
}
