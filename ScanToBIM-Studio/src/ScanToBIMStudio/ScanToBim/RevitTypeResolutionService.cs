using Autodesk.Revit.DB;
using System.Globalization;
using System.Text.RegularExpressions;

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

            T? duplicated = TryDuplicateMissingRequestedType(
                document,
                available,
                requestedName,
                action);
            if (duplicated != null)
            {
                return duplicated;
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

        public static bool CanResolveRequestedType(
            Document document,
            string? requestedName,
            string action)
        {
            return action switch
            {
                "create_wall" => CanResolve<WallType>(
                    document,
                    requestedName,
                    action),
                "create_floor" => CanResolve<FloorType>(
                    document,
                    requestedName,
                    action),
                "create_ceiling" => CanResolve<CeilingType>(
                    document,
                    requestedName,
                    action),
                _ => false
            };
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

        private static bool CanResolve<T>(
            Document document,
            string? requestedName,
            string action)
            where T : ElementType
        {
            List<T> available = new FilteredElementCollector(document)
                .OfClass(typeof(T))
                .Cast<T>()
                .ToList();
            if (available.Any(
                item => item.Name.Equals(
                    requestedName,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            if (TryFindDuplicateSourceFloorType(
                available.OfType<FloorType>(),
                requestedName,
                action) != null)
            {
                return true;
            }
            if (!RevitTypeAliasPolicy.IsDefaultAlias(action, requestedName))
            {
                return false;
            }
            ElementId defaultId =
                document.GetDefaultElementTypeId(GetElementTypeGroup(action));
            if (document.GetElement(defaultId) is T)
            {
                return true;
            }
            return action == "create_wall"
                ? available.Any(
                    item => item is WallType wall &&
                            wall.Kind == WallKind.Basic)
                : available.Any();
        }

        private static T? TryDuplicateMissingRequestedType<T>(
            Document document,
            List<T> available,
            string? requestedName,
            string action)
            where T : ElementType
        {
            FloorType? source = TryFindDuplicateSourceFloorType(
                available.OfType<FloorType>(),
                requestedName,
                action);
            if (source == null || string.IsNullOrWhiteSpace(requestedName))
            {
                return null;
            }
            ElementType duplicate = (ElementType)source.Duplicate(requestedName);
            return duplicate as T;
        }

        private static FloorType? TryFindDuplicateSourceFloorType(
            IEnumerable<FloorType> available,
            string? requestedName,
            string action)
        {
            if (!string.Equals(
                    action,
                    "create_floor",
                    StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(requestedName))
            {
                return null;
            }

            double? requestedThicknessMm = ExtractMetricThicknessMm(requestedName);
            if (requestedThicknessMm == null)
            {
                return null;
            }

            List<FloorType> matches = available
                .Where(item =>
                {
                    double? existingThicknessMm =
                        ExtractMetricThicknessMm(item.Name);
                    return existingThicknessMm != null &&
                        Math.Abs(
                            existingThicknessMm.Value -
                            requestedThicknessMm.Value) <= 1e-6;
                })
                .ToList();
            if (matches.Count == 0)
            {
                return null;
            }

            FloorType? concrete = matches.FirstOrDefault(
                item => item.Name.IndexOf(
                    "concrete",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            if (concrete != null)
            {
                return concrete;
            }
            return matches.Count == 1 ? matches[0] : null;
        }

        private static double? ExtractMetricThicknessMm(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }
            Match match = Regex.Match(
                name,
                @"(\d+(?:\.\d+)?)\s*mm\b",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                return null;
            }
            if (!double.TryParse(
                    match.Groups[1].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double millimeters))
            {
                return null;
            }
            return millimeters > 0 ? millimeters : null;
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
