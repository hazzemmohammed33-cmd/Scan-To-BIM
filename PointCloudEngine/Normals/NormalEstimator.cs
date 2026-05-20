using System;
using System.Collections.Generic;
using MathNet.Numerics.LinearAlgebra;
using PointCloudEngine.Models;

namespace PointCloudEngine.Normals
{
    /// <summary>
    /// Estimates surface normals using PCA on K-nearest neighborhoods.
    /// The active pipeline can supply a prebuilt KD-tree so Stage 3 and Stage 4
    /// no longer need to rebuild the same spatial index independently.
    /// </summary>
    public static class NormalEstimator
    {
        public static List<PointWithNormal> Estimate(
            PointCloud cloud,
            int k = 20,
            Point3D? viewpoint = null,
            KdTree? kdTree = null,
            Action<string>? progressSink = null)
        {
            if (cloud == null)
                throw new ArgumentNullException(nameof(cloud));
            if (k < 3)
                throw new ArgumentException("Normal estimation requires at least 3 neighbors.", nameof(k));

            Point3D vp = viewpoint ?? new Point3D(0, 0, 0);
            IList<Point3D> points = cloud.Points;
            int count = points.Count;

            if (kdTree == null)
            {
                progressSink?.Invoke($"  Building KD-Tree for {count:N0} points...");
                kdTree = new KdTree();
                kdTree.Build(points);
            }

            progressSink?.Invoke($"  Estimating normals (K={k})...");
            var result = new List<PointWithNormal>(count);
            int reportInterval = Math.Max(1, count / 10);

            for (int i = 0; i < count; i++)
            {
                Point3D point = points[i];
                List<int> neighborIndices = kdTree.KNearestNeighbors(point, k);
                (float nx, float ny, float nz, float curvature) = ComputeNormal(points, neighborIndices);
                (nx, ny, nz) = FlipTowardViewpoint(point, nx, ny, nz, vp);

                result.Add(new PointWithNormal(
                    point.X,
                    point.Y,
                    point.Z,
                    nx,
                    ny,
                    nz,
                    curvature,
                    point.R,
                    point.G,
                    point.B,
                    point.Intensity));

                if (count > 1000 && i % reportInterval == 0)
                {
                    progressSink?.Invoke($"    {i * 100 / count}% done...");
                }
            }

            progressSink?.Invoke("  Normal estimation complete.");
            return result;
        }

        private static (float nx, float ny, float nz, float curvature) ComputeNormal(
            IList<Point3D> points,
            List<int> indices)
        {
            int count = indices.Count;
            if (count < 3)
            {
                return (0f, 0f, 1f, 0f);
            }

            double cx = 0.0;
            double cy = 0.0;
            double cz = 0.0;

            foreach (int index in indices)
            {
                cx += points[index].X;
                cy += points[index].Y;
                cz += points[index].Z;
            }

            cx /= count;
            cy /= count;
            cz /= count;

            double[,] covariance = new double[3, 3];
            foreach (int index in indices)
            {
                double dx = points[index].X - cx;
                double dy = points[index].Y - cy;
                double dz = points[index].Z - cz;

                covariance[0, 0] += dx * dx;
                covariance[0, 1] += dx * dy;
                covariance[0, 2] += dx * dz;
                covariance[1, 0] += dy * dx;
                covariance[1, 1] += dy * dy;
                covariance[1, 2] += dy * dz;
                covariance[2, 0] += dz * dx;
                covariance[2, 1] += dz * dy;
                covariance[2, 2] += dz * dz;
            }

            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    covariance[r, c] /= count;
                }
            }

            Matrix<double> matrix = Matrix<double>.Build.DenseOfArray(covariance);
            var svd = matrix.Svd(computeVectors: true);
            Matrix<double> vectors = svd.VT.Transpose();

            double nx = vectors[0, 2];
            double ny = vectors[1, 2];
            double nz = vectors[2, 2];

            double curvature = 0.0;
            Vector<double> singularValues = svd.S;
            double total = singularValues[0] + singularValues[1] + singularValues[2];
            if (total > 0.0)
            {
                curvature = singularValues[2] / total;
            }

            double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length < 1e-9)
            {
                return (0f, 0f, 1f, 0f);
            }

            return ((float)(nx / length), (float)(ny / length), (float)(nz / length), (float)curvature);
        }

        private static (float nx, float ny, float nz) FlipTowardViewpoint(
            Point3D point,
            float nx,
            float ny,
            float nz,
            Point3D viewpoint)
        {
            float dx = viewpoint.X - point.X;
            float dy = viewpoint.Y - point.Y;
            float dz = viewpoint.Z - point.Z;

            float dot = nx * dx + ny * dy + nz * dz;
            if (dot < 0)
            {
                nx = -nx;
                ny = -ny;
                nz = -nz;
            }

            return (nx, ny, nz);
        }

        public static List<PointWithNormal> EstimateWithStats(
            PointCloud cloud,
            int k = 20,
            Point3D? viewpoint = null)
        {
            Console.WriteLine("  Normal Estimator:");
            Console.WriteLine($"    K neighbors : {k}");
            Console.WriteLine($"    Input points: {cloud.Count:N0}");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            List<PointWithNormal> result = Estimate(cloud, k, viewpoint, progressSink: Console.WriteLine);
            stopwatch.Stop();

            Console.WriteLine($"    Output normals: {result.Count:N0}");
            Console.WriteLine($"    Time: {stopwatch.ElapsedMilliseconds} ms");

            return result;
        }
    }
}
