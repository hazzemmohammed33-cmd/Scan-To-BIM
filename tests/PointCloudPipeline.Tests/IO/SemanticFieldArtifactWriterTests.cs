using PointCloudEngine.Classification;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class SemanticFieldArtifactWriterTests
{
    [Fact]
    public void CandidatePalette_AssignsDistinctColorsToBeamAndColumn()
    {
        (int beamR, int beamG, int beamB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Beam);
        (int columnR, int columnG, int columnB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Column);
        (int unknownR, int unknownG, int unknownB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Unknown);

        Assert.NotEqual((unknownR, unknownG, unknownB), (beamR, beamG, beamB));
        Assert.NotEqual((unknownR, unknownG, unknownB), (columnR, columnG, columnB));
        Assert.NotEqual((beamR, beamG, beamB), (columnR, columnG, columnB));
    }

    [Theory]
    [InlineData(SegmentLabel.Wall, SegmentLabel.FinishSurface)]
    [InlineData(SegmentLabel.FinishSurface, SegmentLabel.FinishSurfaceCandidate)]
    [InlineData(SegmentLabel.Floor, SegmentLabel.FloorCandidate)]
    [InlineData(SegmentLabel.Ceiling, SegmentLabel.CeilingCandidate)]
    public void CandidatePalette_UsesSameColorForSemanticVisualGroups(
        SegmentLabel authoritative,
        SegmentLabel candidate)
    {
        Assert.Equal(
            SemanticFieldArtifactWriter.ColorFor(authoritative),
            SemanticFieldArtifactWriter.ColorFor(candidate));
    }

    [Fact]
    public void WriteIntegratedModelPriorityColoredXyz_UsesPointLevelDoorOverWallSegment()
    {
        string path = Path.Combine(Path.GetTempPath(), $"integrated_priority_{Guid.NewGuid():N}.xyz");
        try
        {
            var cloud = new PointCloud(new List<Point3D>
            {
                new(0, 0, 0),
                new(1, 0, 0)
            });
            int[] assignments = { 0, 0 };
            var classifications = new[]
            {
                new SegmentClassification
                {
                    SegmentIndex = 0,
                    Label = SegmentLabel.Wall,
                    Confidence = 0.9f,
                    Source = "randla"
                }
            };
            var prediction = new RandLaScenePrediction
            {
                LabelSpace = "s3dis13",
                PointCount = 2,
                CheckpointArea = "Area_1",
                CheckpointSnapshot = "snap-26001",
                Predictions = new[]
                {
                    new RandLaPointPrediction { PointIndex = 0, ClassId = 2, Confidence = 0.9f },
                    new RandLaPointPrediction { PointIndex = 1, ClassId = 6, Confidence = 0.4f }
                }
            };

            SemanticFieldArtifactWriter.WriteIntegratedModelPriorityColoredXyz(
                path,
                cloud,
                assignments,
                classifications,
                prediction);

            string[] pointLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith("#"))
                .ToArray();

            (int wallR, int wallG, int wallB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Wall);
            (int doorR, int doorG, int doorB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Door);
            Assert.EndsWith($"{wallR} {wallG} {wallB}", pointLines[0]);
            Assert.EndsWith($"{doorR} {doorG} {doorB}", pointLines[1]);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void WriteIntegratedModelPriorityColoredXyz_OmitsUnsegmentedReducedPoints()
    {
        string path = Path.Combine(Path.GetTempPath(), $"integrated_priority_segment_bound_{Guid.NewGuid():N}.xyz");
        try
        {
            var cloud = new PointCloud(new List<Point3D>
            {
                new(0, 0, 0),
                new(1, 0, 0),
                new(2, 0, 0)
            });
            int[] assignments = { 0, -1, 0 };
            var classifications = new[]
            {
                new SegmentClassification
                {
                    SegmentIndex = 0,
                    Label = SegmentLabel.Wall,
                    Confidence = 0.9f,
                    Source = "randla"
                }
            };
            var prediction = new RandLaScenePrediction
            {
                LabelSpace = "s3dis13",
                PointCount = 3,
                CheckpointArea = "Area_1",
                CheckpointSnapshot = "snap-26001",
                Predictions = new[]
                {
                    new RandLaPointPrediction { PointIndex = 0, ClassId = 2, Confidence = 0.9f },
                    new RandLaPointPrediction { PointIndex = 1, ClassId = 6, Confidence = 0.9f },
                    new RandLaPointPrediction { PointIndex = 2, ClassId = 2, Confidence = 0.9f }
                }
            };

            SemanticFieldArtifactWriter.WriteIntegratedModelPriorityColoredXyz(
                path,
                cloud,
                assignments,
                classifications,
                prediction);

            string[] pointLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith("#"))
                .ToArray();

            (int wallR, int wallG, int wallB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Wall);
            (int unknownR, int unknownG, int unknownB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Unknown);
            Assert.Equal(2, pointLines.Length);
            Assert.All(pointLines, line => Assert.EndsWith($"{wallR} {wallG} {wallB}", line));
            Assert.DoesNotContain(pointLines, line => line.EndsWith($"{unknownR} {unknownG} {unknownB}"));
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
