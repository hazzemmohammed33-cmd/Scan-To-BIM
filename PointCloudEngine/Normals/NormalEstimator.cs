using System;
using System.Collections.Generic;
using MathNet.Numerics.LinearAlgebra;
using PointCloudEngine.Models;

namespace PointCloudEngine.Normals
{
    /// <summary>
    /// Estimates a surface normal for every point in a cloud using PCA.
    ///
    /// Algorithm per point:
    ///   1. Find K nearest neighbors via KD-Tree
    ///   2. Compute centroid of those K neighbors
    ///   3. Build 3×3 covariance matrix (describes the shape/spread of the neighborhood)
    ///   4. SVD on covariance → smallest singular vector = the normal direction
    ///   5. Flip normal toward scanner viewpoint for consistent outward orientation
    /// </summary>
    public static class NormalEstimator
    {
        /// <summary>
        /// Estimates normals for all points. Returns a matching List of PointWithNormal.
        /// </summary>
        /// <param name="cloud">Downsampled point cloud from Stage 2.</param>
        /// <param name="k">Number of neighbors to use per point. Default 20, range 10–30.</param>
        /// <param name="viewpoint">
        /// Scanner position used to orient normals outward.
        /// If null, defaults to origin (0, 0, 0).
        /// </param>
        public static List<PointWithNormal> Estimate(
            PointCloud cloud,
            int k = 20, //number of neighbors to use per point
            Point3D? viewpoint = null)
        {
            Point3D vp = viewpoint ?? new Point3D(0, 0, 0);
            var points = cloud.Points;
            int n = points.Count;

            // ── Step 1: Build KD-Tree once for the whole cloud ──
            Console.WriteLine($"  Building KD-Tree for {n:N0} points...");
            var kdTree = new KdTree();
            kdTree.Build(points);

            // ── Step 2–5: Process each point ──
            Console.WriteLine($"  Estimating normals (K={k})...");
            var result = new List<PointWithNormal>(n);
            int reportInterval = Math.Max(1, n / 10);

            for (int i = 0; i < n; i++)
            {
                Point3D p = points[i];

                // Find K nearest neighbors (returns their indices into cloud.Points)
                List<int> neighborIndices = kdTree.KNearestNeighbors(p, k);

                // Compute normal via PCA/SVD on the neighborhood
                (float nx, float ny, float nz, float curvature) = ComputeNormal(points, neighborIndices);

                // Flip normal to consistently point toward scanner
                (nx, ny, nz) = FlipTowardViewpoint(p, nx, ny, nz, vp);

                result.Add(new PointWithNormal(p.X, p.Y, p.Z, nx, ny, nz, curvature));

                // Print progress every 10%
                if (n > 1000 && i % reportInterval == 0)
                    Console.WriteLine($"    {i * 100 / n}% done...");
            }

            Console.WriteLine($"  Normal estimation complete.");
            return result;
        }

        // ── PCA: covariance matrix → SVD → normal ──────────────────────────────────
        private static (float nx, float ny, float nz, float curvature) ComputeNormal(
            IList<Point3D> points, List<int> indices)
        {
            int count = indices.Count;
            if (count < 3) return (0f, 0f, 1f, 0f); // Not enough neighbors — return up vector with 0 curvature

            // Compute centroid of the neighborhood
            double cx = 0, cy = 0, cz = 0;
            foreach (int idx in indices)
            {
                cx += points[idx].X;
                cy += points[idx].Y;
                cz += points[idx].Z;
            }
            cx /= count; cy /= count; cz /= count;

            // Build 3×3 covariance matrix
            // Each element cov[r,c] = average of (dr * dc) for all neighbors
            double[,] cov = new double[3, 3];
            foreach (int idx in indices)
            {
                double dx = points[idx].X - cx;
                double dy = points[idx].Y - cy;
                double dz = points[idx].Z - cz;

                cov[0, 0] += dx * dx;  cov[0, 1] += dx * dy;  cov[0, 2] += dx * dz;
                cov[1, 0] += dy * dx;  cov[1, 1] += dy * dy;  cov[1, 2] += dy * dz;
                cov[2, 0] += dz * dx;  cov[2, 1] += dz * dy;  cov[2, 2] += dz * dz;
            }
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    cov[r, c] /= count;

            // SVD via MathNet.Numerics
            var M   = Matrix<double>.Build.DenseOfArray(cov);
            var svd = M.Svd(computeVectors: true); //breaks down shape into 3 orthogonal axes

            // V columns are eigenvectors sorted by descending singular value.
            // The LAST column (index 2) = smallest singular value = normal direction.
            var V = svd.VT.Transpose();
            double nx = V[0, 2];
            double ny = V[1, 2];
            double nz = V[2, 2];

            // Curvature calculation: λ = σ3 / (σ1 + σ2 + σ3)
            double curvature = 0.0;
            var S = svd.S;
            double sumS = S[0] + S[1] + S[2];
            if (sumS > 0)
                curvature = S[2] / sumS;

            // Normalize to unit length (SVD result should already be unit, but be safe)
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-9) return (0f, 0f, 1f, 0f);

            return ((float)(nx / len), (float)(ny / len), (float)(nz / len), (float)curvature);
        }

        // ── Orientation fix: flip normal so it faces the scanner ───────────────────
        // SVD gives a normal that could point either inward or outward — it's random.
        // We fix this by checking the dot product with the vector toward the viewpoint:
        //   dot > 0 → normal already faces scanner ✅
        //   dot < 0 → normal faces away from scanner → flip it ❌→✅
        private static (float nx, float ny, float nz) FlipTowardViewpoint(
            Point3D p, float nx, float ny, float nz, Point3D vp)
        {
            // Vector from surface point toward scanner
            float dx = vp.X - p.X;
            float dy = vp.Y - p.Y;
            float dz = vp.Z - p.Z;

            float dot = nx * dx + ny * dy + nz * dz;
            if (dot < 0)
            {
                nx = -nx; ny = -ny; nz = -nz;
            }

            return (nx, ny, nz);
        }

        /// <summary>
        /// Same as Estimate() but prints a formatted stats block to the console.
        /// Use this in PipelineRunner to match Dev 1's output style.
        /// </summary>
        public static List<PointWithNormal> EstimateWithStats(
            PointCloud cloud, int k = 20, Point3D? viewpoint = null)
        {
            Console.WriteLine($"  Normal Estimator:");
            Console.WriteLine($"    K neighbors : {k}");
            Console.WriteLine($"    Input points: {cloud.Count:N0}");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = Estimate(cloud, k, viewpoint);
            sw.Stop();

            Console.WriteLine($"    Output normals: {result.Count:N0}");
            Console.WriteLine($"    Time: {sw.ElapsedMilliseconds} ms");

            return result;
        }
    }
}
