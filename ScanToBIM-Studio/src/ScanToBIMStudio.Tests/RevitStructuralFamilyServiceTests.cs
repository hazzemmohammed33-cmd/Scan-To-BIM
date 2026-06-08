using ScanToBIMStudio.ScanToBim;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitStructuralFamilyServiceTests
    {
        [Fact]
        public void Fixture_ProvidesGroupedColumnGeometryAndTypeTarget()
        {
            AiRevitAction column = RoomShellPlanFixture.Column();

            Assert.Equal("create_column", column.Action);
            Assert.Equal(3, column.SourceIds.Count);
            Assert.Equal(
                new[] { 0.30, 0.30 },
                column.Parameters.Geometry.RoundedSectionM);
            Assert.Equal(
                "ScanToBIM_Column_300x300mm",
                column.Parameters.FamilyMatch.GeneratedTypeName);
        }

        [Fact]
        public void Fixture_ProvidesBeamCenterlineAndStructuralTarget()
        {
            AiRevitAction beam = RoomShellPlanFixture.Beam();

            Assert.Equal("create_beam", beam.Action);
            Assert.Equal(2, beam.Parameters.Geometry.Centerline.Count);
            Assert.Equal("StructuralFraming", beam.Parameters.Category);
        }
    }
}
