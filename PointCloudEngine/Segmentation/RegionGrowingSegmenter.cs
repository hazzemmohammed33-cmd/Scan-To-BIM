using System;
using System.Collections.Generic;
using MathNet.Numerics.LinearAlgebra;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Segmentation
{
    /// <summary>
    /// Segments a point cloud into distinct planar regions using Region Growing algorithm.
    /// Growth relies on comparing angles between surface normals.
    /// </summary>
    public static class RegionGrowingSegmenter
    {
        /// <summary>
        /// Segments points into clusters based on normal similarity.
        /// </summary>
        /// <param name="pointsWithNormals">Points with estimated normals from Stage 3.</param>
        /// <param name="kNeighbors">Number of neighbors to query during region growth (KNN).</param>
        /// <param name="angleThresholdDegrees">Max angle (in degrees) to consider a point part of the same region.</param>
        /// <param name="minClusterSize">Minimum number of points required to retain a cluster.</param>
        /// <returns>A list of clusters, where each cluster is a List of PointWithNormal.</returns>
        public static List<List<PointWithNormal>> Segment(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 20,
            float angleThresholdDegrees = 15.0f,
            int minClusterSize = 50)
        {
            int n = pointsWithNormals.Count;
            var clusters = new List<List<PointWithNormal>>();
            
            if (n == 0) return clusters;

            // 1. Convert to Point3D for KdTree processing
            var points3D = new List<Point3D>(n);
            for (int i = 0; i < n; i++)
            {
                points3D.Add(new Point3D(pointsWithNormals[i].X, pointsWithNormals[i].Y, pointsWithNormals[i].Z));
            }

            // 2. Build KdTree
            var kdTree = new KdTree();
            kdTree.Build(points3D);

            bool[] unassigned = new bool[n];
            for (int i = 0; i < n; i++) unassigned[i] = true;

            // Precompute threshold cosine to avoid calling Acos repeatedly
            // cos(theta) = dot product. If normals are unit vectors, their dot product is the cosine of the angle between them.
            float thresholdDot = (float)Math.Cos(angleThresholdDegrees * Math.PI / 180.0);

            // 3. Region Growing loop
            for (int i = 0; i < n; i++)
            {
                if (!unassigned[i]) continue;

                // Start a new cluster
                var currentCluster = new List<PointWithNormal>();
                var seedQueue = new Queue<int>();

                seedQueue.Enqueue(i);
                unassigned[i] = false;

                while (seedQueue.Count > 0)
                {
                    int currentIdx = seedQueue.Dequeue();
                    PointWithNormal currentPoint = pointsWithNormals[currentIdx];
                    currentCluster.Add(currentPoint);

                    // Find K nearest neighbors
                    List<int> neighbors = kdTree.KNearestNeighbors(points3D[currentIdx], kNeighbors);

                    foreach (int neighborIdx in neighbors)
                    {
                        if (unassigned[neighborIdx])
                        {
                            PointWithNormal neighborPoint = pointsWithNormals[neighborIdx];
                            
                            // Check normal angle similarity
                            float dot = currentPoint.Nx * neighborPoint.Nx +
                                        currentPoint.Ny * neighborPoint.Ny +
                                        currentPoint.Nz * neighborPoint.Nz;

                            // Clamp dot product to [-1, 1] to avoid precision issues
                            if (dot > 1.0f) dot = 1.0f;
                            if (dot < -1.0f) dot = -1.0f;

                            if (dot >= thresholdDot) // Angle < Threshold => dot >= thresholdDot (for acute angles)
                            {
                                seedQueue.Enqueue(neighborIdx);
                                unassigned[neighborIdx] = false;
                            }
                        }
                    }
                }

                if (currentCluster.Count >= minClusterSize)
                {
                    clusters.Add(currentCluster);
                }
                // Else, the points are ignored (effectively rejected as noise/small patches)
            }

            return clusters;
        }

        /// <summary>
        /// Wrapper method that mirrors normal estimator stats visualization.
        /// </summary>
        public static List<List<PointWithNormal>> SegmentWithStats(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 20,
            float angleThresholdDegrees = 15.0f,
            int minClusterSize = 50)
        {
            Console.WriteLine($"  Region Growing Segmenter:");
            Console.WriteLine($"    K neighbors     : {kNeighbors}");
            Console.WriteLine($"    Angle threshold : {angleThresholdDegrees} degrees");
            Console.WriteLine($"    Min cluster size: {minClusterSize}");
            Console.WriteLine($"    Input points    : {pointsWithNormals.Count:N0}");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var clusters = Segment(pointsWithNormals, kNeighbors, angleThresholdDegrees, minClusterSize);
            sw.Stop();

            int pointsSegmented = 0;
            foreach (var cluster in clusters)
            {
                pointsSegmented += cluster.Count;
            }

            Console.WriteLine($"    Discovered regions: {clusters.Count:N0}");
            Console.WriteLine($"    Points clustered  : {pointsSegmented:N0} ({((float)pointsSegmented / pointsWithNormals.Count) * 100:F1}%)");
            Console.WriteLine($"    Time: {sw.ElapsedMilliseconds} ms");

            return clusters;
        }
    }
}
