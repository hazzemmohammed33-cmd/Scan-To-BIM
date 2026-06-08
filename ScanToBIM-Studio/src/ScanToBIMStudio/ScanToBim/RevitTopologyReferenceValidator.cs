namespace ScanToBIMStudio.ScanToBim
{
    public static class RevitTopologyReferenceValidator
    {
        public static IReadOnlyList<string> Validate(AiRevitActionPlan plan)
        {
            if (!plan.IsNormalizedRoomShell)
            {
                return Array.Empty<string>();
            }
            var errors = new List<string>();
            HashSet<string> hostKeys = plan.Actions
                .Where(item => item.Action == "create_wall")
                .Select(item => item.Parameters.HostKey ?? string.Empty)
                .Where(item => item.Length > 0)
                .ToHashSet(StringComparer.Ordinal);
            foreach (AiRevitAction action in plan.Actions)
            {
                if (action.Action == "create_wall_opening")
                {
                    if (!hostKeys.Contains(action.Parameters.HostKey ?? string.Empty))
                    {
                        errors.Add(
                            $"{action.ActionId}: opening host '{action.Parameters.HostKey}' was not found.");
                    }
                    try
                    {
                        ValidateCornerPoints(
                            action.Parameters.Opening.CornerPoints);
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{action.ActionId}: {ex.Message}");
                    }
                }
                if (action.Action == "place_hosted_family" &&
                    !plan.Actions.Any(
                        item => item.ActionId == action.Parameters.OpeningActionId &&
                                item.Action == "create_wall_opening"))
                {
                    errors.Add(
                        $"{action.ActionId}: dependent opening '{action.Parameters.OpeningActionId}' was not found.");
                }
            }
            return errors;
        }

        public static void ValidateCornerPoints(
            IReadOnlyList<List<double>> points)
        {
            if (points.Count != 2 ||
                points.Any(point => point.Count != 3) ||
                points.SelectMany(point => point).Any(
                    value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                throw new InvalidOperationException(
                    "Wall opening requires two finite XYZ corner points.");
            }
            if (points[0].SequenceEqual(points[1]))
            {
                throw new InvalidOperationException(
                    "Wall opening corner points must be distinct.");
            }
        }
    }
}
