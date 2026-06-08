using ScanToBIMStudio.ScanToBim;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class AiRevitActionPlanModelsTests
    {
        [Fact]
        public void SaveAndLoad_RoundTripsNormalizedTopologyFields()
        {
            string path = System.IO.Path.GetTempFileName();
            try
            {
                AiRevitActionPlan original = RoomShellPlanFixture.CreatePlan();
                original.Save(path);

                AiRevitActionPlan loaded = AiRevitActionPlan.Load(path);

                Assert.True(loaded.IsNormalizedRoomShell);
                Assert.Equal("office_1", loaded.RoomId);
                Assert.Equal(4, loaded.Footprint.Corners.Count);
                Assert.Contains(
                    loaded.Actions,
                    item => item.Action == "create_wall_opening");
                Assert.Equal("1.1", loaded.SchemaVersion);
                Assert.Equal(16, loaded.CoordinateStatus.LocalToProject.Count);

                loaded.Actions.Add(RoomShellPlanFixture.Column());
                loaded.Actions.Add(RoomShellPlanFixture.Beam());
                loaded.Save(path);
                loaded = AiRevitActionPlan.Load(path);
                Assert.Contains(
                    loaded.Actions,
                    item => item.Action == "create_column");
                Assert.Contains(
                    loaded.Actions,
                    item => item.Action == "create_beam");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }
    }
}
