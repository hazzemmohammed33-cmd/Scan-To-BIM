using System;
using System.Collections.Generic;
using System.IO;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace TestDataGenerator
{
    /// <summary>
    /// Generates synthetic point cloud data for a rectangular room.
    /// Each surface (4 walls, floor, ceiling) is generated as a plane
    /// with configurable Gaussian noise to simulate real LiDAR scanner behavior.
    /// 
    /// Original code by the project team, adapted to use the shared PointCloudEngine library.
    /// </summary>
    internal class Program
    {
        private static readonly Random Rng = new Random(42);  // Fixed seed for reproducibility

        static void Main(string[] args)
        {
            float roomWidth = 5.0f;   // X axis
            float roomHeight = 3.0f;  // Y axis (up)
            float roomDepth = 4.0f;   // Z axis

            int pointsPerPlane = 2000;
            float noiseScale = 0.02f; // 2cm standard deviation — realistic for LiDAR

            List<Point3D> roomPoints = new List<Point3D>();

            // Floor: y = 0
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.Y, fixedValue: 0f,
                min1: 0f, max1: roomWidth,
                min2: 0f, max2: roomDepth,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Ceiling: y = roomHeight
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.Y, fixedValue: roomHeight,
                min1: 0f, max1: roomWidth,
                min2: 0f, max2: roomDepth,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Wall 1: x = 0
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.X, fixedValue: 0f,
                min1: 0f, max1: roomHeight,
                min2: 0f, max2: roomDepth,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Wall 2: x = roomWidth
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.X, fixedValue: roomWidth,
                min1: 0f, max1: roomHeight,
                min2: 0f, max2: roomDepth,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Wall 3: z = 0
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.Z, fixedValue: 0f,
                min1: 0f, max1: roomWidth,
                min2: 0f, max2: roomHeight,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Wall 4: z = roomDepth
            roomPoints.AddRange(GeneratePlane(
                axis: FixedAxis.Z, fixedValue: roomDepth,
                min1: 0f, max1: roomWidth,
                min2: 0f, max2: roomHeight,
                count: pointsPerPlane, noiseScale: noiseScale));

            // Save using the shared library
            PointCloud cloud = new PointCloud(roomPoints);
            string outputPath = "room.xyz";
            XyzFileHandler.WriteXyz(outputPath, cloud);

            Console.WriteLine("=== Synthetic Room Generator ===");
            Console.WriteLine($"Room dimensions: {roomWidth} x {roomHeight} x {roomDepth} m");
            Console.WriteLine($"Points per plane: {pointsPerPlane}");
            Console.WriteLine($"Noise (σ): {noiseScale} m ({noiseScale * 100} cm)");
            Console.WriteLine($"Total points: {cloud.Count}");
            Console.WriteLine($"Output file: {Path.GetFullPath(outputPath)}");
            Console.WriteLine();
            Console.WriteLine("Ground truth planes:");
            Console.WriteLine($"  1) Floor   => y = 0");
            Console.WriteLine($"  2) Ceiling => y = {roomHeight}");
            Console.WriteLine($"  3) Wall    => x = 0");
            Console.WriteLine($"  4) Wall    => x = {roomWidth}");
            Console.WriteLine($"  5) Wall    => z = 0");
            Console.WriteLine($"  6) Wall    => z = {roomDepth}");
        }

        private enum FixedAxis { X, Y, Z }

        private static List<Point3D> GeneratePlane(
            FixedAxis axis,
            float fixedValue,
            float min1, float max1,
            float min2, float max2,
            int count,
            float noiseScale)
        {
            List<Point3D> points = new List<Point3D>(count);

            for (int i = 0; i < count; i++)
            {
                float v1 = RandomRange(min1, max1);
                float v2 = RandomRange(min2, max2);
                float noisyFixed = fixedValue + GaussianNoise(noiseScale);

                Point3D p;
                switch (axis)
                {
                    case FixedAxis.X: p = new Point3D(noisyFixed, v1, v2); break;
                    case FixedAxis.Y: p = new Point3D(v1, noisyFixed, v2); break;
                    case FixedAxis.Z: p = new Point3D(v1, v2, noisyFixed); break;
                    default: throw new ArgumentOutOfRangeException(nameof(axis));
                }

                points.Add(p);
            }

            return points;
        }

        private static float RandomRange(float min, float max)
        {
            return (float)(min + Rng.NextDouble() * (max - min));
        }

        /// <summary>
        /// Box-Muller transform for Gaussian noise.
        /// noiseScale acts as standard deviation (σ).
        /// ~68% of points land within ±σ of the true surface.
        /// </summary>
        private static float GaussianNoise(float stddev)
        {
            double u1 = 1.0 - Rng.NextDouble();
            double u2 = 1.0 - Rng.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
            return (float)(z * stddev);
        }
    }
}
