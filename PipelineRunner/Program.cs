using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PointCloudEngine.Pipeline;
using PointCloudEngine.Pipeline.Stages;

namespace PipelineRunner
{
    /// <summary>
    /// Runs the active structural preprocessing pipeline.
    ///
    /// Active stages:
    ///   1. Read XYZ input
    ///   2. Density reduction (voxel or hybrid)
    ///   3. Normal estimation
    ///   4. Optional DBSCAN noise removal (flag)
    ///   5. Region growing segmentation
    ///   6. PCA feature preparation
    ///   7. Optional segment classification placeholder (flag)
    ///
    /// Archived:
    ///   - old RANSAC Stage 5
    ///   - old Stage 6 output path
    ///   - legacy BIM/Rhino flow
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                PrintBanner();

                string defaultInputPath = ResolveDefaultInputPath();
                PipelineConfig config = PipelineConfig.FromArgs(args, defaultInputPath);
                var logger = new ConsolePipelineLogger();

                PrintConfigurationSummary(config, logger);

                var stages = new List<IPipelineStage>
                {
                    new ReadPointCloudStage(),
                    new DensityReductionStage(),
                    new NormalEstimationStage(),
                    new DbscanNoiseRemovalStage(),
                    new RegionGrowingStage(),
                    new PcaFeatureExtractionStage(),
                    new SegmentClassificationStage()
                };

                var context = new PipelineContext(config, logger);
                var pipeline = new PipelineExecutor(stages);

                pipeline.Execute(context);
                PrintSummary(context);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Pipeline execution failed.");
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        private static void PrintBanner()
        {
            Console.WriteLine("==============================================");
            Console.WriteLine("  PointCloudPipeline - Active Structural Flow ");
            Console.WriteLine("==============================================");
            Console.WriteLine();
        }

        private static void PrintConfigurationSummary(PipelineConfig config, IPipelineLogger logger)
        {
            logger.Info("Pipeline configuration:");
            logger.Info($"  Input file: {Path.GetFullPath(config.InputFilePath)}");
            logger.Info($"  Output directory: {Path.GetFullPath(config.OutputDirectory)}");
            logger.Info($"  Density mode: {config.DensityReduction.Mode}");
            logger.Info($"  Voxel size: {config.DensityReduction.VoxelSize:F3} m");

            if (config.DensityReduction.Mode == DensityReductionMode.Hybrid)
            {
                logger.Info($"  Minimum distance pass: {config.DensityReduction.MinimumDistance:F3} m");
            }

            logger.Info($"  Normal K: {config.NormalEstimation.KNeighbors}");
            logger.Info($"  Segment K: {config.RegionGrowing.KNeighbors}");
            logger.Info($"  Segment angle threshold: {config.RegionGrowing.AngleThresholdDegrees} degrees");
            logger.Info($"  PCA feature extraction: {(config.FeatureExtraction.EnablePcaFeatureExtraction ? "enabled" : "disabled")}");
            logger.Info($"  Intermediate artifacts: {(config.OutputArtifacts.WriteFilteredCloud || config.OutputArtifacts.WriteNormals || config.OutputArtifacts.WriteSegments ? "enabled" : "disabled")}");
            logger.Info(string.Empty);
        }

        private static void PrintSummary(PipelineContext context)
        {
            Console.WriteLine("Pipeline summary:");

            if (context.InputCloud != null)
            {
                Console.WriteLine($"  Input points: {context.InputCloud.Count:N0}");
            }

            if (context.ReducedCloud != null)
            {
                Console.WriteLine($"  Reduced points: {context.ReducedCloud.Count:N0}");
            }

            if (context.PointsWithNormals != null)
            {
                Console.WriteLine($"  Points with normals: {context.PointsWithNormals.Count:N0}");
            }

            if (context.Segments != null)
            {
                Console.WriteLine($"  Segments: {context.Segments.Count:N0}");
            }

            if (context.SegmentFeatures != null)
            {
                Console.WriteLine($"  Segment feature rows: {context.SegmentFeatures.Count:N0}");
            }

            if (context.SegmentClassifications != null)
            {
                Console.WriteLine($"  Segment classifications: {context.SegmentClassifications.Count:N0}");
            }

            if (context.StageMetrics.Count > 0)
            {
                Console.WriteLine("  Stage execution metrics:");
                long totalDurationMs = 0;
                long totalMemoryDeltaBytes = 0;
                foreach (PipelineContext.StageExecutionMetric metric in context.StageMetrics)
                {
                    long memDelta = metric.MemoryAfterBytes - metric.MemoryBeforeBytes;
                    totalDurationMs += metric.DurationMs;
                    totalMemoryDeltaBytes += memDelta;
                    double memoryDeltaMb = memDelta / 1024.0 / 1024.0;
                    Console.WriteLine(
                        $"    - {metric.StageName}: {metric.DurationMs} ms, points {metric.InputPoints:N0}->{metric.OutputPoints:N0}, memory delta {memoryDeltaMb:F2} MB");
                }

                double totalMemoryDeltaMb = totalMemoryDeltaBytes / 1024.0 / 1024.0;
                PipelineContext.StageExecutionMetric first = context.StageMetrics[0];
                PipelineContext.StageExecutionMetric last = context.StageMetrics[^1];
                int netPointDelta = 0;
                foreach (PipelineContext.StageExecutionMetric m in context.StageMetrics)
                {
                    netPointDelta += m.OutputPoints - m.InputPoints;
                }

                Console.WriteLine(
                    $"  Stage execution totals: {totalDurationMs} ms, points {first.InputPoints:N0}->{last.OutputPoints:N0} (sum of per-stage point deltas {netPointDelta:N0}), memory delta {totalMemoryDeltaMb:F2} MB");
            }

            Console.WriteLine();
            Console.WriteLine("Structured run summary:");
            Console.WriteLine(BuildStructuredRunSummary(context));
            Console.WriteLine();
            Console.WriteLine("Reserved next step: classifier inference consumes PCA descriptors; training stays in the future ml/ workspace.");
        }

        private static string BuildStructuredRunSummary(PipelineContext context)
        {
            long totalDurationMs = 0;
            long totalMemoryDeltaBytes = 0;
            int sumPerStagePointDelta = 0;
            foreach (PipelineContext.StageExecutionMetric m in context.StageMetrics)
            {
                totalDurationMs += m.DurationMs;
                totalMemoryDeltaBytes += m.MemoryAfterBytes - m.MemoryBeforeBytes;
                sumPerStagePointDelta += m.OutputPoints - m.InputPoints;
            }

            int? pipelineFirstInputPoints = null;
            int? pipelineLastOutputPoints = null;
            if (context.StageMetrics.Count > 0)
            {
                pipelineFirstInputPoints = context.StageMetrics[0].InputPoints;
                pipelineLastOutputPoints = context.StageMetrics[^1].OutputPoints;
            }

            var summary = new
            {
                inputPoints = context.InputCloud?.Count ?? 0,
                reducedPoints = context.ReducedCloud?.Count ?? 0,
                pointsWithNormals = context.PointsWithNormals?.Count ?? 0,
                segments = context.Segments?.Count ?? 0,
                segmentFeatureRows = context.SegmentFeatures?.Count ?? 0,
                segmentClassifications = context.SegmentClassifications?.Count ?? 0,
                stageMetrics = context.StageMetrics,
                stageMetricsTotals = new
                {
                    totalDurationMs,
                    totalMemoryDeltaBytes,
                    pipelineFirstInputPoints,
                    pipelineLastOutputPoints,
                    sumPerStagePointDelta
                }
            };

            return JsonSerializer.Serialize(summary, new JsonSerializerOptions
            {
                WriteIndented = true
            });
        }

        private static string ResolveDefaultInputPath()
        {
            string current = Directory.GetCurrentDirectory();
            DirectoryInfo? directory = new DirectoryInfo(current);

            while (directory != null)
            {
                string[] candidates =
                {
                    Path.Combine(directory.FullName, "room.xyz"),
                    Path.Combine(directory.FullName, "PointCloudPipeline", "room.xyz")
                };

                foreach (string candidate in candidates)
                {
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }

                directory = directory.Parent;
            }

            return Path.Combine(current, "PointCloudPipeline", "room.xyz");
        }
    }
}
