namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Represents a classifier prediction for one segment.
    /// This contract is intentionally lightweight so RF, XGBoost, or future DL
    /// inference can all return the same shape.
    /// </summary>
    public sealed class SegmentClassification
    {
        public int SegmentIndex { get; init; }
        public SegmentLabel Label { get; init; } = SegmentLabel.Unknown;
        public float Confidence { get; init; }
        public string Source { get; init; } = "unclassified";
        public string? RandLaLabelSpace { get; init; }
        public string? CheckpointArea { get; init; }
        public string? CheckpointSnapshot { get; init; }
        public string? EvidenceSummary { get; init; }
    }
}
