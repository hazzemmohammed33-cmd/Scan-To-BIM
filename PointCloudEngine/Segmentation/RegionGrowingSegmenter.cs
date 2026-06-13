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
        /// <summary>
        /// Runs region growing and returns clusters plus <see cref="RegionGrowingResult.PointClusterId"/>:
        /// index i maps to cluster id [0, Clusters.Count), or -1 if unassigned.
        /// Rejected small clusters have their points marked unassigned again so they can join other seeds.
        /// </summary>
        public static RegionGrowingResult Segment(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 18,
            float angleThresholdDegrees = 2.0f,
            int minClusterSize = 30,
            int maxClusterSize = 1_000_000,
            float curvatureThreshold = 0.03f,
            bool enableColorBoundary = true,
            float colorBoundaryThreshold = 25.0f,
            bool enableOrientationBoundary = true,
            float horizontalNormalZMin = 0.65f,
            float verticalNormalZMax = 0.45f,
            bool enablePlaneBoundary = true,
            float planeOffsetThreshold = 0.03f,
            KdTree? kdTree = null)
        {
            int pointCount = pointsWithNormals.Count;
            var clusters = new List<List<PointWithNormal>>();
            var pointClusterId = new int[pointCount];
            for (int i = 0; i < pointCount; i++)
            {
                pointClusterId[i] = -1;
            }

            if (pointCount == 0)
            {
                return new RegionGrowingResult(clusters, pointClusterId);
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

                var currentIndices = new List<int>();
                var seedQueue = new Queue<int>();

                seedQueue.Enqueue(seedIndex);
                unassigned[seedIndex] = false;
                currentIndices.Add(seedIndex);

                while (seedQueue.Count > 0 && currentIndices.Count < maxClusterSize)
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

                        if (enableColorBoundary &&
                            IsColorBoundary(currentPoint, neighbor, colorBoundaryThreshold))
                        {
                            continue;
                        }

                        if (enableOrientationBoundary &&
                            IsOrientationBoundary(
                                currentPoint,
                                neighbor,
                                horizontalNormalZMin,
                                verticalNormalZMax))
                        {
                            continue;
                        }

                        if (enablePlaneBoundary &&
                            IsPlaneBoundary(currentPoint, neighbor, planeOffsetThreshold))
                        {
                            continue;
                        }

                        unassigned[neighborIndex] = false;
                        currentIndices.Add(neighborIndex);

                        if (neighbor.Curvature < curvatureThreshold)
                        {
                            seedQueue.Enqueue(neighborIndex);
                        }
                    }
                }

                if (currentIndices.Count >= minClusterSize)
                {
                    int newClusterId = clusters.Count;
                    var clusterPoints = new List<PointWithNormal>(currentIndices.Count);
                    foreach (int idx in currentIndices)
                    {
                        clusterPoints.Add(pointsWithNormals[idx]);
                        pointClusterId[idx] = newClusterId;
                    }

                    clusters.Add(clusterPoints);
                }
                else
                {
                    foreach (int idx in currentIndices)
                    {
                        unassigned[idx] = true;
                    }
                }
            }

            return new RegionGrowingResult(clusters, pointClusterId);
        }

        private static bool IsOrientationBoundary(
            PointWithNormal current,
            PointWithNormal neighbor,
            float horizontalNormalZMin,
            float verticalNormalZMax)
        {
            if (!float.IsFinite(horizontalNormalZMin) ||
                !float.IsFinite(verticalNormalZMax) ||
                horizontalNormalZMin <= verticalNormalZMax)
            {
                return false;
            }

            bool currentHorizontal = MathF.Abs(current.Nz) >= horizontalNormalZMin;
            bool neighborHorizontal = MathF.Abs(neighbor.Nz) >= horizontalNormalZMin;
            bool currentVertical = MathF.Abs(current.Nz) <= verticalNormalZMax;
            bool neighborVertical = MathF.Abs(neighbor.Nz) <= verticalNormalZMax;
            return (currentHorizontal && neighborVertical) ||
                   (currentVertical && neighborHorizontal);
        }

        private static bool IsColorBoundary(
            PointWithNormal current,
            PointWithNormal neighbor,
            float threshold)
        {
            if (!current.HasRgb || !neighbor.HasRgb || !float.IsFinite(threshold) || threshold <= 0f)
            {
                return false;
            }

            float dr = current.R!.Value - neighbor.R!.Value;
            float dg = current.G!.Value - neighbor.G!.Value;
            float db = current.B!.Value - neighbor.B!.Value;
            float distance = MathF.Sqrt(dr * dr + dg * dg + db * db);
            return distance > threshold;
        }

        private static bool IsPlaneBoundary(
            PointWithNormal current,
            PointWithNormal neighbor,
            float threshold)
        {
            if (!float.IsFinite(threshold) || threshold <= 0f)
            {
                return false;
            }

            float dx = neighbor.X - current.X;
            float dy = neighbor.Y - current.Y;
            float dz = neighbor.Z - current.Z;
            float offset = MathF.Abs(dx * current.Nx + dy * current.Ny + dz * current.Nz);
            return offset > threshold;
        }

        public static RegionGrowingResult SegmentWithStats(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 18,
            float angleThresholdDegrees = 2.0f,
            int minClusterSize = 30,
            int maxClusterSize = 1_000_000,
            float curvatureThreshold = 0.03f,
            bool enableColorBoundary = true,
            float colorBoundaryThreshold = 25.0f,
            bool enableOrientationBoundary = true,
            float horizontalNormalZMin = 0.65f,
            float verticalNormalZMax = 0.45f,
            bool enablePlaneBoundary = true,
            float planeOffsetThreshold = 0.03f)
        {
            Console.WriteLine("  Region Growing Segmenter (Curvature-based):");
            Console.WriteLine($"    K neighbors      : {kNeighbors}");
            Console.WriteLine($"    Angle threshold  : {angleThresholdDegrees} degrees");
            Console.WriteLine($"    Curvature thresh : {curvatureThreshold}");
            Console.WriteLine($"    Color boundary   : {(enableColorBoundary ? $"{colorBoundaryThreshold:F1} RGB distance" : "disabled")}");
            Console.WriteLine($"    Orientation split: {(enableOrientationBoundary ? $"horizontal |Nz|>={horizontalNormalZMin:F2}, vertical |Nz|<={verticalNormalZMax:F2}" : "disabled")}");
            Console.WriteLine($"    Plane boundary   : {(enablePlaneBoundary ? $"{planeOffsetThreshold:F3} m local offset" : "disabled")}");
            Console.WriteLine($"    Cluster size     : {minClusterSize} (min) / {maxClusterSize:N0} (max)");
            Console.WriteLine($"    Input points     : {pointsWithNormals.Count:N0}");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            RegionGrowingResult result = Segment(
                pointsWithNormals,
                kNeighbors,
                angleThresholdDegrees,
                minClusterSize,
                maxClusterSize,
                curvatureThreshold,
                enableColorBoundary,
                colorBoundaryThreshold,
                enableOrientationBoundary,
                horizontalNormalZMin,
                verticalNormalZMax,
                enablePlaneBoundary,
                planeOffsetThreshold);
            stopwatch.Stop();

            int clusteredPoints = 0;
            foreach (List<PointWithNormal> cluster in result.Clusters)
            {
                clusteredPoints += cluster.Count;
            }

            Console.WriteLine($"    Discovered regions: {result.Clusters.Count:N0}");
            Console.WriteLine($"    Points clustered  : {clusteredPoints:N0} ({((float)clusteredPoints / pointsWithNormals.Count) * 100:F1}%)");
            Console.WriteLine($"    Time: {stopwatch.ElapsedMilliseconds} ms");

            return result;
        }
    }
}
