using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitExecutionPreflightService
    {
        public IReadOnlyList<string> Validate(Document document, AiRevitActionPlan plan)
        {
            var levels = new FilteredElementCollector(document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .Select(item => item.Name);
            var wallTypes = CollectNames<WallType>(document);
            var floorTypes = CollectNames<FloorType>(document);
            var ceilingTypes = CollectNames<CeilingType>(document);
            return RevitExecutionReferenceValidator.Validate(
                plan,
                levels,
                wallTypes,
                floorTypes,
                ceilingTypes);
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

