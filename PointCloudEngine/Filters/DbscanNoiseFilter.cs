using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// DBSCAN on 3D positions; output keeps only points that are not noise (-1).
    /// Neighbor search uses a uniform grid (cell size = eps).
    /// </summary>
    public static class DbscanNoiseFilter
    {
        private const int Noise = -1;
        private const int Undefined = -2;

        public static (PointCloud Cloud, List<PointWithNormal> Normals) FilterCorrelated(
            PointCloud reduced,
            List<PointWithNormal> pointsWithNormals,
            float eps,
            int minPoints)
        {
            if (reduced == null)
                throw new ArgumentNullException(nameof(reduced));
            if (pointsWithNormals == null)
                throw new ArgumentNullException(nameof(pointsWithNormals));
            if (reduced.Count != pointsWithNormals.Count)
            {
                throw new ArgumentException("ReducedCloud and PointsWithNormals must have the same length.");
            }

            if (eps <= 0f)
                throw new ArgumentException("eps must be positive.", nameof(eps));
            if (minPoints < 2)
                throw new ArgumentException("minPoints must be at least 2.", nameof(minPoints));

            IList<Point3D> pts = reduced.Points;
            int n = pts.Count;
            if (n == 0)
            {
                return (new PointCloud(reduced.Metadata), new List<PointWithNormal>());
            }

            float epsSq = eps * eps;
            Dictionary<(int, int, int), List<int>> grid = BuildGrid(pts, eps);

            var labels = new int[n];
            for (int i = 0; i < n; i++)
            {
                labels[i] = Undefined;
            }

            int clusterId = 0;

            for (int i = 0; i < n; i++)
            {
                if (labels[i] != Undefined)
                {
                    continue;
                }

                List<int> neighbors = RegionQuery(pts, grid, epsSq, eps, i);
                if (neighbors.Count < minPoints)
                {
                    labels[i] = Noise;
                    continue;
                }

                clusterId++;
                ExpandCluster(pts, grid, epsSq, eps, minPoints, labels, neighbors, i, clusterId);
            }

            var newPts = new List<Point3D>();
            var newNormals = new List<PointWithNormal>();
            for (int i = 0; i < n; i++)
            {
                if (labels[i] != Noise)
                {
                    newPts.Add(pts[i]);
                    newNormals.Add(pointsWithNormals[i]);
                }
            }

            return (new PointCloud(newPts, reduced.Metadata), newNormals);
        }

        private static void ExpandCluster(
            IList<Point3D> pts,
            Dictionary<(int, int, int), List<int>> grid,
            float epsSq,
            float eps,
            int minPoints,
            int[] labels,
            List<int> seedNeighbors,
            int seedIndex,
            int clusterId)
        {
            var seeds = new Queue<int>();
            foreach (int p in seedNeighbors)
            {
                if (labels[p] == Noise)
                {
                    labels[p] = clusterId;
                }

                if (labels[p] == Undefined)
                {
                    labels[p] = clusterId;
                    seeds.Enqueue(p);
                }
            }

            labels[seedIndex] = clusterId;

            while (seeds.Count > 0)
            {
                int q = seeds.Dequeue();
                List<int> qNeigh = RegionQuery(pts, grid, epsSq, eps, q);
                if (qNeigh.Count < minPoints)
                {
                    continue;
                }

                foreach (int r in qNeigh)
                {
                    if (labels[r] == Noise)
                    {
                        labels[r] = clusterId;
                    }

                    if (labels[r] == Undefined)
                    {
                        labels[r] = clusterId;
                        seeds.Enqueue(r);
                    }
                }
            }
        }

        private static Dictionary<(int, int, int), List<int>> BuildGrid(IList<Point3D> pts, float eps)
        {
            var map = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < pts.Count; i++)
            {
                Point3D p = pts[i];
                int ix = (int)MathF.Floor(p.X / eps);
                int iy = (int)MathF.Floor(p.Y / eps);
                int iz = (int)MathF.Floor(p.Z / eps);
                var key = (ix, iy, iz);
                if (!map.TryGetValue(key, out List<int>? bucket))
                {
                    bucket = new List<int>();
                    map[key] = bucket;
                }

                bucket.Add(i);
            }

            return map;
        }

        private static List<int> RegionQuery(
            IList<Point3D> pts,
            Dictionary<(int, int, int), List<int>> grid,
            float epsSq,
            float eps,
            int index)
        {
            Point3D p = pts[index];
            int ix = (int)MathF.Floor(p.X / eps);
            int iy = (int)MathF.Floor(p.Y / eps);
            int iz = (int)MathF.Floor(p.Z / eps);

            var result = new List<int>();
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var key = (ix + dx, iy + dy, iz + dz);
                        if (!grid.TryGetValue(key, out List<int>? bucket))
                        {
                            continue;
                        }

                        foreach (int j in bucket)
                        {
                            if (SquaredDist(p, pts[j]) <= epsSq)
                            {
                                result.Add(j);
                            }
                        }
                    }
                }
            }

            return result;
        }

        private static float SquaredDist(Point3D a, Point3D b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }
    }
}
