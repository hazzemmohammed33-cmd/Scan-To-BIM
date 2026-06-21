using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PointCloudEngine.Bim
{
    public sealed class RevitProjectContext
    {
        public string ProjectName { get; init; } = "Scan-to-BIM Demo";
        public string Units { get; init; } = "meters";
        public string TargetTool { get; init; } = "Revit";
        public IReadOnlyList<RevitLevelContext> Levels { get; init; } = new[]
        {
            new RevitLevelContext { Name = "Level 1", ElevationM = 0f }
        };
        public string DefaultLevel { get; init; } = "Level 1";
        public IReadOnlyDictionary<string, RevitCategoryRule> CategoryRules { get; init; } =
            DefaultCategoryRules();
        public RevitAiPolicy AiPolicy { get; init; } = new();
        public RevitCoordinateContext Coordinates { get; init; } = new();
        public RevitTopologyTolerances TopologyTolerances { get; init; } = new();
        public RevitContinuityTolerances ContinuityTolerances { get; init; } = new();
        public bool UsedDemoDefaults { get; init; }

        public static RevitProjectContext LoadOrDefault(string? filePath, string fallbackProjectName)
        {
            string? resolvedPath = ResolveExistingPath(filePath);
            if (resolvedPath == null)
            {
                return CreateDefault(fallbackProjectName, usedDemoDefaults: true);
            }

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };

            string json = File.ReadAllText(resolvedPath);
            RevitProjectContext? parsed = JsonSerializer.Deserialize<RevitProjectContext>(json, options);
            if (parsed == null)
            {
                throw new InvalidOperationException($"Project context is empty or invalid: {resolvedPath}");
            }

            return parsed.Normalize(fallbackProjectName, usedDemoDefaults: false);
        }

        private static string? ResolveExistingPath(string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return null;
            }

            if (Path.IsPathRooted(filePath))
            {
                return File.Exists(filePath) ? Path.GetFullPath(filePath) : null;
            }

            foreach (string root in CandidateRoots())
            {
                string candidate = Path.GetFullPath(Path.Combine(root, filePath));
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static IEnumerable<string> CandidateRoots()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    yield return directory.FullName;
                    directory = directory.Parent;
                }
            }
        }

        private static RevitProjectContext CreateDefault(string fallbackProjectName, bool usedDemoDefaults) =>
            new()
            {
                ProjectName = string.IsNullOrWhiteSpace(fallbackProjectName) ? "Scan-to-BIM Demo" : fallbackProjectName,
                UsedDemoDefaults = usedDemoDefaults
            };

        private RevitProjectContext Normalize(string fallbackProjectName, bool usedDemoDefaults)
        {
            IReadOnlyList<RevitLevelContext> levels = Levels.Count == 0
                ? new[] { new RevitLevelContext { Name = "Level 1", ElevationM = 0f } }
                : Levels;

            string defaultLevel = string.IsNullOrWhiteSpace(DefaultLevel)
                ? levels[0].Name
                : DefaultLevel;

            var rules = new Dictionary<string, RevitCategoryRule>(
                DefaultCategoryRules(),
                StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, RevitCategoryRule> entry in CategoryRules)
            {
                if (!string.IsNullOrWhiteSpace(entry.Key))
                {
                    rules[entry.Key] = entry.Value;
                }
            }

            return new RevitProjectContext
            {
                ProjectName = string.IsNullOrWhiteSpace(ProjectName) ? fallbackProjectName : ProjectName,
                Units = string.IsNullOrWhiteSpace(Units) ? "meters" : Units,
                TargetTool = string.IsNullOrWhiteSpace(TargetTool) ? "Revit" : TargetTool,
                Levels = levels,
                DefaultLevel = defaultLevel,
                CategoryRules = rules,
                AiPolicy = AiPolicy ?? new RevitAiPolicy(),
                Coordinates = Coordinates ?? new RevitCoordinateContext(),
                TopologyTolerances = (TopologyTolerances ?? new RevitTopologyTolerances()).Validate(),
                ContinuityTolerances = (ContinuityTolerances ?? new RevitContinuityTolerances()).Validate(),
                UsedDemoDefaults = usedDemoDefaults
            };
        }

        private static IReadOnlyDictionary<string, RevitCategoryRule> DefaultCategoryRules() =>
            new Dictionary<string, RevitCategoryRule>(StringComparer.OrdinalIgnoreCase)
            {
                ["Wall"] = new RevitCategoryRule
                {
                    Create = true,
                    MinHeightM = 1.8f,
                    MinLengthM = 0.8f,
                    MaxThicknessM = 0.4f,
                    DefaultRevitType = "Basic Wall",
                    DefaultThicknessM = 0.2f
                },
                ["Floor"] = new RevitCategoryRule
                {
                    Create = true,
                    MinAreaM2 = 2.0f,
                    DefaultRevitType = "Generic Floor"
                },
                ["Ceiling"] = new RevitCategoryRule
                {
                    Create = true,
                    MinAreaM2 = 2.0f,
                    DefaultRevitType = "Generic Ceiling"
                },
                ["Column"] = new RevitCategoryRule
                {
                    Create = true,
                    MinHeightM = 1.0f,
                    DefaultRevitType = "M_Rectangular Column"
                },
                ["Beam"] = new RevitCategoryRule
                {
                    Create = true,
                    MinLengthM = 0.5f,
                    DefaultRevitType = "Rectangular Beam"
                }
            };

        public RevitLevelContext ResolveDefaultLevel()
        {
            RevitLevelContext? level = Levels.FirstOrDefault(
                entry => entry.Name.Equals(DefaultLevel, StringComparison.OrdinalIgnoreCase));
            return level ?? Levels[0];
        }
    }

    public sealed class RevitLevelContext
    {
        public string Name { get; init; } = "Level 1";
        public float ElevationM { get; init; }
    }

    public sealed class RevitCategoryRule
    {
        public bool Create { get; init; } = true;
        public float? MinHeightM { get; init; }
        public float? MinLengthM { get; init; }
        public float? MaxThicknessM { get; init; }
        public float? MinAreaM2 { get; init; }
        public string DefaultRevitType { get; init; } = "Generic Model";
        public string? PreferredFamilyNameContains { get; init; }
        public string? PreferredFamilyFilePath { get; init; }
        public float? DefaultThicknessM { get; init; }
    }

    public sealed class RevitAiPolicy
    {
        public bool AllowMergeWallFragments { get; init; } = true;
        public bool AllowInferredGeometry { get; init; }
        public bool PreferReviewForAmbiguous { get; init; } = true;
        public bool AskBeforeDrawing { get; init; } = true;
    }

    public sealed class RevitCoordinateContext
    {
        public string CoordinateSystem { get; init; } = "local_survey_origin";
        public JsonElement LocalToProject { get; init; }
        public string Source { get; init; } = "project_transform_pending";
        public bool AllowLocalPlacementForDemo { get; init; }

        public bool TryGetLocalToProjectMatrix(out double[] matrix)
        {
            matrix = Array.Empty<double>();
            if (LocalToProject.ValueKind == JsonValueKind.Undefined ||
                LocalToProject.ValueKind == JsonValueKind.Null)
            {
                return false;
            }

            if (LocalToProject.ValueKind == JsonValueKind.String)
            {
                string? value = LocalToProject.GetString();
                if (string.Equals(value, "identity", StringComparison.OrdinalIgnoreCase))
                {
                    matrix = IdentityMatrix();
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(value))
                {
                    matrix = ParseMatrixText(value);
                    return true;
                }

                return false;
            }

            if (LocalToProject.ValueKind == JsonValueKind.Array)
            {
                var values = new List<double>();
                FlattenMatrixArray(LocalToProject, values);
                matrix = values.ToArray();
                return matrix.Length > 0;
            }

            return false;
        }

        public static double[] IdentityMatrix() =>
        [
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1
        ];

        private static void FlattenMatrixArray(JsonElement element, List<double> values)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Array)
                {
                    FlattenMatrixArray(item, values);
                    continue;
                }

                if (item.ValueKind != JsonValueKind.Number ||
                    !item.TryGetDouble(out double value) ||
                    !double.IsFinite(value))
                {
                    throw new InvalidOperationException(
                        "coordinates.local_to_project must contain finite numeric values.");
                }

                values.Add(value);
            }
        }

        private static double[] ParseMatrixText(string value)
        {
            string trimmed = value.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                JsonElement parsed = JsonSerializer.Deserialize<JsonElement>(trimmed);
                if (parsed.ValueKind != JsonValueKind.Array)
                {
                    throw new InvalidOperationException(
                        "coordinates.local_to_project matrix text must be a JSON array.");
                }

                var values = new List<double>();
                FlattenMatrixArray(parsed, values);
                return values.ToArray();
            }

            return Array.ConvertAll(
                trimmed.Split(
                    new[] { ',', ';', ' ' },
                    StringSplitOptions.RemoveEmptyEntries),
                token => double.Parse(
                    token,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    public sealed class RevitTopologyTolerances
    {
        public double ClosureM { get; init; } = 0.05;
        public double VerticalBoundM { get; init; } = 0.02;
        public double OrthogonalityDeg { get; init; } = 5.0;
        public double SideAssignmentM { get; init; } = 0.25;
        public double MinimumWallSpanM { get; init; } = 0.80;
        public double OpeningHostM { get; init; } = 0.35;
        public double OpeningCornerClearanceM { get; init; } = 0.15;
        public double OpeningOverlapM { get; init; } = 0.05;
        public bool DoorGapDetectionEnabled { get; init; } = true;
        public double DoorGapGridM { get; init; } = 0.05;
        public double DoorGapPlaneBandM { get; init; } = 0.12;
        public int DoorGapMinPointsPerCell { get; init; } = 1;
        public double DoorGapMinWidthM { get; init; } = 0.60;
        public double DoorGapMaxWidthM { get; init; } = 1.40;
        public double DoorGapMinHeightM { get; init; } = 1.80;
        public double DoorGapMaxHeightM { get; init; } = 2.40;
        public double DoorGapFloorBandM { get; init; } = 0.10;
        public double DoorGapJambProbeM { get; init; } = 0.20;
        public double DoorGapLintelProbeM { get; init; } = 0.20;
        public double DoorGapMaxInteriorOccupancyRatio { get; init; } = 0.20;
        public double DoorGapMinJambCoverageRatio { get; init; } = 0.45;
        public double DoorGapMinLintelCoverageRatio { get; init; } = 0.50;
        public double DoorGapLeafMatchM { get; init; } = 0.10;
        public double DoorGapDirectionalMinScore { get; init; } = 0.55;
        public double DoorGapDirectionalMinMargin { get; init; } = 0.08;
        public double DoorBeamHeadClearanceM { get; init; } = 0.015;
        public double DoorBeamPlanClearanceM { get; init; } = 0.10;
        public double ColumnGroupingDistanceM { get; init; } = 0.10;
        public double ColumnVerticalOverlapRatio { get; init; } = 0.60;
        public double WindowRoundingM { get; init; } = 0.05;
        public double WindowSillRoundingM { get; init; } = 0.05;
        public double WindowPreferredSillM { get; init; } = 0.90;
        public double WindowPreferredHeightM { get; init; } = 1.60;
        public double WindowMinSillM { get; init; } = 0.60;
        public double WindowMaxSillM { get; init; } = 1.80;
        public double WindowHeadClearanceM { get; init; } = 0.02;
        public double DoorRoundingM { get; init; } = 0.10;
        public double StructuralSectionRoundingM { get; init; } = 0.05;
        public double BeamUnobservedDepthM { get; init; } = 0.30;
        public double TypeDimensionVerifyM { get; init; } = 0.005;
        public double ElementConsolidationOverlapM { get; init; } = 0.02;

        internal RevitTopologyTolerances Validate()
        {
            ValidatePositive(ClosureM, nameof(ClosureM));
            ValidatePositive(VerticalBoundM, nameof(VerticalBoundM));
            ValidatePositive(SideAssignmentM, nameof(SideAssignmentM));
            ValidatePositive(MinimumWallSpanM, nameof(MinimumWallSpanM));
            ValidatePositive(OpeningHostM, nameof(OpeningHostM));
            ValidatePositive(OpeningCornerClearanceM, nameof(OpeningCornerClearanceM));
            ValidatePositive(OpeningOverlapM, nameof(OpeningOverlapM));
            ValidatePositive(DoorGapGridM, nameof(DoorGapGridM));
            ValidatePositive(DoorGapPlaneBandM, nameof(DoorGapPlaneBandM));
            if (DoorGapMinPointsPerCell <= 0)
            {
                throw new InvalidOperationException(
                    $"Topology tolerance {nameof(DoorGapMinPointsPerCell)} must be positive.");
            }
            ValidatePositive(DoorGapMinWidthM, nameof(DoorGapMinWidthM));
            ValidatePositive(DoorGapMaxWidthM, nameof(DoorGapMaxWidthM));
            ValidatePositive(DoorGapMinHeightM, nameof(DoorGapMinHeightM));
            ValidatePositive(DoorGapMaxHeightM, nameof(DoorGapMaxHeightM));
            ValidatePositive(DoorGapFloorBandM, nameof(DoorGapFloorBandM));
            ValidatePositive(DoorGapJambProbeM, nameof(DoorGapJambProbeM));
            ValidatePositive(DoorGapLintelProbeM, nameof(DoorGapLintelProbeM));
            ValidateRatio(
                DoorGapMaxInteriorOccupancyRatio,
                nameof(DoorGapMaxInteriorOccupancyRatio));
            ValidateRatio(
                DoorGapMinJambCoverageRatio,
                nameof(DoorGapMinJambCoverageRatio));
            ValidateRatio(
                DoorGapMinLintelCoverageRatio,
                nameof(DoorGapMinLintelCoverageRatio));
            ValidatePositive(DoorGapLeafMatchM, nameof(DoorGapLeafMatchM));
            ValidateRatio(
                DoorGapDirectionalMinScore,
                nameof(DoorGapDirectionalMinScore));
            ValidateRatio(
                DoorGapDirectionalMinMargin,
                nameof(DoorGapDirectionalMinMargin));
            ValidatePositive(
                DoorBeamHeadClearanceM,
                nameof(DoorBeamHeadClearanceM));
            ValidatePositive(
                DoorBeamPlanClearanceM,
                nameof(DoorBeamPlanClearanceM));
            if (DoorGapMaxWidthM < DoorGapMinWidthM)
            {
                throw new InvalidOperationException(
                    $"Topology tolerance {nameof(DoorGapMaxWidthM)} must be >= {nameof(DoorGapMinWidthM)}.");
            }
            if (DoorGapMaxHeightM < DoorGapMinHeightM)
            {
                throw new InvalidOperationException(
                    $"Topology tolerance {nameof(DoorGapMaxHeightM)} must be >= {nameof(DoorGapMinHeightM)}.");
            }
            ValidatePositive(ColumnGroupingDistanceM, nameof(ColumnGroupingDistanceM));
            ValidateRatio(
                ColumnVerticalOverlapRatio,
                nameof(ColumnVerticalOverlapRatio));
            ValidatePositive(WindowRoundingM, nameof(WindowRoundingM));
            ValidatePositive(WindowSillRoundingM, nameof(WindowSillRoundingM));
            ValidatePositive(WindowPreferredSillM, nameof(WindowPreferredSillM));
            ValidatePositive(WindowPreferredHeightM, nameof(WindowPreferredHeightM));
            ValidatePositive(WindowMinSillM, nameof(WindowMinSillM));
            ValidatePositive(WindowMaxSillM, nameof(WindowMaxSillM));
            ValidatePositive(WindowHeadClearanceM, nameof(WindowHeadClearanceM));
            if (WindowMaxSillM < WindowMinSillM)
            {
                throw new InvalidOperationException(
                    $"Topology tolerance {nameof(WindowMaxSillM)} must be >= {nameof(WindowMinSillM)}.");
            }
            ValidatePositive(DoorRoundingM, nameof(DoorRoundingM));
            ValidatePositive(
                StructuralSectionRoundingM,
                nameof(StructuralSectionRoundingM));
            ValidatePositive(
                BeamUnobservedDepthM,
                nameof(BeamUnobservedDepthM));
            ValidatePositive(TypeDimensionVerifyM, nameof(TypeDimensionVerifyM));
            ValidatePositive(
                ElementConsolidationOverlapM,
                nameof(ElementConsolidationOverlapM));
            if (!double.IsFinite(OrthogonalityDeg) ||
                OrthogonalityDeg <= 0 ||
                OrthogonalityDeg > 45)
            {
                throw new InvalidOperationException(
                    "Topology orthogonality_deg must be finite and in (0, 45].");
            }
            return this;
        }

        private static void ValidatePositive(double value, string name)
        {
            if (!double.IsFinite(value) || value <= 0)
            {
                throw new InvalidOperationException(
                    $"Topology tolerance {name} must be finite and positive.");
            }
        }

        private static void ValidateRatio(double value, string name)
        {
            if (!double.IsFinite(value) || value <= 0 || value > 1)
            {
                throw new InvalidOperationException(
                    $"Topology ratio {name} must be finite and in (0, 1].");
            }
        }
    }

    public sealed class RevitContinuityTolerances
    {
        public double ColumnFootprintGapM { get; init; } = 0.10;
        public double ColumnVerticalOverlapRatio { get; init; } = 0.60;
        public double ColumnSectionDeltaM { get; init; } = 0.05;
        public double BeamAxisDriftM { get; init; } = 0.10;
        public double BeamDirectionDeltaDeg { get; init; } = 5.0;
        public double BeamElevationDeltaM { get; init; } = 0.05;
        public double BeamSectionDeltaM { get; init; } = 0.05;
        public double BeamIntervalGapM { get; init; } = 0.15;
        public double SlabElevationDeltaM { get; init; } = 0.03;
        public double SlabBoundaryGapM { get; init; } = 0.10;
        public double WallAxisDriftM { get; init; } = 0.08;
        public double WallDirectionDeltaDeg { get; init; } = 3.0;
        public double WallSpanGapM { get; init; } = 0.15;
        public double WallThicknessDeltaM { get; init; } = 0.03;
        public double EvidenceStrengthTieDelta { get; init; } = 0.05;

        internal RevitContinuityTolerances Validate()
        {
            ValidatePositive(ColumnFootprintGapM, nameof(ColumnFootprintGapM));
            ValidateRatio(ColumnVerticalOverlapRatio, nameof(ColumnVerticalOverlapRatio));
            ValidatePositive(ColumnSectionDeltaM, nameof(ColumnSectionDeltaM));
            ValidatePositive(BeamAxisDriftM, nameof(BeamAxisDriftM));
            ValidatePositive(BeamDirectionDeltaDeg, nameof(BeamDirectionDeltaDeg));
            ValidatePositive(BeamElevationDeltaM, nameof(BeamElevationDeltaM));
            ValidatePositive(BeamSectionDeltaM, nameof(BeamSectionDeltaM));
            ValidatePositive(BeamIntervalGapM, nameof(BeamIntervalGapM));
            ValidatePositive(SlabElevationDeltaM, nameof(SlabElevationDeltaM));
            ValidatePositive(SlabBoundaryGapM, nameof(SlabBoundaryGapM));
            ValidatePositive(WallAxisDriftM, nameof(WallAxisDriftM));
            ValidatePositive(WallDirectionDeltaDeg, nameof(WallDirectionDeltaDeg));
            ValidatePositive(WallSpanGapM, nameof(WallSpanGapM));
            ValidatePositive(WallThicknessDeltaM, nameof(WallThicknessDeltaM));
            ValidateRatio(EvidenceStrengthTieDelta, nameof(EvidenceStrengthTieDelta));
            return this;
        }

        private static void ValidatePositive(double value, string name)
        {
            if (!double.IsFinite(value) || value <= 0)
            {
                throw new InvalidOperationException(
                    $"Continuity tolerance {name} must be finite and positive.");
            }
        }

        private static void ValidateRatio(double value, string name)
        {
            if (!double.IsFinite(value) || value < 0 || value > 1)
            {
                throw new InvalidOperationException(
                    $"Continuity ratio {name} must be finite and in [0, 1].");
            }
        }
    }
}


