using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.Commands;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitActionPlanExecutionOptions
    {
        public bool RequireUserConfirmation { get; set; } = true;

        public bool ShowDialogs { get; set; } = true;

        public bool UseLowestAvailableLevel { get; set; }
    }

    public sealed class RevitActionPlanExecutionService
    {
        public Result ExecuteLoadedSession(Document document, ref string message)
        {
            return ExecuteLoadedSession(
                document,
                ref message,
                new RevitActionPlanExecutionOptions());
        }

        public Result ExecuteLoadedSession(
            Document document,
            ref string message,
            RevitActionPlanExecutionOptions options)
        {
            return CreateFromAiPlanCommand.ExecuteLoadedSession(
                document,
                ref message,
                options);
        }

        public static string ApplyLowestAvailableLevel(
            Document document,
            AiRevitActionPlan plan)
        {
            Level? level = new FilteredElementCollector(document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(item => item.Elevation)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (level == null)
            {
                throw new InvalidOperationException(
                    "No Revit levels were found in the active document.");
            }

            foreach (AiRevitAction action in plan.Actions)
            {
                if (UsesLevel(action))
                {
                    action.Parameters.Revit.Level = level.Name;
                }
            }
            return level.Name;
        }

        private static bool UsesLevel(AiRevitAction action) =>
            action.Action == "create_wall" ||
            action.Action == "create_floor" ||
            action.Action == "create_ceiling" ||
            action.Action == "create_column" ||
            action.Action == "create_beam" ||
            action.Action == "place_hosted_family";
    }
}
