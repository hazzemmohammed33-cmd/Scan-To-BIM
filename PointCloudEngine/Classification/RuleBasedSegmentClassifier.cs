using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using PointCloudEngine.Features;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Deterministic Tier-B classifier using scan-derived Z-bands and PCA geometry.
    /// </summary>
    public sealed class RuleBasedSegmentClassifier : ISegmentClassifier
    {
        private readonly ZBands _zBands;
        private readonly TierBThresholds _thresholds;

        public RuleBasedSegmentClassifier(ZBands zBands, TierBThresholds thresholds)
        {
            _zBands = zBands.Validate();
            _thresholds = thresholds.Validate();
        }

        public string Name => "tier-b-rule-based";

        public IReadOnlyList<SegmentClassification> Classify(IReadOnlyList<SegmentFeatures> features)
        {
            if (features == null)
                throw new ArgumentNullException(nameof(features));

            var results = new List<SegmentClassification>(features.Count);
            foreach (SegmentFeatures feature in features)
            {
                SegmentLabel label = ClassifyOne(feature);
                results.Add(new SegmentClassification
                {
                    SegmentIndex = feature.SegmentIndex,
                    Label = label,
                    Confidence = 0f,
                    Source = "tier_b"
                });
            }

            return results;
        }

        public static PreflightReport LoadPreflightReport(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Preflight report path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Preflight report not found: {path}", path);

            string json = File.ReadAllText(path);
            PreflightReport? report = JsonSerializer.Deserialize<PreflightReport>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (report == null)
                throw new InvalidOperationException($"Failed to parse preflight report: {path}");

            return report.Validate();
        }

        public static TierBThresholds LoadThresholds(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Tier-B threshold path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Tier-B threshold file not found: {path}", path);

            string yaml = File.ReadAllText(path);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            TierBThresholds? thresholds = deserializer.Deserialize<TierBThresholds>(yaml);
            if (thresholds == null)
                throw new InvalidOperationException($"Failed to parse Tier-B thresholds: {path}");

            return thresholds.Validate();
        }

        private SegmentLabel ClassifyOne(SegmentFeatures f)
        {
            float absNormalZ = Math.Abs(Safe(f.NormalZ));
            float planarity = Safe(f.Planarity);
            float linearity = Safe(f.Linearity);
            float sphericity = Safe(f.Sphericity);
            float centroidZ = Safe(f.CentroidZ);
            float area = Math.Max(0f, Safe(f.AreaM2));
            float aspect = Math.Max(1f, Safe(f.AABBAspectRatio));

            if (_zBands.Floor.Contains(centroidZ) &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.FloorPlanarityMin &&
                area > _thresholds.MinFloorAreaM2)
            {
                return SegmentLabel.Floor;
            }

            if (_zBands.Ceiling.Contains(centroidZ) &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.CeilingPlanarityMin &&
                area > _thresholds.MinCeilingAreaM2)
            {
                return SegmentLabel.Ceiling;
            }

            if (absNormalZ < _thresholds.WallNormalZAbsMax &&
                planarity > _thresholds.WallPlanarityMin &&
                f.SizeZ > _thresholds.MinWallHeightM)
            {
                return SegmentLabel.Wall;
            }

            if (IsHvacCandidate(f, _thresholds))
            {
                return SegmentLabel.HvacCandidate;
            }

            return SegmentLabel.Clutter;
        }

        private static float Safe(float value)
        {
            return float.IsFinite(value) ? value : 0f;
        }

        public static bool IsHvacCandidate(SegmentFeatures feature, TierBThresholds thresholds)
        {
            float linearity = Safe(feature.Linearity);
            float sphericity = Safe(feature.Sphericity);
            float planarity = Safe(feature.Planarity);
            float aspect = Math.Max(1f, Safe(feature.AABBAspectRatio));

            return (linearity > thresholds.CylinderLinearityMin &&
                    sphericity < thresholds.CylinderSphericityMax) ||
                   (planarity > thresholds.DuctPlanarityMin &&
                    linearity > thresholds.DuctLinearityMin &&
                    aspect > thresholds.DuctAspectMin);
        }
    }

    public sealed class PreflightReport
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = string.Empty;

        [JsonPropertyName("z_bands")]
        public ZBands ZBands { get; set; } = new();

        [JsonPropertyName("passes")]
        public PreflightPasses Passes { get; set; } = new();

        public PreflightReport Validate()
        {
            if (!string.Equals(SchemaVersion, "1.0", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Unsupported preflight schema_version '{SchemaVersion}'.");
            }

            ZBands = ZBands.Validate();
            if (!Passes.PdP10AboveThreshold || !Passes.DocP10AboveThreshold)
            {
                throw new InvalidOperationException("Preflight report indicates scan-quality gates failed.");
            }

            return this;
        }
    }

    public sealed class PreflightPasses
    {
        [JsonPropertyName("pd_p10_above_threshold")]
        public bool PdP10AboveThreshold { get; set; }

        [JsonPropertyName("doc_p10_above_threshold")]
        public bool DocP10AboveThreshold { get; set; }
    }

    public sealed class ZBands
    {
        [JsonPropertyName("floor")]
        public ZBand Floor { get; set; } = new();

        [JsonPropertyName("ceiling")]
        public ZBand Ceiling { get; set; } = new();

        public ZBands Validate()
        {
            Floor = Floor.Validate(nameof(Floor));
            Ceiling = Ceiling.Validate(nameof(Ceiling));
            if (Ceiling.Center - Floor.Center < 2.0f)
            {
                throw new InvalidOperationException("Floor and ceiling Z-bands must be at least 2 meters apart.");
            }

            if (Floor.High >= Ceiling.Low)
            {
                throw new InvalidOperationException("Floor Z-band must be below ceiling Z-band.");
            }

            return this;
        }
    }

    public sealed class ZBand
    {
        [JsonPropertyName("low")]
        public float Low { get; set; }

        [JsonPropertyName("high")]
        public float High { get; set; }

        [JsonIgnore]
        public float Center => (Low + High) * 0.5f;

        public bool Contains(float z) => z >= Low && z <= High;

        public ZBand Validate(string name)
        {
            if (!float.IsFinite(Low) || !float.IsFinite(High) || Low > High)
            {
                throw new InvalidOperationException($"{name} Z-band must have finite low <= high values.");
            }

            return this;
        }
    }

    public sealed class TierBThresholds
    {
        public float MinFloorAreaM2 { get; set; } = 4.0f;
        public float MinCeilingAreaM2 { get; set; } = 4.0f;
        public float MinWallHeightM { get; set; } = 1.5f;
        public float HorizontalNormalZMin { get; set; } = 0.85f;
        public float WallNormalZAbsMax { get; set; } = 0.2f;
        public float FloorPlanarityMin { get; set; } = 0.4f;
        public float CeilingPlanarityMin { get; set; } = 0.4f;
        public float WallPlanarityMin { get; set; } = 0.5f;
        public float CylinderLinearityMin { get; set; } = 0.7f;
        public float CylinderSphericityMax { get; set; } = 0.05f;
        public float DuctPlanarityMin { get; set; } = 0.5f;
        public float DuctLinearityMin { get; set; } = 0.4f;
        public float DuctAspectMin { get; set; } = 4.0f;

        public TierBThresholds Validate()
        {
            RequirePositive(MinFloorAreaM2, nameof(MinFloorAreaM2));
            RequirePositive(MinCeilingAreaM2, nameof(MinCeilingAreaM2));
            RequirePositive(MinWallHeightM, nameof(MinWallHeightM));
            RequireFinite(HorizontalNormalZMin, nameof(HorizontalNormalZMin));
            RequireFinite(WallNormalZAbsMax, nameof(WallNormalZAbsMax));
            RequireFinite(FloorPlanarityMin, nameof(FloorPlanarityMin));
            RequireFinite(CeilingPlanarityMin, nameof(CeilingPlanarityMin));
            RequireFinite(WallPlanarityMin, nameof(WallPlanarityMin));
            RequireFinite(CylinderLinearityMin, nameof(CylinderLinearityMin));
            RequireFinite(CylinderSphericityMax, nameof(CylinderSphericityMax));
            RequireFinite(DuctPlanarityMin, nameof(DuctPlanarityMin));
            RequireFinite(DuctLinearityMin, nameof(DuctLinearityMin));
            if (!float.IsFinite(DuctAspectMin) || DuctAspectMin < 1f)
                throw new InvalidOperationException($"{nameof(DuctAspectMin)} must be finite and >= 1.");

            return this;
        }

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"{name} must be finite and > 0.");
        }

        private static void RequireFinite(float value, string name)
        {
            if (!float.IsFinite(value))
                throw new InvalidOperationException($"{name} must be finite.");
        }
    }
}
