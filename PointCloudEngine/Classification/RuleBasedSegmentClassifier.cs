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
                (SegmentLabel label, float confidence, string reason) = ClassifyOne(feature);
                results.Add(new SegmentClassification
                {
                    SegmentIndex = feature.SegmentIndex,
                    Label = label,
                    Confidence = confidence,
                    Source = "geometric_rule",
                    DecisionTier = IsReviewOnly(label)
                        ? "review"
                        : "candidate",
                    ResidualReason = reason,
                    PromotionStatus = "review_only",
                    MethodIds = ["segment.adaptive_region_growing", "features.pca_normals", "features.color_rgb_intensity"]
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

        public static TierBThresholds LoadGeometricRuleThresholds(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Geometric rule path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Geometric rule file not found: {path}", path);

            string yaml = File.ReadAllText(path);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            GeometricRuleConfig? rules = deserializer.Deserialize<GeometricRuleConfig>(yaml);
            if (rules == null)
                throw new InvalidOperationException($"Failed to parse geometric rule file: {path}");

            return rules.ToThresholds().Validate();
        }

        private (SegmentLabel Label, float Confidence, string Reason) ClassifyOne(SegmentFeatures f)
        {
            float absNormalZ = Math.Abs(Safe(f.NormalZ));
            float planarity = Safe(f.Planarity);
            float linearity = Safe(f.Linearity);
            float sphericity = Safe(f.Sphericity);
            float centroidZ = Safe(f.CentroidZ);
            float area = Math.Max(0f, Safe(f.AreaM2));
            bool horizontalPlane =
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.HorizontalPlaneReviewPlanarityMin;
            bool verticalPlane =
                absNormalZ < _thresholds.WallNormalZAbsMax &&
                planarity > _thresholds.WallPlanarityMin;

            if (_zBands.Floor.Contains(centroidZ) &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.FloorPlanarityMin &&
                area > _thresholds.MinFloorAreaM2)
            {
                return (SegmentLabel.Floor, ConfidenceFrom(planarity, _thresholds.FloorPlanarityMin), string.Empty);
            }

            if (_zBands.Ceiling.Contains(centroidZ) &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.CeilingPlanarityMin &&
                area > _thresholds.MinCeilingAreaM2)
            {
                return (SegmentLabel.Ceiling, ConfidenceFrom(planarity, _thresholds.CeilingPlanarityMin), string.Empty);
            }

            if (_zBands.Floor.ContainsWithTolerance(centroidZ, _thresholds.ZBandToleranceM) &&
                horizontalPlane)
            {
                return (SegmentLabel.FloorCandidate, 0.62f, "horizontal_floor_fragment_below_final_area_threshold");
            }

            if (_zBands.Ceiling.ContainsWithTolerance(centroidZ, _thresholds.ZBandToleranceM) &&
                horizontalPlane)
            {
                return (SegmentLabel.CeilingCandidate, 0.62f, "horizontal_ceiling_fragment_below_final_area_threshold");
            }

            if (verticalPlane && f.SizeZ > _thresholds.MinWallHeightM)
            {
                if (LooksLikeDoorOpeningReview(f, _thresholds))
                {
                    return (SegmentLabel.DoorOpeningReview, 0.6f, "color_or_opening_evidence_requires_review");
                }

                return (SegmentLabel.Wall, ConfidenceFrom(planarity, _thresholds.WallPlanarityMin), string.Empty);
            }

            if (verticalPlane && f.SizeZ >= _thresholds.PartialWallMinHeightM)
            {
                return (SegmentLabel.WallCandidate, 0.62f, "vertical_wall_fragment_below_final_height_threshold");
            }

            if (horizontalPlane)
            {
                return (SegmentLabel.ReviewRequired, 0.55f, "horizontal_plane_outside_floor_ceiling_bands");
            }

            if (IsHvacCandidate(f, _thresholds))
            {
                return (SegmentLabel.HvacCandidate, Math.Clamp(linearity, 0f, 1f), "mep_candidate_requires_fit_stage");
            }

            return (SegmentLabel.Clutter, 0.5f, "unsupported_geometry");
        }

        private static float Safe(float value)
        {
            return float.IsFinite(value) ? value : 0f;
        }

        private static bool IsReviewOnly(SegmentLabel label)
        {
            return label is SegmentLabel.Clutter or
                SegmentLabel.ReviewRequired or
                SegmentLabel.DoorOpeningReview;
        }

        public static bool IsHvacCandidate(SegmentFeatures feature, TierBThresholds thresholds)
        {
            if (feature.PointCount < thresholds.HvacMinPointCount)
            {
                return false;
            }

            float linearity = Safe(feature.Linearity);
            float sphericity = Safe(feature.Sphericity);
            float planarity = Safe(feature.Planarity);
            float aspect = Math.Max(1f, Safe(feature.AABBAspectRatio));
            (float shortest, float middle, float longest) = SortedExtents(feature);
            bool ductOrPipeScale =
                longest >= thresholds.HvacMinLengthM &&
                middle <= thresholds.HvacMaxCrossSectionM &&
                shortest <= thresholds.HvacMaxCrossSectionM &&
                aspect >= thresholds.DuctAspectMin;

            if (!ductOrPipeScale || (!thresholds.HvacAllowVerticalRuns && IsVerticalDominantExtent(feature, longest)))
            {
                return false;
            }

            return (linearity > thresholds.CylinderLinearityMin &&
                    sphericity < thresholds.CylinderSphericityMax) ||
                   (planarity > thresholds.DuctPlanarityMin &&
                    linearity > thresholds.DuctLinearityMin);
        }

        private static (float Shortest, float Middle, float Longest) SortedExtents(SegmentFeatures feature)
        {
            Span<float> sizes = stackalloc[]
            {
                Math.Max(0f, Safe(feature.SizeX)),
                Math.Max(0f, Safe(feature.SizeY)),
                Math.Max(0f, Safe(feature.SizeZ))
            };
            sizes.Sort();
            return (sizes[0], sizes[1], sizes[2]);
        }

        private static bool IsVerticalDominantExtent(SegmentFeatures feature, float longest)
        {
            const float epsilon = 1e-4f;
            return Math.Abs(Math.Max(0f, Safe(feature.SizeZ)) - longest) <= epsilon;
        }

        private static bool LooksLikeDoorOpeningReview(SegmentFeatures feature, TierBThresholds thresholds)
        {
            if (!thresholds.EnableDoorWindowColorReview || !feature.HasRgb)
            {
                return false;
            }

            float colorSpread = Math.Max(feature.AverageRed, Math.Max(feature.AverageGreen, feature.AverageBlue)) -
                                Math.Min(feature.AverageRed, Math.Min(feature.AverageGreen, feature.AverageBlue));
            return colorSpread >= thresholds.DoorWindowColorDeltaMin &&
                   feature.SizeZ >= 1.6f &&
                   feature.SizeX >= thresholds.MinGapWidthM &&
                   feature.SizeX <= thresholds.MaxGapWidthM;
        }

        private static float ConfidenceFrom(float observed, float threshold)
        {
            if (threshold <= 0f)
            {
                return Math.Clamp(observed, 0f, 1f);
            }

            return Math.Clamp(0.55f + ((observed - threshold) / Math.Max(threshold, 1e-6f)) * 0.3f, 0.55f, 0.95f);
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

        public bool ContainsWithTolerance(float z, float tolerance)
        {
            float safeTolerance = float.IsFinite(tolerance) && tolerance > 0f ? tolerance : 0f;
            return z >= Low - safeTolerance && z <= High + safeTolerance;
        }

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
        public int HvacMinPointCount { get; set; } = 96;
        public float HvacMinLengthM { get; set; } = 1.2f;
        public float HvacMaxCrossSectionM { get; set; } = 0.6f;
        public bool HvacAllowVerticalRuns { get; set; }
        public float PartialWallMinHeightM { get; set; } = 0.6f;
        public float HorizontalPlaneReviewPlanarityMin { get; set; } = 0.3f;
        public float ZBandToleranceM { get; set; } = 0.25f;
        public bool EnableDoorWindowColorReview { get; set; } = true;
        public float DoorWindowColorDeltaMin { get; set; } = 20.0f;
        public float MinGapWidthM { get; set; } = 0.6f;
        public float MaxGapWidthM { get; set; } = 2.4f;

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
            if (HvacMinPointCount <= 0)
                throw new InvalidOperationException($"{nameof(HvacMinPointCount)} must be > 0.");
            RequirePositive(HvacMinLengthM, nameof(HvacMinLengthM));
            RequirePositive(HvacMaxCrossSectionM, nameof(HvacMaxCrossSectionM));
            RequirePositive(PartialWallMinHeightM, nameof(PartialWallMinHeightM));
            if (PartialWallMinHeightM > MinWallHeightM)
                throw new InvalidOperationException($"{nameof(PartialWallMinHeightM)} must be <= {nameof(MinWallHeightM)}.");
            RequireFinite(HorizontalPlaneReviewPlanarityMin, nameof(HorizontalPlaneReviewPlanarityMin));
            RequireFinite(ZBandToleranceM, nameof(ZBandToleranceM));
            RequireFinite(DoorWindowColorDeltaMin, nameof(DoorWindowColorDeltaMin));
            RequirePositive(MinGapWidthM, nameof(MinGapWidthM));
            if (!float.IsFinite(MaxGapWidthM) || MaxGapWidthM < MinGapWidthM)
                throw new InvalidOperationException($"{nameof(MaxGapWidthM)} must be finite and >= {nameof(MinGapWidthM)}.");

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

    public sealed class GeometricRuleConfig
    {
        public string SchemaVersion { get; set; } = "1.0";
        public GeometricClassificationConfig Classification { get; set; } = new();

        public TierBThresholds ToThresholds()
        {
            return new TierBThresholds
            {
                MinFloorAreaM2 = Classification.Floor.MinAreaM2,
                MinCeilingAreaM2 = Classification.Ceiling.MinAreaM2,
                MinWallHeightM = Classification.Wall.MinHeightM,
                HorizontalNormalZMin = Math.Min(Classification.Floor.MinNormalZ, Classification.Ceiling.MinNormalZ),
                WallNormalZAbsMax = Classification.Wall.MaxAbsNormalZ,
                FloorPlanarityMin = Classification.Floor.MinPlanarity,
                CeilingPlanarityMin = Classification.Ceiling.MinPlanarity,
                WallPlanarityMin = Classification.Wall.MinPlanarity,
                PartialWallMinHeightM = Classification.Wall.PartialMinHeightM,
                HorizontalPlaneReviewPlanarityMin = Math.Min(Classification.Floor.ReviewMinPlanarity, Classification.Ceiling.ReviewMinPlanarity),
                ZBandToleranceM = Math.Max(Classification.Floor.ZBandToleranceM, Classification.Ceiling.ZBandToleranceM),
                CylinderLinearityMin = Classification.HvacCandidate.CylinderLinearityMin,
                CylinderSphericityMax = Classification.HvacCandidate.CylinderSphericityMax,
                DuctPlanarityMin = Classification.HvacCandidate.DuctPlanarityMin,
                DuctLinearityMin = Classification.HvacCandidate.DuctLinearityMin,
                DuctAspectMin = Classification.HvacCandidate.DuctAspectMin,
                HvacMinPointCount = Classification.HvacCandidate.MinPointCount,
                HvacMinLengthM = Classification.HvacCandidate.MinLengthM,
                HvacMaxCrossSectionM = Classification.HvacCandidate.MaxCrossSectionM,
                HvacAllowVerticalRuns = Classification.HvacCandidate.AllowVerticalRuns,
                EnableDoorWindowColorReview = Classification.DoorWindowReview.EnableColorEvidence,
                DoorWindowColorDeltaMin = Classification.DoorWindowReview.MinColorDelta,
                MinGapWidthM = Classification.DoorWindowReview.MinGapWidthM,
                MaxGapWidthM = Classification.DoorWindowReview.MaxGapWidthM
            };
        }
    }

    public sealed class GeometricClassificationConfig
    {
        public WallRuleConfig Wall { get; set; } = new();
        public HorizontalRuleConfig Floor { get; set; } = new();
        public HorizontalRuleConfig Ceiling { get; set; } = new();
        public DoorWindowReviewConfig DoorWindowReview { get; set; } = new();
        public HvacCandidateRuleConfig HvacCandidate { get; set; } = new();
    }

    public sealed class WallRuleConfig
    {
        public float MinHeightM { get; set; } = 1.5f;
        public float PartialMinHeightM { get; set; } = 0.6f;
        public float MaxAbsNormalZ { get; set; } = 0.2f;
        public float MinPlanarity { get; set; } = 0.5f;
    }

    public sealed class HorizontalRuleConfig
    {
        public float MinAreaM2 { get; set; } = 4.0f;
        public float MinNormalZ { get; set; } = 0.85f;
        public float MinPlanarity { get; set; } = 0.4f;
        public float ReviewMinPlanarity { get; set; } = 0.3f;
        public float ZBandToleranceM { get; set; } = 0.25f;
    }

    public sealed class DoorWindowReviewConfig
    {
        public bool EnableColorEvidence { get; set; } = true;
        public float MinColorDelta { get; set; } = 20.0f;
        public float MinGapWidthM { get; set; } = 0.6f;
        public float MaxGapWidthM { get; set; } = 2.4f;
    }

    public sealed class HvacCandidateRuleConfig
    {
        public int MinPointCount { get; set; } = 96;
        public float MinLengthM { get; set; } = 1.2f;
        public float MaxCrossSectionM { get; set; } = 0.6f;
        public bool AllowVerticalRuns { get; set; }
        public float CylinderLinearityMin { get; set; } = 0.7f;
        public float CylinderSphericityMax { get; set; } = 0.05f;
        public float DuctPlanarityMin { get; set; } = 0.5f;
        public float DuctLinearityMin { get; set; } = 0.4f;
        public float DuctAspectMin { get; set; } = 4.0f;
    }
}
