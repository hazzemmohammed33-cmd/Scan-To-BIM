using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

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
        public string FusionOutcome { get; init; } = "not_evaluated";
        public string ResidualReason { get; init; } = string.Empty;
        public string PromotionStatus { get; init; } = "review_only";
        public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
        public StructuralContextEvidence? ContextEvidence { get; init; }
        public string LearnedEvidenceStatus { get; init; } = "unavailable";
        public float? LearnedCoverageRatio { get; init; }
        public float? LearnedWinningVoteRatio { get; init; }
        public float? LearnedMeanConfidence { get; init; }
        public int? LearnedWinningRawClassId { get; init; }
        public string? LearnedWinningRawClassName { get; init; }
        public SegmentLabel? LearnedMappedLabel { get; init; }
        public IReadOnlyList<RandLaCompetingClassSummary> LearnedTopCompetingClasses { get; init; } =
            Array.Empty<RandLaCompetingClassSummary>();
        public string? GeometryPlausibilityStatus { get; init; }
        public string? FallbackReason { get; init; }
        public string? RandLaLabelSpace { get; init; }
        public string? CheckpointArea { get; init; }
        public string? CheckpointSnapshot { get; init; }
        public string? EvidenceSummary { get; init; }
    }

    public sealed record RandLaCompetingClassSummary
    {
        public int RawClassId { get; init; }
        public string RawClassName { get; init; } = string.Empty;
        public SegmentLabel? MappedLabel { get; init; }
        public int VoteCount { get; init; }
        public float VoteRatio { get; init; }
        public float MeanConfidence { get; init; }
    }

    public sealed record StructuralContextEvidence
    {
        public string StructuralContextStage { get; init; } = string.Empty;
        public IReadOnlyList<string> NearestWallCandidateIds { get; init; } = Array.Empty<string>();
        public float? WallClearanceM { get; init; }
        public string? ZBandRelation { get; init; }
        public float? CeilingDistanceM { get; init; }
        [JsonPropertyName("beam_depth_z_m")]
        public float? BeamDepthZM { get; init; }
        [JsonPropertyName("beam_bottom_height_m")]
        public float? BeamBottomHeightM { get; init; }
        [JsonPropertyName("beam_span_mode")]
        public string? BeamSpanMode { get; init; }
        public IReadOnlyList<string> SpanWallCandidateIds { get; init; } = Array.Empty<string>();
        public float? ColorContrast { get; init; }
        [JsonPropertyName("rgb_std_dev")]
        public float? RgbStdDev { get; init; }
        [JsonPropertyName("rgb_range")]
        public float? RgbRange { get; init; }
        public float? PlaneOffsetM { get; init; }
        [JsonPropertyName("opening_orientation")]
        public string? OpeningOrientation { get; init; }
        [JsonPropertyName("wall_plane_association")]
        public string? WallPlaneAssociation { get; init; }
        [JsonPropertyName("footprint_coverage_ratio")]
        public float? FootprintCoverageRatio { get; init; }
        [JsonPropertyName("room_boundary_support")]
        public string? RoomBoundarySupport { get; init; }
        [JsonPropertyName("wall_line_support")]
        public string? WallLineSupport { get; init; }
        [JsonPropertyName("orientation")]
        public string? Orientation { get; init; }
        [JsonPropertyName("coplanar_assembly_id")]
        public string? CoplanarAssemblyId { get; init; }
        [JsonPropertyName("coplanar_neighbor_ids")]
        public IReadOnlyList<string> CoplanarNeighborIds { get; init; } = Array.Empty<string>();
        [JsonPropertyName("assembly_area_m2")]
        public float? AssemblyAreaM2 { get; init; }
        [JsonPropertyName("assembly_support_count")]
        public int? AssemblySupportCount { get; init; }
        [JsonPropertyName("mixed_orientation_reason")]
        public string? MixedOrientationReason { get; init; }
        [JsonPropertyName("ceiling_vertical_depth_ratio")]
        public float? CeilingVerticalDepthRatio { get; init; }
        [JsonPropertyName("ceiling_point_purity")]
        public float? CeilingPointPurity { get; init; }
        [JsonPropertyName("column_span_ratio")]
        public float? ColumnSpanRatio { get; init; }
        [JsonPropertyName("column_support_mode")]
        public string? ColumnSupportMode { get; init; }
        [JsonPropertyName("post_beam_wall_source_ids")]
        public IReadOnlyList<string> PostBeamWallSourceIds { get; init; } = Array.Empty<string>();
        [JsonPropertyName("window_instance_id")]
        public string? WindowInstanceId { get; init; }
        [JsonPropertyName("window_instance_role")]
        public string? WindowInstanceRole { get; init; }
        [JsonPropertyName("window_instance_member_ids")]
        public IReadOnlyList<string> WindowInstanceMemberIds { get; init; } = Array.Empty<string>();
        [JsonPropertyName("window_instance_score")]
        public float? WindowInstanceScore { get; init; }
        [JsonPropertyName("review_subtype")]
        public string? ReviewSubtype { get; init; }
        public string RuleOutcome { get; init; } = string.Empty;
    }
}
