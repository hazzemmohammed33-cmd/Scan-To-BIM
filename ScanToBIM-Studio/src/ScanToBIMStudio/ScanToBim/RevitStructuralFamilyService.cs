using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class StructuralFamilyPlacement
    {
        public FamilyInstance? Instance { get; set; }
        public FamilyTypeRealization? Realization { get; set; }
        public string? DeferredReason { get; set; }
        public bool Created => Instance != null;
    }

    public sealed class RevitStructuralFamilyService
    {
        private readonly RevitFamilyTypeRealizationService _types =
            new RevitFamilyTypeRealizationService();
        private readonly RevitProjectionService _projection =
            new RevitProjectionService();

        public StructuralFamilyPlacement TryCreate(
            Document document,
            Level level,
            AiRevitAction action,
            CoordinateStatus coordinates)
        {
            BuiltInCategory category = action.Action == "create_beam"
                ? BuiltInCategory.OST_StructuralFraming
                : ResolveColumnCategory(
                    document,
                    action.Parameters.FamilyMatch.PreferredFamilyNameContains);
            (string firstParameter, string secondParameter) =
                ResolveSectionParameters(document, category);
            FamilyTypeRealization realization;
            try
            {
                realization = _types.Realize(
                    document,
                    category,
                    action.Parameters.FamilyMatch,
                    firstParameter,
                    secondParameter,
                    existingToleranceM: 0.05);
            }
            catch (Exception ex)
            {
                return new StructuralFamilyPlacement
                {
                    DeferredReason = ex.Message
                };
            }
            if (!realization.IsReady)
            {
                return new StructuralFamilyPlacement
                {
                    Realization = realization,
                    DeferredReason = realization.FailureReason
                };
            }
            FamilySymbol symbol = realization.Symbol!;
            if (!symbol.IsActive)
            {
                symbol.Activate();
                document.Regenerate();
            }
            FamilyInstance instance = action.Action == "create_beam"
                ? document.Create.NewFamilyInstance(
                    _projection.ProjectBeam(action, coordinates),
                    symbol,
                    level,
                    StructuralType.Beam)
                : CreateColumn(
                    document,
                    level,
                    symbol,
                    action,
                    coordinates,
                    category);
            return new StructuralFamilyPlacement
            {
                Instance = instance,
                Realization = realization
            };
        }

        public FamilyTypeRealization Analyze(
            Document document,
            AiRevitAction action)
        {
            BuiltInCategory category = action.Action == "create_beam"
                ? BuiltInCategory.OST_StructuralFraming
                : ResolveColumnCategory(
                    document,
                    action.Parameters.FamilyMatch.PreferredFamilyNameContains);
            (string firstParameter, string secondParameter) =
                ResolveSectionParameters(document, category);
            return _types.Analyze(
                document,
                category,
                action.Parameters.FamilyMatch,
                firstParameter,
                secondParameter,
                existingToleranceM: 0.05);
        }

        private FamilyInstance CreateColumn(
            Document document,
            Level level,
            FamilySymbol symbol,
            AiRevitAction action,
            CoordinateStatus coordinates,
            BuiltInCategory category)
        {
            RevitGeometry geometry = action.Parameters.Geometry;
            FamilyInstance instance = document.Create.NewFamilyInstance(
                _projection.ProjectPoint(geometry.Center, coordinates),
                symbol,
                level,
                category == BuiltInCategory.OST_Columns
                    ? StructuralType.NonStructural
                    : StructuralType.Column);
            double baseElevation = geometry.BaseElevationM
                ?? throw new InvalidOperationException(
                    "Column base elevation is required.");
            double topElevation = geometry.TopElevationM
                ?? throw new InvalidOperationException(
                    "Column top elevation is required.");
            SetParameter(
                instance.get_Parameter(
                    BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM),
                RevitProjectionService.ToFeet(baseElevation) - level.Elevation,
                "column base offset");
            Parameter? topLevel = instance.get_Parameter(
                BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
            if (topLevel != null && !topLevel.IsReadOnly)
            {
                topLevel.Set(level.Id);
            }
            SetParameter(
                instance.get_Parameter(
                    BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM),
                RevitProjectionService.ToFeet(topElevation) - level.Elevation,
                "column top offset");
            return instance;
        }

        private static void SetParameter(
            Parameter? parameter,
            double value,
            string description)
        {
            if (parameter == null || parameter.IsReadOnly || !parameter.Set(value))
            {
                throw new InvalidOperationException(
                    $"Revit could not set {description}.");
            }
        }

        private static BuiltInCategory ResolveColumnCategory(
            Document document,
            string? preferredFamily)
        {
            List<FamilySymbol> architectural = new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_Columns)
                .Cast<FamilySymbol>()
                .ToList();
            bool hasPreferredArchitectural = architectural.Any(
                symbol =>
                    string.IsNullOrWhiteSpace(preferredFamily) ||
                    symbol.FamilyName.IndexOf(
                        preferredFamily,
                        StringComparison.OrdinalIgnoreCase) >= 0);
            if (hasPreferredArchitectural || architectural.Count > 0)
            {
                return BuiltInCategory.OST_Columns;
            }
            bool hasStructural = new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .Any();
            return hasStructural
                ? BuiltInCategory.OST_StructuralColumns
                : BuiltInCategory.OST_Columns;
        }

        private static (string First, string Second) ResolveSectionParameters(
            Document document,
            BuiltInCategory category)
        {
            List<FamilySymbol> symbols = new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(category)
                .Cast<FamilySymbol>()
                .ToList();
            string[][] pairs =
            {
                new[] { "Width", "Depth" },
                new[] { "b", "h" },
                new[] { "Width", "Height" }
            };
            foreach (string[] pair in pairs)
            {
                if (symbols.Any(
                    symbol =>
                        symbol.LookupParameter(pair[0]) != null &&
                        symbol.LookupParameter(pair[1]) != null))
                {
                    return (pair[0], pair[1]);
                }
            }
            return ("Width", "Depth");
        }
    }
}
