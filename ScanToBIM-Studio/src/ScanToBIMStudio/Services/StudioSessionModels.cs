using System;

namespace ScanToBIMStudio.Services
{
    public enum StudioWindowState
    {
        Closed,
        Initializing,
        Ready,
        Degraded,
        Closing
    }

    public enum StudioServiceState
    {
        Stopped,
        Starting,
        Ready,
        Degraded,
        Failed
    }

    public enum StudioServiceOwnership
    {
        External,
        Studio
    }

    public enum StudioDrawState
    {
        Idle,
        Queued,
        Executing,
        Succeeded,
        Rejected,
        Failed
    }

    public sealed class StudioSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public StudioWindowState WindowState { get; set; } = StudioWindowState.Closed;
        public Uri? UiOrigin { get; set; }
        public string? ActiveJobId { get; set; }
        public DocumentBinding? DocumentBinding { get; set; }
        public ReviewedActionPlanReference? ReviewedPlan { get; set; }
        public StudioDrawState DrawState { get; set; } = StudioDrawState.Idle;

        public void InvalidateDocumentBinding()
        {
            DocumentBinding = null;
            ReviewedPlan = null;
            DrawState = StudioDrawState.Idle;
        }
    }

    public sealed class DocumentBinding
    {
        public DocumentBinding(int runtimeId, string pathName, string title, DateTimeOffset validatedAtUtc)
        {
            RuntimeId = runtimeId;
            PathName = pathName;
            Title = title;
            ValidatedAtUtc = validatedAtUtc;
        }

        public int RuntimeId { get; }
        public string PathName { get; }
        public string Title { get; }
        public DateTimeOffset ValidatedAtUtc { get; }
    }

    public sealed class LocalServiceInstance
    {
        public string Service { get; set; } = string.Empty;
        public Uri? Endpoint { get; set; }
        public StudioServiceState State { get; set; } = StudioServiceState.Stopped;
        public StudioServiceOwnership Ownership { get; set; } = StudioServiceOwnership.External;
        public int? ProcessId { get; set; }
        public string Detail { get; set; } = string.Empty;
    }

    public sealed class ReviewedActionPlanReference
    {
        public string JobId { get; set; } = string.Empty;
        public string SourcePath { get; set; } = string.Empty;
        public string SourceIdentity { get; set; } = string.Empty;
        public string ReviewedPath { get; set; } = string.Empty;
        public string ReviewedIdentity { get; set; } = string.Empty;
        public string PreviewPath { get; set; } = string.Empty;
        public int UnresolvedRequiredCount { get; set; }
        public string CoordinateStatus { get; set; } = string.Empty;

        public bool DrawEligible => UnresolvedRequiredCount == 0
            && !string.IsNullOrWhiteSpace(ReviewedPath)
            && !string.IsNullOrWhiteSpace(ReviewedIdentity);
    }
}
