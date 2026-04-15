using System;
using System.Collections.Generic;
using PointCloudEngine.Models;          // PointWithNormal (active model — unchanged)
using PointCloudEngine.Legacy.Models;  // DetectedPlane (legacy — archived alongside this class)

namespace PointCloudEngine.Legacy.Fitting
{
    /// <summary>
    /// [LEGACY — NOT CALLED BY ACTIVE PIPELINE]
    /// Preserved for reference. Superseded by the PCA + Random Forest classification path.
    /// See: real data research/structural element detection pipeline edits.md §2 (Region-PCA-RF Stack)
    ///
    /// Fits a mathematical plane to a cluster of points using RANSAC.
    ///
    /// Algorithm per cluster:
    ///   1. Randomly sample 3 points → compute candidate plane equation
    ///   2. Count inliers (points within distanceThreshold of the plane)
    ///   3. Repeat for maxIterations, keep the plane with the most inliers
    ///   4. Collect all inliers for the best plane
    ///   5. Compute confidence score = inlierRatio × fitQuality
    ///   6. Classify as Wall / Floor / Ceiling based on normal direction
    /// </summary>
    [Obsolete("Legacy class — not called by active pipeline. Superseded by PCA+RF classifier. See PointCloudEngine/Legacy/README.md.")]
    public static class RansacPlaneFitter
    {
        /// <summary>
        /// Fits a plane to a single cluster and returns a DetectedPlane.
        /// </summary>
        /// <param name="cluster">Points from one Region Growing cluster (Stage 4 output).</param>
        /// <param name="clusterIndex">Index of this cluster, used for deterministic RNG seeding.</param>
        /// <param name="distanceThreshold">
        /// Max perpendicular distance (meters) from a point to the plane for it to be
        /// counted as an inlier. Typical: 0.01–0.03 m (1–3 cm). Should match your
        /// scanner's noise level.
        /// </param>
        /// <param name="maxIterations">
        /// Number of RANSAC trials. More = slower but more reliable.
        /// 200 is sufficient for pre-segmented clusters of a few thousand points.
        /// </param>
        /// <param name="maxExpectedRMS">
        /// Normalization ceiling for fit quality component of confidence.
        /// If RMS error equals this value, fit quality = 0. Default: 0.02 m.
        /// </param>
        public static DetectedPlane FitPlane(
            List<PointWithNormal> cluster,
            int clusterIndex,
            float distanceThreshold = 0.02f,
            int maxIterations = 200,
            float maxExpectedRMS = 0.05f)
        {
            int n = cluster.Count;

            // Degenerate case: not enough points to define a plane
            if (n < 3)
            {
                return new DetectedPlane
                {
                    A = 0, B = 0, C = 1, D = 0,
                    Inliers = cluster,
                    Confidence = 0f,
                    ClusterIndex = clusterIndex,
                    Label = "Unknown"
                };
            }

            // Deterministic seed per cluster so results are reproducible between runs
            Random rng = new Random(42 + clusterIndex);
            float bestA = 0, bestB = 0, bestC = 0, bestD = 0;
            int bestInlierCount = 0;

            // ── RANSAC Loop ────────────────────────────────────────────────────────
            for (int iter = 0; iter < maxIterations; iter++)
            {
                // Step 1: Pick 3 distinct random indices
                int i1 = rng.Next(n);
                int i2, i3;
                do { i2 = rng.Next(n); } while (i2 == i1);
                do { i3 = rng.Next(n); } while (i3 == i1 || i3 == i2);

                var p1 = cluster[i1];
                var p2 = cluster[i2];
                var p3 = cluster[i3];

                // Step 2: Compute plane normal via cross product
                // v1 = P2 - P1,  v2 = P3 - P1
                float v1x = p2.X - p1.X, v1y = p2.Y - p1.Y, v1z = p2.Z - p1.Z;
                float v2x = p3.X - p1.X, v2y = p3.Y - p1.Y, v2z = p3.Z - p1.Z;

                // Normal = v1 × v2
                float nx = v1y * v2z - v1z * v2y;
                float ny = v1z * v2x - v1x * v2z;
                float nz = v1x * v2y - v1y * v2x;

                // Normalize to unit length so D has metric meaning (distance in meters)
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-9f) continue; // Collinear points — skip this sample
                nx /= len; ny /= len; nz /= len;

                // D from plane equation: n·P + D = 0  →  D = -n·P1
                float d = -(nx * p1.X + ny * p1.Y + nz * p1.Z);

                // Step 3: Count inliers — points close to this candidate plane
                int inlierCount = 0;
                for (int j = 0; j < n; j++)
                {
                    // Signed distance = n·Q + D; we take the absolute value
                    float dist = Math.Abs(nx * cluster[j].X + ny * cluster[j].Y
                                       + nz * cluster[j].Z + d);
                    if (dist <= distanceThreshold)
                        inlierCount++;
                }

                // Step 4: Track the best plane found so far
                if (inlierCount > bestInlierCount)
                {
                    bestInlierCount = inlierCount;
                    bestA = nx; bestB = ny; bestC = nz; bestD = d;
                }
            }

            // ── Collect Final Inliers ──────────────────────────────────────────────
            var inliers = new List<PointWithNormal>();
            double sumSqDist = 0.0;

            for (int j = 0; j < n; j++)
            {
                float dist = Math.Abs(bestA * cluster[j].X + bestB * cluster[j].Y
                                    + bestC * cluster[j].Z + bestD);
                if (dist <= distanceThreshold)
                {
                    inliers.Add(cluster[j]);
                    sumSqDist += dist * dist;
                }
            }

            // ── Compute Confidence Score ───────────────────────────────────────────
            // Component 1: What fraction of the cluster lies on this plane?
            float inlierRatio = (float)inliers.Count / n;

            // Component 2: How tightly do the inliers hug the plane? (RMS error)
            float rmsError = inliers.Count > 0
                ? (float)Math.Sqrt(sumSqDist / inliers.Count)
                : float.MaxValue;

            // Normalize RMS: 0 RMS → fitQuality = 1.0;  RMS ≥ maxExpectedRMS → 0.0
            float fitQuality = 1.0f - Math.Min(rmsError / maxExpectedRMS, 1.0f);

            // Combined score: both components must be high for a high confidence
            float confidence = inlierRatio * fitQuality;

            // ── Build Result ───────────────────────────────────────────────────────
            var plane = new DetectedPlane
            {
                A = bestA,
                B = bestB,
                C = bestC,
                D = bestD,
                Inliers = inliers,
                Confidence = confidence,
                ClusterIndex = clusterIndex
            };

            // Auto-classify based on the normal's vertical component
            plane.Classify();

            return plane;
        }

        /// <summary>
        /// Runs RANSAC on every cluster from Stage 4.
        /// Filters out planes below the minimum confidence threshold.
        /// </summary>
        public static List<DetectedPlane> FitAllClusters(
            List<List<PointWithNormal>> clusters,
            float distanceThreshold = 0.02f,
            int maxIterations = 200,
            float minConfidence = 0.3f)
        {
            var planes = new List<DetectedPlane>();

            for (int i = 0; i < clusters.Count; i++)
            {
                var plane = FitPlane(clusters[i], i, distanceThreshold, maxIterations);

                if (plane.Confidence >= minConfidence)
                    planes.Add(plane);
            }

            return planes;
        }

        /// <summary>
        /// Same as FitAllClusters but prints a formatted stats block to the console.
        /// Follows the same output style as the other stages in the pipeline.
        /// </summary>
        public static List<DetectedPlane> FitAllClustersWithStats(
            List<List<PointWithNormal>> clusters,
            float distanceThreshold = 0.02f,
            int maxIterations = 200,
            float minConfidence = 0.3f)
        {
            Console.WriteLine($"  RANSAC Plane Fitter:");
            Console.WriteLine($"    Distance threshold: {distanceThreshold:F3} m ({distanceThreshold * 100:F1} cm)");
            Console.WriteLine($"    Max iterations    : {maxIterations}");
            Console.WriteLine($"    Min confidence    : {minConfidence:P0}");
            Console.WriteLine($"    Input clusters    : {clusters.Count}");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var planes = FitAllClusters(clusters, distanceThreshold, maxIterations, minConfidence);
            sw.Stop();

            // Tally labels for summary
            int walls = 0, floors = 0, unknown = 0;
            foreach (var p in planes)
            {
                switch (p.Label)
                {
                    case "Wall":    walls++;    break;
                    case "Floor":   floors++;   break;
                    default:        unknown++;  break;
                }
            }

            Console.WriteLine($"    Accepted planes   : {planes.Count} " +
                $"(rejected {clusters.Count - planes.Count} low-confidence)");
            Console.WriteLine($"    Walls: {walls}  Floors: {floors}  Unknown: {unknown}");
            Console.WriteLine($"    Time: {sw.ElapsedMilliseconds} ms");

            // Per-plane detail line
            foreach (var p in planes)
            {
                Console.WriteLine($"      [{p.Label,-7}] Cluster {p.ClusterIndex,2}: " +
                    $"confidence={p.Confidence:P1}  " +
                    $"inliers={p.Inliers.Count,6}  " +
                    $"n=({p.A:F3},{p.B:F3},{p.C:F3})");
            }

            return planes;
        }
    }
}
