using System;
using PointCloudEngine.Features;

namespace PointCloudEngine.Classification
{
    public sealed record RandLaGeometryPlausibilityResult
    {
        public bool IsPlausible { get; init; }
        public string Status { get; init; } = "not_evaluated";
        public string Reason { get; init; } = string.Empty;
    }

    public static class RandLaGeometryPlausibility
    {
        public static RandLaGeometryPlausibilityResult Evaluate(SegmentLabel learnedLabel, SegmentFeatures feature)
        {
            if (feature == null)
            {
                throw new ArgumentNullException(nameof(feature));
            }

            return learnedLabel switch
            {
                SegmentLabel.Wall => Require(
                    feature.Planarity >= 0.35f && feature.Verticality >= 0.45f && feature.SizeZ >= 0.6f,
                    "plausible_wall",
                    "wall requires a vertical planar segment with meaningful height"),
                SegmentLabel.Floor => Require(
                    feature.Planarity >= 0.35f && MathF.Abs(feature.NormalZ) >= 0.55f && feature.SizeZ <= 0.35f,
                    "plausible_floor",
                    "floor requires a mostly horizontal planar segment"),
                SegmentLabel.Ceiling => Require(
                    feature.Planarity >= 0.35f && MathF.Abs(feature.NormalZ) >= 0.55f && feature.SizeZ <= 0.45f,
                    "plausible_ceiling",
                    "ceiling requires a mostly horizontal planar segment"),
                SegmentLabel.Beam => Require(
                    feature.Linearity >= 0.25f && feature.SizeZ <= MathF.Max(1.2f, MathF.Max(feature.SizeX, feature.SizeY)),
                    "plausible_beam",
                    "beam requires elongated or bounded overhead-like geometry"),
                SegmentLabel.Column => Require(
                    feature.SizeZ >= MathF.Max(feature.SizeX, feature.SizeY) * 1.2f && feature.SizeZ >= 0.5f,
                    "plausible_column",
                    "column requires vertical extent greater than horizontal footprint"),
                SegmentLabel.Door => Require(
                    feature.Planarity >= 0.25f && feature.Verticality >= 0.35f && feature.SizeZ >= 0.8f,
                    "plausible_door",
                    "door requires a vertical planar opening-sized segment"),
                SegmentLabel.Window => Require(
                    feature.Planarity >= 0.25f && feature.Verticality >= 0.35f,
                    "plausible_window",
                    "window requires a vertical planar segment"),
                SegmentLabel.Clutter => new RandLaGeometryPlausibilityResult
                {
                    IsPlausible = true,
                    Status = "plausible_clutter",
                    Reason = "clutter is allowed as a learned fallback category"
                },
                _ => new RandLaGeometryPlausibilityResult
                {
                    IsPlausible = false,
                    Status = "unsupported_label",
                    Reason = $"learned label {learnedLabel} is not allowed to override geometry"
                }
            };
        }

        private static RandLaGeometryPlausibilityResult Require(bool condition, string status, string failureReason)
        {
            return condition
                ? new RandLaGeometryPlausibilityResult
                {
                    IsPlausible = true,
                    Status = status,
                    Reason = "geometry plausibility gate passed"
                }
                : new RandLaGeometryPlausibilityResult
                {
                    IsPlausible = false,
                    Status = "implausible_geometry",
                    Reason = failureReason
                };
        }
    }
}
