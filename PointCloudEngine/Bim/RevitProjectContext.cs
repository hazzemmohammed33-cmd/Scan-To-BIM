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
        public bool AllowLocalPlacementForDemo { get; init; } = true;
    }
}
