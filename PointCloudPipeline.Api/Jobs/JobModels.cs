using PointCloudEngine.Pipeline;

namespace PointCloudPipeline.Api.Jobs
{
    public enum JobStatus
    {
        Queued,
        Running,
        Succeeded,
        Failed
    }

    public sealed record ArtifactRecord(string Kind, string Path, long? SizeBytes);

    public sealed class JobRecord
    {
        public required string Id { get; init; }
        public required string CreatedBy { get; init; }
        public required PipelineConfig PipelineConfig { get; init; }
        public required string InputFilePath { get; init; }
        public required string OutputDirectory { get; init; }
        public JobStatus Status { get; set; }
        public string? ErrorMessage { get; set; }
        public DateTimeOffset CreatedAtUtc { get; init; }
        public DateTimeOffset? StartedAtUtc { get; set; }
        public DateTimeOffset? CompletedAtUtc { get; set; }
        public List<ArtifactRecord> Artifacts { get; } = new();

        public static JobRecord CreateQueued(
            string id,
            string createdBy,
            string inputFilePath,
            string outputDirectory,
            PipelineConfig pipelineConfig)
        {
            return new JobRecord
            {
                Id = id,
                CreatedBy = createdBy,
                InputFilePath = inputFilePath,
                OutputDirectory = outputDirectory,
                PipelineConfig = pipelineConfig,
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
                createdBy = CreatedBy,
                inputFilePath = InputFilePath,
                outputDirectory = OutputDirectory,
                createdAtUtc = CreatedAtUtc,
                startedAtUtc = StartedAtUtc,
                completedAtUtc = CompletedAtUtc,
                errorMessage = ErrorMessage,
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
