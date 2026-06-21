using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class HostedFamilyPlacement
    {
        public FamilyInstance? Instance { get; set; }
        public string? DeferredReason { get; set; }
        public FamilySymbol? Symbol { get; set; }
        public bool Created => Instance != null;
    }

    public sealed class HostedFamilyMatch
    {
        public FamilySymbol? Symbol { get; set; }
        public double WidthM { get; set; }
        public double HeightM { get; set; }
        public double Score { get; set; }
        public bool IsMatch => Symbol != null;
    }

    public sealed class RevitHostedFamilyService
    {
        private readonly RevitFamilyTypeRealizationService _types =
            new RevitFamilyTypeRealizationService();

        public HostedFamilyPlacement TryCreate(
            Document document,
            Wall host,
            Level level,
            AiRevitAction familyAction,
            AiRevitAction openingAction,
            CoordinateStatus? coordinates = null)
        {
            PrepareDecision(familyAction, openingAction);
            BuiltInCategory category = Category(familyAction);
            (string firstParameter, string secondParameter) =
                ResolveDimensionParameters(document, category);
            FamilyTypeRealization realization = _types.Realize(
                document,
                category,
                familyAction.Parameters.FamilyMatch,
                firstParameter,
                secondParameter,
                ExistingTolerance(category));
            if (!realization.IsReady)
            {
                return new HostedFamilyPlacement
                {
                    DeferredReason = realization.FailureReason ??
                    "No compatible loaded family symbol matched the approved opening."
                };
            }
            if (!RevitFamilyTypeRealizationService.WithinMaximumHeight(
                    realization.SecondDimensionM,
                    familyAction.Parameters.FamilyMatch.MaximumAllowedHeightM))
            {
                return new HostedFamilyPlacement
                {
                    DeferredReason =
                        "Resolved hosted family exceeds the architectural head-clearance constraint."
                };
            }
            FamilySymbol symbol = realization.Symbol!;
            familyAction.Parameters.ExecutionState = "ready";
            if (!symbol.IsActive)
            {
                symbol.Activate();
                document.Regenerate();
            }
            (XYZ first, XYZ second) =
                RevitOpeningCreationService.GetCorners(
                    openingAction,
                    coordinates);
            XYZ location = new XYZ(
                (first.X + second.X) / 2.0,
                (first.Y + second.Y) / 2.0,
                level.Elevation);
            FamilyInstance instance = document.Create.NewFamilyInstance(
                location,
                symbol,
                host,
                level,
                StructuralType.NonStructural);
            if (string.Equals(
                openingAction.Parameters.Opening.Kind,
                "window",
                StringComparison.OrdinalIgnoreCase))
            {
                Parameter? sill = instance.get_Parameter(
                    BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);
                double sillM =
                    openingAction.Parameters.Opening.BaseOrSillM ?? 0.0;
                if (sill != null && !sill.IsReadOnly)
                {
                    sill.Set(RevitProjectionService.ToFeet(sillM));
                }
            }
            return new HostedFamilyPlacement
            {
                Instance = instance,
                Symbol = symbol
            };
        }

        public static HostedFamilyMatch ResolveMatch(
            Document document,
            AiRevitAction familyAction,
            AiRevitAction openingAction)
        {
            BuiltInCategory category = string.Equals(
                familyAction.Parameters.FamilyCategory,
                "Windows",
                StringComparison.OrdinalIgnoreCase)
                ? BuiltInCategory.OST_Windows
                : BuiltInCategory.OST_Doors;
            IEnumerable<FamilySymbol> symbols = new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(category)
                .Cast<FamilySymbol>();
            string? familyName = familyAction.Parameters.RequestedFamily;
            string? typeName = familyAction.Parameters.RequestedType;
            if (!string.IsNullOrWhiteSpace(familyName))
            {
                symbols = symbols.Where(
                    item => item.FamilyName.Equals(
                        familyName,
                        StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(typeName))
            {
                symbols = symbols.Where(
                    item => item.Name.Equals(
                        typeName,
                        StringComparison.OrdinalIgnoreCase));
            }
            double estimatedWidth =
                openingAction.Parameters.Opening.WidthM ?? 0.0;
            double estimatedHeight =
                openingAction.Parameters.Opening.HeightM ?? 0.0;
            bool isWindow = category == BuiltInCategory.OST_Windows;
            double widthTolerance = isWindow ? 0.05 : 0.025;
            double heightTolerance = isWindow ? 0.05 : 0.025;
            HostedFamilyMatch? best = symbols
                .Select(symbol =>
                {
                    double? width = ReadDimensionM(
                        symbol,
                        "Width",
                        "Rough Width");
                    double? height = ReadDimensionM(
                        symbol,
                        "Height",
                        "Rough Height");
                    if (!width.HasValue || !height.HasValue)
                    {
                        return null;
                    }
                    return new HostedFamilyMatch
                    {
                        Symbol = symbol,
                        WidthM = width.Value,
                        HeightM = height.Value,
                        Score =
                            Math.Abs(estimatedWidth - width.Value) +
                            Math.Abs(estimatedHeight - height.Value)
                    };
                })
                .Where(item =>
                    item != null &&
                    Math.Abs(estimatedWidth - item.WidthM) <= widthTolerance &&
                    Math.Abs(estimatedHeight - item.HeightM) <= heightTolerance)
                .OrderBy(item => item!.Score)
                .ThenBy(item => item!.Symbol!.FamilyName, StringComparer.Ordinal)
                .ThenBy(item => item!.Symbol!.Name, StringComparer.Ordinal)
                .FirstOrDefault();
            return best ?? new HostedFamilyMatch();
        }

        public FamilyTypeRealization Analyze(
            Document document,
            AiRevitAction familyAction,
            AiRevitAction openingAction)
        {
            PrepareDecision(familyAction, openingAction);
            BuiltInCategory category = Category(familyAction);
            (string firstParameter, string secondParameter) =
                ResolveDimensionParameters(document, category);
            FamilyTypeRealization result = _types.Analyze(
                document,
                category,
                familyAction.Parameters.FamilyMatch,
                firstParameter,
                secondParameter,
                ExistingTolerance(category));
            RevitFamilyTypeRealizationService.ApplyDecision(
                familyAction.Parameters.FamilyMatch,
                result);
            familyAction.Parameters.ExecutionState = result.IsReady
                ? "ready"
                : result.Mode == "duplicate_required"
                    ? "ready"
                    : "review_required";
            return result;
        }

        public static void ApplyMatch(
            AiRevitAction familyAction,
            HostedFamilyMatch match)
        {
            FamilyMatchDecision decision = familyAction.Parameters.FamilyMatch;
            if (!match.IsMatch)
            {
                decision.Status = "review_required_no_suitable_type";
                familyAction.Parameters.ExecutionState = "review_required";
                return;
            }
            decision.SelectedFamily = match.Symbol!.FamilyName;
            decision.SelectedType = match.Symbol.Name;
            decision.SelectedWidthM = match.WidthM;
            decision.SelectedHeightM = match.HeightM;
            decision.MatchScore = match.Score;
            decision.Status = "matched";
            familyAction.Parameters.RequestedFamily = match.Symbol.FamilyName;
            familyAction.Parameters.RequestedType = match.Symbol.Name;
            familyAction.Parameters.ExecutionState = "ready";
        }

        private static double? ReadDimensionM(
            FamilySymbol symbol,
            params string[] parameterNames)
        {
            foreach (string name in parameterNames)
            {
                Parameter? parameter = symbol.LookupParameter(name);
                if (parameter != null &&
                    parameter.StorageType == StorageType.Double &&
                    parameter.AsDouble() > 0)
                {
                    return RevitProjectionService.ToMeters(parameter.AsDouble());
                }
            }
            return null;
        }

        private static void PrepareDecision(
            AiRevitAction familyAction,
            AiRevitAction openingAction)
        {
            FamilyMatchDecision decision = familyAction.Parameters.FamilyMatch;
            OpeningGeometry opening = openingAction.Parameters.Opening;
            bool hasExplicitTarget =
                decision.RoundedTargetDimensionsM.Count >= 2 &&
                IsPositiveFinite(decision.RoundedTargetDimensionsM[0]) &&
                IsPositiveFinite(decision.RoundedTargetDimensionsM[1]);
            double width = hasExplicitTarget
                ? decision.RoundedTargetDimensionsM[0]
                : opening.RoundedWidthM ??
                    opening.WidthM ??
                    decision.EstimatedWidthM ??
                    0;
            double height = hasExplicitTarget
                ? decision.RoundedTargetDimensionsM[1]
                : opening.RoundedHeightM ??
                    opening.HeightM ??
                    decision.EstimatedHeightM ??
                    0;
            decision.EstimatedWidthM =
                opening.EstimatedWidthM ?? opening.WidthM;
            decision.EstimatedHeightM =
                opening.EstimatedHeightM ?? opening.HeightM;
            decision.EstimatedSillM =
                opening.EstimatedSillM ?? opening.BaseOrSillM;
            if (!hasExplicitTarget)
            {
                decision.RoundedTargetDimensionsM = new List<double>
                {
                    width,
                    height
                };
            }
            string category = string.Equals(
                opening.Kind,
                "window",
                StringComparison.OrdinalIgnoreCase)
                ? "Window"
                : "Door";
            bool constrainedHeight =
                decision.MaximumAllowedHeightM.HasValue &&
                height > decision.MaximumAllowedHeightM.Value;
            if (constrainedHeight)
            {
                height = decision.MaximumAllowedHeightM!.Value;
                decision.RoundedTargetDimensionsM = new List<double>
                {
                    width,
                    height
                };
            }
            if (constrainedHeight || string.IsNullOrWhiteSpace(decision.GeneratedTypeName))
            {
                decision.GeneratedTypeName =
                RevitFamilyTypeRealizationService.GeneratedTypeName(
                    category,
                    width,
                    height);
            }
            decision.VerificationToleranceM ??= 0.005;
        }

        private static bool IsPositiveFinite(double value) =>
            value > 0 &&
            !double.IsNaN(value) &&
            !double.IsInfinity(value);

        private static BuiltInCategory Category(AiRevitAction familyAction)
        {
            return string.Equals(
                familyAction.Parameters.FamilyCategory,
                "Windows",
                StringComparison.OrdinalIgnoreCase)
                ? BuiltInCategory.OST_Windows
                : BuiltInCategory.OST_Doors;
        }

        private static double ExistingTolerance(BuiltInCategory category) =>
            category == BuiltInCategory.OST_Windows ? 0.05 : 0.025;

        private static (string First, string Second) ResolveDimensionParameters(
            Document document,
            BuiltInCategory category)
        {
            IEnumerable<FamilySymbol> symbols =
                new FilteredElementCollector(document)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(category)
                    .Cast<FamilySymbol>();
            if (symbols.Any(
                symbol =>
                    symbol.LookupParameter("Width") != null &&
                    symbol.LookupParameter("Height") != null))
            {
                return ("Width", "Height");
            }
            return ("Rough Width", "Rough Height");
        }
    }
}
