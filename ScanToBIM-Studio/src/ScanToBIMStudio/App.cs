using System;
using System.Reflection;
using System.Windows.Interop;
using System.Windows.Threading;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using ScanToBIMStudio.Bridge;
using ScanToBIMStudio.Ribbon;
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
    private static PushButton? OpenStudioRibbonButton;
    private static RibbonButtonAnimation? OpenStudioRibbonAnimation;
    private static DispatcherTimer? RibbonAnimationTimer;
    private static int RibbonAnimationFrameIndex;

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
                window.NotifyThemeChanged(ToThemeName(UIThemeManager.CurrentTheme));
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
            application.ThemeChanged += OnThemeChanged;

            const string tabName = "ScanToBIM Studio";
            try
            {
                application.CreateRibbonTab(tabName);
            }
            catch (ArgumentException)
            {
                // The tab may already exist when another Studio module is loaded.
            }

            RibbonPanel panel = application.CreateRibbonPanel(tabName, "Reality Modeling");
            string assemblyPath = Assembly.GetExecutingAssembly().Location;

            var openStudio = new PushButtonData(
                "OpenScanToBimStudio",
                "Scan-To-BIM\nStudio",
                assemblyPath,
                "ScanToBIMStudio.Commands.OpenScanToBimStudioCommand")
            {
                ToolTip = "Open the integrated modeless Scan-To-BIM Studio."
            };
            var openStudioButton = (PushButton)panel.AddItem(openStudio);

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

            OpenStudioRibbonButton = openStudioButton;
            RefreshRibbonAnimation(UIThemeManager.CurrentTheme);
            EnsureRibbonAnimationTimer();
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
        application.ThemeChanged -= OnThemeChanged;
        StudioWindows.Close();
        DrawQueue.Clear();
        DrawExternalEvent?.Dispose();
        DrawExternalEvent = null;
        DrawHandler = null;
        OpenStudioRibbonButton = null;
        OpenStudioRibbonAnimation = null;
        if (RibbonAnimationTimer != null)
        {
            RibbonAnimationTimer.Stop();
            RibbonAnimationTimer.Tick -= OnRibbonAnimationTick;
            RibbonAnimationTimer = null;
        }

        return Result.Succeeded;
    }

    private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
    {
        ActiveDocumentRuntimeId = e.CurrentActiveView?.Document?.GetHashCode();
        DrawQueue.Clear();
    }

    private static void OnThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        string themeName = ToThemeName(UIThemeManager.CurrentTheme);
        RefreshRibbonAnimation(UIThemeManager.CurrentTheme);
        StudioWindows.TryWithOpenWindow(window =>
        {
            if (window is ScanToBimStudioWindow studioWindow)
            {
                studioWindow.NotifyThemeChanged(themeName);
            }
        });
    }

    private static void BindActiveDocument(UIApplication application)
    {
        ActiveDocumentRuntimeId =
            application.ActiveUIDocument?.Document?.GetHashCode();
    }

    private static string ToThemeName(UITheme theme)
    {
        return theme == UITheme.Dark ? "dark" : "light";
    }

    private static void EnsureRibbonAnimationTimer()
    {
        if (RibbonAnimationTimer != null)
        {
            RibbonAnimationTimer.Start();
            return;
        }

        RibbonAnimationTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(280)
        };
        RibbonAnimationTimer.Tick += OnRibbonAnimationTick;
        RibbonAnimationTimer.Start();
    }

    private static void OnRibbonAnimationTick(object? sender, EventArgs e)
    {
        if (OpenStudioRibbonAnimation == null)
        {
            return;
        }

        RibbonAnimationFrameIndex =
            (RibbonAnimationFrameIndex + 1) % OpenStudioRibbonAnimation.FrameCount;
        ApplyRibbonAnimationFrame();
    }

    private static void RefreshRibbonAnimation(UITheme theme)
    {
        OpenStudioRibbonAnimation = RibbonIconFactory.CreateOpenStudioAnimation(theme);
        RibbonAnimationFrameIndex = 0;
        ApplyRibbonAnimationFrame();
    }

    private static void ApplyRibbonAnimationFrame()
    {
        if (OpenStudioRibbonButton == null || OpenStudioRibbonAnimation == null)
        {
            return;
        }

        OpenStudioRibbonButton.Image =
            OpenStudioRibbonAnimation.GetSmallFrame(RibbonAnimationFrameIndex);
        OpenStudioRibbonButton.LargeImage =
            OpenStudioRibbonAnimation.GetLargeFrame(RibbonAnimationFrameIndex);
    }
}
