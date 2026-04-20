using System;
using System.Collections.Generic;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Segmentation
{
    /// <summary>
    /// Segments points into smooth regions based on normal similarity.
    /// The active pipeline can reuse the KD-tree built on the filtered cloud
    /// so segmentation no longer pays the full spatial-index setup cost again.
    /// </summary>
    public static class RegionGrowingSegmenter
    {
        public static List<List<PointWithNormal>> Segment(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 30,
            float angleThresholdDegrees = 5.0f,
            int minClusterSize = 50,
            int maxClusterSize = 1_000_000,
            float curvatureThreshold = 0.05f,
            KdTree? kdTree = null)
        {
            int pointCount = pointsWithNormals.Count;
            var clusters = new List<List<PointWithNormal>>();
            if (pointCount == 0)
            {
                return clusters;
            }

            var points3D = new List<Point3D>(pointCount);
            for (int i = 0; i < pointCount; i++)
            {
                points3D.Add(pointsWithNormals[i].ToPoint3D());
            }

            if (kdTree == null)
            {
                kdTree = new KdTree();
                kdTree.Build(points3D);
            }

            bool[] unassigned = new bool[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                unassigned[i] = true;
            }

            float thresholdDot = (float)Math.Cos(angleThresholdDegrees * Math.PI / 180.0);

            int[] sortedIndices = new int[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                sortedIndices[i] = i;
            }

            Array.Sort(sortedIndices, (a, b) => pointsWithNormals[a].Curvature.CompareTo(pointsWithNormals[b].Curvature));

            foreach (int seedIndex in sortedIndices)
            {
                if (!unassigned[seedIndex])
                {
                    continue;
                }

                var currentCluster = new List<PointWithNormal>();
                var seedQueue = new Queue<int>();

                seedQueue.Enqueue(seedIndex);
                unassigned[seedIndex] = false;
                currentCluster.Add(pointsWithNormals[seedIndex]);

                while (seedQueue.Count > 0 && currentCluster.Count < maxClusterSize)
                {
                    int currentIndex = seedQueue.Dequeue();
                    PointWithNormal currentPoint = pointsWithNormals[currentIndex];
                    List<int> neighbors = kdTree.KNearestNeighbors(points3D[currentIndex], kNeighbors);

                    foreach (int neighborIndex in neighbors)
                    {
                        if (!unassigned[neighborIndex])
                        {
                            continue;
                        }

                        PointWithNormal neighbor = pointsWithNormals[neighborIndex];
                        float dot = currentPoint.Nx * neighbor.Nx +
                                    currentPoint.Ny * neighbor.Ny +
                                    currentPoint.Nz * neighbor.Nz;

                        dot = Math.Clamp(dot, -1.0f, 1.0f);
                        if (Math.Abs(dot) < thresholdDot)
                        {
                            continue;
                        }

                        unassigned[neighborIndex] = false;
                        currentCluster.Add(neighbor);

                        if (neighbor.Curvature < curvatureThreshold)
                        {
                            seedQueue.Enqueue(neighborIndex);
                        }
                    }
                }

                if (currentCluster.Count >= minClusterSize)
                {
                    clusters.Add(currentCluster);
                }
            }

            return clusters;
        }

        public static List<List<PointWithNormal>> SegmentWithStats(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 30,
            float angleThresholdDegrees = 5.0f,
            int minClusterSize = 50,
            int maxClusterSize = 1_000_000,
            float curvatureThreshold = 0.05f)
        {
            Console.WriteLine("  Region Growing Segmenter (Curvature-based):");
            Console.WriteLine($"    K neighbors      : {kNeighbors}");
            Console.WriteLine($"    Angle threshold  : {angleThresholdDegrees} degrees");
            Console.WriteLine($"    Curvature thresh : {curvatureThreshold}");
            Console.WriteLine($"    Cluster size     : {minClusterSize} (min) / {maxClusterSize:N0} (max)");
            Console.WriteLine($"    Input points     : {pointsWithNormals.Count:N0}");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            List<List<PointWithNormal>> clusters = Segment(
                pointsWithNormals,
                kNeighbors,
                angleThresholdDegrees,
                minClusterSize,
                maxClusterSize,
                curvatureThreshold);
            stopwatch.Stop();

            int clusteredPoints = 0;
            foreach (List<PointWithNormal> cluster in clusters)
            {
                clusteredPoints += cluster.Count;
            }

            Console.WriteLine($"    Discovered regions: {clusters.Count:N0}");
            Console.WriteLine($"    Points clustered  : {clusteredPoints:N0} ({((float)clusteredPoints / pointsWithNormals.Count) * 100:F1}%)");
            Console.WriteLine($"    Time: {stopwatch.ElapsedMilliseconds} ms");

            return clusters;
        }
    }
}
