using System.Collections.Generic;

namespace PointCloudEngine.Models
{
    public sealed class SourceProvenance
    {
        public string SourceId { get; init; } = "scan-001";
        public string InputPath { get; init; } = string.Empty;
        public string InputFormat { get; init; } = "auto";
        public string StandardReference { get; init; } = "ASTM E2807 / E57";
        public string Units { get; init; } = "m";
        public bool HasRgb { get; init; }
        public bool HasIntensity { get; init; }
        public long? RawPointCount { get; init; }
        public string MetadataPreservationStatus { get; init; } = "pending";
        public IReadOnlyList<string> MethodIds { get; init; } = [];
        public IReadOnlyList<string> Warnings { get; init; } = [];
    }
}
