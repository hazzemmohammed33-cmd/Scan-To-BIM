using System;
using System.Collections.Generic;

namespace PointCloudEngine.Models
{
    /// <summary>
    /// Represents one region-growing segment and the points that belong to it.
    /// This is the handoff contract between segmentation, feature extraction,
    /// and later classification/inference stages.
    /// </summary>
    public sealed class SegmentCluster
    {
        public int Index { get; }
        public IReadOnlyList<PointWithNormal> Points { get; }
        public int Count => Points.Count;
        public BoundingBox BoundingBox { get; }
        public float AverageHeight { get; }

        public SegmentCluster(int index, IReadOnlyList<PointWithNormal> points)
        {
            if (points == null)
                throw new ArgumentNullException(nameof(points));
            if (points.Count == 0)
                throw new ArgumentException("A segment cluster must contain at least one point.", nameof(points));

            Index = index;
            Points = points;
            BoundingBox = ComputeBoundingBox(points);
            AverageHeight = ComputeAverageHeight(points);
        }

        private static BoundingBox ComputeBoundingBox(IReadOnlyList<PointWithNormal> points)
        {
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;

            foreach (PointWithNormal point in points)
            {
                if (point.X < minX) minX = point.X;
                if (point.Y < minY) minY = point.Y;
                if (point.Z < minZ) minZ = point.Z;
                if (point.X > maxX) maxX = point.X;
                if (point.Y > maxY) maxY = point.Y;
                if (point.Z > maxZ) maxZ = point.Z;
            }

            return new BoundingBox
            {
                Min = new Point3D(minX, minY, minZ),
                Max = new Point3D(maxX, maxY, maxZ)
            };
        }

        private static float ComputeAverageHeight(IReadOnlyList<PointWithNormal> points)
        {
            double sum = 0.0;
            foreach (PointWithNormal point in points)
            {
                sum += point.Z;
            }

            return (float)(sum / points.Count);
        }
    }
}
