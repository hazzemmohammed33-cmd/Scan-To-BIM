using ScanToBIMStudio.ScanToBim;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.Services
{
    public sealed class ContinuityDrawQueueService
    {
        private const string QueueSchemaVersion = "1.0";
        private const string QueueArtifactType = "continuity_draw_queue";

        public ContinuityDrawQueueResult AddReviewedPlan(
            string sourcePlanPath,
            AiRevitActionPlan reviewedPlan,
            string? projectContextPath = null)
        {
            if (string.IsNullOrWhiteSpace(sourcePlanPath))
            {
                throw new ArgumentException("Source plan path is required.", nameof(sourcePlanPath));
            }
            if (!reviewedPlan.IsNormalizedRoomShell)
            {
                throw new InvalidOperationException("Only reviewed normalized room-shell plans can be queued.");
            }

            string reviewedPath = ReviewedPlanPath(sourcePlanPath);
            Directory.CreateDirectory(Path.GetDirectoryName(reviewedPath)!);
            reviewedPlan.Save(reviewedPath);

            string reviewedIdentity = ComputeFileIdentity(reviewedPath);
            string queuePath = QueuePath(reviewedPath);
            ContinuityDrawQueueManifest queue = File.Exists(queuePath)
                ? LoadQueue(queuePath)
                : NewQueue(queuePath, projectContextPath);

            ContinuityDrawQueueEntry entry = BuildEntry(
                reviewedPath,
                reviewedIdentity,
                reviewedPlan);
            int existingIndex = queue.Entries.FindIndex(item =>
                IsSameQueueEntry(item, entry));
            if (existingIndex >= 0)
            {
                queue.Entries[existingIndex] = entry;
                for (int index = queue.Entries.Count - 1; index >= 0; index--)
                {
                    if (index != existingIndex &&
                        IsSameQueueEntry(queue.Entries[index], entry))
                    {
                        queue.Entries.RemoveAt(index);
                    }
                }
            }
            else
            {
                queue.Entries.Add(entry);
            }

            queue.UpdatedAtUtc = UtcNow();
            queue.Status = queue.Entries.Any(item => item.EligibilityStatus != "eligible")
                ? "blocked"
                : "ready";
            File.WriteAllText(
                queuePath,
                JsonSerializer.Serialize(queue, AiRevitActionPlan.JsonOptions),
                Encoding.UTF8);

            return new ContinuityDrawQueueResult
            {
                QueuePath = queuePath,
                ReviewedPlanPath = reviewedPath,
                EntryCount = queue.Entries.Count,
                QueueStatus = queue.Status
            };
        }

        private static bool IsSameQueueEntry(
            ContinuityDrawQueueEntry existing,
            ContinuityDrawQueueEntry candidate)
        {
            if (string.Equals(
                existing.SourcePlanPath,
                candidate.SourcePlanPath,
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return !string.IsNullOrWhiteSpace(existing.RoomId) &&
                !string.IsNullOrWhiteSpace(candidate.RoomId) &&
                string.Equals(
                    existing.RoomId,
                    candidate.RoomId,
                    StringComparison.OrdinalIgnoreCase);
        }

        public ContinuityDrawQueuePruneResult PruneMissingSources(string queuePath)
        {
            if (string.IsNullOrWhiteSpace(queuePath))
            {
                throw new ArgumentException("Queue path is required.", nameof(queuePath));
            }
            if (!File.Exists(queuePath))
            {
                throw new FileNotFoundException("Continuity draw queue was not found.", queuePath);
            }

            ContinuityDrawQueueManifest queue = LoadQueue(queuePath);
            int before = queue.Entries.Count;
            queue.Entries = queue.Entries
                .Where(entry => File.Exists(entry.SourcePlanPath))
                .ToList();
            int removed = before - queue.Entries.Count;
            if (removed > 0)
            {
                queue.UpdatedAtUtc = UtcNow();
                queue.Status = queue.Entries.Any(item => item.EligibilityStatus != "eligible")
                    ? "blocked"
                    : "ready";
                File.WriteAllText(
                    queuePath,
                    JsonSerializer.Serialize(queue, AiRevitActionPlan.JsonOptions),
                    Encoding.UTF8);
            }

            return new ContinuityDrawQueuePruneResult
            {
                QueuePath = queuePath,
                RemovedCount = removed,
                EntryCount = queue.Entries.Count,
                QueueStatus = queue.Status
            };
        }

        private static ContinuityDrawQueueManifest NewQueue(
            string queuePath,
            string? projectContextPath)
        {
            string? projectIdentity = null;
            string? existingProjectContextPath =
                string.IsNullOrWhiteSpace(projectContextPath)
                    ? null
                    : projectContextPath;
            if (existingProjectContextPath != null &&
                File.Exists(existingProjectContextPath))
            {
                projectIdentity = ComputeFileIdentity(existingProjectContextPath);
            }
            return new ContinuityDrawQueueManifest
            {
                QueueId = "queue_" + ShortHash(queuePath),
                ProjectContextPath = projectContextPath,
                ProjectContextIdentity = projectIdentity,
                CreatedAtUtc = UtcNow(),
                UpdatedAtUtc = UtcNow(),
                Status = "ready"
            };
        }

        private static ContinuityDrawQueueEntry BuildEntry(
            string reviewedPath,
            string reviewedIdentity,
            AiRevitActionPlan plan)
        {
            ApprovalSummary summary = ApprovalSummary.FromPlan(plan);
            string eligibility = Eligibility(plan, summary);
            return new ContinuityDrawQueueEntry
            {
                EntryId = "entry_" + ShortHash(reviewedPath),
                RoomId = plan.RoomId ?? Path.GetFileNameWithoutExtension(reviewedPath),
                SourcePlanPath = reviewedPath,
                SourcePlanIdentity = reviewedIdentity,
                ReviewState = eligibility == "eligible" ? "reviewed" : "blocked",
                ApprovalSummary = summary,
                CoordinateStatus = plan.CoordinateStatus,
                MatrixIdentity = plan.CoordinateStatus.MatrixIdentity,
                AddedAtUtc = UtcNow(),
                LastValidatedAtUtc = UtcNow(),
                EligibilityStatus = eligibility
            };
        }

        private static string Eligibility(
            AiRevitActionPlan plan,
            ApprovalSummary summary)
        {
            if (summary.PendingRequired > 0)
            {
                return "incomplete_review";
            }
            CoordinateStatus coordinates = plan.CoordinateStatus;
            if (string.Equals(coordinates.Status, "missing", StringComparison.OrdinalIgnoreCase) ||
                coordinates.LocalToProject.Count != 16)
            {
                return "unsafe_coordinates";
            }
            return "eligible";
        }

        private static ContinuityDrawQueueManifest LoadQueue(string queuePath)
        {
            ContinuityDrawQueueManifest? queue =
                JsonSerializer.Deserialize<ContinuityDrawQueueManifest>(
                    File.ReadAllText(queuePath),
                    AiRevitActionPlan.JsonOptions);
            if (queue == null || queue.ArtifactType != QueueArtifactType)
            {
                throw new InvalidDataException("Existing draw queue manifest is invalid.");
            }
            return queue;
        }

        private static string ReviewedPlanPath(string sourcePlanPath)
        {
            string directory = Path.GetDirectoryName(sourcePlanPath) ??
                Directory.GetCurrentDirectory();
            string name = Path.GetFileNameWithoutExtension(sourcePlanPath);
            if (!name.EndsWith("_reviewed", StringComparison.OrdinalIgnoreCase))
            {
                name += "_reviewed";
            }
            return Path.Combine(directory, name + ".json");
        }

        private static string QueuePath(string reviewedPath)
        {
            string directory = Path.GetDirectoryName(reviewedPath) ??
                Directory.GetCurrentDirectory();
            return Path.Combine(SharedQueueDirectory(directory), "project_continuity_draw_queue.json");
        }

        public static string QueuePathForReviewedPlan(string reviewedPath) =>
            QueuePath(reviewedPath);

        public static string ReviewedPlanPathForSourcePlan(string sourcePlanPath) =>
            ReviewedPlanPath(sourcePlanPath);

        public ContinuityDirectCreationGuard EvaluateDirectCreationGuard(
            string sourcePlanPath,
            string? roomId)
        {
            if (string.IsNullOrWhiteSpace(sourcePlanPath))
            {
                throw new ArgumentException("Source plan path is required.", nameof(sourcePlanPath));
            }

            string reviewedPath = ReviewedPlanPath(sourcePlanPath);
            string queuePath = QueuePath(reviewedPath);
            if (!File.Exists(queuePath))
            {
                return new ContinuityDirectCreationGuard
                {
                    QueuePath = queuePath,
                    ReviewedPlanPath = reviewedPath
                };
            }

            ContinuityDrawQueueManifest queue = LoadQueue(queuePath);
            string normalizedRoomId = string.IsNullOrWhiteSpace(roomId)
                ? string.Empty
                : roomId!.Trim();
            string reviewedFullPath = Path.GetFullPath(reviewedPath);
            List<ContinuityDrawQueueEntry> eligibleEntries = queue.Entries
                .Where(item => string.Equals(
                    item.EligibilityStatus,
                    "eligible",
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
            bool currentReviewedPlanQueued = eligibleEntries.Any(item =>
                string.Equals(
                    Path.GetFullPath(item.SourcePlanPath),
                    reviewedFullPath,
                    StringComparison.OrdinalIgnoreCase));
            HashSet<string> eligibleRooms = eligibleEntries
                .Select(item => item.RoomId?.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Cast<string>()
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool currentRoomQueued = currentReviewedPlanQueued ||
                (!string.IsNullOrWhiteSpace(normalizedRoomId) &&
                 eligibleRooms.Contains(normalizedRoomId));
            int otherEligibleRoomCount;
            if (!string.IsNullOrWhiteSpace(normalizedRoomId))
            {
                otherEligibleRoomCount = eligibleRooms.Count(item =>
                    !string.Equals(
                        item,
                        normalizedRoomId,
                        StringComparison.OrdinalIgnoreCase));
            }
            else if (currentReviewedPlanQueued && eligibleRooms.Count > 0)
            {
                otherEligibleRoomCount = Math.Max(0, eligibleRooms.Count - 1);
            }
            else
            {
                otherEligibleRoomCount = eligibleRooms.Count;
            }
            bool shouldBlock = otherEligibleRoomCount > 0;
            string? reason = shouldBlock
                ? currentRoomQueued
                    ? $"The shared continuity queue already contains {otherEligibleRoomCount} other eligible reviewed room(s). " +
                      "Drawing this room directly can create duplicated shared walls. " +
                      "Use Resolve and Draw Queue so continuity produces one canonical wall per shared boundary."
                    : $"The shared continuity queue for this area already contains {otherEligibleRoomCount} eligible reviewed room(s). " +
                      "Direct room-by-room creation can duplicate shared walls across adjacent rooms. " +
                      "Add this reviewed room to the queue and use Resolve and Draw Queue instead."
                : null;

            return new ContinuityDirectCreationGuard
            {
                QueuePath = queuePath,
                ReviewedPlanPath = reviewedPath,
                EligibleRoomCount = eligibleRooms.Count,
                OtherEligibleRoomCount = otherEligibleRoomCount,
                CurrentRoomQueued = currentRoomQueued,
                CurrentReviewedPlanQueued = currentReviewedPlanQueued,
                ShouldBlockDirectCreation = shouldBlock,
                Reason = reason
            };
        }

        private static string SharedQueueDirectory(string reviewedDirectory)
        {
            var directory = new DirectoryInfo(Path.GetFullPath(reviewedDirectory));
            if (directory.Name.Equals("IntegratedMode", StringComparison.OrdinalIgnoreCase) &&
                directory.Parent?.Parent != null)
            {
                return directory.Parent.Parent.FullName;
            }
            return directory.FullName;
        }

        private static string ComputeFileIdentity(string path)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(File.ReadAllBytes(path));
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static string ShortHash(string value)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
            return BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLowerInvariant();
        }

        private static string UtcNow() =>
            DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

        private sealed class ContinuityDrawQueueManifest
        {
            [JsonPropertyName("schema_version")]
            public string SchemaVersion { get; set; } = QueueSchemaVersion;

            [JsonPropertyName("artifact_type")]
            public string ArtifactType { get; set; } = QueueArtifactType;

            [JsonPropertyName("queue_id")]
            public string QueueId { get; set; } = string.Empty;

            [JsonPropertyName("project_context_path")]
            public string? ProjectContextPath { get; set; }

            [JsonPropertyName("project_context_identity")]
            public string? ProjectContextIdentity { get; set; }

            [JsonPropertyName("created_at_utc")]
            public string CreatedAtUtc { get; set; } = string.Empty;

            [JsonPropertyName("updated_at_utc")]
            public string UpdatedAtUtc { get; set; } = string.Empty;

            [JsonPropertyName("entries")]
            public List<ContinuityDrawQueueEntry> Entries { get; set; } =
                new List<ContinuityDrawQueueEntry>();

            [JsonPropertyName("status")]
            public string Status { get; set; } = "ready";

            [JsonPropertyName("diagnostics")]
            public List<object> Diagnostics { get; set; } = new List<object>();
        }

        private sealed class ContinuityDrawQueueEntry
        {
            [JsonPropertyName("entry_id")]
            public string EntryId { get; set; } = string.Empty;

            [JsonPropertyName("room_id")]
            public string RoomId { get; set; } = string.Empty;

            [JsonPropertyName("source_plan_path")]
            public string SourcePlanPath { get; set; } = string.Empty;

            [JsonPropertyName("source_plan_identity")]
            public string SourcePlanIdentity { get; set; } = string.Empty;

            [JsonPropertyName("review_state")]
            public string ReviewState { get; set; } = "reviewed";

            [JsonPropertyName("approval_summary")]
            public ApprovalSummary ApprovalSummary { get; set; } = new ApprovalSummary();

            [JsonPropertyName("coordinate_status")]
            public CoordinateStatus CoordinateStatus { get; set; } = new CoordinateStatus();

            [JsonPropertyName("matrix_identity")]
            public string? MatrixIdentity { get; set; }

            [JsonPropertyName("added_at_utc")]
            public string AddedAtUtc { get; set; } = string.Empty;

            [JsonPropertyName("last_validated_at_utc")]
            public string LastValidatedAtUtc { get; set; } = string.Empty;

            [JsonPropertyName("eligibility_status")]
            public string EligibilityStatus { get; set; } = "eligible";
        }

        private sealed class ApprovalSummary
        {
            [JsonPropertyName("approved")]
            public int Approved { get; set; }

            [JsonPropertyName("rejected")]
            public int Rejected { get; set; }

            [JsonPropertyName("pending_required")]
            public int PendingRequired { get; set; }

            public static ApprovalSummary FromPlan(AiRevitActionPlan plan)
            {
                var summary = new ApprovalSummary();
                foreach (AiRevitAction action in plan.Actions)
                {
                    InferenceApproval approval = action.Parameters.Approval;
                    if (string.Equals(approval.State, "approved", StringComparison.OrdinalIgnoreCase))
                    {
                        summary.Approved++;
                    }
                    else if (string.Equals(approval.State, "rejected", StringComparison.OrdinalIgnoreCase))
                    {
                        summary.Rejected++;
                    }
                    else if (approval.Required)
                    {
                        summary.PendingRequired++;
                    }
                }
                return summary;
            }
        }
    }

    public sealed class ContinuityDrawQueueResult
    {
        public string QueuePath { get; set; } = string.Empty;
        public string ReviewedPlanPath { get; set; } = string.Empty;
        public int EntryCount { get; set; }
        public string QueueStatus { get; set; } = string.Empty;
    }

    public sealed class ContinuityDrawQueuePruneResult
    {
        public string QueuePath { get; set; } = string.Empty;
        public int RemovedCount { get; set; }
        public int EntryCount { get; set; }
        public string QueueStatus { get; set; } = string.Empty;
    }

    public sealed class ContinuityDirectCreationGuard
    {
        public string QueuePath { get; set; } = string.Empty;
        public string ReviewedPlanPath { get; set; } = string.Empty;
        public int EligibleRoomCount { get; set; }
        public int OtherEligibleRoomCount { get; set; }
        public bool CurrentRoomQueued { get; set; }
        public bool CurrentReviewedPlanQueued { get; set; }
        public bool ShouldBlockDirectCreation { get; set; }
        public string? Reason { get; set; }
    }
}
