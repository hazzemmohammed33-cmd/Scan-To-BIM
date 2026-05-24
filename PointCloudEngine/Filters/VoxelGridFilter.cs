using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// Downsamples a point cloud using a voxel grid approach.
    /// Divides 3D space into uniform cubic voxels. All points within each voxel
    /// are replaced by their centroid (average position).
    /// 
    /// Algorithm:
    ///   1. For each point, compute voxel index: ix = floor(x / voxelSize), etc.
    ///   2. Accumulate points per voxel using a dictionary.
    ///   3. Output one centroid point per occupied voxel.
    /// 
    /// This is the same algorithm as PCL's VoxelGrid filter, implemented in pure C#.
    /// </summary>
    public static class VoxelGridFilter
    {
        /// <summary>
        /// Applies voxel grid downsampling to the input point cloud.
        /// </summary>
        /// <param name="input">The point cloud to downsample.</param>
        /// <param name="voxelSize">
        /// Side length of each cubic voxel in the same units as the point cloud.
        /// Typical values for building scans: 0.02–0.05 (2–5 cm).
        /// Smaller = more points retained. Larger = more aggressive reduction.
        /// </param>
        /// <returns>A new downsampled PointCloud with one point per occupied voxel.</returns>
        public static PointCloud Apply(PointCloud input, float voxelSize)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (voxelSize <= 0)
                throw new ArgumentException("Voxel size must be positive.", nameof(voxelSize));

            // Dictionary key: voxel grid index (ix, iy, iz)
            // Dictionary value: accumulated centroid and optional RGB sums.
            var voxelMap = new Dictionary<
                (int ix, int iy, int iz),
                (double sumX, double sumY, double sumZ, int count, int sumR, int sumG, int sumB, int colorCount)>();

            float invVoxelSize = 1.0f / voxelSize;

            // Pass 1: Accumulate points into voxels
            foreach (Point3D p in input.Points)
            {
                // Compute voxel index for this point
                int ix = (int)MathF.Floor(p.X * invVoxelSize);
                int iy = (int)MathF.Floor(p.Y * invVoxelSize);
                int iz = (int)MathF.Floor(p.Z * invVoxelSize);

                var key = (ix, iy, iz);

                if (voxelMap.TryGetValue(key, out var accumulated))
                {
                    // Add to existing voxel
                    voxelMap[key] = (
                        accumulated.sumX + p.X,
                        accumulated.sumY + p.Y,
                        accumulated.sumZ + p.Z,
                        accumulated.count + 1,
                        accumulated.sumR + (p.HasColor ? p.R : 0),
                        accumulated.sumG + (p.HasColor ? p.G : 0),
                        accumulated.sumB + (p.HasColor ? p.B : 0),
                        accumulated.colorCount + (p.HasColor ? 1 : 0)
                    );
                }
                else
                {
                    // First point in this voxel
                    voxelMap[key] = (
                        p.X,
                        p.Y,
                        p.Z,
                        1,
                        p.HasColor ? p.R : 0,
                        p.HasColor ? p.G : 0,
                        p.HasColor ? p.B : 0,
                        p.HasColor ? 1 : 0);
                }
            }

            // Pass 2: Compute centroids
            List<Point3D> filtered = new List<Point3D>(voxelMap.Count);

            foreach (var entry in voxelMap.Values)
            {
                float cx = (float)(entry.sumX / entry.count);
                float cy = (float)(entry.sumY / entry.count);
                float cz = (float)(entry.sumZ / entry.count);

                if (entry.colorCount == entry.count && entry.count > 0)
                {
                    byte r = (byte)Math.Clamp((int)Math.Round((double)entry.sumR / entry.count), 0, 255);
                    byte g = (byte)Math.Clamp((int)Math.Round((double)entry.sumG / entry.count), 0, 255);
                    byte b = (byte)Math.Clamp((int)Math.Round((double)entry.sumB / entry.count), 0, 255);
                    filtered.Add(new Point3D(cx, cy, cz, r, g, b));
                }
                else
                {
                    filtered.Add(new Point3D(cx, cy, cz));
                }
            }

            return new PointCloud(filtered);
        }

        /// <summary>
        /// Applies the filter and prints statistics to the console.
        /// </summary>
        public static PointCloud ApplyWithStats(PointCloud input, float voxelSize)
        {
            Console.WriteLine($"  Voxel Grid Filter:");
            Console.WriteLine($"    Voxel size: {voxelSize:F3} m ({voxelSize * 100:F1} cm)");
            Console.WriteLine($"    Input points: {input.Count:N0}");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            PointCloud result = Apply(input, voxelSize);
            stopwatch.Stop();

            double reductionPercent = (1.0 - (double)result.Count / input.Count) * 100.0;
            //we calculate reduction percentage both here and in program.cs bc this reduction percentage is specific to this filter
            //we will do the same for the other filters

            Console.WriteLine($"    Output points: {result.Count:N0}");
            Console.WriteLine($"    Reduction: {reductionPercent:F1}%");
            Console.WriteLine($"    Time: {stopwatch.ElapsedMilliseconds} ms");

            return result;
        }
    }
}
