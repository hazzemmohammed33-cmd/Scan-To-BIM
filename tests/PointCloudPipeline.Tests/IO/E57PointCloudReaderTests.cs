using System;
using System.IO;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class E57PointCloudReaderTests
{
    [Fact]
    public void ResolveFormat_DetectsE57WhenAuto()
    {
        PointCloudInputFormat format = E57PointCloudReader.ResolveFormat(
            "sample-room.e57",
            PointCloudInputFormat.Auto);

        Assert.Equal(PointCloudInputFormat.E57, format);
    }

    [Fact]
    public void Read_LoadsOfficialBunnyFixture()
    {
        string fixturePath = Path.Combine(
            AppContext.BaseDirectory,
            "Fixtures",
            "e57",
            "bunnyFloat.e57");

        PointCloud cloud = E57PointCloudReader.Read(fixturePath);

        Assert.Equal(30_571, cloud.Count);
        Assert.NotNull(cloud.Metadata);
        Assert.Equal("e57", cloud.Metadata!.InputFormat);
        Assert.False(cloud.Metadata.HasRgb);
        Assert.False(cloud.Metadata.HasIntensity);
        Assert.Single(cloud.Metadata.ScannerSourceIds);

        BoundingBox bounds = cloud.GetBoundingBox();
        Assert.True(bounds.SizeX > 0f);
        Assert.True(bounds.SizeY > 0f);
        Assert.True(bounds.SizeZ > 0f);
    }
}
