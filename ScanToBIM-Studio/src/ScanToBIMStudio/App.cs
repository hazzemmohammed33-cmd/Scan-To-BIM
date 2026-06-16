using System;
using System.Reflection;
using System.Windows.Interop;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using ScanToBIMStudio.Bridge;
using ScanToBIMStudio.Services;
using ScanToBIMStudio.Views;

namespace ScanToBIMStudio;

public sealed class App : IExternalApplication
{
    private static readonly StudioWindowManager StudioWindows = new();
    private static readonly DrawActionPlanRequestQueue DrawQueue = new();
    private static DrawActionPlanExternalEventHandler? DrawHandler;
    private static ExternalEvent? DrawExternalEvent;
    private static int? ActiveDocumentRuntimeId;

    public static void OpenStudioWindow(UIApplication application)
    {
        BindActiveDocument(application);
        if (DrawExternalEvent == null)
        {
            throw new InvalidOperationException("The Revit draw bridge is not initialized.");
        }

        StudioWindows.ShowOrFocus(
            () =>
            {
                StudioHostSettings settings = StudioHostSettings.Load();
                var router = new StudioHostMessageRouter(
                    settings,
                    DrawQueue,
                    DrawExternalEvent,
                    () => ActiveDocumentRuntimeId);
                var window = new ScanToBimStudioWindow(
                    settings,
                    router,
                    DrawHandler);
                var helper = new WindowInteropHelper(window);
                helper.Owner = application.MainWindowHandle;
                return window;
            });
    }

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            DrawHandler = new DrawActionPlanExternalEventHandler(DrawQueue);
            DrawExternalEvent = ExternalEvent.Create(DrawHandler);
            application.ViewActivated += OnViewActivated;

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

            var resolveQueue = new PushButtonData(
                "ResolveAndDrawQueue",
                "Resolve+Draw\nQueue",
                assemblyPath,
                "ScanToBIMStudio.Commands.ResolveAndDrawQueueCommand")
            {
                ToolTip = "Resolve the reviewed continuity draw queue and create canonical Revit elements."
            };
            panel.AddItem(resolveQueue);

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
        application.ViewActivated -= OnViewActivated;
        StudioWindows.Close();
        DrawQueue.Clear();
        DrawExternalEvent?.Dispose();
        DrawExternalEvent = null;
        DrawHandler = null;
        return Result.Succeeded;
    }

    private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
    {
        ActiveDocumentRuntimeId = e.CurrentActiveView?.Document?.GetHashCode();
        DrawQueue.Clear();
    }

    private static void BindActiveDocument(UIApplication application)
    {
        ActiveDocumentRuntimeId =
            application.ActiveUIDocument?.Document?.GetHashCode();
    }
}
