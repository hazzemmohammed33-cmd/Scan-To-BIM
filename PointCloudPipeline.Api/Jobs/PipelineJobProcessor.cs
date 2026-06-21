using Microsoft.Extensions.Options;
using System.Text.Json;
using PointCloudEngine.Pipeline;
using PointCloudEngine.Pipeline.Stages;

namespace PointCloudPipeline.Api.Jobs
{
    public sealed class PipelineJobProcessor : BackgroundService
    {
        private readonly IJobQueue _queue;
        private readonly IJobRepository _repository;
        private readonly ApiJobOptions _options;
        private readonly ILogger<PipelineJobProcessor> _logger;
        private readonly ILogger<RevitArtifactPreparationService> _revitArtifactLogger;
        private readonly SemaphoreSlim _concurrencyGate;

        public PipelineJobProcessor(
            IJobQueue queue,
            IJobRepository repository,
            IOptions<ApiJobOptions> options,
            ILogger<PipelineJobProcessor> logger,
            ILogger<RevitArtifactPreparationService> revitArtifactLogger)
        {
            _queue = queue;
            _repository = repository;
            _logger = logger;
            _revitArtifactLogger = revitArtifactLogger;
            _options = options.Value;
            _concurrencyGate = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrentJobs), Math.Max(1, _options.MaxConcurrentJobs));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                string jobId = await _queue.DequeueAsync(stoppingToken);
                await _concurrencyGate.WaitAsync(stoppingToken);

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await ProcessOneJobAsync(jobId, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Unhandled exception while processing job {JobId}", jobId);
                    }
                    finally
                    {
                        _concurrencyGate.Release();
                    }
                }, stoppingToken);
            }
        }

        private async Task ProcessOneJobAsync(string jobId, CancellationToken cancellationToken)
        {
            JobRecord? job = await _repository.GetAsync(jobId, cancellationToken);
            if (job is null)
            {
                _logger.LogWarning("Skipping unknown job id: {JobId}", jobId);
                return;
            }

            job.Status = JobStatus.Running;
            job.StartedAtUtc = DateTimeOffset.UtcNow;
            job.ProgressPercent = 0;
            job.ProgressStage = "Starting pipeline";
            await _repository.UpdateAsync(job, cancellationToken);

            try
            {
                string outputDirectory = Path.GetFullPath(job.OutputDirectory);
                Directory.CreateDirectory(outputDirectory);

                var logger = new ConsolePipelineLogger();
                var context = new PipelineContext(job.PipelineConfig, logger);
                var stages = new List<IPipelineStage>
                {
                    new ReadPointCloudStage(),
                    new DensityReductionStage()
                };

                if (job.PipelineConfig.RequiresScanQualityPreflight)
                {
                    stages.Add(new ScanQualityPreflightStage());
                }

                stages.AddRange(new IPipelineStage[]
                {
                    new NormalEstimationStage(),
                    new DbscanNoiseRemovalStage(),
                    new RegionGrowingStage(),
                    new PcaFeatureExtractionStage(),
                    new SegmentClassificationStage(),
                    new BimExportStage()
                });

                job.Stage = JobStage.Pipeline;
                await _repository.UpdateAsync(job, cancellationToken);
                var executor = new PipelineExecutor(stages);
                job.RandLaStatus = job.PipelineConfig.ShouldAttemptRandLa ? "pending" : "skipped";
                job.RandLaDetail = job.PipelineConfig.ShouldAttemptRandLa
                    ? "Waiting for RandLA classification."
                    : "RandLA was skipped by the selected classification mode.";
                ApiRandLaSidecarManager.EnsureSidecarAvailable(context);
                int totalWorkUnits = stages.Count + 2;
                await executor.ExecuteAsync(context, async progress =>
                {
                    if (progress.StageName == "Segment classification" &&
                        progress.CompletedStages < stages.Count)
                    {
                        job.RandLaStatus = job.PipelineConfig.ShouldAttemptRandLa ? "running" : "skipped";
                    }

                    if (progress.CompletedStages > 0 &&
                        stages[progress.CompletedStages - 1].Name == "Segment classification")
                    {
                        if (!job.PipelineConfig.ShouldAttemptRandLa)
                        {
                            job.RandLaStatus = "skipped";
                        }
                        else if (context.LearnedInferenceDegraded || context.RandLaPrediction is null)
                        {
                            job.RandLaStatus = "failed";
                            job.RandLaDetail = context.LearnedInferenceDegradedReason
                                ?? "RandLA did not return a usable prediction; geometry fallback was used.";
                        }
                        else
                        {
                            job.RandLaStatus = "succeeded";
                            job.RandLaDetail =
                                $"RandLA completed with checkpoint {context.ActiveCheckpointArea}/{context.ActiveCheckpointSnapshot}.";
                        }
                    }

                    job.ProgressPercent = (int)Math.Round(
                        progress.CompletedStages * 100d / totalWorkUnits,
                        MidpointRounding.AwayFromZero);
                    job.ProgressStage = progress.StageName;
                    await _repository.UpdateAsync(job, cancellationToken);
                });

                var revitArtifacts = new RevitArtifactPreparationService(_options, _revitArtifactLogger);
                job.Stage = JobStage.RevitReview;
                job.ProgressStage = "Preparing Revit review artifacts";
                await _repository.UpdateAsync(job, cancellationToken);
                await revitArtifacts.PrepareAsync(context, job.ProcessingDirectives, cancellationToken);
                PopulatePlanningStatus(job, context.ResolveArtifactPath("ai_revit_action_plan.json"));
                job.ProgressPercent = (int)Math.Round(
                    (stages.Count + 1) * 100d / totalWorkUnits,
                    MidpointRounding.AwayFromZero);
                job.ProgressStage = "Publishing artifacts";
                await _repository.UpdateAsync(job, cancellationToken);

                PopulateArtifacts(job, context);

                job.Status = JobStatus.Succeeded;
                job.Stage = JobStage.Succeeded;
                job.ProgressPercent = 100;
                job.ProgressStage = "Artifacts ready";
                job.CompletedAtUtc = DateTimeOffset.UtcNow;
                await _repository.UpdateAsync(job, cancellationToken);
            }
            catch (Exception ex)
            {
                job.Status = JobStatus.Failed;
                job.FailureCode = _determineFailureCode(job, ex);
                job.ErrorMessage = ex.Message;
                job.Stage = JobStage.Failed;
                job.ProgressStage = $"Failed during {job.ProgressStage}";
                job.CompletedAtUtc = DateTimeOffset.UtcNow;
                await _repository.UpdateAsync(job, cancellationToken);
            }
        }

        private static string? _determineFailureCode(JobRecord job, Exception ex)
        {
            string message = ex.Message.ToLowerInvariant();
            if (message.Contains("pipeline"))
            {
                return JobFailureCode.PipelineFailed;
            }
            if (message.Contains("topology"))
            {
                return JobFailureCode.TopologyGenerationFailed;
            }
            if (message.Contains("preview"))
            {
                return JobFailureCode.PreviewGenerationFailed;
            }
            return null;
        }

        private static void PopulateArtifacts(JobRecord job, PipelineContext context)
        {
            job.Artifacts.Clear();

            void AddArtifactIfExists(string kind, string suffix)
            {
                string artifactPath = context.ResolveArtifactPath(suffix);
                if (!File.Exists(artifactPath))
                    return;

                var fileInfo = new FileInfo(artifactPath);
                job.Artifacts.Add(new ArtifactRecord(kind, artifactPath, fileInfo.Length));
            }

            AddArtifactIfExists("filtered_xyz", "filtered.xyz");
            AddArtifactIfExists("normals_xyz", "normals.xyz");
            AddArtifactIfExists("segmented_xyz", "segmented.xyz");
            AddArtifactIfExists("segment_features_csv", "segment_features.csv");
            AddArtifactIfExists("segment_classifications.csv", "segment_classifications.csv");
            AddArtifactIfExists("semantic_candidates.xyz", "semantic_labels.xyz");
            AddArtifactIfExists("model_semantic_labels.xyz", "model_semantic_labels.xyz");
            AddArtifactIfExists("bim_handoff.json", "bim_handoff.json");
            AddArtifactIfExists("ai_revit_review.json", "ai_revit_review.json");
            AddArtifactIfExists("ai_revit_action_plan.json", "ai_revit_action_plan.json");
            AddArtifactIfExists("normalized_room_shell_plan.json", "normalized_room_shell_plan.json");
            AddArtifactIfExists("revit_execution_preview.json", "revit_execution_preview.json");
            AddArtifactIfExists("revit_execution_result.json", "revit_execution_result.json");
            AddArtifactIfExists("building.ifc", "building.ifc");
            AddArtifactIfExists("preflight_json", "preflight.json");
        }

        private static void PopulatePlanningStatus(JobRecord job, string actionPlanPath)
        {
            if (!File.Exists(actionPlanPath))
            {
                return;
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(actionPlanPath));
            JsonElement root = document.RootElement;
            job.PlanningMode = root.TryGetProperty("planning_model", out JsonElement model)
                ? model.GetString() ?? string.Empty
                : string.Empty;
            job.PlanningDetail =
                root.TryGetProperty("planning_degraded_reason", out JsonElement reason)
                    ? reason.GetString() ?? string.Empty
                    : string.Empty;
        }

    }
}
