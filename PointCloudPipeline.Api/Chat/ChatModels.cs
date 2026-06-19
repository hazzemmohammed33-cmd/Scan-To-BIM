namespace PointCloudPipeline.Api.Chat
{
    public enum ChatIntent
    {
        ChatOnly,
        ProcessPointCloud,
        UpdateProcessingPreferences,
        ReviewHelp,
        SummarizeCurrentJob,
        DrawPrepare,
        OutOfScope
    }

    public enum ChatCommandType
    {
        None,
        ProcessPointCloud,
        PrepareDraw,
        Summarize,
        UpdatePreferences
    }

    public static class ElementNames
    {
        public const string Walls = "walls";
        public const string Floors = "floors";
        public const string Ceilings = "ceilings";
        public const string Doors = "doors";
        public const string Windows = "windows";
        public const string Columns = "columns";
        public const string Beams = "beams";

        public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
        {
            Walls, Floors, Ceilings, Doors, Windows, Columns, Beams
        };
    }

    public sealed record ChatCommand
    (
        ChatCommandType Type,
        string[] ElementScope,
        string[] ExcludeElements,
        string[] ReviewScope,
        bool SummaryRequired,
        bool UseAiPlanning,
        bool AllowDeterministicFallback,
        bool AllowLocalPlacementForDemo,
        string Notes
    );

    public sealed record ChatMessage
    (
        string Role,
        string Content
    );

    public sealed record ChatRequest
    (
        string Message,
        string SessionId,
        string CurrentJobId,
        string CurrentRoomId,
        string SelectedInputFile,
        string CurrentActionPlanPath,
        string CurrentReviewedActionPlanPath,
        ChatMessage[] ChatHistory,
        string PreferredModel = ""
    );

    public sealed record ChatResponse
    (
        string AssistantMessage,
        bool InScope,
        ChatIntent Intent,
        bool RequiresConfirmation,
        ChatCommand? Command,
        ConfirmationAction? ConfirmationAction
    );

    public sealed record ConfirmationAction
    (
        ChatCommandType Type
    );

    public sealed class ChatDirectives
    {
        public string Source { get; set; } = "user_chat";
        public string OriginalMessage { get; set; } = string.Empty;
        public string[] ElementScope { get; set; } = Array.Empty<string>();
        public string[] ExcludeElements { get; set; } = Array.Empty<string>();
        public bool SummaryRequired { get; set; }
        public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed record ProcessingDirectives
    (
        string OriginalInstruction,
        string[] ExcludedElements,
        bool IsFullScene,
        string PreferredPlanningModel = ""
    )
    {
        public static ProcessingDirectives FullScene { get; } =
            new(string.Empty, Array.Empty<string>(), true);
    }
}
