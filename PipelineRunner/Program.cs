using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PointCloudEngine.IO;
using PointCloudEngine.Classification;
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
    ///   8. Optional semantic segment classification (flag)
    ///   9. BIM handoff export for IFC and AI-assisted Revit review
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
                stages.Add(new BimExportStage());

                var context = new PipelineContext(config, logger);
                InitializeReservedArtifactPaths(context);
                var pipeline = new PipelineExecutor(stages);

                if (config.ShouldAttemptRandLa)
                {
                    SidecarManager.EnsureSidecarAvailable(context, ResolveRepoRoot());
                }
                else
                {
                    logger.Info("RandLA worker skipped by classification mode.");
                }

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
            logger.Info($"  Segment orientation boundary: {(config.RegionGrowing.EnableOrientationBoundary ? $"horizontal |Nz| >= {config.RegionGrowing.OrientationHorizontalNormalZMin:F2}, vertical |Nz| <= {config.RegionGrowing.OrientationVerticalNormalZMax:F2}" : "disabled")}");
            logger.Info($"  Segment plane boundary: {(config.RegionGrowing.EnablePlaneBoundary ? $"{config.RegionGrowing.PlaneOffsetThreshold:F3} m local offset" : "disabled")}");
            logger.Info($"  PCA feature extraction: {(config.FeatureExtraction.EnablePcaFeatureExtraction ? "enabled" : "disabled")}");
            logger.Info($"  Classification mode: {config.FeatureExtraction.ClassificationMode}");
            logger.Info($"  Preflight thresholds: {config.Preflight.ScanQualityThresholdsPath}");
            logger.Info($"  Preflight voxel size: {config.Preflight.VoxelSize:F3} m");
            logger.Info($"  Preflight artifact override: {(string.IsNullOrWhiteSpace(config.FeatureExtraction.PreflightArtifactPath) ? "<none>" : config.FeatureExtraction.PreflightArtifactPath)}");
            logger.Info($"  Tier-B thresholds: {config.FeatureExtraction.TierBThresholdsPath}");
            logger.Info($"  Intermediate artifacts: {(config.OutputArtifacts.WriteFilteredCloud || config.OutputArtifacts.WriteNormals || config.OutputArtifacts.WriteSegments ? "enabled" : "disabled")}");
            logger.Info($"  BIM-Net endpoint: {config.BimNetEndpoint}");
            logger.Info($"  RandLA endpoint: {config.RandLaEndpoint}");
            logger.Info($"  RandLA label space: {config.RandLa.LabelSpace}");
            logger.Info($"  RandLA request timeout: {config.RandLa.RequestTimeoutSeconds}s");
            logger.Info($"  RandLA max points per pass: {config.RandLa.MaxPointsPerPass:N0}");
            logger.Info($"  RandLA min coverage ratio: {config.RandLa.MinimumCoverageRatio:F2}");
            logger.Info($"  RandLA min winning vote ratio: {config.RandLa.MinimumWinningVoteRatio:F2}");
            logger.Info($"  RandLA min mean confidence: {config.RandLa.MinimumMeanConfidence:F2}");
            logger.Info($"  Dense BIM-Net blocks: {(config.DenseBimNet.Enabled ? "enabled" : "disabled")}");
            logger.Info($"  Dense BIM-Net endpoint: {config.DenseBimNet.Endpoint}");
            logger.Info($"  Dense BIM-Net voxel/grid/overlap: {config.DenseBimNet.VoxelSizeM:F3} m / {config.DenseBimNet.GridSize} / {config.DenseBimNet.OverlapRatio:P0}");
            logger.Info($"  RandLA checkpoint root: {Path.GetFullPath(config.Sidecar.CheckpointRoot)}");
            logger.Info($"  RandLA checkpoint area: {config.Sidecar.CheckpointArea}");
            logger.Info($"  RandLA checkpoint snapshot override: {(string.IsNullOrWhiteSpace(config.Sidecar.CheckpointSnapshot) ? "<auto>" : config.Sidecar.CheckpointSnapshot)}");
            logger.Info($"  RandLA worker backend: {config.Sidecar.Backend}");
            logger.Info($"  RandLA multiblock profile: {config.Sidecar.RandLaMultiblockProfile}");
            logger.Info($"  RandLA multiblock coverage target: {config.Sidecar.RandLaMultiblockCoverageTarget:P0}");
            logger.Info($"  RandLA multiblock max blocks: {config.Sidecar.RandLaMultiblockMaxBlocks}");
            logger.Info($"  RandLA multiblock center voxel size: {config.Sidecar.RandLaMultiblockCenterVoxelSize:F3} m");
            logger.Info($"  RandLA multiblock min new points: {config.Sidecar.RandLaMultiblockMinNewPoints:N0}");
            logger.Info($"  RandLA Conda env: {config.CondaEnvName}");
            logger.Info($"  RandLA Conda executable: {config.Sidecar.CondaExecutable}");
            logger.Info($"  RandLA TF1 Conda executable: {config.Sidecar.Tf1CondaExecutable}");
            logger.Info($"  RandLA TF1 env: {config.Sidecar.Tf1EnvName}");
            logger.Info($"  RandLA sidecar port: {config.Sidecar.SidecarPort}");
            logger.Info($"  RandLA health polling: every {config.Sidecar.HealthPollIntervalSeconds}s for up to {config.Sidecar.HealthPollTimeoutSeconds}s");
            logger.Info($"  Tier-A confidence threshold: {config.TierAConfidenceThreshold:F2}");
            logger.Info($"  Export mode: {config.ExportMode}");
            logger.Info($"  Layout rules: {config.Layout.RulesPath}");
            logger.Info($"  BIM export config: {config.BimExport.ConfigPath}");
            logger.Info($"  Project context: {config.BimExport.ProjectContextPath}");
            logger.Info($"  Project transform: {(string.IsNullOrWhiteSpace(config.BimExport.ProjectTransformPath) ? "<identity/default>" : config.BimExport.ProjectTransformPath)}");
            logger.Info($"  Final export minimum confidence: {config.BimExport.FinalExportMinConfidence:F2}");
            logger.Info(config.DenseBimNet.Enabled
                ? "  Active classifier path: RandLA scene worker + geometric-rule fallback + dense BIM-Net comparison artifacts"
                : "  Active classifier path: RandLA scene worker + geometric-rule fallback");
            if (config.ExportMode == ExportMode.Revit || config.ExportMode == ExportMode.Both)
            {
                logger.Info("  Revit authoring remains Phase-2; AI Revit review handoff is emitted for confirmed downstream drawing.");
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
            context.AiRevitReviewPath = context.ResolveArtifactPath(ArtifactSchemas.AiRevitReviewSuffix);
            context.IfcExportPath = context.ResolveArtifactPath(ArtifactSchemas.IfcBuildingSuffix);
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

            Console.WriteLine($"  RandLA worker available: {context.SidecarAvailable}");
            if (!string.IsNullOrWhiteSpace(context.ActiveCheckpointArea))
            {
                Console.WriteLine($"  Active checkpoint: {context.ActiveCheckpointArea}/{context.ActiveCheckpointSnapshot}");
            }
            if (!string.IsNullOrWhiteSpace(context.SidecarBackend))
            {
                Console.WriteLine($"  Worker backend: {context.SidecarBackend}");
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
            Console.WriteLine("Next tuning step: refine scan-quality thresholds, coverage targets, and worker launch defaults for learned RandLA production runs.");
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
                classificationMode = context.Config.FeatureExtraction.ClassificationMode.ToString(),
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
                    projectContextPath = context.Config.BimExport.ProjectContextPath,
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
                    context.AiRevitReviewPath,
                    context.IfcExportPath,
                    context.RevitBimQaPath
                },
                sidecarBackend = context.SidecarBackend,
                checkpointArea = context.ActiveCheckpointArea,
                checkpointSnapshot = context.ActiveCheckpointSnapshot,
                randLaFusion = new
                {
                    labelSpace = context.Config.RandLa.LabelSpace,
                    requestTimeoutSeconds = context.Config.RandLa.RequestTimeoutSeconds,
                    maxPointsPerPass = context.Config.RandLa.MaxPointsPerPass,
                    minimumCoverageRatio = context.Config.RandLa.MinimumCoverageRatio,
                    minimumWinningVoteRatio = context.Config.RandLa.MinimumWinningVoteRatio,
                    minimumMeanConfidence = context.Config.RandLa.MinimumMeanConfidence,
                    multiblockProfile = context.Config.Sidecar.RandLaMultiblockProfile,
                    multiblockCoverageTarget = context.Config.Sidecar.RandLaMultiblockCoverageTarget,
                    multiblockMaxBlocks = context.Config.Sidecar.RandLaMultiblockMaxBlocks,
                    multiblockCenterVoxelSize = context.Config.Sidecar.RandLaMultiblockCenterVoxelSize,
                    multiblockMinNewPoints = context.Config.Sidecar.RandLaMultiblockMinNewPoints,
                    endpoint = context.Config.RandLaEndpoint.ToString(),
                    tierAConfidenceThreshold = context.Config.TierAConfidenceThreshold,
                    tierAThresholdControlsRandLaMeanConfidence = false,
                    geometryPlausibilityGate = "audit_only_for_priority_model_labels",
                    fallbackPolicy = "soft_model_priority_for_non_clutter_door_beam_column_wall_window_else_tier_b_for_nonpriority_or_unavailable_invalid_evidence"
                },
                learnedInferenceDegraded = context.LearnedInferenceDegraded,
                learnedInferenceDegradedReason = context.LearnedInferenceDegradedReason,
                randLaPredictionPointCount = context.RandLaPrediction?.Predictions.Count ?? 0,
                randLaPredictionLabelSpace = context.RandLaPrediction?.LabelSpace,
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
                string randLaMarker = Path.Combine(directory.FullName, "ml", "randla_worker.py");
                if (File.Exists(randLaMarker))
                {
                    return directory.FullName;
                }

                string bimNetMarker = Path.Combine(directory.FullName, "ml", "bimnet_worker.py");
                if (File.Exists(bimNetMarker))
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
                Uri healthUri = BuildHealthUri(context.Config.RandLaEndpoint);
                Uri predictUri = BuildLoopbackUri(context.Config.RandLaEndpoint);
                IPipelineLogger log = context.Logger;
                context.SidecarAvailable = false;

                if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2), out RandLaWorkerHealth? existingHealth))
                {
                    if (!WorkerHealthMatchesConfig(existingHealth, context, out string mismatchReason))
                    {
                        log.Info($"WARNING: Existing RandLA worker health check passed, but worker config is incompatible: {mismatchReason}");
                    }
                    else if (TryProbePredictRoute(predictUri, TimeSpan.FromSeconds(2), out string predictProbeStatus))
                    {
                        context.SidecarAvailable = true;
                        ApplyHealth(context, existingHealth);
                        log.Info("RandLA worker health check succeeded (existing process).");
                        return;
                    }

                    else
                    {
                        log.Info($"WARNING: Existing RandLA worker health check passed, but predict route is incompatible: {predictProbeStatus}");
                    }
                }

                TimeSpan pollInterval = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollIntervalSeconds);
                TimeSpan pollTimeout = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollTimeoutSeconds);

                if (!context.Config.RandLaEndpoint.IsLoopback)
                {
                    log.Info($"RandLA endpoint {context.Config.RandLaEndpoint} is not loopback; auto-launch skipped and endpoint will only be polled.");
                    if (PollUntilReady(healthUri, predictUri, context, pollInterval, pollTimeout, out RandLaWorkerHealth? remoteHealth))
                    {
                        context.SidecarAvailable = true;
                        ApplyHealth(context, remoteHealth);
                        log.Info("RandLA worker became reachable while polling non-loopback endpoint.");
                        return;
                    }

                    WarnTierBOnly(log);
                    return;
                }

                string condaEnv = context.Config.Sidecar.CondaEnvName;
                string condaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(context.Config.Sidecar.CondaExecutable);
                int launchPort = context.Config.RandLaEndpoint.Port > 0
                    ? context.Config.RandLaEndpoint.Port
                    : context.Config.Sidecar.SidecarPort;
                string arguments =
                    $"run -n {condaEnv} uvicorn ml.randla_worker:app --host 127.0.0.1 --port {launchPort}";
                log.Info($"RandLA worker launch port resolved from effective RandLA endpoint: {launchPort}");

                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = condaExecutable,
                        Arguments = arguments,
                        WorkingDirectory = repoRoot,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    string checkpointRoot = RandLaRuntimeResolver.ResolveCheckpointRoot(repoRoot, context.Config.Sidecar.CheckpointRoot);
                    string checkpointArea = RandLaRuntimeResolver.ResolveCheckpointArea(checkpointRoot, context.Config.Sidecar.CheckpointArea);
                    string tf1CondaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(context.Config.Sidecar.Tf1CondaExecutable);

                    psi.Environment["RANDLA_CHECKPOINT_ROOT"] = checkpointRoot;
                    psi.Environment["RANDLA_CHECKPOINT_AREA"] = checkpointArea;
                    psi.Environment["RANDLA_BACKEND"] = context.Config.Sidecar.Backend;
                    psi.Environment["RANDLA_TF1_CONDA_EXE"] = tf1CondaExecutable;
                    psi.Environment["RANDLA_TF1_ENV_NAME"] = context.Config.Sidecar.Tf1EnvName;
                    psi.Environment["RANDLA_MULTIBLOCK_PROFILE"] = context.Config.Sidecar.RandLaMultiblockProfile;
                    psi.Environment["RANDLA_MULTIBLOCK_COVERAGE_TARGET"] = context.Config.Sidecar.RandLaMultiblockCoverageTarget.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    psi.Environment["RANDLA_MULTIBLOCK_MAX_BLOCKS"] = context.Config.Sidecar.RandLaMultiblockMaxBlocks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    psi.Environment["RANDLA_MULTIBLOCK_CENTER_VOXEL_SIZE"] = context.Config.Sidecar.RandLaMultiblockCenterVoxelSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    psi.Environment["RANDLA_MULTIBLOCK_MIN_NEW_POINTS"] = context.Config.Sidecar.RandLaMultiblockMinNewPoints.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(context.Config.Sidecar.CheckpointSnapshot))
                    {
                        psi.Environment["RANDLA_CHECKPOINT_SNAPSHOT"] = context.Config.Sidecar.CheckpointSnapshot!;
                    }
                    psi.Environment["RANDLA_LABEL_SPACE"] = context.Config.RandLa.LabelSpace;
                    psi.Environment["RANDLA_MAX_POINTS_PER_PASS"] = context.Config.RandLa.MaxPointsPerPass.ToString();

                    Process? proc = Process.Start(psi);
                    if (proc != null)
                    {
                        _ = Task.Run(() => DrainStream(proc.StandardOutput));
                        _ = Task.Run(() => DrainStream(proc.StandardError));
                    }

                    log.Info($"Started RandLA worker: {condaExecutable} {arguments}");
                }
                catch (Exception ex)
                {
                    log.Info($"WARNING: Failed to start RandLA worker process: {ex.Message}");
                }

                if (PollUntilReady(healthUri, predictUri, context, pollInterval, pollTimeout, out RandLaWorkerHealth? launchedHealth))
                {
                    context.SidecarAvailable = true;
                    ApplyHealth(context, launchedHealth);
                    log.Info("RandLA worker became reachable after launch/poll.");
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
                var builder = new UriBuilder(BuildLoopbackUri(predictEndpoint))
                {
                    Path = "/health",
                    Query = string.Empty
                };

                return builder.Uri;
            }

            private static Uri BuildLoopbackUri(Uri endpoint)
            {
                var builder = new UriBuilder(endpoint)
                {
                    Host = endpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                        ? "127.0.0.1"
                        : endpoint.Host
                };

                return builder.Uri;
            }

            private static bool PollUntilReady(
                Uri healthUri,
                Uri predictUri,
                PipelineContext context,
                TimeSpan pollInterval,
                TimeSpan pollTimeout,
                out RandLaWorkerHealth? health)
            {
                health = null;
                DateTime deadline = DateTime.UtcNow.Add(pollTimeout);
                while (DateTime.UtcNow < deadline)
                {
                    if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2), out health) &&
                        WorkerHealthMatchesConfig(health, context, out _) &&
                        TryProbePredictRoute(predictUri, TimeSpan.FromSeconds(2), out _))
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

            private static bool TryPollHealth(Uri healthUri, TimeSpan timeout, out RandLaWorkerHealth? health)
            {
                health = null;
                try
                {
                    using var client = new HttpClient
                    {
                        Timeout = timeout
                    };

                    using HttpResponseMessage response = client.GetAsync(healthUri).GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                    {
                        return false;
                    }

                    string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    health = JsonSerializer.Deserialize<RandLaWorkerHealth>(
                        body,
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        });
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            private static bool WorkerHealthMatchesConfig(
                RandLaWorkerHealth? health,
                PipelineContext context,
                out string reason)
            {
                string expectedBackend = context.Config.Sidecar.Backend;
                string actualBackend = string.IsNullOrWhiteSpace(health?.Backend)
                    ? "randla_worker"
                    : health!.Backend!;
                if (!string.Equals(actualBackend, expectedBackend, StringComparison.OrdinalIgnoreCase))
                {
                    reason = $"backend '{actualBackend}' does not match requested backend '{expectedBackend}'";
                    return false;
                }

                string expectedArea = context.Config.Sidecar.CheckpointArea;
                string actualArea = health?.CheckpointArea ?? string.Empty;
                if (!RandLaRuntimeResolver.CheckpointAreasMatch(actualArea, expectedArea))
                {
                    reason = $"checkpoint area '{actualArea}' does not match requested area '{expectedArea}'";
                    return false;
                }

                reason = string.Empty;
                return true;
            }

            private static bool TryProbePredictRoute(Uri predictUri, TimeSpan timeout, out string status)
            {
                status = string.Empty;
                try
                {
                    using var client = new HttpClient
                    {
                        Timeout = timeout
                    };

                    using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
                    using HttpResponseMessage response = client.PostAsync(predictUri, content).GetAwaiter().GetResult();
                    if (response.StatusCode == System.Net.HttpStatusCode.NotFound ||
                        response.StatusCode == System.Net.HttpStatusCode.MethodNotAllowed)
                    {
                        status = $"{(int)response.StatusCode} {response.ReasonPhrase}";
                        return false;
                    }

                    status = $"{(int)response.StatusCode} {response.ReasonPhrase}";
                    return true;
                }
                catch (Exception ex)
                {
                    status = ex.Message;
                    return false;
                }
            }

            private static void ApplyHealth(PipelineContext context, RandLaWorkerHealth? health)
            {
                if (health == null)
                {
                    return;
                }

                context.ActiveCheckpointArea = health.CheckpointArea;
                context.ActiveCheckpointSnapshot = health.CheckpointSnapshot;
                context.SidecarBackend = string.IsNullOrWhiteSpace(health.Backend) ? "randla_worker" : health.Backend;
                if (!string.IsNullOrWhiteSpace(health.Detail))
                {
                    context.Logger.Info($"RandLA worker detail: {health.Detail}");
                }
                context.Logger.Info($"RandLA worker checkpoint: {health.CheckpointArea}/{health.CheckpointSnapshot} ({health.CheckpointFormat})");
            }

            private static string ResolveWorkerPath(string repoRoot, string path)
            {
                if (Path.IsPathRooted(path))
                {
                    return Path.GetFullPath(path);
                }

                return Path.GetFullPath(Path.Combine(repoRoot, path));
            }

            private static void WarnTierBOnly(IPipelineLogger log)
            {
                log.Info("WARNING: RandLA worker unavailable - Tier-B only.");
            }
        }
    }
}
