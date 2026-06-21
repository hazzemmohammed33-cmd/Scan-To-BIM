using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public static class RevitExecutionReferenceValidator
    {
        public static IReadOnlyList<string> Validate(
            Document document,
            AiRevitActionPlan plan,
            IEnumerable<string> levels)
        {
            HashSet<string> availableLevels = levels.ToHashSet(
                StringComparer.OrdinalIgnoreCase);
            return ValidateCore(
                plan,
                availableLevels,
                action => RevitTypeResolutionService.CanResolveRequestedType(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action));
        }

        public static IReadOnlyList<string> Validate(
            AiRevitActionPlan plan,
            IEnumerable<string> levels,
            IEnumerable<string> wallTypes,
            IEnumerable<string> floorTypes,
            IEnumerable<string> ceilingTypes)
        {
            HashSet<string> availableLevels = levels.ToHashSet(
                StringComparer.OrdinalIgnoreCase);
            HashSet<string> availableWallTypes = wallTypes.ToHashSet(
                StringComparer.OrdinalIgnoreCase);
            HashSet<string> availableFloorTypes = floorTypes.ToHashSet(
                StringComparer.OrdinalIgnoreCase);
            HashSet<string> availableCeilingTypes = ceilingTypes.ToHashSet(
                StringComparer.OrdinalIgnoreCase);
            return ValidateCore(
                plan,
                availableLevels,
                action => IsAvailableByAction(
                    action,
                    availableWallTypes,
                    availableFloorTypes,
                    availableCeilingTypes));
        }

        private static IReadOnlyList<string> ValidateCore(
            AiRevitActionPlan plan,
            HashSet<string> availableLevels,
            Func<AiRevitAction, bool> typeExists)
        {
            var errors = new List<string>();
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
                if (string.IsNullOrWhiteSpace(typeName) ||
                    !typeExists(action))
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

        private static bool IsAvailableByAction(
            AiRevitAction action,
            HashSet<string> wallTypes,
            HashSet<string> floorTypes,
            HashSet<string> ceilingTypes)
        {
            string? typeName = action.Parameters.Revit.TargetType;
            return action.Action switch
            {
                "create_wall" => CanUseFallback(typeName, wallTypes),
                "create_floor" => CanUseFallback(typeName, floorTypes),
                "create_ceiling" => CanUseFallback(typeName, ceilingTypes),
                _ => false
            };
        }

        private static bool CanUseFallback(
            string? requestedName,
            HashSet<string> availableTypes) =>
            !string.IsNullOrWhiteSpace(requestedName) &&
            availableTypes.Count > 0;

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
