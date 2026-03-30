using System;
using System.IO;
using PointCloudEngine.Filters;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PipelineRunner
{
    /// <summary>
    /// Runs the point cloud processing pipeline.
    /// Currently: Stage 1 (read .xyz) → Stage 2 (voxel grid filter) → save output.
    /// Will be extended with Stages 3–6 as they are implemented.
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
            //did the user type at  least 1 argument? if yes take the first argument as the input file
            //if not take "room.xyz" as the input file
            //did the user type at least 2 arguments? if yes take the second argument as the voxel size
            //if not take 0.05f as the voxel size
            string inputFile = args.Length >= 1 ? args[0] : "D:\\PCO\\PointCloudPipeline\\room.xyz";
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

            // ── Summary ──
            Console.WriteLine("── Pipeline Summary ──");
            Console.WriteLine($"  Input:     {cloud.Count:N0} points");
            Console.WriteLine($"  Output:    {filtered.Count:N0} points");
            Console.WriteLine($"  Reduction: {(1.0 - (double)filtered.Count / cloud.Count) * 100:F1}%");
            Console.WriteLine($"  Voxel size: {voxelSize} m ({voxelSize * 100:F0} cm)");

            // Later stages will be added here:
            // [Stage 3] Normal Estimation
            // [Stage 4] Region Growing Segmentation
            // [Stage 5] RANSAC Plane Detection
            // [Stage 6] Output Structure (JSON)
        }
    }
}
