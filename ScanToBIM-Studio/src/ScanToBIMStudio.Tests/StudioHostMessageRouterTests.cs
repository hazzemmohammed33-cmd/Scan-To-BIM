using System;
using System.IO;
using ScanToBIMStudio.Bridge;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class StudioHostMessageRouterTests
    {
        [Fact]
        public void Validate_RejectsAiActionPlanPath()
        {
            string root = CreateTempRoot();
            try
            {
                string plan = Path.Combine(root, "room_ai_revit_action_plan_reviewed.json");
                File.WriteAllText(plan, "{}");

                InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
                    () => ReviewedDrawPlanPathValidator.Validate(
                        plan,
                        root,
                        hasExplicitJobsRoot: true));

                Assert.Contains("_normalized_room_shell_plan_reviewed.json", ex.Message);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void Validate_RejectsReviewedDrawPlanWhenNewerReviewedDrawPlanExists()
        {
            string root = CreateTempRoot();
            try
            {
                string stale = Path.Combine(root, "room_a_normalized_room_shell_plan_reviewed.json");
                string latest = Path.Combine(root, "room_b_normalized_room_shell_plan_reviewed.json");
                File.WriteAllText(stale, "{}");
                File.WriteAllText(latest, "{}");
                File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddMinutes(-5));
                File.SetLastWriteTimeUtc(latest, DateTime.UtcNow);

                InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
                    () => ReviewedDrawPlanPathValidator.Validate(
                        stale,
                        root,
                        hasExplicitJobsRoot: true));

                Assert.Contains("latest", ex.Message);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void Validate_AcceptsLatestReviewedNormalizedShellPlan()
        {
            string root = CreateTempRoot();
            try
            {
                string plan = Path.Combine(root, "room_normalized_room_shell_plan_reviewed.json");
                File.WriteAllText(plan, "{}");

                string result = ReviewedDrawPlanPathValidator.Validate(
                    plan,
                    root,
                    hasExplicitJobsRoot: true);

                Assert.Equal(Path.GetFullPath(plan), result);
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        private static string CreateTempRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }
    }
}
