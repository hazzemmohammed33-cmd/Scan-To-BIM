using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;
using ScanToBIMStudio.Services;

namespace ScanToBIMStudio.Bridge
{
    public sealed class StudioHostMessageRouter
    {
        private static readonly JsonSerializerOptions JsonOptions =
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private readonly StudioHostSettings _settings;
        private readonly DrawActionPlanRequestQueue _queue;
        private readonly ExternalEvent _externalEvent;
        private readonly Func<int?> _activeDocumentRuntimeId;
        private readonly string _jobsRoot;
        private readonly bool _hasExplicitJobsRoot;

        public StudioHostMessageRouter(
            StudioHostSettings settings,
            DrawActionPlanRequestQueue queue,
            ExternalEvent externalEvent,
            Func<int?> activeDocumentRuntimeId)
        {
            _settings = settings;
            _queue = queue;
            _externalEvent = externalEvent;
            _activeDocumentRuntimeId = activeDocumentRuntimeId;
            _hasExplicitJobsRoot = !string.IsNullOrWhiteSpace(settings.Jobs.RootDirectory);
            _jobsRoot = ResolveJobsRoot(settings);
        }

        public HostNotification Route(string webMessageAsJson, string source)
        {
            DrawActionPlanHostMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<DrawActionPlanHostMessage>(
                    webMessageAsJson,
                    JsonOptions);
            }
            catch (JsonException ex)
            {
                return Reject(string.Empty, "malformed_json", ex.Message);
            }

            if (message == null)
            {
                return Reject(string.Empty, "malformed_json", "Host message was empty.");
            }

            string requestId = string.IsNullOrWhiteSpace(message.RequestId)
                ? Guid.NewGuid().ToString("D")
                : message.RequestId.Trim();

            if (!IsTrustedSource(source))
            {
                return Reject(requestId, "untrusted_origin", "Draw requests are only accepted from the configured Studio origin.");
            }

            if (!string.Equals(message.SchemaVersion, "1.0", StringComparison.Ordinal))
            {
                return Reject(requestId, "unsupported_schema", "Unsupported host message schema.");
            }

            if (!string.Equals(message.Type, "draw_action_plan", StringComparison.Ordinal) &&
                !string.Equals(message.Type, "add_to_draw_queue", StringComparison.Ordinal) &&
                !string.Equals(message.Type, "resolve_draw_queue", StringComparison.Ordinal))
            {
                return Reject(requestId, "unsupported_message", "Only draw_action_plan, add_to_draw_queue, and resolve_draw_queue are accepted by the Revit host bridge.");
            }

            if (string.IsNullOrWhiteSpace(message.JobId))
            {
                return Reject(requestId, "missing_job_id", "Draw request is missing the owning job id.");
            }

            string actionPlanPath;
            try
            {
                actionPlanPath = ReviewedDrawPlanPathValidator.Validate(
                    message.Payload.ActionPlanPath,
                    _jobsRoot,
                    _hasExplicitJobsRoot);
            }
            catch (Exception ex) when (
                ex is ArgumentException ||
                ex is InvalidOperationException ||
                ex is FileNotFoundException)
            {
                return Reject(requestId, "invalid_action_plan_path", ex.Message);
            }

            if (string.Equals(message.Type, "add_to_draw_queue", StringComparison.Ordinal))
            {
                return AddReviewedPlanToQueue(requestId, actionPlanPath);
            }

            if (string.Equals(message.Type, "resolve_draw_queue", StringComparison.Ordinal))
            {
                return ResolveAndDrawQueue(requestId, message.JobId.Trim(), actionPlanPath);
            }

            return QueueDrawRequest(requestId, message.JobId.Trim(), actionPlanPath);
        }

        private HostNotification AddReviewedPlanToQueue(string requestId, string actionPlanPath)
        {
            AiRevitActionPlan plan;
            try
            {
                plan = AiRevitActionPlan.Load(actionPlanPath);
            }
            catch (Exception ex)
            {
                return Reject(requestId, "action_plan_unreadable", ex.Message);
            }

            try
            {
                ContinuityDrawQueueResult result =
                    new ContinuityDrawQueueService().AddReviewedPlan(actionPlanPath, plan);
                return HostNotifications.DrawState(
                    requestId,
                    "succeeded",
                    "queue_added",
                    $"Reviewed room added to draw queue: {result.QueuePath}",
                    result.QueuePath);
            }
            catch (Exception ex)
            {
                return Reject(requestId, "queue_add_failed", ex.Message);
            }
        }

        private HostNotification ResolveAndDrawQueue(string requestId, string jobId, string actionPlanPath)
        {
            string queuePath = ContinuityDrawQueueService.QueuePathForReviewedPlan(actionPlanPath);
            ContinuityQueueResolveResult resolved;
            try
            {
                resolved = new ContinuityQueueResolverService().Resolve(queuePath);
            }
            catch (Exception ex)
            {
                return Reject(requestId, "queue_resolve_failed", ex.Message);
            }

            return QueueDrawRequest(requestId, jobId, resolved.ResolvedPlanPath, "queue_resolved", "Continuity queue resolved and Revit draw request queued.");
        }

        private HostNotification QueueDrawRequest(
            string requestId,
            string jobId,
            string actionPlanPath,
            string queuedCode = "queued",
            string queuedMessage = "Revit draw request queued.")
        {
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(actionPlanPath);
            }
            catch (Exception ex)
            {
                return Reject(requestId, "action_plan_unreadable", ex.Message);
            }

            var request = new DrawActionPlanRequest
            {
                RequestId = requestId,
                JobId = jobId,
                ActionPlanPath = actionPlanPath,
                ActionPlanIdentity = ComputeIdentity(bytes),
                ExactPlanBytes = bytes,
                DocumentRuntimeId = _activeDocumentRuntimeId(),
                EnqueuedAtUtc = DateTimeOffset.UtcNow
            };
            if (request.DocumentRuntimeId == null)
            {
                return Reject(requestId, "no_active_document", "Open a Revit document before creating elements.");
            }

            if (!_queue.TryEnqueue(request, out string rejection))
            {
                return Reject(requestId, "draw_request_busy", rejection);
            }

            _externalEvent.Raise();
            return HostNotifications.DrawState(
                requestId,
                "queued",
                queuedCode,
                queuedMessage,
                actionPlanPath);
        }

        private bool IsTrustedSource(string source)
        {
            if (!Uri.TryCreate(source, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            string origin = uri.GetLeftPart(UriPartial.Authority);
            string packagedOrigin = new Uri($"https://{_settings.StudioUi.VirtualHostName}").GetLeftPart(UriPartial.Authority);
            if (string.Equals(origin, packagedOrigin, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!_settings.StudioUi.AllowDeveloperServer)
            {
                return false;
            }

            return Uri.TryCreate(_settings.StudioUi.DeveloperServerUrl, UriKind.Absolute, out Uri? developerUri) &&
                   string.Equals(origin, developerUri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
        }

        private static HostNotification Reject(string requestId, string code, string message) =>
            HostNotifications.DrawState(requestId, "rejected", code, message);

        private static string ComputeIdentity(byte[] bytes) =>
            ActionPlanExecutionIdentity.ComputeBytes(bytes);

        private static string ResolveJobsRoot(StudioHostSettings settings)
        {
            if (!string.IsNullOrWhiteSpace(settings.Jobs.RootDirectory))
            {
                return Path.GetFullPath(settings.Jobs.RootDirectory);
            }

            string current = AppDomain.CurrentDomain.BaseDirectory;
            foreach (string candidate in new[] { current, Directory.GetCurrentDirectory() }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                DirectoryInfo? directory = new DirectoryInfo(candidate);
                while (directory != null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "PointCloudPipeline.slnx")))
                    {
                        return Path.GetFullPath(Path.Combine(directory.FullName, ".tmp"));
                    }

                    directory = directory.Parent;
                }
            }

            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), ".tmp"));
        }
    }
}
