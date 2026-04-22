using System;
using System.Collections.Generic;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Segmentation
{
    public sealed class PostAssignMetrics
    {
        public int OrphansBefore { get; init; }
        public int Assigned { get; init; }
        public int OrphansAfter { get; init; }
    }

    /// <summary>
    /// Assigns orphan points (cluster id -1) to the nearest segment whose neighbor
    /// passes a normal-consistency gate, optionally falling back to nearest assigned neighbor.
    /// </summary>
    public static class SegmentationPostAssigner
    {
        public static (RegionGrowingResult Result, PostAssignMetrics Metrics) Apply(
            IReadOnlyList<PointWithNormal> pointsWithNormals,
            IList<Point3D> points3D,
            KdTree kdTree,
            RegionGrowingResult input,
            int neighborK,
            float minNormalDot,
            bool fallbackToNearestAssigned)
        {
            if (pointsWithNormals.Count != points3D.Count)
            {
                throw new ArgumentException("pointsWithNormals and points3D must have the same length.");
            }

            int n = pointsWithNormals.Count;
            var clusters = new List<List<PointWithNormal>>(input.Clusters.Count);
            foreach (List<PointWithNormal> c in input.Clusters)
            {
                clusters.Add(new List<PointWithNormal>(c));
            }

            var pointClusterId = new int[n];
            Array.Copy(input.PointClusterId, pointClusterId, n);

            int orphansBefore = 0;
            for (int i = 0; i < n; i++)
            {
                if (pointClusterId[i] < 0)
                {
                    orphansBefore++;
                }
            }

            int assigned = 0;
            for (int i = 0; i < n; i++)
            {
                if (pointClusterId[i] >= 0)
                {
                    continue;
                }

                PointWithNormal pi = pointsWithNormals[i];
                List<int> neighbors = kdTree.KNearestNeighbors(points3D[i], neighborK);

                int bestCluster = -1;
                float bestSqDist = float.MaxValue;

                foreach (int j in neighbors)
                {
                    if (j == i || pointClusterId[j] < 0)
                    {
                        continue;
                    }

                    PointWithNormal pj = pointsWithNormals[j];
                    float dot = Math.Abs(pi.Nx * pj.Nx + pi.Ny * pj.Ny + pi.Nz * pj.Nz);
                    dot = Math.Clamp(dot, 0f, 1f);
                    if (dot < minNormalDot)
                    {
                        continue;
                    }

                    float dx = points3D[i].X - points3D[j].X;
                    float dy = points3D[i].Y - points3D[j].Y;
                    float dz = points3D[i].Z - points3D[j].Z;
                    float sq = dx * dx + dy * dy + dz * dz;
                    if (sq < bestSqDist)
                    {
                        bestSqDist = sq;
                        bestCluster = pointClusterId[j];
                    }
                }

                if (bestCluster < 0 && fallbackToNearestAssigned)
                {
                    foreach (int j in neighbors)
                    {
                        if (j == i || pointClusterId[j] < 0)
                        {
                            continue;
                        }

                        float dx = points3D[i].X - points3D[j].X;
                        float dy = points3D[i].Y - points3D[j].Y;
                        float dz = points3D[i].Z - points3D[j].Z;
                        float sq = dx * dx + dy * dy + dz * dz;
                        if (sq < bestSqDist)
                        {
                            bestSqDist = sq;
                            bestCluster = pointClusterId[j];
                        }
                    }
                }

                if (bestCluster >= 0)
                {
                    clusters[bestCluster].Add(pi);
                    pointClusterId[i] = bestCluster;
                    assigned++;
                }
            }

            int orphansAfter = orphansBefore - assigned;
            var metrics = new PostAssignMetrics
            {
                OrphansBefore = orphansBefore,
                Assigned = assigned,
                OrphansAfter = orphansAfter
            };
            return (new RegionGrowingResult(clusters, pointClusterId), metrics);
        }
    }
}
