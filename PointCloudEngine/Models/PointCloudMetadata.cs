using System.Collections.Generic;

namespace PointCloudEngine.Models
{
    public sealed class PointCloudMetadata
    {
        public string SourceId { get; init; } = "scan-001";
        public string InputPath { get; init; } = string.Empty;
        public string InputFormat { get; init; } = "auto";
        public string Units { get; init; } = "m";
        public bool HasRgb { get; init; }
        public bool HasIntensity { get; init; }
        public IReadOnlyList<string> ScannerSourceIds { get; init; } = [];
        public string StandardReference { get; init; } = "ASTM E2807 / E57";
        public IReadOnlyDictionary<string, string> Extra { get; init; } = new Dictionary<string, string>();
    }
}
