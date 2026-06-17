using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitProjectionServiceTests
    {
        [Fact]
        public void ProjectWall_OffsetsInteriorFinishFaceToCreationCenterline()
        {
            AiRevitAction action = Wall(
                "wall:west",
                new List<List<double>>
                {
                    new List<double> { 0, 0, 0.2 },
                    new List<double> { 0, 4, 0.2 }
                },
                new List<double> { 1, 0 },
                "finish_face_interior");

            IReadOnlyList<IReadOnlyList<double>> line =
                RevitProjectionService.ProjectWallCreationCenterlineMeters(action);

            Assert.Equal(-0.1, line[0][0], 6);
            Assert.Equal(-0.1, line[1][0], 6);
            Assert.Equal(0.2, line[0][2], 6);
        }

        [Fact]
        public void ProjectWall_PreservesLegacyCenterlineGeometry()
        {
            AiRevitAction action = Wall(
                "wall:west",
                new List<List<double>>
                {
                    new List<double> { 0, 0, 0 },
                    new List<double> { 0, 4, 0 }
                },
                new List<double>(),
                null);

            IReadOnlyList<IReadOnlyList<double>> line =
                RevitProjectionService.ProjectWallCreationCenterlineMeters(action);

            Assert.Equal(0.0, line[0][0], 6);
            Assert.Equal(0.0, line[1][0], 6);
        }

        private static AiRevitAction Wall(
            string hostKey,
            List<List<double>> centerline,
            List<double> interiorNormal,
            string? locationLine)
        {
            return new AiRevitAction
            {
                ActionId = "wall",
                Action = "create_wall",
                Parameters = new AiRevitParameters
                {
                    HostKey = hostKey,
                    Geometry = new RevitGeometry
                    {
                        Centerline = centerline,
                        InteriorFaceNormal = interiorNormal,
                        LocationLine = locationLine,
                        ThicknessM = 0.2
                    }
                }
            };
        }
    }
}
