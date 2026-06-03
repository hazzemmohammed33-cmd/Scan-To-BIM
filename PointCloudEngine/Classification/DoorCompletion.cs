using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Features;

namespace PointCloudEngine.Classification
{
    public sealed record DoorCompletionArtifact
    {
        public string SchemaVersion { get; init; } = "1.0";
        public IReadOnlyList<string> MethodIds { get; init; } =
            new[] { "classify.post_fusion_door_rectifier" };
        public IReadOnlyList<DoorCompletionCandidate> Candidates { get; init; } =
            Array.Empty<DoorCompletionCandidate>();
    }

    public sealed record DoorCompletionCandidate
    {
        public int SegmentIndex { get; init; }
        public int PointClusterIndex { get; init; } = -1;
        public string Source { get; init; } = string.Empty;
        public string FusionOutcome { get; init; } = string.Empty;
        public string WidthAxis { get; init; } = string.Empty;
        public string PlaneAxis { get; init; } = string.Empty;
        public float PlaneCoordinate { get; init; }
        public RectangularExtent OriginalExtent { get; init; } = new();
        public RectangularExtent CompletedExtent { get; init; } = new();
        public IReadOnlyList<DoorCompletionCorner> CompletedCorners { get; init; } =
            Array.Empty<DoorCompletionCorner>();
        public float WidthM { get; init; }
        public float HeightM { get; init; }
        public float ThicknessM { get; init; }
        public float BottomSnapM { get; init; }
        public string CompletionReason { get; init; } = string.Empty;
        public string ReviewStatus { get; init; } = "completed_for_review";
    }

    public sealed record DoorCompletionCorner
    {
        public float X { get; init; }
        public float Y { get; init; }
        public float Z { get; init; }
    }

    public static class DoorCompletion
    {
        private const float MinDoorWidthM = 0.35f;
        private const float MaxDoorWidthM = 1.80f;
        private const float MinDoorHeightM = 1.20f;
        private const float MaxDoorThicknessM = 0.55f;
        private const float MaxFloorSnapM = 0.35f;
        public static DoorCompletionArtifact CompleteDoors(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications)
        {
            if (features == null)
                throw new ArgumentNullException(nameof(features));
            if (classifications == null)
                throw new ArgumentNullException(nameof(classifications));

            Dictionary<int, SegmentFeatures> featuresBySegment = features.ToDictionary(f => f.SegmentIndex);
            float? floorZ = EstimateFloorZ(featuresBySegment, classifications);
            var candidates = new List<DoorCompletionCandidate>();

            foreach (SegmentClassification classification in classifications.OrderBy(c => c.SegmentIndex))
            {
                if (classification.Label != SegmentLabel.Door ||
                    !featuresBySegment.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature))
                {
                    continue;
                }

                if (TryCompleteDoor(feature, classification, floorZ, pointClusterIndex: -1, out DoorCompletionCandidate candidate))
                {
                    candidates.Add(candidate);
                }
            }

            return new DoorCompletionArtifact
            {
                Candidates = candidates
            };
        }

        private static bool TryCompleteDoor(
            SegmentFeatures feature,
            SegmentClassification classification,
            float? floorZ,
            int pointClusterIndex,
            out DoorCompletionCandidate candidate)
        {
            candidate = new DoorCompletionCandidate
            {
                SegmentIndex = feature.SegmentIndex,
                CompletionReason = "door segment did not pass conservative rectangular completion support"
            };

            float width = MathF.Max(feature.SizeX, feature.SizeY);
            float thickness = MathF.Min(feature.SizeX, feature.SizeY);
            float height = feature.SizeZ;

            if (width < MinDoorWidthM ||
                width > MaxDoorWidthM ||
                height < MinDoorHeightM ||
                thickness > MaxDoorThicknessM)
            {
                return false;
            }

            RectangularExtent original = ToExtent(feature);
            float completedMinZ = feature.MinZ;
            float bottomSnap = 0f;
            if (floorZ.HasValue)
            {
                float gap = feature.MinZ - floorZ.Value;
                if (gap > 0f && gap <= MaxFloorSnapM)
                {
                    completedMinZ = floorZ.Value;
                    bottomSnap = gap;
                }
            }

            RectangularExtent completed = original with { MinZ = completedMinZ };
            bool xIsWidth = feature.SizeX >= feature.SizeY;
            string widthAxis = xIsWidth ? "x" : "y";
            string planeAxis = xIsWidth ? "y" : "x";
            float planeCoordinate = xIsWidth
                ? (feature.MinY + feature.MaxY) * 0.5f
                : (feature.MinX + feature.MaxX) * 0.5f;

            candidate = new DoorCompletionCandidate
            {
                SegmentIndex = feature.SegmentIndex,
                PointClusterIndex = pointClusterIndex,
                Source = classification.Source,
                FusionOutcome = classification.FusionOutcome,
                WidthAxis = widthAxis,
                PlaneAxis = planeAxis,
                PlaneCoordinate = planeCoordinate,
                OriginalExtent = original,
                CompletedExtent = completed,
                CompletedCorners = BuildCorners(completed, xIsWidth, planeCoordinate),
                WidthM = width,
                HeightM = completed.MaxZ - completed.MinZ,
                ThicknessM = thickness,
                BottomSnapM = bottomSnap,
                CompletionReason = bottomSnap > 0f
                    ? "post-fusion door rectangle completed and snapped to detected floor plane"
                    : "post-fusion door rectangle completed from model-priority door segment bounds",
                ReviewStatus = "completed_for_review"
            };
            return true;
        }

        private static RectangularExtent ToExtent(SegmentFeatures feature) => new()
        {
            MinX = feature.MinX,
            MinY = feature.MinY,
            MinZ = feature.MinZ,
            MaxX = feature.MaxX,
            MaxY = feature.MaxY,
            MaxZ = feature.MaxZ
        };

        private static IReadOnlyList<DoorCompletionCorner> BuildCorners(
            RectangularExtent extent,
            bool xIsWidth,
            float planeCoordinate)
        {
            if (xIsWidth)
            {
                return new[]
                {
                    new DoorCompletionCorner { X = extent.MinX, Y = planeCoordinate, Z = extent.MinZ },
                    new DoorCompletionCorner { X = extent.MaxX, Y = planeCoordinate, Z = extent.MinZ },
                    new DoorCompletionCorner { X = extent.MaxX, Y = planeCoordinate, Z = extent.MaxZ },
                    new DoorCompletionCorner { X = extent.MinX, Y = planeCoordinate, Z = extent.MaxZ }
                };
            }

            return new[]
            {
                new DoorCompletionCorner { X = planeCoordinate, Y = extent.MinY, Z = extent.MinZ },
                new DoorCompletionCorner { X = planeCoordinate, Y = extent.MaxY, Z = extent.MinZ },
                new DoorCompletionCorner { X = planeCoordinate, Y = extent.MaxY, Z = extent.MaxZ },
                new DoorCompletionCorner { X = planeCoordinate, Y = extent.MinY, Z = extent.MaxZ }
            };
        }

        private static float? EstimateFloorZ(
            IReadOnlyDictionary<int, SegmentFeatures> featuresBySegment,
            IReadOnlyList<SegmentClassification> classifications)
        {
            List<float> floorTops = classifications
                .Where(c => c.Label == SegmentLabel.Floor)
                .Select(c => featuresBySegment.TryGetValue(c.SegmentIndex, out SegmentFeatures? f)
                    ? (float?)f.MaxZ
                    : null)
                .Where(z => z.HasValue)
                .Select(z => z!.Value)
                .OrderBy(z => z)
                .ToList();

            if (floorTops.Count == 0)
            {
                return null;
            }

            return floorTops[floorTops.Count / 2];
        }
    }
}
