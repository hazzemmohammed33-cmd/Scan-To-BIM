using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitExecutionPreflightService
    {
        public IReadOnlyList<string> Validate(Document document, AiRevitActionPlan plan)
        {
            ResolveHostedFamilyMatches(document, plan);
            ResolveStructuralFamilyMatches(document, plan);
            var levels = new FilteredElementCollector(document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .Select(item => item.Name);
            var wallTypes = CollectNames<WallType>(document);
            var floorTypes = CollectNames<FloorType>(document);
            var ceilingTypes = CollectNames<CeilingType>(document);
            var errors = RevitExecutionReferenceValidator.Validate(
                plan,
                levels,
                wallTypes,
                floorTypes,
                ceilingTypes).ToList();
            errors = errors.Concat(
                RevitTopologyReferenceValidator.Validate(plan)).ToList();
            if (plan.IsNormalizedRoomShell)
            {
                try
                {
                    RevitProjectionService.EffectiveMatrix(plan.CoordinateStatus);
                }
                catch (Exception ex)
                {
                    errors.Add("Coordinate preflight failed: " + ex.Message);
                }
                if (string.Equals(
                        plan.CoordinateStatus.Status,
                        "missing",
                        StringComparison.OrdinalIgnoreCase) &&
                    !plan.CoordinateStatus.AllowLocalPlacementForDemo)
                {
                    errors.Add(
                        "Coordinate preflight failed: local_to_project is missing.");
                }
            }
            return errors;
        }

        private static void ResolveHostedFamilyMatches(
            Document document,
            AiRevitActionPlan plan)
        {
            var service = new RevitHostedFamilyService();
            foreach (AiRevitAction familyAction in plan.Actions.Where(
                item => item.Action == "place_hosted_family"))
            {
                AiRevitAction? openingAction = plan.Actions.FirstOrDefault(
                    item =>
                        item.Action == "create_wall_opening" &&
                        item.ActionId == familyAction.Parameters.OpeningActionId);
                if (openingAction == null)
                {
                    continue;
                }
                service.Analyze(document, familyAction, openingAction);
            }
        }

        private static void ResolveStructuralFamilyMatches(
            Document document,
            AiRevitActionPlan plan)
        {
            var service = new RevitStructuralFamilyService();
            foreach (AiRevitAction action in plan.Actions.Where(
                item =>
                    item.Action == "create_column" ||
                    item.Action == "create_beam"))
            {
                FamilyTypeRealization realization =
                    service.Analyze(document, action);
                RevitFamilyTypeRealizationService.ApplyDecision(
                    action.Parameters.FamilyMatch,
                    realization);
                action.Parameters.ExecutionState =
                    realization.IsReady ? "ready" : "review_required";
            }
        }

        private static HashSet<string> CollectNames<T>(Document document)
            where T : ElementType
        {
            HashSet<string> names = new FilteredElementCollector(document)
                .OfClass(typeof(T))
                .Cast<T>()
                .Select(item => item.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            RevitTypeResolutionService.AddSupportedAlias<T>(names);
            return names;
        }
    }
}

