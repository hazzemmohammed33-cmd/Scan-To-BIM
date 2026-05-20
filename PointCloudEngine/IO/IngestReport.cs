using System.Collections.Generic;

namespace PointCloudEngine.IO
{
    public sealed class IngestReport
    {
        public string SchemaVersion { get; init; } = ArtifactSchemas.DefaultSchemaVersion;
        public string InputPath { get; init; } = string.Empty;
        public string InputFormat { get; init; } = "auto";
        public string StandardReference { get; init; } = "ASTM E2807 / E57";
        public string SourceId { get; init; } = "scan-001";
        public string Units { get; init; } = "m";
        public long InputPointCount { get; init; }
        public bool HasRgb { get; init; }
        public bool HasIntensity { get; init; }
        public string MetadataPreservationStatus { get; init; } = "preserved";
        public IReadOnlyList<string> MethodIds { get; init; } = [];
        public IReadOnlyList<string> Warnings { get; init; } = [];
    }
}
