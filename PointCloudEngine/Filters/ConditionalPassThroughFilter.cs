using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Filters
{
    public static class ConditionalPassThroughFilter
    {
        public static PointCloud Apply(
            PointCloud input,
            float? minX = null,
            float? maxX = null,
            float? minY = null,
            float? maxY = null,
            float? minZ = null,
            float? maxZ = null)
        {
            ArgumentNullException.ThrowIfNull(input);

            var kept = new List<Point3D>(input.Points.Count);
            foreach (Point3D point in input.Points)
            {
                if (minX.HasValue && point.X < minX.Value) continue;
                if (maxX.HasValue && point.X > maxX.Value) continue;
                if (minY.HasValue && point.Y < minY.Value) continue;
                if (maxY.HasValue && point.Y > maxY.Value) continue;
                if (minZ.HasValue && point.Z < minZ.Value) continue;
                if (maxZ.HasValue && point.Z > maxZ.Value) continue;
                kept.Add(point);
            }

            return new PointCloud(kept, input.Metadata);
        }
    }
}
