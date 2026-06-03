using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Features;
using PointCloudEngine.Models;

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
        private const float ModelDoorClusterGapM = 0.42f;
        private const int MinPointsForDoorClusterSplit = 20;

        public static DoorCompletionArtifact CompleteDoors(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications)
        {
            return CompleteDoors(features, classifications, null, null, null);
        }

        public static DoorCompletionArtifact CompleteDoors(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications,
            PointCloud? reducedCloud,
            IReadOnlyList<int>? pointToSegmentAssignments,
            RandLaScenePrediction? prediction)
        {
            if (features == null)
                throw new ArgumentNullException(nameof(features));
            if (classifications == null)
                throw new ArgumentNullException(nameof(classifications));

            Dictionary<int, SegmentFeatures> featuresBySegment = features.ToDictionary(f => f.SegmentIndex);
            Dictionary<int, SegmentClassification> classificationsBySegment =
                classifications.ToDictionary(c => c.SegmentIndex);
            float? floorZ = EstimateFloorZ(featuresBySegment, classifications);
            var candidates = new List<DoorCompletionCandidate>();
            var completedSegments = new HashSet<int>();

            if (reducedCloud != null &&
                pointToSegmentAssignments != null &&
                prediction != null &&
                pointToSegmentAssignments.Count == reducedCloud.Count &&
                prediction.Validate(reducedCloud.Count).IsValid)
            {
                foreach (KeyValuePair<int, List<Point3D>> group in GroupModelDoorPointsBySegment(
                             reducedCloud,
                             pointToSegmentAssignments,
                             prediction))
                {
                    classificationsBySegment.TryGetValue(group.Key, out SegmentClassification? sourceClassification);
                    SegmentClassification modelPointClassification = new SegmentClassification
                    {
                        SegmentIndex = group.Key,
                        Label = SegmentLabel.Door,
                        Confidence = sourceClassification?.Confidence ?? 1f,
                        Source = "randla_point_priority",
                        FusionOutcome = sourceClassification?.FusionOutcome ?? "point_level_door_priority",
                    };

                    IReadOnlyList<List<Point3D>> clusters = SplitDoorPointClusters(group.Value);
                    for (int clusterIndex = 0; clusterIndex < clusters.Count; clusterIndex++)
                    {
                        SegmentFeatures pointFeature = FeatureFromPoints(group.Key, clusters[clusterIndex]);
                        if (TryCompleteDoor(
                                pointFeature,
                                modelPointClassification,
                                floorZ,
                                clusterIndex,
                                out DoorCompletionCandidate candidate))
                        {
                            candidates.Add(candidate);
                            completedSegments.Add(group.Key);
                        }
                    }
                }
            }

            foreach (SegmentClassification classification in classifications.OrderBy(c => c.SegmentIndex))
            {
                if (classification.Label != SegmentLabel.Door ||
                    completedSegments.Contains(classification.SegmentIndex) ||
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

        private static IReadOnlyDictionary<int, List<Point3D>> GroupModelDoorPointsBySegment(
            PointCloud reducedCloud,
            IReadOnlyList<int> pointToSegmentAssignments,
            RandLaScenePrediction prediction)
        {
            var bySegment = new Dictionary<int, List<Point3D>>();
            foreach (RandLaPointPrediction pointPrediction in prediction.Predictions)
            {
                if (pointPrediction.PointIndex < 0 ||
                    pointPrediction.PointIndex >= reducedCloud.Count ||
                    !RandLaLabelMapper.TryMap(prediction.LabelSpace, pointPrediction.ClassId, out SegmentLabel label) ||
                    label != SegmentLabel.Door)
                {
                    continue;
                }

                int segmentIndex = pointToSegmentAssignments[pointPrediction.PointIndex];
                if (segmentIndex < 0)
                {
                    continue;
                }

                if (!bySegment.TryGetValue(segmentIndex, out List<Point3D>? points))
                {
                    points = new List<Point3D>();
                    bySegment[segmentIndex] = points;
                }

                points.Add(reducedCloud.Points[pointPrediction.PointIndex]);
            }

            return bySegment;
        }

        private static SegmentFeatures FeatureFromPoints(int segmentIndex, IReadOnlyList<Point3D> points)
        {
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            foreach (Point3D point in points)
            {
                if (point.X < minX) minX = point.X;
                if (point.Y < minY) minY = point.Y;
                if (point.Z < minZ) minZ = point.Z;
                if (point.X > maxX) maxX = point.X;
                if (point.Y > maxY) maxY = point.Y;
                if (point.Z > maxZ) maxZ = point.Z;
            }

            return new SegmentFeatures
            {
                SegmentIndex = segmentIndex,
                PointCount = points.Count,
                MinX = minX,
                MinY = minY,
                MinZ = minZ,
                MaxX = maxX,
                MaxY = maxY,
                MaxZ = maxZ,
                SizeX = maxX - minX,
                SizeY = maxY - minY,
                SizeZ = maxZ - minZ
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

        private static IReadOnlyList<List<Point3D>> SplitDoorPointClusters(IReadOnlyList<Point3D> points)
        {
            if (points.Count == 0)
            {
                return Array.Empty<List<Point3D>>();
            }

            if (points.Count < MinPointsForDoorClusterSplit)
            {
                return new[] { points.ToList() };
            }

            float minX = points.Min(p => p.X);
            float maxX = points.Max(p => p.X);
            float minY = points.Min(p => p.Y);
            float maxY = points.Max(p => p.Y);
            bool xIsWidth = (maxX - minX) >= (maxY - minY);

            List<Point3D> sorted = points
                .OrderBy(p => xIsWidth ? p.X : p.Y)
                .ToList();
            var clusters = new List<List<Point3D>>();
            var current = new List<Point3D> { sorted[0] };
            float previous = xIsWidth ? sorted[0].X : sorted[0].Y;

            for (int i = 1; i < sorted.Count; i++)
            {
                Point3D point = sorted[i];
                float coordinate = xIsWidth ? point.X : point.Y;
                if (coordinate - previous > ModelDoorClusterGapM)
                {
                    clusters.Add(current);
                    current = new List<Point3D>();
                }

                current.Add(point);
                previous = coordinate;
            }

            clusters.Add(current);
            return clusters;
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
