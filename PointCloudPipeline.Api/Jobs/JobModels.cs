using PointCloudEngine.Pipeline;
using PointCloudPipeline.Api.Chat;

namespace PointCloudPipeline.Api.Jobs
{
    public enum JobStatus
    {
        Queued,
        Running,
        Succeeded,
        Failed
    }

    public enum JobStage
    {
        Queued,
        Pipeline,
        RevitReview,
        RevitActionPlan,
        RevitTopology,
        RevitPreview,
        Succeeded,
        Failed
    }

    public static class JobFailureCode
    {
        public const string PipelineFailed = "pipeline_failed";
        public const string ReviewArtifactMissing = "review_artifact_missing";
        public const string AiPlanningFailed = "ai_planning_failed";
        public const string FallbackPlanningFailed = "fallback_planning_failed";
        public const string TopologyGenerationFailed = "topology_generation_failed";
        public const string PreviewGenerationFailed = "preview_generation_failed";
    }

    public static class JobArtifactKind
    {
        public const string FilteredXyz = "filtered_xyz";
        public const string NormalsXyz = "normals_xyz";
        public const string SegmentedXyz = "segmented_xyz";
        public const string SegmentFeaturesCsv = "segment_features_csv";
        public const string SegmentClassificationsCsv = "segment_classifications.csv";
        public const string SemanticCandidatesXyz = "semantic_candidates.xyz";
        public const string ModelSemanticLabelsXyz = "model_semantic_labels.xyz";
        public const string BimHandoffJson = "bim_handoff.json";
        public const string AiRevitReviewJson = "ai_revit_review.json";
        public const string AiRevitActionPlanJson = "ai_revit_action_plan.json";
        public const string NormalizedRoomShellPlanJson = "normalized_room_shell_plan.json";
        public const string AiRevitReviewReviewedJson = "ai_revit_review_reviewed.json";
        public const string AiRevitActionPlanReviewedJson = "ai_revit_action_plan_reviewed.json";
        public const string NormalizedRoomShellPlanReviewedJson = "normalized_room_shell_plan_reviewed.json";
        public const string ReviewedActionPlan = "reviewed_action_plan";
        public const string RevitExecutionPreviewJson = "revit_execution_preview.json";
        public const string RevitExecutionPreviewReviewedJson = "revit_execution_preview_reviewed.json";
        public const string RevitExecutionResultJson = "revit_execution_result.json";
        public const string BuildingIfc = "building.ifc";
        public const string PreflightJson = "preflight_json";
    }

    public sealed record ArtifactRecord(
        string Kind,
        string Path,
        long? SizeBytes,
        string? Identity = null);

    public sealed class JobRecord
    {
        public required string Id { get; init; }
        public required string CreatedBy { get; init; }
        public required PipelineConfig PipelineConfig { get; init; }
        public ProcessingDirectives ProcessingDirectives { get; init; } = ProcessingDirectives.FullScene;
        public required string InputFilePath { get; init; }
        public required string OutputDirectory { get; init; }
        public JobStatus Status { get; set; }
        public JobStage Stage { get; set; } = JobStage.Queued;
        public int ProgressPercent { get; set; }
        public string ProgressStage { get; set; } = "Queued";
        public string? FailureCode { get; set; }
        public string? ErrorMessage { get; set; }
        public string PlanningMode { get; set; } = string.Empty;
        public string PlanningDetail { get; set; } = string.Empty;
        public string RandLaStatus { get; set; } = "pending";
        public string RandLaDetail { get; set; } = string.Empty;
        public DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset? StartedAtUtc { get; set; }
        public DateTimeOffset? CompletedAtUtc { get; set; }
        public List<ArtifactRecord> Artifacts { get; } = new();

        public static JobRecord CreateQueued(
            string id,
            string createdBy,
            string inputFilePath,
            string outputDirectory,
            PipelineConfig pipelineConfig,
            ProcessingDirectives? processingDirectives = null)
        {
            return new JobRecord
            {
                Id = id,
                CreatedBy = createdBy,
                InputFilePath = inputFilePath,
                OutputDirectory = outputDirectory,
                PipelineConfig = pipelineConfig,
                ProcessingDirectives = processingDirectives ?? ProcessingDirectives.FullScene,
                Status = JobStatus.Queued,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
        }

        public object ToStatusResponse()
        {
            return new
            {
                id = Id,
                status = Status.ToString().ToLowerInvariant(),
                stage = Stage.ToString().ToLowerInvariant(),
                progressPercent = ProgressPercent,
                progressStage = ProgressStage,
                failureCode = FailureCode,
                createdBy = CreatedBy,
                inputFilePath = InputFilePath,
                outputDirectory = OutputDirectory,
                processingDirectives = ProcessingDirectives,
                createdAtUtc = CreatedAtUtc,
                startedAtUtc = StartedAtUtc,
                completedAtUtc = CompletedAtUtc,
                errorMessage = ErrorMessage,
                planningMode = PlanningMode,
                planningDetail = PlanningDetail,
                randLaStatus = RandLaStatus,
                randLaDetail = RandLaDetail,
                artifactCount = Artifacts.Count
            };
        }
    }

    public sealed class ApiJobOptions
    {
        public const string SectionName = "ApiJobs";

        public string JobsRootDirectory { get; init; } = string.Empty;
        public int MaxConcurrentJobs { get; init; } = 1;
        public string PythonExecutable { get; init; } = "python";
        public string ScriptsRootDirectory { get; init; } = string.Empty;
        public string ProjectContextPath { get; init; } = string.Empty;
    }
}
