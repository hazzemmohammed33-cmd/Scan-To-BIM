using System.Text.Json.Serialization;

namespace PointCloudPipeline.Api.RevitReview
{
    public sealed class RevitReviewDecision
    {
        [JsonPropertyName("source_id")]
        public string SourceId { get; init; } = string.Empty;

        [JsonPropertyName("action_id")]
        public string ActionId { get; init; } = string.Empty;

        [JsonPropertyName("decision")]
        public string Decision { get; init; } = string.Empty;

        [JsonPropertyName("state")]
        public string State { get; init; } = string.Empty;

        [JsonPropertyName("new_label")]
        public string NewLabel { get; init; } = string.Empty;

        [JsonPropertyName("confidence_override")]
        public double? ConfidenceOverride { get; init; }

        [JsonPropertyName("reason")]
        public string Reason { get; init; } = string.Empty;
    }

    public sealed class RevitReviewRequest
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; init; } = "1.0";

        [JsonPropertyName("room_id")]
        public string RoomId { get; init; } = string.Empty;

        [JsonPropertyName("source_action_plan_path")]
        public string SourceActionPlanPath { get; init; } = string.Empty;

        [JsonPropertyName("source_review_handoff_path")]
        public string SourceReviewHandoffPath { get; init; } = string.Empty;

        [JsonPropertyName("source_plan_kind")]
        public string SourcePlanKind { get; init; } = string.Empty;

        [JsonPropertyName("source_plan_identity")]
        public string SourcePlanIdentity { get; init; } = string.Empty;

        [JsonPropertyName("decisions")]
        public IReadOnlyList<RevitReviewDecision> Decisions { get; init; } =
            Array.Empty<RevitReviewDecision>();
    }

    public sealed class RevitReviewResponse
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; init; } = "1.0";

        [JsonPropertyName("status")]
        public string Status { get; init; } = "reviewed_action_plan_ready";

        [JsonPropertyName("job_id")]
        public string JobId { get; init; } = string.Empty;

        [JsonPropertyName("reviewed_action_plan_path")]
        public string ReviewedPlanPath { get; init; } = string.Empty;

        [JsonPropertyName("reviewed_action_plan_identity")]
        public string ReviewedPlanIdentity { get; init; } = string.Empty;

        [JsonPropertyName("reviewed_review_handoff_path")]
        public string ReviewedReviewHandoffPath { get; init; } = string.Empty;

        [JsonPropertyName("reviewed_normalized_room_shell_plan_path")]
        public string ReviewedNormalizedRoomShellPlanPath { get; init; } = string.Empty;

        [JsonPropertyName("reviewed_execution_preview_path")]
        public string ExecutionPreviewPath { get; init; } = string.Empty;

        [JsonPropertyName("counts")]
        public RevitReviewCounts Counts { get; init; } = new();

        [JsonPropertyName("unresolved_required_count")]
        public int UnresolvedRequiredCount { get; init; }

        [JsonPropertyName("draw_eligible")]
        public bool DrawEligible { get; init; }

        [JsonPropertyName("warnings")]
        public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    }

    public sealed class RevitReviewCounts
    {
        [JsonPropertyName("approved")]
        public int Approved { get; init; }

        [JsonPropertyName("rejected")]
        public int Rejected { get; init; }

        [JsonPropertyName("reclassified")]
        public int Reclassified { get; init; }

        [JsonPropertyName("remaining_review")]
        public int RemainingReview { get; init; }

        [JsonPropertyName("draw_ready")]
        public bool DrawReady { get; init; }
    }

    public sealed class RevitChatRequest
    {
        public string SchemaVersion { get; init; } = "1.0";
        public string RequestId { get; init; } = string.Empty;
        public string SourcePlanIdentity { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
    }

    public sealed class RevitChatResponse
    {
        public string SchemaVersion { get; init; } = "1.0";
        public string RequestId { get; init; } = string.Empty;
        public string Explanation { get; init; } = string.Empty;
        public string ReviewedPlanPath { get; init; } = string.Empty;
        public string ReviewedPlanIdentity { get; init; } = string.Empty;
        public string ExecutionPreviewPath { get; init; } = string.Empty;
        public IReadOnlyList<ValidatedPatchOperation> Operations { get; init; } =
            Array.Empty<ValidatedPatchOperation>();
    }

    public sealed class ValidatedPatchOperation
    {
        public string Operation { get; init; } = string.Empty;
        public string ActionId { get; init; } = string.Empty;
        public string? State { get; init; }
        public double? Value { get; init; }
        public string? Mode { get; init; }
    }
}
