using ScanToBIMStudio.ScanToBim;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitPlanPreviewServiceTests
    {
        [Fact]
        public void Build_ReportsV1CountsCoordinateStatusAndMergeWarning()
        {
            AiRevitActionPlan plan = Office1PreviewFixture.CreatePlan();

            RevitPlanPreview preview = new RevitPlanPreviewService().Build(plan);

            Assert.Equal(3, preview.WallCount);
            Assert.Equal(1, preview.FloorCount);
            Assert.Equal(1, preview.CeilingCount);
            Assert.Equal(2, preview.ReviewCount);
            Assert.Equal(1, preview.IgnoreCount);
            Assert.Contains("local demo placement allowed", preview.CoordinateStatus);
            Assert.Single(preview.Warnings);
            Assert.Contains("Create: 3 walls", preview.ToDisplayText("Ready."));
        }

        [Fact]
        public void Build_ReportsStructuralAndConsolidationCountsWithoutWarningDump()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Add(RoomShellPlanFixture.Column());
            plan.Actions.Add(RoomShellPlanFixture.Beam());
            plan.Consolidations.Add(
                new ConsolidationRecord
                {
                    CanonicalActionId = "column_01",
                    Rule = "column_overlap"
                });

            RevitPlanPreview preview =
                new RevitPlanPreviewService().Build(plan);
            string text = preview.ToDisplayText("Ready.");

            Assert.Equal(1, preview.ColumnCount);
            Assert.Equal(1, preview.BeamCount);
            Assert.Equal(1, preview.ConsolidationCount);
            Assert.Contains("1 columns", text);
            Assert.Contains("1 beams", text);
            Assert.DoesNotContain("Warnings:", text);
            Assert.DoesNotContain("Family sizing decisions:", text);
        }
    }
}

