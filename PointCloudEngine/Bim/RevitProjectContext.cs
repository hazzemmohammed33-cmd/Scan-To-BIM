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
        public bool UsedDemoDefaults { get; init; }

        public static RevitProjectContext LoadOrDefault(string? filePath, string fallbackProjectName)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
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

            string json = File.ReadAllText(filePath);
            RevitProjectContext? parsed = JsonSerializer.Deserialize<RevitProjectContext>(json, options);
            if (parsed == null)
            {
                throw new InvalidOperationException($"Project context is empty or invalid: {filePath}");
            }

            return parsed.Normalize(fallbackProjectName, usedDemoDefaults: false);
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
        public string LocalToProject { get; init; } = "identity";
        public string Source { get; init; } = "project_transform_pending";
        public bool AllowLocalPlacementForDemo { get; init; }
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
        public double ColumnGroupingDistanceM { get; init; } = 0.10;
        public double ColumnVerticalOverlapRatio { get; init; } = 0.60;
        public double WindowRoundingM { get; init; } = 0.05;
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
            ValidatePositive(ColumnGroupingDistanceM, nameof(ColumnGroupingDistanceM));
            ValidateRatio(
                ColumnVerticalOverlapRatio,
                nameof(ColumnVerticalOverlapRatio));
            ValidatePositive(WindowRoundingM, nameof(WindowRoundingM));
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
}
