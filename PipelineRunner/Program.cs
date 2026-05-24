using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PointCloudEngine.IO;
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
    ///   3. Scan-quality preflight on the reduced cloud when semantic handoff requires it
    ///   4. Normal estimation
    ///   5. Optional DBSCAN noise removal (flag)
    ///   6. Region growing segmentation
    ///   7. PCA feature preparation
    ///   8. Optional Tier-B segment classification (flag)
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
                    new DensityReductionStage()
                };

                if (config.RequiresScanQualityPreflight)
                {
                    stages.Add(new ScanQualityPreflightStage());
                }

                stages.Add(new NormalEstimationStage());
                stages.Add(new DbscanNoiseRemovalStage());
                stages.Add(new RegionGrowingStage());
                stages.Add(new PcaFeatureExtractionStage());
                stages.Add(new SegmentClassificationStage());

                var context = new PipelineContext(config, logger);
                InitializeReservedArtifactPaths(context);
                var pipeline = new PipelineExecutor(stages);

                SidecarManager.EnsureSidecarAvailable(context, ResolveRepoRoot());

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
            Console.WriteLine("  PointCloudPipeline - Active Finish-Surface Flow ");
            Console.WriteLine("==============================================");
            Console.WriteLine();
        }

        private static void PrintConfigurationSummary(PipelineConfig config, IPipelineLogger logger)
        {
            logger.Info("Pipeline configuration:");
            logger.Info($"  Input file: {Path.GetFullPath(config.InputFilePath)}");
            logger.Info($"  Input format: {config.InputFormat}");
            logger.Info($"  Output directory: {Path.GetFullPath(config.OutputDirectory)}");
            logger.Info($"  Partition threshold: {config.Partitioning.ThresholdPointCount:N0} points");
            logger.Info($"  Partition size: {(config.Partitioning.PartitionSizePoints.HasValue ? config.Partitioning.PartitionSizePoints.Value.ToString("N0") : "<auto>")}");
            logger.Info($"  Registration mode: {config.Registration.Mode}");
            logger.Info($"  Source scan ID: {(string.IsNullOrWhiteSpace(config.Registration.SourceScanId) ? "<auto>" : config.Registration.SourceScanId)}");
            logger.Info($"  Density mode: {config.DensityReduction.Mode}");
            logger.Info($"  Voxel size: {config.DensityReduction.VoxelSize:F3} m");

            if (config.DensityReduction.Mode == DensityReductionMode.Hybrid)
            {
                logger.Info($"  Minimum distance pass: {config.DensityReduction.MinimumDistance:F3} m");
            }

            logger.Info($"  Normal K: {config.NormalEstimation.KNeighbors}");
            logger.Info($"  Segment K: {config.RegionGrowing.KNeighbors}");
            logger.Info($"  Segment angle threshold: {config.RegionGrowing.AngleThresholdDegrees} degrees");
            logger.Info($"  Segment color boundary: {(config.RegionGrowing.EnableColorBoundary ? $"{config.RegionGrowing.ColorBoundaryThreshold:F1} RGB distance" : "disabled")}");
            logger.Info($"  PCA feature extraction: {(config.FeatureExtraction.EnablePcaFeatureExtraction ? "enabled" : "disabled")}");
            logger.Info($"  Preflight thresholds: {config.Preflight.ScanQualityThresholdsPath}");
            logger.Info($"  Preflight voxel size: {config.Preflight.VoxelSize:F3} m");
            logger.Info($"  Preflight artifact override: {(string.IsNullOrWhiteSpace(config.FeatureExtraction.PreflightArtifactPath) ? "<none>" : config.FeatureExtraction.PreflightArtifactPath)}");
            logger.Info($"  Tier-B thresholds: {config.FeatureExtraction.TierBThresholdsPath}");
            logger.Info($"  Intermediate artifacts: {(config.OutputArtifacts.WriteFilteredCloud || config.OutputArtifacts.WriteNormals || config.OutputArtifacts.WriteSegments ? "enabled" : "disabled")}");
            logger.Info($"  BIM-Net endpoint: {config.BimNetEndpoint}");
            logger.Info($"  Dense BIM-Net blocks: {(config.DenseBimNet.Enabled ? "enabled" : "disabled")}");
            logger.Info($"  Dense BIM-Net endpoint: {config.DenseBimNet.Endpoint}");
            logger.Info($"  Dense BIM-Net voxel/grid/overlap: {config.DenseBimNet.VoxelSizeM:F3} m / {config.DenseBimNet.GridSize} / {config.DenseBimNet.OverlapRatio:P0}");
            logger.Info($"  BIM-Net Conda env: {config.CondaEnvName}");
            logger.Info($"  BIM-Net sidecar port: {config.Sidecar.SidecarPort}");
            logger.Info($"  BIM-Net health polling: every {config.Sidecar.HealthPollIntervalSeconds}s for up to {config.Sidecar.HealthPollTimeoutSeconds}s");
            logger.Info($"  Tier-A confidence threshold: {config.TierAConfidenceThreshold:F2}");
            logger.Info($"  Export mode: {config.ExportMode}");
            logger.Info($"  Layout rules: {config.Layout.RulesPath}");
            logger.Info($"  BIM export config: {config.BimExport.ConfigPath}");
            logger.Info($"  Project transform: {(string.IsNullOrWhiteSpace(config.BimExport.ProjectTransformPath) ? "<identity/default>" : config.BimExport.ProjectTransformPath)}");
            logger.Info($"  Final export minimum confidence: {config.BimExport.FinalExportMinConfidence:F2}");
            logger.Info(config.DenseBimNet.Enabled
                ? "  Active classifier path: geometric rules authoritative; dense BIM-Net comparison artifacts only"
                : "  Active classifier path: geometric rules authoritative; learned sidecars do not override labels");
            if (config.ExportMode == ExportMode.Revit || config.ExportMode == ExportMode.Both)
            {
                logger.Info("  Phase-2 stub, skipping.");
            }

            logger.Info(string.Empty);
        }

        private static void InitializeReservedArtifactPaths(PipelineContext context)
        {
            context.IngestReportPath = context.ResolveArtifactPath(ArtifactSchemas.IngestReportSuffix);
            context.CleaningReportPath = context.ResolveArtifactPath(ArtifactSchemas.CleaningReportSuffix);
            context.RegistrationReportPath = context.ResolveArtifactPath(ArtifactSchemas.RegistrationReportSuffix);
            context.LayoutCandidatesPath = context.ResolveArtifactPath(ArtifactSchemas.LayoutCandidatesSuffix);
            context.LayoutGraphPath = context.ResolveArtifactPath(ArtifactSchemas.LayoutGraphSuffix);
            context.SpaceCandidatesPath = context.ResolveArtifactPath(ArtifactSchemas.SpaceCandidatesSuffix);
            context.OpeningCandidatesPath = context.ResolveArtifactPath(ArtifactSchemas.OpeningCandidatesSuffix);
            context.HvacFitsPath = context.ResolveArtifactPath(ArtifactSchemas.HvacFitsSuffix);
            context.BimHandoffPath = context.ResolveArtifactPath(ArtifactSchemas.BimHandoffSuffix);
            context.RevitBimQaPath = context.ResolveArtifactPath(ArtifactSchemas.RevitBimQaSuffix);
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

            Console.WriteLine($"  BIM-Net sidecar available: {context.SidecarAvailable}");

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
                sidecarAvailable = context.SidecarAvailable,
                input = new
                {
                    format = context.Config.InputFormat.ToString(),
                    sourceScanId = context.Config.Registration.SourceScanId
                },
                geometricRuleConfig = new
                {
                    partitionThresholdPointCount = context.Config.Partitioning.ThresholdPointCount,
                    partitionSizePoints = context.Config.Partitioning.PartitionSizePoints,
                    registrationMode = context.Config.Registration.Mode.ToString(),
                    layoutRulesPath = context.Config.Layout.RulesPath,
                    bimExportConfigPath = context.Config.BimExport.ConfigPath,
                    projectTransformPath = context.Config.BimExport.ProjectTransformPath,
                    finalExportMinConfidence = context.Config.BimExport.FinalExportMinConfidence
                },
                reservedArtifactPaths = new
                {
                    context.IngestReportPath,
                    context.CleaningReportPath,
                    context.RegistrationReportPath,
                    context.LayoutCandidatesPath,
                    context.LayoutGraphPath,
                    context.SpaceCandidatesPath,
                    context.OpeningCandidatesPath,
                    context.HvacFitsPath,
                    context.BimHandoffPath,
                    context.RevitBimQaPath
                },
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

        private static string ResolveRepoRoot()
        {
            string start = AppContext.BaseDirectory;
            DirectoryInfo? directory = new DirectoryInfo(start);

            while (directory != null)
            {
                string marker = Path.Combine(directory.FullName, "ml", "bimnet_worker.py");
                if (File.Exists(marker))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return Directory.GetCurrentDirectory();
        }

        private static class SidecarManager
        {
            public static void EnsureSidecarAvailable(PipelineContext context, string repoRoot)
            {
                Uri activeEndpoint = context.Config.DenseBimNet.Enabled
                    ? context.Config.DenseBimNet.Endpoint
                    : context.Config.Sidecar.BimNetEndpoint;
                Uri healthUri = BuildHealthUri(activeEndpoint);
                IPipelineLogger log = context.Logger;
                context.SidecarAvailable = false;

                if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2)))
                {
                    context.SidecarAvailable = true;
                    log.Info("BIM-Net sidecar health check succeeded (existing process).");
                    return;
                }

                TimeSpan pollInterval = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollIntervalSeconds);
                TimeSpan pollTimeout = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollTimeoutSeconds);

                if (!activeEndpoint.IsLoopback)
                {
                    log.Info($"BIM-Net endpoint {activeEndpoint} is not loopback; auto-launch skipped and endpoint will only be polled.");
                    if (PollUntilReady(healthUri, pollInterval, pollTimeout))
                    {
                        context.SidecarAvailable = true;
                        log.Info("BIM-Net sidecar became reachable while polling non-loopback endpoint.");
                        return;
                    }

                    WarnTierBOnly(log);
                    return;
                }

                string condaEnv = context.Config.Sidecar.CondaEnvName;
                int launchPort = context.Config.Sidecar.SidecarPort;
                string arguments =
                    $"run -n {condaEnv} uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port {launchPort}";
                log.Info($"BIM-Net sidecar launch port resolved from runtime config: {launchPort}");

                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = "conda",
                        Arguments = arguments,
                        WorkingDirectory = repoRoot,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };

                    Process? proc = Process.Start(psi);
                    if (proc != null)
                    {
                        _ = Task.Run(() => DrainStream(proc.StandardOutput));
                        _ = Task.Run(() => DrainStream(proc.StandardError));
                    }

                    log.Info($"Started BIM-Net sidecar: conda {arguments}");
                }
                catch (Exception ex)
                {
                    log.Info($"WARNING: Failed to start BIM-Net sidecar process: {ex.Message}");
                }

                if (PollUntilReady(healthUri, pollInterval, pollTimeout))
                {
                    context.SidecarAvailable = true;
                    log.Info("BIM-Net sidecar became reachable after launch/poll.");
                    return;
                }

                WarnTierBOnly(log);
            }

            private static void DrainStream(StreamReader reader)
            {
                try
                {
                    while (reader.ReadLine() != null)
                    {
                    }
                }
                catch
                {
                    // ignore
                }
            }

            private static Uri BuildHealthUri(Uri predictEndpoint)
            {
                var builder = new UriBuilder(predictEndpoint)
                {
                    Host = predictEndpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                        ? "127.0.0.1"
                        : predictEndpoint.Host,
                    Path = "/health",
                    Query = string.Empty
                };

                return builder.Uri;
            }

            private static bool PollUntilReady(Uri healthUri, TimeSpan pollInterval, TimeSpan pollTimeout)
            {
                DateTime deadline = DateTime.UtcNow.Add(pollTimeout);
                while (DateTime.UtcNow < deadline)
                {
                    if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2)))
                    {
                        return true;
                    }

                    TimeSpan remaining = deadline - DateTime.UtcNow;
                    if (remaining <= TimeSpan.Zero)
                    {
                        break;
                    }

                    Thread.Sleep(remaining < pollInterval ? remaining : pollInterval);
                }

                return false;
            }

            private static bool TryPollHealth(Uri healthUri, TimeSpan timeout)
            {
                try
                {
                    using var client = new HttpClient
                    {
                        Timeout = timeout
                    };

                    using HttpResponseMessage response = client.GetAsync(healthUri).GetAwaiter().GetResult();
                    return response.IsSuccessStatusCode;
                }
                catch
                {
                    return false;
                }
            }

            private static void WarnTierBOnly(IPipelineLogger log)
            {
                log.Info("WARNING: BIM-Net sidecar unavailable - Tier-B only.");
            }
        }
    }
}
