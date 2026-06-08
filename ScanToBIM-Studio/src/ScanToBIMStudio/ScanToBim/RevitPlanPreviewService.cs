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
        public int OpeningCount { get; set; }
        public int HostedFamilyCount { get; set; }
        public int DoorCount { get; set; }
        public int WindowCount { get; set; }
        public int ColumnCount { get; set; }
        public int BeamCount { get; set; }
        public int GeneratedTypeCount { get; set; }
        public int ConsolidationCount { get; set; }
        public int DeferredCount { get; set; }
        public int FallbackOpeningCount { get; set; }
        public int PendingApprovalCount { get; set; }
        public int InferredCount { get; set; }
        public int ExtendedCount { get; set; }
        public bool RoomBlocked { get; set; }
        public string CoordinateStatus { get; set; } = string.Empty;
        public List<string> Warnings { get; } = new List<string>();
        public List<string> FamilyDecisions { get; } = new List<string>();

        public string ToDisplayText(string messageToUser)
        {
            return
                $"{messageToUser}\n\n" +
                $"Ready to create:\n" +
                $"- Walls: {WallCount}\n" +
                $"- Floors: {FloorCount}\n" +
                $"- Ceilings: {CeilingCount}\n" +
                $"- Doors: {DoorCount}\n" +
                $"- Windows: {WindowCount}\n" +
                $"- Columns: {ColumnCount}\n" +
                $"- Beams: {BeamCount}\n" +
                $"- Matched hosted families: {HostedFamilyCount}\n" +
                $"- Generated/reused types: {GeneratedTypeCount}\n" +
                $"- Approved fallback openings: {FallbackOpeningCount}\n" +
                $"- Consolidations: {ConsolidationCount}\n" +
                $"- Deferred optional items: {DeferredCount}\n" +
                $"- Pending approvals: {PendingApprovalCount}\n" +
                $"- Review groups: {ReviewCount}\n" +
                $"- Ignored actions: {IgnoreCount}\n" +
                $"- Rejected actions: {RejectedCount}\n" +
                $"- Coordinates: {CoordinateStatus}\n\n" +
                $"- Room blocked: {(RoomBlocked ? "yes" : "no")}\n\n" +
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
                OpeningCount = plan.Actions.Count(item => item.Action == "create_wall_opening"),
                DoorCount = plan.Actions.Count(
                    item =>
                        item.Action == "create_wall_opening" &&
                        string.Equals(
                            item.Parameters.Opening.Kind,
                            "door",
                            StringComparison.OrdinalIgnoreCase)),
                WindowCount = plan.Actions.Count(
                    item =>
                        item.Action == "create_wall_opening" &&
                        string.Equals(
                            item.Parameters.Opening.Kind,
                            "window",
                            StringComparison.OrdinalIgnoreCase)),
                ColumnCount = plan.Actions.Count(
                    item => item.Action == "create_column"),
                BeamCount = plan.Actions.Count(
                    item => item.Action == "create_beam"),
                GeneratedTypeCount = plan.Actions.Count(
                    item =>
                        !string.IsNullOrWhiteSpace(
                            item.Parameters.FamilyMatch.GeneratedTypeName)),
                ConsolidationCount = plan.Consolidations.Count,
                DeferredCount = plan.Actions.Count(
                    item => string.Equals(
                        item.Parameters.ExecutionState,
                        "review_required",
                        StringComparison.OrdinalIgnoreCase)),
                HostedFamilyCount = plan.Actions.Count(
                    item =>
                        item.Action == "place_hosted_family" &&
                        string.Equals(
                            item.Parameters.FamilyMatch.Status,
                            "matched",
                            StringComparison.OrdinalIgnoreCase)),
                FallbackOpeningCount = plan.Actions.Count(
                    item =>
                        item.Action == "create_wall_opening" &&
                        item.Parameters.Fallback.AllowRawOpening &&
                        item.Parameters.Fallback.RawOpeningApproved),
                PendingApprovalCount = plan.Actions.Count(
                    item => item.Parameters.Approval.Required &&
                            string.Equals(
                                item.Parameters.Approval.State,
                                "pending",
                                StringComparison.OrdinalIgnoreCase)),
                InferredCount = plan.Actions.Count(
                    item => string.Equals(
                        item.Parameters.Provenance,
                        "inferred",
                        StringComparison.OrdinalIgnoreCase)),
                ExtendedCount = plan.Actions.Count(
                    item => string.Equals(
                        item.Parameters.Provenance,
                        "extended",
                        StringComparison.OrdinalIgnoreCase)),
                ReviewCount = plan.Actions.Count(
                    item => item.Action == "review" ||
                            item.Action == "merge_wall_fragments") +
                    plan.Diagnostics.Count +
                    plan.ReviewItems.Count(
                        item => !item.Approval.Required),
                IgnoreCount = plan.Actions.Count(item => item.Action == "ignore"),
                CoordinateStatus = FormatCoordinateStatus(plan.CoordinateStatus)
            };
            if (plan.Actions.Any(item => item.Action == "merge_wall_fragments"))
            {
                preview.Warnings.Add(
                    "Merge suggestions are advisory and are not executable in v1.");
            }
            if (plan.IsNormalizedRoomShell)
            {
                foreach (AiRevitAction family in plan.Actions.Where(
                    item => item.Action == "place_hosted_family"))
                {
                    FamilyMatchDecision match = family.Parameters.FamilyMatch;
                    string estimate =
                        $"{match.EstimatedWidthM:0.###} x {match.EstimatedHeightM:0.###} m";
                    string selected = string.IsNullOrWhiteSpace(match.SelectedType)
                        ? "no suitable loaded type"
                        : $"{match.SelectedFamily} / {match.SelectedType} " +
                          $"({match.SelectedWidthM:0.###} x {match.SelectedHeightM:0.###} m, " +
                          $"score {match.MatchScore:0.###})";
                    preview.FamilyDecisions.Add(
                        $"{family.Parameters.FamilyCategory}: sources " +
                        $"{string.Join(", ", family.SourceIds)}; host " +
                        $"{family.Parameters.HostKey}; estimated {estimate}; selected {selected}.");
                }
                foreach (IGrouping<string, TopologyReviewItem> group in
                    plan.ReviewItems
                        .Where(item => !string.IsNullOrWhiteSpace(item.Reason))
                        .GroupBy(item => item.Reason, StringComparer.Ordinal))
                {
                    preview.Warnings.Add(
                        $"{group.Count()} review-only item(s): {group.Key}");
                }
                preview.RoomBlocked = plan.Actions.Any(
                    item => item.Action == "create_wall" &&
                            item.Parameters.RequiredForClosure &&
                            item.Parameters.Approval.Required &&
                            !RoomShellApprovalService.IsApproved(
                                item.Parameters.Approval));
                if (preview.RoomBlocked)
                {
                    preview.Warnings.Add(
                        "The room cannot execute until every required inferred wall is approved.");
                }
                int disabledFallbacks = plan.Actions.Count(
                    item =>
                        item.Action == "create_wall_opening" &&
                        !(item.Parameters.Fallback.AllowRawOpening &&
                          item.Parameters.Fallback.RawOpeningApproved));
                if (disabledFallbacks > 0)
                {
                    preview.Warnings.Add(
                        $"{disabledFallbacks} raw opening fallback(s) are disabled; unmatched families remain review-only.");
                }
            }
            return preview;
        }

        private static string FormatCoordinateStatus(CoordinateStatus status)
        {
            string source = !string.IsNullOrWhiteSpace(status.Status)
                ? status.Status!
                : string.IsNullOrWhiteSpace(status.Source)
                    ? "unspecified"
                    : status.Source!;
            return status.AllowLocalPlacementForDemo
                ? source + " (local demo placement allowed)"
                : source;
        }
    }
}

