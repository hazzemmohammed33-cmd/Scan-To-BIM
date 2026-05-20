using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// Enforces a minimum point-to-point spacing using a lightweight spatial hash.
    /// This is a practical second pass for the planned hybrid density-reduction path.
    /// </summary>
    public static class MinimumDistanceFilter
    {
        public static PointCloud Apply(PointCloud input, float minimumDistance)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (minimumDistance <= 0)
                throw new ArgumentException("Minimum distance must be positive.", nameof(minimumDistance));

            float cellSize = minimumDistance;
            float invCellSize = 1.0f / cellSize;
            float minimumDistanceSquared = minimumDistance * minimumDistance;

            var accepted = new List<Point3D>(input.Count);
            var cellMap = new Dictionary<(int x, int y, int z), List<Point3D>>();

            foreach (Point3D point in input.Points)
            {
                int cellX = (int)MathF.Floor(point.X * invCellSize);
                int cellY = (int)MathF.Floor(point.Y * invCellSize);
                int cellZ = (int)MathF.Floor(point.Z * invCellSize);

                bool tooClose = false;
                for (int dx = -1; dx <= 1 && !tooClose; dx++)
                {
                    for (int dy = -1; dy <= 1 && !tooClose; dy++)
                    {
                        for (int dz = -1; dz <= 1 && !tooClose; dz++)
                        {
                            var neighborCell = (cellX + dx, cellY + dy, cellZ + dz);
                            if (!cellMap.TryGetValue(neighborCell, out List<Point3D>? bucket))
                            {
                                continue;
                            }

                            foreach (Point3D existing in bucket)
                            {
                                if (SquaredDistance(point, existing) < minimumDistanceSquared)
                                {
                                    tooClose = true;
                                    break;
                                }
                            }
                        }
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                accepted.Add(point);
                var cellKey = (cellX, cellY, cellZ);
                if (!cellMap.TryGetValue(cellKey, out List<Point3D>? cellBucket))
                {
                    cellBucket = new List<Point3D>();
                    cellMap[cellKey] = cellBucket;
                }

                cellBucket.Add(point);
            }

            return new PointCloud(accepted, input.Metadata);
        }

        private static float SquaredDistance(Point3D a, Point3D b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }
    }
}
