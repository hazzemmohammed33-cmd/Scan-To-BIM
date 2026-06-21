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
            string action,
            double? requestedThicknessM = null)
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
                action,
                requestedThicknessM);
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
            if (!string.IsNullOrWhiteSpace(requestedName) &&
                FindCompatibleSource(available, document, action) != null)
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
            string action,
            double? requestedThicknessM)
            where T : ElementType
        {
            T? source = FindCompatibleSource(available, document, action);
            if (source == null || string.IsNullOrWhiteSpace(requestedName))
            {
                return null;
            }
            T? duplicate = source.Duplicate(requestedName!.Trim()) as T;
            if (duplicate == null)
            {
                return null;
            }

            double? thicknessM = PositiveThickness(requestedThicknessM);
            if (!thicknessM.HasValue)
            {
                double? thicknessMm = ExtractMetricThicknessMm(requestedName);
                thicknessM = thicknessMm.HasValue
                    ? thicknessMm.Value / 1000.0
                    : null;
            }
            if (thicknessM.HasValue)
            {
                ResizeHostType(duplicate, thicknessM.Value);
            }
            return duplicate;
        }

        private static T? FindCompatibleSource<T>(
            IEnumerable<T> available,
            Document document,
            string action)
            where T : ElementType
        {
            List<T> candidates = available.ToList();
            ElementId defaultId =
                document.GetDefaultElementTypeId(GetElementTypeGroup(action));
            T? defaultType = document.GetElement(defaultId) as T;
            if (defaultType != null && IsCompatible(defaultType, action))
            {
                return defaultType;
            }

            T? generic = candidates.FirstOrDefault(
                item =>
                    IsCompatible(item, action) &&
                    item.Name.IndexOf(
                        "generic",
                        StringComparison.OrdinalIgnoreCase) >= 0);
            if (generic != null)
            {
                return generic;
            }
            return candidates.FirstOrDefault(item => IsCompatible(item, action));
        }

        private static bool IsCompatible(ElementType type, string action)
        {
            return action switch
            {
                "create_wall" => type is WallType wall &&
                    wall.Kind == WallKind.Basic,
                "create_floor" => type is FloorType,
                "create_ceiling" => type is CeilingType,
                _ => false
            };
        }

        private static void ResizeHostType(
            ElementType type,
            double requestedThicknessM)
        {
            if (!(type is HostObjAttributes hostType))
            {
                return;
            }
            CompoundStructure? structure = hostType.GetCompoundStructure();
            if (structure == null)
            {
                return;
            }

            IList<CompoundStructureLayer> layers = structure.GetLayers();
            int adjustableIndex = layers
                .Select((layer, index) => new { layer, index })
                .Where(item =>
                    item.layer.Function != MaterialFunctionAssignment.Membrane)
                .OrderByDescending(item => item.layer.Width)
                .Select(item => item.index)
                .DefaultIfEmpty(-1)
                .First();
            if (adjustableIndex < 0)
            {
                return;
            }

            double targetFeet = RevitProjectionService.ToFeet(requestedThicknessM);
            double fixedWidth = layers
                .Where((_, index) => index != adjustableIndex)
                .Sum(layer => layer.Width);
            double adjustableWidth = targetFeet - fixedWidth;
            if (adjustableWidth <= 1e-9)
            {
                throw new InvalidOperationException(
                    $"Requested thickness {requestedThicknessM:0.###} m is smaller than the fixed layers in generic type '{type.Name}'.");
            }
            structure.SetLayerWidth(adjustableIndex, adjustableWidth);
            hostType.SetCompoundStructure(structure);
        }

        private static double? PositiveThickness(double? value)
        {
            return value.HasValue &&
                   value.Value > 0 &&
                   !double.IsNaN(value.Value) &&
                   !double.IsInfinity(value.Value)
                ? value
                : null;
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
