using System;
using System.Collections.Generic;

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
        public string DecisionTier { get; init; } = "unclassified";
        public string ResidualReason { get; init; } = string.Empty;
        public string PromotionStatus { get; init; } = "review_only";
        public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
        public StructuralContextEvidence? ContextEvidence { get; init; }
    }

    public sealed record StructuralContextEvidence
    {
        public string StructuralContextStage { get; init; } = string.Empty;
        public IReadOnlyList<string> NearestWallCandidateIds { get; init; } = Array.Empty<string>();
        public float? WallClearanceM { get; init; }
        public string? ZBandRelation { get; init; }
        public float? CeilingDistanceM { get; init; }
        public IReadOnlyList<string> SpanWallCandidateIds { get; init; } = Array.Empty<string>();
        public float? ColorContrast { get; init; }
        public float? PlaneOffsetM { get; init; }
        public string RuleOutcome { get; init; } = string.Empty;
    }
}
