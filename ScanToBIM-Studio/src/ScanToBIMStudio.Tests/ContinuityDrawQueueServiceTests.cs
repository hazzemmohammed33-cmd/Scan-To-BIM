using ScanToBIMStudio.Services;
using System.IO;
using System.Text.Json;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class ContinuityDrawQueueServiceTests
    {
        [Fact]
        public void AddReviewedPlan_WritesReviewedArtifactAndQueueManifest()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            try
            {
                string sourcePath = Path.Combine(
                    directory,
                    "office_1_normalized_room_shell_plan.json");
                File.WriteAllText(sourcePath, "{}");
                var plan = RoomShellPlanFixture.CreatePlan();
                foreach (var action in plan.Actions)
                {
                    if (action.Parameters.Approval.Required)
                    {
                        action.Parameters.Approval.State = "approved";
                    }
                }

                ContinuityDrawQueueResult result =
                    new ContinuityDrawQueueService().AddReviewedPlan(
                        sourcePath,
                        plan);

                Assert.True(File.Exists(result.ReviewedPlanPath));
                Assert.True(File.Exists(result.QueuePath));
                Assert.Equal(1, result.EntryCount);
                Assert.Equal("ready", result.QueueStatus);

                using JsonDocument queue =
                    JsonDocument.Parse(File.ReadAllText(result.QueuePath));
                JsonElement root = queue.RootElement;
                Assert.Equal(
                    "continuity_draw_queue",
                    root.GetProperty("artifact_type").GetString());
                JsonElement entry = root.GetProperty("entries")[0];
                Assert.Equal(
                    result.ReviewedPlanPath,
                    entry.GetProperty("source_plan_path").GetString());
                Assert.Equal(
                    "eligible",
                    entry.GetProperty("eligibility_status").GetString());
                Assert.False(
                    string.IsNullOrWhiteSpace(
                        entry.GetProperty("source_plan_identity").GetString()));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public void AddReviewedPlan_AllowsDemoLocalPlacementWhenMatrixIsValid()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            try
            {
                string sourcePath = Path.Combine(
                    directory,
                    "office_1_normalized_room_shell_plan_reviewed.json");
                File.WriteAllText(sourcePath, "{}");
                var plan = RoomShellPlanFixture.CreatePlan();
                plan.CoordinateStatus.Status = "demo-local-placement";
                plan.CoordinateStatus.AllowLocalPlacementForDemo = true;
                foreach (var action in plan.Actions)
                {
                    if (action.Parameters.Approval.Required)
                    {
                        action.Parameters.Approval.State = "approved";
                    }
                }

                ContinuityDrawQueueResult result =
                    new ContinuityDrawQueueService().AddReviewedPlan(
                        sourcePath,
                        plan);

                using JsonDocument queue =
                    JsonDocument.Parse(File.ReadAllText(result.QueuePath));
                JsonElement entry = queue.RootElement.GetProperty("entries")[0];
                Assert.Equal("ready", result.QueueStatus);
                Assert.Equal(
                    "eligible",
                    entry.GetProperty("eligibility_status").GetString());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public void AddReviewedPlan_UsesSharedScanFolderQueueForIntegratedModeRooms()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            try
            {
                string roomOne = Path.Combine(directory, "office_1", "IntegratedMode");
                string roomTwo = Path.Combine(directory, "office_2", "IntegratedMode");
                Directory.CreateDirectory(roomOne);
                Directory.CreateDirectory(roomTwo);
                var service = new ContinuityDrawQueueService();
                var planOne = ReviewedPlan("office_1");
                var planTwo = ReviewedPlan("office_2");

                ContinuityDrawQueueResult first = service.AddReviewedPlan(
                    Path.Combine(roomOne, "office_1_normalized_room_shell_plan_reviewed.json"),
                    planOne);
                ContinuityDrawQueueResult second = service.AddReviewedPlan(
                    Path.Combine(roomTwo, "office_2_normalized_room_shell_plan_reviewed.json"),
                    planTwo);

                Assert.Equal(first.QueuePath, second.QueuePath);
                Assert.Equal(
                    Path.Combine(directory, "project_continuity_draw_queue.json"),
                    first.QueuePath);
                Assert.Equal(2, second.EntryCount);
                using JsonDocument queue =
                    JsonDocument.Parse(File.ReadAllText(second.QueuePath));
                Assert.Equal(2, queue.RootElement.GetProperty("entries").GetArrayLength());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public void AddReviewedPlan_ReplacesExistingEntryForSameRoomId()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            try
            {
                string firstRoom = Path.Combine(directory, "office_1", "IntegratedMode");
                string secondRoom = Path.Combine(directory, "office_1_reprocessed", "IntegratedMode");
                Directory.CreateDirectory(firstRoom);
                Directory.CreateDirectory(secondRoom);
                var service = new ContinuityDrawQueueService();

                service.AddReviewedPlan(
                    Path.Combine(firstRoom, "office_1_normalized_room_shell_plan_reviewed.json"),
                    ReviewedPlan("office_1"));
                ContinuityDrawQueueResult second = service.AddReviewedPlan(
                    Path.Combine(secondRoom, "office_1_normalized_room_shell_plan_reviewed.json"),
                    ReviewedPlan("office_1"));

                Assert.Equal(1, second.EntryCount);
                using JsonDocument queue =
                    JsonDocument.Parse(File.ReadAllText(second.QueuePath));
                JsonElement entries = queue.RootElement.GetProperty("entries");
                Assert.Single(entries.EnumerateArray());
                Assert.Equal(
                    "office_1",
                    entries[0].GetProperty("room_id").GetString());
                Assert.Equal(
                    second.ReviewedPlanPath,
                    entries[0].GetProperty("source_plan_path").GetString());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public void PruneMissingSources_RemovesDeletedReviewedRoomEntries()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            try
            {
                string roomOne = Path.Combine(directory, "office_1", "IntegratedMode");
                string roomTwo = Path.Combine(directory, "office_2", "IntegratedMode");
                Directory.CreateDirectory(roomOne);
                Directory.CreateDirectory(roomTwo);
                var service = new ContinuityDrawQueueService();

                ContinuityDrawQueueResult first = service.AddReviewedPlan(
                    Path.Combine(roomOne, "office_1_normalized_room_shell_plan_reviewed.json"),
                    ReviewedPlan("office_1"));
                service.AddReviewedPlan(
                    Path.Combine(roomTwo, "office_2_normalized_room_shell_plan_reviewed.json"),
                    ReviewedPlan("office_2"));
                File.Delete(first.ReviewedPlanPath);

                ContinuityDrawQueuePruneResult pruned =
                    service.PruneMissingSources(first.QueuePath);

                Assert.Equal(1, pruned.RemovedCount);
                Assert.Equal(1, pruned.EntryCount);
                using JsonDocument queue =
                    JsonDocument.Parse(File.ReadAllText(first.QueuePath));
                JsonElement entries = queue.RootElement.GetProperty("entries");
                Assert.Single(entries.EnumerateArray());
                Assert.Equal(
                    "office_2",
                    entries[0].GetProperty("room_id").GetString());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        private static ScanToBIMStudio.ScanToBim.AiRevitActionPlan ReviewedPlan(string roomId)
        {
            var plan = RoomShellPlanFixture.CreatePlan();
            plan.RoomId = roomId;
            foreach (var action in plan.Actions)
            {
                if (action.Parameters.Approval.Required)
                {
                    action.Parameters.Approval.State = "approved";
                }
            }
            return plan;
        }
    }
}
