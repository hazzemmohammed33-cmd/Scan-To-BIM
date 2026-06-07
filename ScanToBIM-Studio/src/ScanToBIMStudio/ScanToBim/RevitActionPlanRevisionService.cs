using System.Text.Json;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class ActionRevision
    {
        public string ActionId { get; set; } = string.Empty;
        public string? Level { get; set; }
        public string? TargetType { get; set; }
        public double? WallThicknessM { get; set; }
        public string? Action { get; set; }
    }

    public sealed class RevitActionPlanRevisionService
    {
        private static readonly HashSet<string> AllowedActionCorrections =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "review",
                "ignore"
            };

        public AiRevitActionPlan Revise(
            AiRevitActionPlan original,
            IReadOnlyCollection<ActionRevision> revisions)
        {
            string json = JsonSerializer.Serialize(original, AiRevitActionPlan.JsonOptions);
            AiRevitActionPlan revised =
                JsonSerializer.Deserialize<AiRevitActionPlan>(
                    json,
                    AiRevitActionPlan.JsonOptions)
                ?? throw new InvalidOperationException("Could not clone action plan.");

            foreach (ActionRevision revision in revisions)
            {
                AiRevitAction action = revised.Actions.SingleOrDefault(
                    item => item.ActionId == revision.ActionId)
                    ?? throw new InvalidOperationException(
                        $"Action '{revision.ActionId}' was not found.");
                if (!string.IsNullOrWhiteSpace(revision.Level))
                {
                    action.Parameters.Revit.Level = revision.Level;
                }
                if (!string.IsNullOrWhiteSpace(revision.TargetType))
                {
                    action.Parameters.Revit.TargetType = revision.TargetType;
                }
                if (revision.WallThicknessM.HasValue)
                {
                    if (action.Action != "create_wall" || revision.WallThicknessM <= 0)
                    {
                        throw new InvalidOperationException(
                            "Wall thickness can only update create_wall actions.");
                    }
                    action.Parameters.Geometry.ThicknessM = revision.WallThicknessM;
                }
                string? correctedAction = revision.Action;
                if (!string.IsNullOrWhiteSpace(correctedAction))
                {
                    if (!AllowedActionCorrections.Contains(correctedAction!))
                    {
                        throw new InvalidOperationException(
                            "Only review or ignore action corrections are allowed.");
                    }
                    action.Action = correctedAction!;
                    action.Parameters = new AiRevitParameters();
                }
            }

            ActionPlanValidationResult validation =
                new RevitActionPlanValidator().Validate(revised);
            if (!validation.IsValid)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, validation.Errors));
            }
            return revised;
        }

        public string SaveRevised(
            AiRevitActionPlan original,
            IReadOnlyCollection<ActionRevision> revisions,
            string outputPath)
        {
            AiRevitActionPlan revised = Revise(original, revisions);
            revised.Save(outputPath);
            return outputPath;
        }
    }
}

