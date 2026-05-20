using System;
using System.Collections.Generic;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// PCL-style statistical outlier removal: remove points whose mean distance to
    /// k nearest neighbors (excluding self) is above a robust global threshold.
    /// Uses <b>median + MAD</b> instead of mean + σ so mixed scenes (sparse clutter + dense walls)
    /// do not inflate the global σ and wrongly punch holes in uniform surfaces.
    /// </summary>
    public static class StatisticalOutlierRemovalFilter
    {
        private const float SelfEpsSq = 1e-12f;

        /// <summary>Scale MAD to comparable σ for Gaussian data (common robust convention).</summary>
        private const double MadToSigma = 1.4826;

        /// <summary>
        /// Filters the point cloud by building a new list of retained points.
        /// </summary>
        /// <param name="meanK">Neighbors to average (excluding self); at least 2.</param>
        /// <param name="stddevMultiplier">Multiplier on robust spread (typical 1.5–3; higher keeps more points).</param>
        public static PointCloud Apply(PointCloud input, int meanK, float stddevMultiplier)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (meanK < 2)
                throw new ArgumentException("meanK must be at least 2.", nameof(meanK));
            if (stddevMultiplier <= 0f)
                throw new ArgumentException("stddevMultiplier must be positive.", nameof(stddevMultiplier));

            IList<Point3D> pts = input.Points;
            int n = pts.Count;
            if (n <= meanK)
            {
                return new PointCloud(new List<Point3D>(pts), input.Metadata);
            }

            var kdTree = new KdTree();
            kdTree.Build(pts);

            var meanDistances = new float[n];
            int queryK = Math.Min(meanK + 1, n);

            for (int i = 0; i < n; i++)
            {
                Point3D q = pts[i];
                List<int> neigh = kdTree.KNearestNeighbors(q, queryK);
                var dists = new List<float>(queryK);
                foreach (int j in neigh)
                {
                    float d2 = SquaredDist(q, pts[j]);
                    if (d2 > SelfEpsSq)
                    {
                        dists.Add(MathF.Sqrt(d2));
                    }
                }

                dists.Sort();
                int take = Math.Min(meanK, dists.Count);
                if (take == 0)
                {
                    meanDistances[i] = 0f;
                    continue;
                }

                double sum = 0.0;
                for (int t = 0; t < take; t++)
                {
                    sum += dists[t];
                }

                meanDistances[i] = (float)(sum / take);
            }

            float med = Median(meanDistances, n);
            float mad = MedianAbsoluteDeviation(meanDistances, n, med);
            if (mad < 1e-8f)
            {
                return new PointCloud(new List<Point3D>(pts), input.Metadata);
            }

            double threshold = med + stddevMultiplier * MadToSigma * mad;

            var kept = new List<Point3D>();
            for (int i = 0; i < n; i++)
            {
                if (meanDistances[i] <= threshold)
                {
                    kept.Add(pts[i]);
                }
            }

            return new PointCloud(kept, input.Metadata);
        }

        private static float Median(float[] values, int n)
        {
            if (n == 0)
            {
                return 0f;
            }

            var copy = new float[n];
            Array.Copy(values, copy, n);
            Array.Sort(copy);
            if ((n & 1) == 1)
            {
                return copy[n / 2];
            }

            return 0.5f * (copy[n / 2 - 1] + copy[n / 2]);
        }

        private static float MedianAbsoluteDeviation(float[] values, int n, float median)
        {
            var dev = new float[n];
            for (int i = 0; i < n; i++)
            {
                dev[i] = Math.Abs(values[i] - median);
            }

            return Median(dev, n);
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
