using System.Collections.Generic;

namespace PointCloudEngine.IO
{
    public sealed class CleaningReport
    {
        public string SchemaVersion { get; init; } = ArtifactSchemas.DefaultSchemaVersion;
        public long InputPointCount { get; init; }
        public long OutputPointCount { get; init; }
        public long RemovedPointCount => InputPointCount - OutputPointCount;
        public bool PartitioningRequired { get; init; }
        public int PartitionThresholdPointCount { get; init; }
        public int? PartitionSizePoints { get; init; }
        public long DurationMs { get; init; }
        public IReadOnlyList<CleaningStepReport> Steps { get; init; } = [];
        public IReadOnlyList<string> MethodIds { get; init; } = [];
        public IReadOnlyList<string> Warnings { get; init; } = [];
    }

    public sealed class CleaningStepReport
    {
        public string Name { get; init; } = string.Empty;
        public long InputPointCount { get; init; }
        public long OutputPointCount { get; init; }
        public IReadOnlyDictionary<string, object> Parameters { get; init; } = new Dictionary<string, object>();
        public IReadOnlyList<string> MethodIds { get; init; } = [];
    }
}
