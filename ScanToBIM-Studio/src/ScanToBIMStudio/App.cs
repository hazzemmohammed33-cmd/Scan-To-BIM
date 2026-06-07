using System.Reflection;
using Autodesk.Revit.UI;

namespace ScanToBIMStudio;

public sealed class App : IExternalApplication
{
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

            var loadPlan = new PushButtonData(
                "LoadAiRevitPlan",
                "Load and\nPreview",
                assemblyPath,
                "ScanToBIMStudio.Commands.LoadAiPlanCommand")
            {
                ToolTip = "Load a saved AI Revit action plan and show a read-only preview."
            };
            panel.AddItem(loadPlan);

            var createPlan = new PushButtonData(
                "CreateFromAiRevitPlan",
                "Confirm and\nCreate",
                assemblyPath,
                "ScanToBIMStudio.Commands.CreateFromAiPlanCommand")
            {
                ToolTip = "Confirm and create all native elements atomically from the loaded plan."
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
        return Result.Succeeded;
    }
}

