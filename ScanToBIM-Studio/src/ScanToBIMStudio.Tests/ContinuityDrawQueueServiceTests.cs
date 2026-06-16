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
    }
}
