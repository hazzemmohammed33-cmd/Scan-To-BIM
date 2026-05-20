using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Filters
{
    public static class RadiusOutlierRemovalFilter
    {
        public static PointCloud Apply(PointCloud input, float radius, int minNeighbors)
        {
            ArgumentNullException.ThrowIfNull(input);
            if (radius <= 0f)
            {
                throw new ArgumentException("Radius must be greater than 0.", nameof(radius));
            }

            if (minNeighbors < 1)
            {
                throw new ArgumentException("Minimum neighbors must be at least 1.", nameof(minNeighbors));
            }

            float cellSize = radius;
            float invCellSize = 1.0f / cellSize;
            float radiusSquared = radius * radius;
            var cellMap = new Dictionary<(int x, int y, int z), List<int>>();

            for (int i = 0; i < input.Points.Count; i++)
            {
                Point3D point = input.Points[i];
                var key = (
                    (int)MathF.Floor(point.X * invCellSize),
                    (int)MathF.Floor(point.Y * invCellSize),
                    (int)MathF.Floor(point.Z * invCellSize));

                if (!cellMap.TryGetValue(key, out List<int>? bucket))
                {
                    bucket = new List<int>();
                    cellMap[key] = bucket;
                }

                bucket.Add(i);
            }

            var kept = new List<Point3D>(input.Points.Count);
            for (int i = 0; i < input.Points.Count; i++)
            {
                Point3D point = input.Points[i];
                int cellX = (int)MathF.Floor(point.X * invCellSize);
                int cellY = (int)MathF.Floor(point.Y * invCellSize);
                int cellZ = (int)MathF.Floor(point.Z * invCellSize);
                int neighborCount = 0;

                for (int dx = -1; dx <= 1 && neighborCount < minNeighbors; dx++)
                {
                    for (int dy = -1; dy <= 1 && neighborCount < minNeighbors; dy++)
                    {
                        for (int dz = -1; dz <= 1 && neighborCount < minNeighbors; dz++)
                        {
                            if (!cellMap.TryGetValue((cellX + dx, cellY + dy, cellZ + dz), out List<int>? bucket))
                            {
                                continue;
                            }

                            foreach (int candidateIndex in bucket)
                            {
                                if (candidateIndex == i)
                                {
                                    continue;
                                }

                                if (SquaredDistance(point, input.Points[candidateIndex]) <= radiusSquared)
                                {
                                    neighborCount++;
                                    if (neighborCount >= minNeighbors)
                                    {
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                if (neighborCount >= minNeighbors)
                {
                    kept.Add(point);
                }
            }

            return new PointCloud(kept, input.Metadata);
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
