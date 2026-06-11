using System;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.Bridge
{
    public sealed class DrawActionPlanHostMessage
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("request_id")]
        public string RequestId { get; set; } = string.Empty;

        [JsonPropertyName("job_id")]
        public string JobId { get; set; } = string.Empty;

        [JsonPropertyName("payload")]
        public DrawActionPlanPayload Payload { get; set; } =
            new DrawActionPlanPayload();
    }

    public sealed class DrawActionPlanPayload
    {
        [JsonPropertyName("action_plan_path")]
        public string ActionPlanPath { get; set; } = string.Empty;
    }

    public sealed class DrawActionPlanRequest
    {
        public string RequestId { get; set; } = string.Empty;
        public string JobId { get; set; } = string.Empty;
        public string ActionPlanPath { get; set; } = string.Empty;
        public string ActionPlanIdentity { get; set; } = string.Empty;
        public byte[] ExactPlanBytes { get; set; } = Array.Empty<byte>();
        public int? DocumentRuntimeId { get; set; }
        public DateTimeOffset EnqueuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class HostNotification
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = "1.0";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "draw_state_changed";

        [JsonPropertyName("request_id")]
        public string RequestId { get; set; } = string.Empty;

        [JsonPropertyName("payload")]
        public HostNotificationPayload Payload { get; set; } =
            new HostNotificationPayload();
    }

    public sealed class HostNotificationPayload
    {
        [JsonPropertyName("state")]
        public string State { get; set; } = string.Empty;

        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("result_path")]
        public string ResultPath { get; set; } = string.Empty;
    }

    public static class HostNotifications
    {
        public static HostNotification DrawState(
            string requestId,
            string state,
            string code,
            string message,
            string resultPath = "")
        {
            return new HostNotification
            {
                RequestId = requestId,
                Payload = new HostNotificationPayload
                {
                    State = state,
                    Code = code,
                    Message = message,
                    ResultPath = resultPath
                }
            };
        }
    }
}
