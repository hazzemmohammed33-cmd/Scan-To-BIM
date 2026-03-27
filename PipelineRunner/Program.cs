using System;
using System.IO;
using PointCloudEngine.Filters;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PipelineRunner
{
    /// <summary>
    /// Runs the point cloud processing pipeline.
    /// Stage 1 (read .xyz) → Stage 2 (voxel grid filter) → Stage 3 (normal estimation).
    /// 
    /// Usage: PipelineRunner [inputFile] [voxelSize]
    ///   inputFile: path to .xyz file (default: "room.xyz")
    ///   voxelSize: voxel size in meters (default: 0.05 = 5cm)
    /// </summary>
    internal class Program
    {
        static void Main(string[] args)
        {
            // Parse command-line arguments
            string inputFile = args.Length >= 1 ? args[0] : "D:\\ITI\\PCO project\\PointCloudPipeline\\room.xyz";
            float voxelSize = args.Length >= 2 ? float.Parse(args[1]) : 0.05f;

            Console.WriteLine("╔══════════════════════════════════════════╗");
            Console.WriteLine("║   Point Cloud Processing Pipeline       ║");
            Console.WriteLine("╚══════════════════════════════════════════╝");
            Console.WriteLine();

            // ── STAGE 1: Read input file ──
            Console.WriteLine($"[Stage 1] Reading: {Path.GetFullPath(inputFile)}");
            PointCloud cloud = XyzFileHandler.ReadXyz(inputFile);
            Console.WriteLine($"  Loaded {cloud.Count:N0} points.");

            BoundingBox bbox = cloud.GetBoundingBox();
            Console.WriteLine($"  Bounding box: {bbox}");
            Console.WriteLine();

            // ── STAGE 2: Voxel Grid Filter ──
            Console.WriteLine("[Stage 2] Applying Voxel Grid Filter...");
            PointCloud filtered = VoxelGridFilter.ApplyWithStats(cloud, voxelSize);
            Console.WriteLine();

            // ── Save filtered output ──
            string outputFile = Path.GetFileNameWithoutExtension(inputFile) + "_filtered.xyz";
            XyzFileHandler.WriteXyz(outputFile, filtered);
            Console.WriteLine($"[Output] Saved filtered cloud to: {Path.GetFullPath(outputFile)}");
            Console.WriteLine();

            // ── STAGE 3: Normal Estimation ──
            Console.WriteLine("[Stage 3] Estimating Normals...");
            var pointsWithNormals = NormalEstimator.EstimateWithStats(filtered);
            
            string normalOutputFile = Path.GetFileNameWithoutExtension(inputFile) + "_normals.xyz";
            XyzFileHandler.WriteXyzNormals(normalOutputFile, pointsWithNormals);
            Console.WriteLine($"[Output] Saved cloud with normals to: {Path.GetFullPath(normalOutputFile)}");
            Console.WriteLine();

            // ── Summary ──
            Console.WriteLine("── Pipeline Summary ──");
            Console.WriteLine($"  Input:     {cloud.Count:N0} points");
            Console.WriteLine($"  Output:    {filtered.Count:N0} points");
            Console.WriteLine($"  Reduction: {(1.0 - (double)filtered.Count / cloud.Count) * 100:F1}%");
            Console.WriteLine($"  Voxel size: {voxelSize} m ({voxelSize * 100:F0} cm)");

            // Later stages will be added here:
            // [Stage 4] Region Growing Segmentation
            // [Stage 5] RANSAC Plane Detection
            // [Stage 6] Output Structure (JSON)
        }
    }
}
