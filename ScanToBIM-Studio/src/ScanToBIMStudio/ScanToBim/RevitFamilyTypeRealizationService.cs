using Autodesk.Revit.DB;
using ScanToBIMStudio.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class FamilyTypeCandidate
    {
        public string FamilyName { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string FirstParameterName { get; set; } = string.Empty;
        public string SecondParameterName { get; set; } = string.Empty;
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
            List<FamilyTypeCandidate> candidates = Collect(
                document,
                category,
                firstParameterName,
                secondParameterName);
            if (ShouldLoadPreferredFamily(decision, candidates))
            {
                return LibraryLoadRequired(decision);
            }
            candidates = PreferConfiguredFamily(candidates, decision);
            return AnalyzeCandidates(candidates, decision, existingToleranceM);
        }

        public FamilyTypeRealization Realize(
            Document document,
            BuiltInCategory category,
            FamilyMatchDecision decision,
            string firstParameterName,
            string secondParameterName,
            double existingToleranceM)
        {
            List<FamilyTypeCandidate> candidates = Collect(
                document,
                category,
                firstParameterName,
                secondParameterName);
            if (ShouldLoadPreferredFamily(decision, candidates))
            {
                candidates = LoadPreferredFamilyCandidates(
                    document,
                    category,
                    decision,
                    firstParameterName,
                    secondParameterName);
            }
            candidates = PreferConfiguredFamily(candidates, decision);
            FamilyTypeRealization analysis = AnalyzeCandidates(
                candidates,
                decision,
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

            FamilyTypeCandidate source = new FamilyTypeCandidate
            {
                Symbol = analysis.Symbol,
                FirstParameterName = analysis.Symbol == null ? firstParameterName : string.Empty,
                SecondParameterName = analysis.Symbol == null ? secondParameterName : string.Empty,
            };
            source = candidates.FirstOrDefault(
                item => item.Symbol?.Id == analysis.Symbol?.Id)
                ?? source;

            FamilySymbol symbol = analysis.Symbol!;
            string generatedName = decision.GeneratedTypeName
                ?? throw new InvalidOperationException(
                    "Generated family type name is required.");
            FamilySymbol duplicate = (FamilySymbol)symbol.Duplicate(generatedName);
            string duplicateFirstName = string.IsNullOrWhiteSpace(source.FirstParameterName)
                ? firstParameterName
                : source.FirstParameterName;
            string duplicateSecondName = string.IsNullOrWhiteSpace(source.SecondParameterName)
                ? secondParameterName
                : source.SecondParameterName;
            Parameter firstParameter = duplicate.LookupParameter(duplicateFirstName)
                ?? throw new InvalidOperationException(
                    $"Duplicated type has no '{duplicateFirstName}' parameter.");
            Parameter secondParameter = duplicate.LookupParameter(duplicateSecondName)
                ?? throw new InvalidOperationException(
                    $"Duplicated type has no '{duplicateSecondName}' parameter.");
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
            double actualFirst = ReadDimensionM(duplicate, duplicateFirstName)
                ?? throw new InvalidOperationException(
                    "Duplicated type first dimension could not be verified.");
            double actualSecond = ReadDimensionM(duplicate, duplicateSecondName)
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
        private static FamilyTypeRealization AnalyzeCandidates(
            List<FamilyTypeCandidate> candidates,
            FamilyMatchDecision decision,
            double existingToleranceM)
        {
            (double first, double second) = TargetDimensions(decision);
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
            if (nearest == null)
            {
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
            if (Within(nearest, first, second, existingToleranceM))
            {
                return Describe(nearest, first, second, "matched_existing");
            }
            if (!nearest.FirstWritable || !nearest.SecondWritable)
            {
                return Failure(
                    "dimension_parameters_read_only",
                    "The nearest loaded family type cannot be resized.");
            }
            return Describe(nearest, first, second, "duplicate_required");
        }

        private static List<FamilyTypeCandidate> PreferConfiguredFamily(
            IEnumerable<FamilyTypeCandidate> candidates,
            FamilyMatchDecision decision)
        {
            List<FamilyTypeCandidate> all = candidates.ToList();
            string? preferredFamilyName = PreferredFamilyNameFromReference(
                decision.PreferredFamilyFilePath);
            if (!string.IsNullOrWhiteSpace(preferredFamilyName))
            {
                List<FamilyTypeCandidate> exact = all
                    .Where(
                        item => FamilyNamesMatch(
                            item.FamilyName,
                            preferredFamilyName!))
                    .ToList();
                if (exact.Count > 0)
                {
                    return exact;
                }
            }

            List<FamilyTypeCandidate> preferred = PreferFamily(
                all,
                decision.PreferredFamilyNameContains);
            return preferred.Count > 0 ? preferred : all;
        }

        private static bool ShouldLoadPreferredFamily(
            FamilyMatchDecision decision,
            IEnumerable<FamilyTypeCandidate> candidates)
        {
            string? resolvedPath = ResolvePreferredFamilyPath(decision.PreferredFamilyFilePath);
            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                return false;
            }
            string? preferredFamilyName = PreferredFamilyNameFromReference(resolvedPath);
            if (string.IsNullOrWhiteSpace(preferredFamilyName))
            {
                return false;
            }
            return !candidates.Any(
                item => item.FamilyName.Equals(
                    preferredFamilyName,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static List<FamilyTypeCandidate> LoadPreferredFamilyCandidates(
            Document document,
            BuiltInCategory category,
            FamilyMatchDecision decision,
            string firstParameterName,
            string secondParameterName)
        {
            string? resolvedPath = ResolvePreferredFamilyPath(decision.PreferredFamilyFilePath);
            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                throw new InvalidOperationException(
                    $"Preferred family '{decision.PreferredFamilyFilePath}' was not found in the configured library roots.");
            }

            Family loadedFamily;
            try
            {
                if (!document.LoadFamily(
                        resolvedPath,
                        new PreferredFamilyLoadOptions(),
                        out loadedFamily))
                {
                    throw new InvalidOperationException(
                        $"Revit could not load the preferred family from '{resolvedPath}'.");
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Could not load the preferred family from '{resolvedPath}': {ex.Message}",
                    ex);
            }
            document.Regenerate();
            return Collect(document, category, firstParameterName, secondParameterName);
        }

        private static string? ResolvePreferredFamilyPath(string? requestedPathOrName)
        {
            if (string.IsNullOrWhiteSpace(requestedPathOrName))
            {
                return null;
            }

            string requested = Environment.ExpandEnvironmentVariables(requestedPathOrName!.Trim());
            if (Path.IsPathRooted(requested) && File.Exists(requested))
            {
                return Path.GetFullPath(requested);
            }

            try
            {
                string localCandidate = Path.GetFullPath(requested);
                if (File.Exists(localCandidate))
                {
                    return localCandidate;
                }
            }
            catch
            {
            }

            string? fileName = Path.GetFileName(requested);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            foreach (string root in PreferredFamilySearchRoots())
            {
                string combined = Path.Combine(root, requested);
                if (File.Exists(combined))
                {
                    return Path.GetFullPath(combined);
                }

                foreach (string match in SafeEnumerateFiles(root, fileName))
                {
                    return match;
                }
            }

            return null;
        }

        private static IEnumerable<string> PreferredFamilySearchRoots()
        {
            var roots = new List<string>
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Libraries")
            };

            try
            {
                StudioHostSettings settings = StudioHostSettings.Load();
                roots.AddRange(settings.RevitContent.FamilySearchRoots);
            }
            catch
            {
            }

            string? envRoots = Environment.GetEnvironmentVariable("SCAN_TO_BIM_REVIT_FAMILY_ROOTS");
            if (!string.IsNullOrWhiteSpace(envRoots))
            {
                roots.AddRange(
                    envRoots
                        .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(item => item.Trim())
                        .Where(item => !string.IsNullOrWhiteSpace(item)));
            }

            return roots
                .Where(root => !string.IsNullOrWhiteSpace(root))
                .Select(root =>
                {
                    try
                    {
                        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(root));
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(root => !string.IsNullOrWhiteSpace(root) && Directory.Exists(root!))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }
        private static IEnumerable<string> SafeEnumerateFiles(string root, string fileName)
        {
            try
            {
                return Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories)
                    .Select(Path.GetFullPath)
                    .Take(1)
                    .ToList();
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        private static string? PreferredFamilyNameFromReference(string? pathOrName)
        {
            if (string.IsNullOrWhiteSpace(pathOrName))
            {
                return null;
            }
            return Path.GetFileNameWithoutExtension(pathOrName)?.Trim();
        }

        private static bool FamilyNamesMatch(
            string candidateFamilyName,
            string preferredFamilyName)
        {
            if (candidateFamilyName.Equals(
                    preferredFamilyName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return NormalizeFamilyName(candidateFamilyName).Equals(
                NormalizeFamilyName(preferredFamilyName),
                StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeFamilyName(string familyName)
        {
            return new string(
                familyName
                    .Where(char.IsLetterOrDigit)
                    .ToArray());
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
                .Select(symbol => TryCreateCandidate(symbol, firstParameterName, secondParameterName))
                .Where(item => item != null)
                .Cast<FamilyTypeCandidate>()
                .ToList();
        }

        private static FamilyTypeCandidate? TryCreateCandidate(
            FamilySymbol symbol,
            string preferredFirstParameter,
            string preferredSecondParameter)
        {
            foreach ((string firstName, string secondName) in SectionParameterPairs(
                preferredFirstParameter,
                preferredSecondParameter))
            {
                Parameter? first = symbol.LookupParameter(firstName);
                Parameter? second = symbol.LookupParameter(secondName);
                double? firstM = ReadDimensionM(symbol, firstName);
                double? secondM = ReadDimensionM(symbol, secondName);
                if (!firstM.HasValue || !secondM.HasValue)
                {
                    continue;
                }
                return new FamilyTypeCandidate
                {
                    FamilyName = symbol.FamilyName,
                    TypeName = symbol.Name,
                    FirstParameterName = firstName,
                    SecondParameterName = secondName,
                    FirstDimensionM = firstM.Value,
                    SecondDimensionM = secondM.Value,
                    FirstWritable = first != null && !first.IsReadOnly,
                    SecondWritable = second != null && !second.IsReadOnly,
                    Symbol = symbol
                };
            }
            return null;
        }

        private static IEnumerable<(string First, string Second)> SectionParameterPairs(
            string preferredFirstParameter,
            string preferredSecondParameter)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pairs = new List<(string First, string Second)>();

            void AddPair(string first, string second)
            {
                if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second))
                {
                    return;
                }
                string key = first + "\u0000" + second;
                if (seen.Add(key))
                {
                    pairs.Add((first, second));
                }
            }

            AddPair(preferredFirstParameter, preferredSecondParameter);
            AddPair("Width", "Depth");
            AddPair("b", "h");
            AddPair("Width", "Height");
            return pairs;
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

        private static FamilyTypeRealization LibraryLoadRequired(
            FamilyMatchDecision decision)
        {
            (double first, double second) = TargetDimensions(decision);
            return new FamilyTypeRealization
            {
                FirstDimensionM = first,
                SecondDimensionM = second,
                MatchScore = 0,
                Mode = "library_load_required",
                FailureCode = "preferred_family_load_pending",
                FailureReason =
                    $"Preferred family '{decision.PreferredFamilyFilePath}' will be searched and loaded during execution."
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

        private sealed class PreferredFamilyLoadOptions : IFamilyLoadOptions
        {
            public bool OnFamilyFound(
                bool familyInUse,
                out bool overwriteParameterValues)
            {
                overwriteParameterValues = false;
                return true;
            }

            public bool OnSharedFamilyFound(
                Family sharedFamily,
                bool familyInUse,
                out FamilySource source,
                out bool overwriteParameterValues)
            {
                source = FamilySource.Family;
                overwriteParameterValues = false;
                return true;
            }
        }
    }
}






