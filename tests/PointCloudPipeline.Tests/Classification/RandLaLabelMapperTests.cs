using PointCloudEngine.Classification;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class RandLaLabelMapperTests
{
    [Theory]
    [InlineData(0, SegmentLabel.Ceiling)]
    [InlineData(1, SegmentLabel.Floor)]
    [InlineData(2, SegmentLabel.Wall)]
    [InlineData(3, SegmentLabel.Beam)]
    [InlineData(4, SegmentLabel.Column)]
    [InlineData(5, SegmentLabel.Window)]
    [InlineData(6, SegmentLabel.Door)]
    [InlineData(7, SegmentLabel.Clutter)]
    [InlineData(8, SegmentLabel.Clutter)]
    [InlineData(9, SegmentLabel.Clutter)]
    [InlineData(10, SegmentLabel.Clutter)]
    [InlineData(11, SegmentLabel.Clutter)]
    [InlineData(12, SegmentLabel.Clutter)]
    public void TryMapS3Dis_PreservesArchitecturalOpeningsAndMapsFurnitureToClutter(
        int classId,
        SegmentLabel expectedLabel)
    {
        bool mapped = RandLaLabelMapper.TryMap("s3dis13", classId, out SegmentLabel label);

        Assert.True(mapped);
        Assert.Equal(expectedLabel, label);
    }
}
