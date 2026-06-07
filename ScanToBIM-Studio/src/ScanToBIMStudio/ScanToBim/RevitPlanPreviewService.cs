namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitPlanPreview
    {
        public int WallCount { get; set; }
        public int FloorCount { get; set; }
        public int CeilingCount { get; set; }
        public int ReviewCount { get; set; }
        public int IgnoreCount { get; set; }
        public int RejectedCount { get; set; }
        public string CoordinateStatus { get; set; } = string.Empty;
        public List<string> Warnings { get; } = new List<string>();

        public string ToDisplayText(string messageToUser)
        {
            string warningText = Warnings.Count == 0
                ? "None"
                : string.Join(Environment.NewLine, Warnings.Select(item => "- " + item));
            return
                $"{messageToUser}\n\n" +
                $"Ready to create:\n" +
                $"- Walls: {WallCount}\n" +
                $"- Floors: {FloorCount}\n" +
                $"- Ceilings: {CeilingCount}\n" +
                $"- Review groups: {ReviewCount}\n" +
                $"- Ignored actions: {IgnoreCount}\n" +
                $"- Rejected actions: {RejectedCount}\n" +
                $"- Coordinates: {CoordinateStatus}\n\n" +
                $"Warnings:\n{warningText}\n\n" +
                "This preview is read-only.";
        }
    }

    public sealed class RevitPlanPreviewService
    {
        public RevitPlanPreview Build(AiRevitActionPlan plan)
        {
            var preview = new RevitPlanPreview
            {
                WallCount = plan.Actions.Count(item => item.Action == "create_wall"),
                FloorCount = plan.Actions.Count(item => item.Action == "create_floor"),
                CeilingCount = plan.Actions.Count(item => item.Action == "create_ceiling"),
                ReviewCount = plan.Actions.Count(
                    item => item.Action == "review" ||
                            item.Action == "merge_wall_fragments"),
                IgnoreCount = plan.Actions.Count(item => item.Action == "ignore"),
                CoordinateStatus = FormatCoordinateStatus(plan.CoordinateStatus)
            };
            if (plan.Actions.Any(item => item.Action == "merge_wall_fragments"))
            {
                preview.Warnings.Add(
                    "Merge suggestions are advisory and are not executable in v1.");
            }
            return preview;
        }

        private static string FormatCoordinateStatus(CoordinateStatus status)
        {
            string source = string.IsNullOrWhiteSpace(status.Source)
                ? "unspecified"
                : status.Source!;
            return status.AllowLocalPlacementForDemo
                ? source + " (local demo placement allowed)"
                : source;
        }
    }
}

