using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class FamilyTypeCandidate
    {
        public string FamilyName { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public double FirstDimensionM { get; set; }
        public double SecondDimensionM { get; set; }
        public bool FirstWritable { get; set; }
        public bool SecondWritable { get; set; }
        public FamilySymbol? Symbol { get; set; }
    }

    public sealed class FamilyTypeRealization
    {
        public FamilySymbol? Symbol { get; set; }
        public double FirstDimensionM { get; set; }
        public double SecondDimensionM { get; set; }
        public double MatchScore { get; set; }
        public string Mode { get; set; } = "deferred";
        public string? FailureCode { get; set; }
        public string? FailureReason { get; set; }
        public bool IsReady => Symbol != null;
    }

    public sealed class RevitFamilyTypeRealizationService
    {
        public FamilyTypeRealization Analyze(
            Document document,
            BuiltInCategory category,
            FamilyMatchDecision decision,
            string firstParameterName,
            string secondParameterName,
            double existingToleranceM)
        {
            (double first, double second) = TargetDimensions(decision);
            List<FamilyTypeCandidate> candidates = Collect(
                document,
                category,
                firstParameterName,
                secondParameterName);
            candidates = PreferFamily(
                candidates,
                decision.PreferredFamilyNameContains);
            if (decision.MaximumAllowedHeightM.HasValue &&
                second > decision.MaximumAllowedHeightM.Value + 1e-9)
            {
                return Failure(
                    "target_exceeds_maximum_allowed_height",
                    "The requested family height exceeds the structural head-clearance constraint.");
            }
            List<FamilyTypeCandidate> reusableCandidates = candidates
                .Where(item => WithinMaximumHeight(item, decision.MaximumAllowedHeightM))
                .ToList();
            FamilyTypeCandidate? generated = reusableCandidates.FirstOrDefault(
                item =>
                    item.TypeName.Equals(
                        decision.GeneratedTypeName,
                        StringComparison.OrdinalIgnoreCase) &&
                    Within(
                        item,
                        first,
                        second,
                        decision.VerificationToleranceM ?? 0.005));
            if (generated != null)
            {
                return Describe(generated, first, second, "reuse_generated");
            }
            if (candidates.Any(
                item => item.TypeName.Equals(
                    decision.GeneratedTypeName,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return Failure(
                    "generated_type_name_conflict",
                    "A generated type with the requested name exists but has different dimensions.");
            }
            FamilyTypeCandidate? nearest = SelectNearest(
                reusableCandidates,
                first,
                second);
            if (nearest != null && Within(nearest, first, second, existingToleranceM))
            {
                return Describe(nearest, first, second, "matched_existing");
            }
            if (nearest != null)
            {
                if (nearest.FirstWritable && nearest.SecondWritable)
                {
                    return Describe(nearest, first, second, "duplicate_required");
                }
                return Failure(
                    "dimension_parameters_read_only",
                    "The nearest loaded family type cannot be resized.");
            }
            if (decision.MaximumAllowedHeightM.HasValue)
            {
                FamilyTypeCandidate? resizeSource = SelectNearest(
                    candidates.Where(
                        item => item.FirstWritable && item.SecondWritable),
                    first,
                    second);
                if (resizeSource != null)
                {
                    return DescribeResizeSource(resizeSource, first, second);
                }
                return Failure(
                    "no_compatible_family_type_within_height_constraint",
                    "No loaded family type can satisfy the structural head-clearance constraint.");
            }
            return Failure(
                "no_compatible_family_type",
                "No loaded family type exposes readable rectangular dimensions.");
        }

        public FamilyTypeRealization Realize(
            Document document,
            BuiltInCategory category,
            FamilyMatchDecision decision,
            string firstParameterName,
            string secondParameterName,
            double existingToleranceM)
        {
            FamilyTypeRealization analysis = Analyze(
                document,
                category,
                decision,
                firstParameterName,
                secondParameterName,
                existingToleranceM);
            if (!analysis.IsReady ||
                !string.Equals(
                    analysis.Mode,
                    "duplicate_required",
                    StringComparison.Ordinal))
            {
                ApplyDecision(decision, analysis);
                return analysis;
            }

            FamilySymbol source = analysis.Symbol!;
            string generatedName = decision.GeneratedTypeName
                ?? throw new InvalidOperationException(
                    "Generated family type name is required.");
            FamilySymbol duplicate = (FamilySymbol)source.Duplicate(generatedName);
            Parameter firstParameter = duplicate.LookupParameter(firstParameterName)
                ?? throw new InvalidOperationException(
                    $"Duplicated type has no '{firstParameterName}' parameter.");
            Parameter secondParameter = duplicate.LookupParameter(secondParameterName)
                ?? throw new InvalidOperationException(
                    $"Duplicated type has no '{secondParameterName}' parameter.");
            if (firstParameter.IsReadOnly || secondParameter.IsReadOnly)
            {
                throw new InvalidOperationException(
                    "Duplicated type dimension parameters are read-only.");
            }
            (double first, double second) = TargetDimensions(decision);
            if (!firstParameter.Set(RevitProjectionService.ToFeet(first)) ||
                !secondParameter.Set(RevitProjectionService.ToFeet(second)))
            {
                throw new InvalidOperationException(
                    "Revit rejected one or more duplicated type dimensions.");
            }
            document.Regenerate();
            double actualFirst = ReadDimensionM(duplicate, firstParameterName)
                ?? throw new InvalidOperationException(
                    "Duplicated type first dimension could not be verified.");
            double actualSecond = ReadDimensionM(duplicate, secondParameterName)
                ?? throw new InvalidOperationException(
                    "Duplicated type second dimension could not be verified.");
            double verification = decision.VerificationToleranceM ?? 0.005;
            if (Math.Abs(actualFirst - first) > verification ||
                Math.Abs(actualSecond - second) > verification)
            {
                throw new InvalidOperationException(
                    "Duplicated type dimensions did not verify within tolerance.");
            }
            if (!WithinMaximumHeight(
                    actualSecond,
                    decision.MaximumAllowedHeightM))
            {
                throw new InvalidOperationException(
                    "Duplicated family type exceeds the structural head-clearance constraint.");
            }
            var realized = new FamilyTypeRealization
            {
                Symbol = duplicate,
                FirstDimensionM = actualFirst,
                SecondDimensionM = actualSecond,
                MatchScore =
                    Math.Abs(actualFirst - first) +
                    Math.Abs(actualSecond - second),
                Mode = "duplicated_resized"
            };
            ApplyDecision(decision, realized);
            return realized;
        }

        public static FamilyTypeCandidate? SelectNearest(
            IEnumerable<FamilyTypeCandidate> candidates,
            double firstTargetM,
            double secondTargetM)
        {
            return candidates
                .OrderBy(
                    item =>
                        Math.Abs(item.FirstDimensionM - firstTargetM) +
                        Math.Abs(item.SecondDimensionM - secondTargetM))
                .ThenBy(item => item.FamilyName, StringComparer.Ordinal)
                .ThenBy(item => item.TypeName, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        public static FamilyTypeCandidate? SelectNearestWithinMaximumHeight(
            IEnumerable<FamilyTypeCandidate> candidates,
            double firstTargetM,
            double secondTargetM,
            double? maximumHeightM)
        {
            return SelectNearest(
                candidates.Where(item => WithinMaximumHeight(item, maximumHeightM)),
                firstTargetM,
                secondTargetM);
        }

        public static bool WithinMaximumHeight(
            double heightM,
            double? maximumHeightM) =>
            !maximumHeightM.HasValue ||
            heightM <= maximumHeightM.Value + 1e-9;

        public static List<FamilyTypeCandidate> PreferFamily(
            IEnumerable<FamilyTypeCandidate> candidates,
            string? familyNameContains)
        {
            List<FamilyTypeCandidate> all = candidates.ToList();
            if (string.IsNullOrWhiteSpace(familyNameContains))
            {
                return all;
            }
            List<FamilyTypeCandidate> preferred = all
                .Where(
                    item =>
                        item.FamilyName.IndexOf(
                            familyNameContains,
                            StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            return preferred.Count > 0 ? preferred : all;
        }

        public static string GeneratedTypeName(
            string category,
            double firstDimensionM,
            double secondDimensionM)
        {
            return
                $"ScanToBIM_{category}_" +
                $"{Math.Round(firstDimensionM * 1000):0}x" +
                $"{Math.Round(secondDimensionM * 1000):0}mm";
        }

        public static void ApplyDecision(
            FamilyMatchDecision decision,
            FamilyTypeRealization realization)
        {
            decision.Realization = realization.Mode;
            decision.Status = realization.IsReady ? "ready" : "deferred";
            decision.FailureCode = realization.FailureCode;
            decision.FailureReason = realization.FailureReason;
            if (!realization.IsReady)
            {
                return;
            }
            decision.SelectedFamily = realization.Symbol!.FamilyName;
            decision.SelectedType = realization.Symbol.Name;
            decision.SelectedWidthM = realization.FirstDimensionM;
            decision.SelectedHeightM = realization.SecondDimensionM;
            decision.ActualDimensionsM = new List<double>
            {
                realization.FirstDimensionM,
                realization.SecondDimensionM
            };
            decision.MatchScore = realization.MatchScore;
        }

        private static List<FamilyTypeCandidate> Collect(
            Document document,
            BuiltInCategory category,
            string firstParameterName,
            string secondParameterName)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(category)
                .Cast<FamilySymbol>()
                .Select(
                    symbol =>
                    {
                        Parameter? first = symbol.LookupParameter(firstParameterName);
                        Parameter? second = symbol.LookupParameter(secondParameterName);
                        double? firstM = ReadDimensionM(
                            symbol,
                            firstParameterName);
                        double? secondM = ReadDimensionM(
                            symbol,
                            secondParameterName);
                        if (!firstM.HasValue || !secondM.HasValue)
                        {
                            return null;
                        }
                        return new FamilyTypeCandidate
                        {
                            FamilyName = symbol.FamilyName,
                            TypeName = symbol.Name,
                            FirstDimensionM = firstM.Value,
                            SecondDimensionM = secondM.Value,
                            FirstWritable = first != null && !first.IsReadOnly,
                            SecondWritable = second != null && !second.IsReadOnly,
                            Symbol = symbol
                        };
                    })
                .Where(item => item != null)
                .Cast<FamilyTypeCandidate>()
                .ToList();
        }

        private static FamilyTypeRealization Describe(
            FamilyTypeCandidate candidate,
            double first,
            double second,
            string mode)
        {
            return new FamilyTypeRealization
            {
                Symbol = candidate.Symbol,
                FirstDimensionM = candidate.FirstDimensionM,
                SecondDimensionM = candidate.SecondDimensionM,
                MatchScore =
                    Math.Abs(candidate.FirstDimensionM - first) +
                    Math.Abs(candidate.SecondDimensionM - second),
                Mode = mode
            };
        }

        private static FamilyTypeRealization DescribeResizeSource(
            FamilyTypeCandidate source,
            double first,
            double second)
        {
            return new FamilyTypeRealization
            {
                Symbol = source.Symbol,
                FirstDimensionM = first,
                SecondDimensionM = second,
                MatchScore = 0.0,
                Mode = "duplicate_required"
            };
        }

        private static FamilyTypeRealization Failure(
            string code,
            string reason)
        {
            return new FamilyTypeRealization
            {
                FailureCode = code,
                FailureReason = reason
            };
        }

        private static bool Within(
            FamilyTypeCandidate candidate,
            double first,
            double second,
            double tolerance)
        {
            return
                Math.Abs(candidate.FirstDimensionM - first) <= tolerance &&
                Math.Abs(candidate.SecondDimensionM - second) <= tolerance;
        }

        private static bool WithinMaximumHeight(
            FamilyTypeCandidate candidate,
            double? maximumHeightM) =>
            WithinMaximumHeight(candidate.SecondDimensionM, maximumHeightM);

        private static (double First, double Second) TargetDimensions(
            FamilyMatchDecision decision)
        {
            if (decision.RoundedTargetDimensionsM.Count == 2)
            {
                return (
                    decision.RoundedTargetDimensionsM[0],
                    decision.RoundedTargetDimensionsM[1]);
            }
            if (decision.EstimatedWidthM.HasValue &&
                decision.EstimatedHeightM.HasValue)
            {
                return (
                    decision.EstimatedWidthM.Value,
                    decision.EstimatedHeightM.Value);
            }
            throw new InvalidOperationException(
                "Family realization requires two target dimensions.");
        }

        private static double? ReadDimensionM(
            FamilySymbol symbol,
            string parameterName)
        {
            Parameter? parameter = symbol.LookupParameter(parameterName);
            if (parameter == null ||
                parameter.StorageType != StorageType.Double ||
                parameter.AsDouble() <= 0)
            {
                return null;
            }
            return RevitProjectionService.ToMeters(parameter.AsDouble());
        }
    }
}
