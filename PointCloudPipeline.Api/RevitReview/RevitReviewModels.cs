namespace PointCloudPipeline.Api.RevitReview
{
    public sealed class RevitReviewDecision
    {
        public string ActionId { get; init; } = string.Empty;
        public string State { get; init; } = string.Empty;
    }

    public sealed class RevitReviewRequest
    {
        public string SchemaVersion { get; init; } = "1.0";
        public string SourcePlanKind { get; init; } = string.Empty;
        public string SourcePlanIdentity { get; init; } = string.Empty;
        public IReadOnlyList<RevitReviewDecision> Decisions { get; init; } =
            Array.Empty<RevitReviewDecision>();
    }

    public sealed class RevitReviewResponse
    {
        public string SchemaVersion { get; init; } = "1.0";
        public string JobId { get; init; } = string.Empty;
        public string ReviewedPlanPath { get; init; } = string.Empty;
        public string ReviewedPlanIdentity { get; init; } = string.Empty;
        public string ExecutionPreviewPath { get; init; } = string.Empty;
        public int UnresolvedRequiredCount { get; init; }
        public bool DrawEligible { get; init; }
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
