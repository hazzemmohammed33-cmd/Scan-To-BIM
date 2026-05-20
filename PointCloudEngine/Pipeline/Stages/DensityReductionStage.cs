using System;
using System.Collections.Generic;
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

            DensityReductionConfig dr = context.Config.DensityReduction;
            IDensityReducer reducer = dr.Mode switch
            {
                DensityReductionMode.Hybrid => new HybridDensityReducer(),
                _ => new VoxelGridDensityReducer()
            };

            context.Logger.Info($"  Strategy: {reducer.Name}");
            context.Logger.Info($"  Input points: {input.Count:N0}");
            context.Logger.Info($"  Voxel size: {dr.VoxelSize:F3} m");
            if (dr.Mode == DensityReductionMode.Hybrid)
            {
                context.Logger.Info($"  Minimum distance pass: {dr.MinimumDistance:F3} m");
            }

            var steps = new List<CleaningStepReport>();
            var methodIds = new List<string>();
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            PointCloud working = input;

            if (dr.ConditionalFilterEnabled)
            {
                int before = working.Count;
                working = ConditionalPassThroughFilter.Apply(
                    working,
                    dr.ConditionalMinX,
                    dr.ConditionalMaxX,
                    dr.ConditionalMinY,
                    dr.ConditionalMaxY,
                    dr.ConditionalMinZ,
                    dr.ConditionalMaxZ);
                methodIds.Add("clean.conditional_passthrough");
                steps.Add(new CleaningStepReport
                {
                    Name = "conditional_passthrough",
                    InputPointCount = before,
                    OutputPointCount = working.Count,
                    Parameters = new Dictionary<string, object>
                    {
                        ["min_x"] = dr.ConditionalMinX is float minX ? minX : "unset",
                        ["max_x"] = dr.ConditionalMaxX is float maxX ? maxX : "unset",
                        ["min_y"] = dr.ConditionalMinY is float minY ? minY : "unset",
                        ["max_y"] = dr.ConditionalMaxY is float maxY ? maxY : "unset",
                        ["min_z"] = dr.ConditionalMinZ is float minZ ? minZ : "unset",
                        ["max_z"] = dr.ConditionalMaxZ is float maxZ ? maxZ : "unset"
                    },
                    MethodIds = ["clean.conditional_passthrough"]
                });
                context.Logger.Info($"  Conditional pass-through: {before:N0} -> {working.Count:N0} points");
            }

            PointCloud reduced = reducer.Reduce(working, dr);
            methodIds.Add("downsample.voxel_grid");
            steps.Add(new CleaningStepReport
            {
                Name = reducer.Name,
                InputPointCount = working.Count,
                OutputPointCount = reduced.Count,
                Parameters = new Dictionary<string, object>
                {
                    ["mode"] = dr.Mode.ToString(),
                    ["voxel_size"] = dr.VoxelSize,
                    ["minimum_distance"] = dr.MinimumDistance
                },
                MethodIds = ["downsample.voxel_grid"]
            });

            if (dr.SorEnabled)
            {
                int before = reduced.Count;
                reduced = StatisticalOutlierRemovalFilter.Apply(reduced, dr.SorMeanK, dr.SorStddevMultiplier);
                methodIds.Add("clean.statistical_outlier");
                steps.Add(new CleaningStepReport
                {
                    Name = "statistical_outlier_removal",
                    InputPointCount = before,
                    OutputPointCount = reduced.Count,
                    Parameters = new Dictionary<string, object>
                    {
                        ["mean_k"] = dr.SorMeanK,
                        ["stddev_multiplier"] = dr.SorStddevMultiplier
                    },
                    MethodIds = ["clean.statistical_outlier"]
                });
                context.Logger.Info($"  SOR (median+MAD threshold): mean-k={dr.SorMeanK}, mult={dr.SorStddevMultiplier:F2} -> {before:N0} -> {reduced.Count:N0} points");
            }

            if (dr.RadiusOutlierEnabled)
            {
                int before = reduced.Count;
                reduced = RadiusOutlierRemovalFilter.Apply(reduced, dr.RadiusOutlierRadius, dr.RadiusOutlierMinNeighbors);
                methodIds.Add("clean.radius_outlier");
                steps.Add(new CleaningStepReport
                {
                    Name = "radius_outlier_removal",
                    InputPointCount = before,
                    OutputPointCount = reduced.Count,
                    Parameters = new Dictionary<string, object>
                    {
                        ["radius"] = dr.RadiusOutlierRadius,
                        ["min_neighbors"] = dr.RadiusOutlierMinNeighbors
                    },
                    MethodIds = ["clean.radius_outlier"]
                });
                context.Logger.Info($"  Radius outlier removal: radius={dr.RadiusOutlierRadius:F3}, min-neighbors={dr.RadiusOutlierMinNeighbors} -> {before:N0} -> {reduced.Count:N0} points");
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

            context.CleaningReportPath ??= context.ResolveArtifactPath(ArtifactSchemas.CleaningReportSuffix);
            bool partitioningRequired = input.Count > context.Config.Partitioning.ThresholdPointCount;
            var report = new CleaningReport
            {
                InputPointCount = input.Count,
                OutputPointCount = reduced.Count,
                PartitioningRequired = partitioningRequired,
                PartitionThresholdPointCount = context.Config.Partitioning.ThresholdPointCount,
                PartitionSizePoints = context.Config.Partitioning.PartitionSizePoints,
                DurationMs = stopwatch.ElapsedMilliseconds,
                Steps = steps,
                MethodIds = methodIds,
                Warnings = partitioningRequired && context.Config.Partitioning.PartitionSizePoints == null
                    ? ["Input exceeds partition threshold; no explicit partition size was configured for this run."]
                    : []
            };
            CleaningReportWriter.Write(context.CleaningReportPath, report);
            context.Logger.Info($"  Saved cleaning report: {context.CleaningReportPath}");
        }
    }
}
