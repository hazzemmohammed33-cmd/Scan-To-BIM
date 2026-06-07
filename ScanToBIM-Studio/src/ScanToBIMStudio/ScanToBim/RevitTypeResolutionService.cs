using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public static class RevitTypeResolutionService
    {
        public static T Resolve<T>(
            Document document,
            string? requestedName,
            string action)
            where T : ElementType
        {
            List<T> available = new FilteredElementCollector(document)
                .OfClass(typeof(T))
                .Cast<T>()
                .ToList();
            T? exact = available.FirstOrDefault(
                item => item.Name.Equals(
                    requestedName,
                    StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                return exact;
            }

            if (RevitTypeAliasPolicy.IsDefaultAlias(action, requestedName))
            {
                ElementId defaultId =
                    document.GetDefaultElementTypeId(GetElementTypeGroup(action));
                T? defaultType = document.GetElement(defaultId) as T;
                if (defaultType != null)
                {
                    return defaultType;
                }

                T? compatible = action == "create_wall"
                    ? available.FirstOrDefault(
                        item => item is WallType wall &&
                                wall.Kind == WallKind.Basic)
                    : available.FirstOrDefault();
                if (compatible != null)
                {
                    return compatible;
                }
            }

            string examples = string.Join(
                ", ",
                available.Select(item => item.Name).Take(5));
            throw new InvalidOperationException(
                $"{typeof(T).Name} '{requestedName}' was not found. " +
                $"Available examples: {examples}");
        }

        public static void AddSupportedAlias<T>(ISet<string> names)
            where T : ElementType
        {
            if (names.Count == 0)
            {
                return;
            }
            if (typeof(T) == typeof(WallType))
            {
                names.Add(RevitTypeAliasPolicy.BasicWall);
            }
            else if (typeof(T) == typeof(FloorType))
            {
                names.Add(RevitTypeAliasPolicy.GenericFloor);
            }
            else if (typeof(T) == typeof(CeilingType))
            {
                names.Add(RevitTypeAliasPolicy.GenericCeiling);
            }
        }

        private static ElementTypeGroup GetElementTypeGroup(string action)
        {
            return action switch
            {
                "create_wall" => ElementTypeGroup.WallType,
                "create_floor" => ElementTypeGroup.FloorType,
                "create_ceiling" => ElementTypeGroup.CeilingType,
                _ => throw new InvalidOperationException(
                    $"Action '{action}' has no Revit element type group.")
            };
        }
    }
}
