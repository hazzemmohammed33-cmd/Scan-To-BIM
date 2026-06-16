using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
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
    public void WriteCandidateColoredXyz_PaintsNonFloorCeilingPointsInsideCompletedWindowRectangle()
    {
        string path = Path.Combine(Path.GetTempPath(), $"semantic_window_rectangle_{Guid.NewGuid():N}.xyz");
        SegmentCluster clutter = new(
            3,
            new[]
            {
                new PointWithNormal(0.04f, 1.00f, 2.00f, 1.0f, 0.0f, 0.0f),
                new PointWithNormal(0.04f, 2.20f, 2.00f, 1.0f, 0.0f, 0.0f),
                new PointWithNormal(0.04f, 1.00f, 2.10f, 0.0f, 0.0f, 1.0f)
            });
        SegmentCluster ceiling = new(
            4,
            new[]
            {
                new PointWithNormal(0.04f, 1.00f, 2.20f, 0.0f, 0.0f, 1.0f)
            });
        var classifications = new[]
        {
            new SegmentClassification
            {
                SegmentIndex = 2,
                Label = SegmentLabel.Window,
                FusionOutcome = "window_vertical_rectangle_completion",
                EvidenceSummary = "anchor_id=segment_000000; seed_member_ids=segment_000000; cap_ids=segment_000001; rectangle_axis=HorizontalY; horizontal=[0.000,2.000]; vertical=[1.000,3.000]"
            },
            new SegmentClassification
            {
                SegmentIndex = clutter.Index,
                Label = SegmentLabel.Clutter
            },
            new SegmentClassification
            {
                SegmentIndex = ceiling.Index,
                Label = SegmentLabel.CeilingCandidate
            }
        };
        var features = new[]
        {
            Feature(0, minX: 0.00f, maxX: 0.03f),
            Feature(1, minX: 0.01f, maxX: 0.04f),
            Feature(2, minX: 0.02f, maxX: 0.05f),
            Feature(3, minX: 0.04f, maxX: 0.04f)
        };
        var reducedCloud = new PointCloud(
            new List<Point3D>
            {
                new(0.04f, 1.00f, 2.00f, 20, 20, 20),
                new(0.04f, 1.50f, 2.50f, 30, 30, 30),
                new(0.04f, 1.60f, 2.50f, 180, 180, 180),
                new(0.04f, 2.50f, 2.50f, 30, 30, 30)
            });

        try
        {
            SemanticFieldArtifactWriter.WriteCandidateColoredXyz(
                path,
                new[] { clutter, ceiling },
                classifications,
                features,
                reducedCloud);

            string[] pointLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith('#'))
                .ToArray();

            Assert.Equal(5, pointLines.Length);
            Assert.EndsWith("255 235 0", pointLines[0], StringComparison.Ordinal);
            Assert.EndsWith("170 170 170", pointLines[1], StringComparison.Ordinal);
            Assert.EndsWith("255 235 0", pointLines[2], StringComparison.Ordinal);
            Assert.EndsWith("65 120 255", pointLines[3], StringComparison.Ordinal);
            Assert.EndsWith("255 235 0", pointLines[4], StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static SegmentFeatures Feature(int index, float minX, float maxX) =>
        new()
        {
            SegmentIndex = index,
            PointCount = 10,
            MinX = minX,
            MaxX = maxX,
            MinY = 0.0f,
            MaxY = 2.0f,
            MinZ = 1.0f,
            MaxZ = 3.0f,
            SizeX = maxX - minX,
            SizeY = 2.0f,
            SizeZ = 2.0f
        };
}
