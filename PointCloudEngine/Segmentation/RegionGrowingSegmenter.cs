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
        /// <param name="angleThresholdDegrees"> angle (in degrees) to consider a point part of the same region.</param>
        /// <param name="minClusterSize">Minimum number of points required to retain a cluster.</param>
        /// <returns>A list of clusters, where each cluster is a List of PointWithNormal.</returns>
        public static List<List<PointWithNormal>> Segment(
            List<PointWithNormal> pointsWithNormals,
            int kNeighbors = 30,
            float angleThresholdDegrees = 5.0f,
            int minClusterSize = 50,
            int maxClusterSize = 1000000,
            float curvatureThreshold = 0.05f)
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
            //kdtree is rebuilt bc it cant be passed from stage 3 (normal estimation) to this stage (region growing) 
            //kdtree is local to the stage's code (encapsulated) unless we pass the kdtree object from one stage to the other
            //this is done to keep each stage independent of the other (decoupling)
            
            var kdTree = new KdTree();
            kdTree.Build(points3D);

            bool[] unassigned = new bool[n];
            for (int i = 0; i < n; i++) unassigned[i] = true;

            // this is done to calculate the angle between two normal vectors and determine a flat surface formed by a set of points

            // Precompute threshold cosine to avoid calling Acos repeatedly
            // cos(theta) = dot product. If normals are unit vectors, their dot product is the cosine of the angle between them.

            //meaning: arccosine is heavy on cpu so we flip it to cosine 
            //instead of float angle = Math.Acos(dotProduct) * (180.0 / Math.PI); 

            //a dot product is a measure of the similarity of two vectors (a way to multiply two vectors to get a single number that represents how much they point in the same direction.)
            //if the dot product is 1 the vectors are parallel angle is 0
            //if the dot product is 0 the vectors are perpendicular angle is 90
            //if the dot product is -1 the vectors are anti-parallel angle is 180

            float thresholdDot = (float)Math.Cos(angleThresholdDegrees * Math.PI / 180.0); 

            //point with lowest normal curvature becomes seed (from which the region grows)

            //summary of process:
            //1.pick a seed point
            //2.find its neighbors
            //3.check if the angle between the seed point's normal and the neighbor's normal is less than the threshold
            //4.if it is, add the neighbor to the cluster and repeat the process and check if curvature is also less than the threshold, if it is, point becomes a seed itself
            //5.if it is not, discard the neighbor
            //6.repeat until all points are assigned to a cluster

            //note: for the first seed, the first unassigned point in the cloud is chosen as the seed

            // 2.5 Prepare indices sorted by curvature for seeding
            // This ensures we start regions in the "flattest" areas (lowest curvature)
            var sortedIndices = new int[n];
            for (int i = 0; i < n; i++) sortedIndices[i] = i;
            Array.Sort(sortedIndices, (a, b) => pointsWithNormals[a].Curvature.CompareTo(pointsWithNormals[b].Curvature));

            // 3. Region Growing loop
            foreach (int i in sortedIndices)
            {
                if (!unassigned[i]) continue;

                // Start a new cluster
                var currentCluster = new List<PointWithNormal>();
                var seedQueue = new Queue<int>();

                seedQueue.Enqueue(i);
                unassigned[i] = false;
                currentCluster.Add(pointsWithNormals[i]); // Add the seed point initially

                while (seedQueue.Count > 0 && currentCluster.Count < maxClusterSize)
                {
                    int currentIdx = seedQueue.Dequeue();
                    //makes a currentpoint variable that holds the point with the current index
                    //as an object of type pointwithnormal
                    PointWithNormal currentPoint = pointsWithNormals[currentIdx];
                    // Removed extra currentCluster.Add here to prevent 169% double-counting bug

                    // Find K nearest neighbors
                    //returns list of neighbors for current point, 
                    // searches kdtree using kdnearestneighbors function, 
                    // inputs the point and the number of neighbors it wants to have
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

                            if (Math.Abs(dot) >= thresholdDot) // Angle < Threshold => dot >= thresholdDot (for acute and obtuse angles)
                            {
                                unassigned[neighborIdx] = false;
                                currentCluster.Add(neighborPoint);

                                // If neighbor is also relatively flat, it can become a seed to expand the region
                                if (neighborPoint.Curvature < curvatureThreshold)
                                {
                                    seedQueue.Enqueue(neighborIdx);
                                }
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
            int kNeighbors = 30,
            float angleThresholdDegrees = 5.0f,
            int minClusterSize = 50,
            int maxClusterSize = 1000000,
            float curvatureThreshold = 0.05f)
        {
            Console.WriteLine($"  Region Growing Segmenter (Curvature-based):");
            Console.WriteLine($"    K neighbors      : {kNeighbors}");
            Console.WriteLine($"    Angle threshold  : {angleThresholdDegrees} degrees");
            Console.WriteLine($"    Curvature thresh : {curvatureThreshold}");
            Console.WriteLine($"    Cluster size     : {minClusterSize} (min) / {maxClusterSize:N0} (max)");
            Console.WriteLine($"    Input points     : {pointsWithNormals.Count:N0}");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var clusters = Segment(pointsWithNormals, kNeighbors, angleThresholdDegrees, minClusterSize, maxClusterSize, curvatureThreshold);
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
