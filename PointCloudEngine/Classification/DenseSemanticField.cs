using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using PointCloudEngine.Models;

namespace PointCloudEngine.Classification
{
    public static class DenseResidualReasons
    {
        public const string LowConfidence = "low_confidence";
        public const string Clutter = "clutter";
        public const string Uncovered = "uncovered";
        public const string UnknownClass = "unknown_class";
        public const string DeferredArchitecture = "deferred_architecture";
        public const string HvacLike = "hvac_like";
        public const string SidecarUnavailable = "sidecar_unavailable";
        public const string MalformedPrediction = "malformed_prediction";
    }

    public sealed class DenseBlockPrediction
    {
        public required DenseSceneBlock Block { get; init; }
        public required int[][][] Labels { get; init; }
        public required float[][][] Confidences { get; init; }
        public IReadOnlyDictionary<int, string> ClassNames { get; init; } = new Dictionary<int, string>();
    }

    public sealed class DenseSemanticField
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; init; } = "1.0";

        [JsonPropertyName("voxel_size_m")]
        public float VoxelSizeM { get; init; }

        [JsonPropertyName("block_size_m")]
        public float BlockSizeM { get; init; }

        [JsonPropertyName("stride_m")]
        public float StrideM { get; init; }

        [JsonPropertyName("merge_strategy")]
        public string MergeStrategy { get; init; } = "confidence_weighted_vote";

        [JsonPropertyName("points")]
        public List<DensePointSemanticRecord> Points { get; } = new();

        [JsonPropertyName("semantic_candidates")]
        public List<SemanticArchitecturalCandidate> SemanticCandidates { get; } = new();

        [JsonIgnore]
        public List<DenseResidualRegion> Residuals { get; } = new();

        [JsonIgnore]
        public List<DenseFragmentationRecord> Fragmentation { get; } = new();

        [JsonIgnore]
        public List<string> Warnings { get; } = new();

        [JsonIgnore]
        public DenseMergeStatistics Statistics { get; init; } = new();
    }

    public sealed class DensePointSemanticRecord
    {
        [JsonPropertyName("point_index")]
        public int PointIndex { get; init; }

        [JsonPropertyName("x")]
        public float X { get; init; }

        [JsonPropertyName("y")]
        public float Y { get; init; }

        [JsonPropertyName("z")]
        public float Z { get; init; }

        [JsonPropertyName("label")]
        public string Label { get; set; } = "Unknown";

        [JsonPropertyName("confidence")]
        public float Confidence { get; init; }

        [JsonPropertyName("source")]
        public string Source { get; set; } = "dense_bimnet";

        [JsonPropertyName("vote_count")]
        public int VoteCount { get; init; }

        [JsonPropertyName("candidate_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CandidateId { get; set; }

        [JsonIgnore]
        public bool IsResidual { get; set; }

        [JsonIgnore]
        public string? ResidualReason { get; set; }

        [JsonIgnore]
        public SegmentLabel? SegmentLabel { get; set; }

        [JsonIgnore]
        public Point3D Point => new(X, Y, Z);
    }

    public sealed class SemanticArchitecturalCandidate
    {
        [JsonPropertyName("candidate_id")]
        public string CandidateId { get; init; } = string.Empty;

        [JsonPropertyName("label")]
        public string Label { get; init; } = string.Empty;

        [JsonPropertyName("point_count")]
        public int PointCount { get; init; }

        [JsonPropertyName("component_count")]
        public int ComponentCount { get; init; }

        [JsonPropertyName("small_component_count")]
        public int SmallComponentCount { get; init; }

        [JsonPropertyName("largest_component_point_count")]
        public int LargestComponentPointCount { get; init; }

        [JsonPropertyName("fragmentation_score")]
        public float FragmentationScore { get; init; }

        [JsonPropertyName("coherence_status")]
        public string CoherenceStatus { get; init; } = "review_required";

        [JsonPropertyName("recommended_path")]
        public string RecommendedPath { get; init; } = "reviewer_attention";
    }

    public sealed class DenseResidualRegion
    {
        [JsonPropertyName("reason")]
        public string Reason { get; init; } = string.Empty;

        [JsonPropertyName("point_count")]
        public int PointCount { get; init; }

        [JsonPropertyName("recommended_path")]
        public string RecommendedPath { get; init; } = "tier_b_geometry";
    }

    public sealed class DenseFragmentationRecord
    {
        [JsonPropertyName("label")]
        public string Label { get; init; } = string.Empty;

        [JsonPropertyName("component_count")]
        public int ComponentCount { get; init; }

        [JsonPropertyName("small_component_count")]
        public int SmallComponentCount { get; init; }

        [JsonPropertyName("largest_component_point_count")]
        public int LargestComponentPointCount { get; init; }

        [JsonPropertyName("fragmentation_score")]
        public float FragmentationScore { get; init; }

        [JsonPropertyName("candidate_ids")]
        public List<string> CandidateIds { get; init; } = new();
    }

    public sealed class DenseMergeStatistics
    {
        public int TotalBlocks { get; set; }
        public int NonEmptyBlocks { get; set; }
        public int SuccessfulPredictions { get; set; }
        public int CoveredPointCount { get; set; }
        public int ResidualPointCount { get; set; }
        public int MergedPointCount { get; set; }
        public long ElapsedInferenceMs { get; set; }
    }
}
