using PointCloudEngine.Classification;
using PointCloudEngine.IO;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class DoorCompletionArtifactWriterTests
{
    [Fact]
    public void WriteFilledRectanglesXyz_WritesInteriorDoorPanelPoints()
    {
        string path = Path.Combine(Path.GetTempPath(), $"door_completion_{Guid.NewGuid():N}.xyz");
        try
        {
            var artifact = new DoorCompletionArtifact
            {
                Candidates = new[]
                {
                    new DoorCompletionCandidate
                    {
                        SegmentIndex = 3,
                        WidthAxis = "x",
                        PlaneAxis = "y",
                        PlaneCoordinate = 4f,
                        CompletedExtent = new RectangularExtent
                        {
                            MinX = 0f,
                            MaxX = 1f,
                            MinY = 3.95f,
                            MaxY = 4.05f,
                            MinZ = 0f,
                            MaxZ = 2f
                        },
                        CompletedCorners = new[]
                        {
                            new DoorCompletionCorner { X = 0f, Y = 4f, Z = 0f },
                            new DoorCompletionCorner { X = 1f, Y = 4f, Z = 0f },
                            new DoorCompletionCorner { X = 1f, Y = 4f, Z = 2f },
                            new DoorCompletionCorner { X = 0f, Y = 4f, Z = 2f }
                        }
                    }
                }
            };

            DoorCompletionArtifactWriter.WriteFilledRectanglesXyz(path, artifact, spacingM: 0.5f);

            string[] pointLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith("#"))
                .ToArray();

            (int doorR, int doorG, int doorB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Door);
            Assert.Equal(15, pointLines.Length);
            Assert.Contains(
                $"0.500000 4.000000 1.000000 {doorR} {doorG} {doorB}",
                pointLines);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
