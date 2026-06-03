using Microsoft.Extensions.Options;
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
        private readonly SemaphoreSlim _concurrencyGate;

        public PipelineJobProcessor(
            IJobQueue queue,
            IJobRepository repository,
            IOptions<ApiJobOptions> options,
            ILogger<PipelineJobProcessor> logger)
        {
            _queue = queue;
            _repository = repository;
            _logger = logger;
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

                var executor = new PipelineExecutor(stages);
                await MarkSidecarAvailabilityAsync(context, cancellationToken);
                executor.Execute(context);

                PopulateArtifacts(job, context);

                job.Status = JobStatus.Succeeded;
                job.CompletedAtUtc = DateTimeOffset.UtcNow;
                await _repository.UpdateAsync(job, cancellationToken);
            }
            catch (Exception ex)
            {
                job.Status = JobStatus.Failed;
                job.ErrorMessage = ex.Message;
                job.CompletedAtUtc = DateTimeOffset.UtcNow;
                await _repository.UpdateAsync(job, cancellationToken);
            }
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
            AddArtifactIfExists("building.ifc", "building.ifc");
            AddArtifactIfExists("preflight_json", "preflight.json");
        }

        private async Task MarkSidecarAvailabilityAsync(PipelineContext context, CancellationToken cancellationToken)
        {
            if (!context.Config.ShouldAttemptRandLa)
            {
                return;
            }

            try
            {
                Uri predictionEndpoint = context.Config.RandLaEndpoint;
                Uri healthEndpoint = new Uri(predictionEndpoint, "/health");
                using var client = new HttpClient
                {
                    Timeout = TimeSpan.FromSeconds(2)
                };

                using HttpResponseMessage response = await client.GetAsync(healthEndpoint, cancellationToken);
                context.SidecarAvailable = response.IsSuccessStatusCode;
                context.SidecarBackend = context.SidecarAvailable ? "api-health" : null;
            }
            catch (Exception ex)
            {
                context.SidecarAvailable = false;
                context.LearnedInferenceDegraded = true;
                context.LearnedInferenceDegradedReason = $"worker health check failed: {ex.Message}";
            }
        }
    }
}
