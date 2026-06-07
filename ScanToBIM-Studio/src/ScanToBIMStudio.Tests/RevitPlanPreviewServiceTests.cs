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
            Assert.Contains("read-only", preview.ToDisplayText("Ready."));
        }
    }
}

