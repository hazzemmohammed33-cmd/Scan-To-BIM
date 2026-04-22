using System;
using PointCloudEngine.Filters;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class DensityReductionStage : IPipelineStage
    {
        public string Name => "Density reduction";

        public void Execute(PipelineContext context)
        {
            PointCloud input = context.InputCloud
                ?? throw new InvalidOperationException("InputCloud is required before density reduction.");

            IDensityReducer reducer = context.Config.DensityReduction.Mode switch
            {
                DensityReductionMode.Hybrid => new HybridDensityReducer(),
                _ => new VoxelGridDensityReducer()
            };

            context.Logger.Info($"  Strategy: {reducer.Name}");
            context.Logger.Info($"  Input points: {input.Count:N0}");
            context.Logger.Info($"  Voxel size: {context.Config.DensityReduction.VoxelSize:F3} m");
            if (context.Config.DensityReduction.Mode == DensityReductionMode.Hybrid)
            {
                context.Logger.Info($"  Minimum distance pass: {context.Config.DensityReduction.MinimumDistance:F3} m");
            }

            if (context.Config.DensityReduction.SorEnabled)
            {
                context.Logger.Info($"  Statistical outlier removal: enabled (after density reduction)");
            }

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            PointCloud reduced = reducer.Reduce(input, context.Config.DensityReduction);
            DensityReductionConfig dr = context.Config.DensityReduction;
            if (dr.SorEnabled)
            {
                int before = reduced.Count;
                reduced = StatisticalOutlierRemovalFilter.Apply(reduced, dr.SorMeanK, dr.SorStddevMultiplier);
                context.Logger.Info($"  SOR (median+MAD threshold): mean-k={dr.SorMeanK}, mult={dr.SorStddevMultiplier:F2} → {before:N0} → {reduced.Count:N0} points");
            }

            stopwatch.Stop();

            context.ReducedCloud = reduced;
            context.ReducedCloudSpatialIndex = null;

            double reductionPercent = input.Count == 0
                ? 0.0
                : (1.0 - (double)reduced.Count / input.Count) * 100.0;

            context.Logger.Info($"  Output points: {reduced.Count:N0}");
            context.Logger.Info($"  Reduction: {reductionPercent:F1}%");
            context.Logger.Info($"  Time: {stopwatch.ElapsedMilliseconds} ms");

            if (context.Config.OutputArtifacts.WriteFilteredCloud)
            {
                string artifactPath = context.ResolveArtifactPath("filtered.xyz");
                XyzFileHandler.WriteXyz(artifactPath, reduced);
                context.Logger.Info($"  Saved filtered cloud: {artifactPath}");
            }
        }
    }
}
