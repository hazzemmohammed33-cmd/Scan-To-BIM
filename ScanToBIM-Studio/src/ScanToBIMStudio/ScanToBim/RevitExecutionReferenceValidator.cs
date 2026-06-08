namespace ScanToBIMStudio.ScanToBim
{
    public static class RevitExecutionReferenceValidator
    {
        public static IReadOnlyList<string> Validate(
            AiRevitActionPlan plan,
            IEnumerable<string> levels,
            IEnumerable<string> wallTypes,
            IEnumerable<string> floorTypes,
            IEnumerable<string> ceilingTypes)
        {
            var errors = new List<string>();
            var availableLevels = levels.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var typesByAction = new Dictionary<string, HashSet<string>>
            {
                ["create_wall"] = wallTypes.ToHashSet(StringComparer.OrdinalIgnoreCase),
                ["create_floor"] = floorTypes.ToHashSet(StringComparer.OrdinalIgnoreCase),
                ["create_ceiling"] = ceilingTypes.ToHashSet(StringComparer.OrdinalIgnoreCase)
            };
            foreach (AiRevitAction action in plan.Actions.Where(IsCreateAction))
            {
                string prefix = string.IsNullOrWhiteSpace(action.ActionId)
                    ? action.Action
                    : action.ActionId;
                string? levelName = action.Parameters.Revit.Level;
                if (string.IsNullOrWhiteSpace(levelName) ||
                    !availableLevels.Contains(levelName!))
                {
                    errors.Add($"{prefix}: level '{levelName}' was not found.");
                }

                string? typeName = action.Parameters.Revit.TargetType;
                HashSet<string> availableTypes = typesByAction[action.Action];
                if (string.IsNullOrWhiteSpace(typeName) ||
                    !availableTypes.Contains(typeName!))
                {
                    errors.Add($"{prefix}: {action.Action} type '{typeName}' was not found.");
                }
            }
            foreach (AiRevitAction action in plan.Actions.Where(IsStructuralAction))
            {
                string prefix = string.IsNullOrWhiteSpace(action.ActionId)
                    ? action.Action
                    : action.ActionId;
                string? levelName = action.Parameters.Revit.Level;
                if (string.IsNullOrWhiteSpace(levelName) ||
                    !availableLevels.Contains(levelName!))
                {
                    errors.Add($"{prefix}: level '{levelName}' was not found.");
                }
            }
            return errors;
        }

        private static bool IsCreateAction(AiRevitAction action)
        {
            return action.Action == "create_wall" ||
                   action.Action == "create_floor" ||
                   action.Action == "create_ceiling";
        }

        private static bool IsStructuralAction(AiRevitAction action)
        {
            return action.Action == "create_column" ||
                   action.Action == "create_beam";
        }
    }
}

