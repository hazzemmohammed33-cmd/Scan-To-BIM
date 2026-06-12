using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Linq;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;
using Uncodium.E57;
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

    [Fact]
    public void ExtractColors_InterleavesE57ChannelsByPoint()
    {
        var data3d = new Data3d(
            Type: null,
            Guid: null,
            Points: null,
            Pose: null,
            OriginalGuids: null,
            PointGroupingSchemes: null,
            Name: null,
            Description: null,
            CartesianBounds: null,
            SphericalBounds: null,
            IndexBounds: null,
            IntensityLimits: null,
            ColorLimits: null,
            AcquisitionStart: null,
            AcquisitionEnd: null,
            SensorVendor: null,
            SensorModel: null,
            SensorSerialNumber: null,
            SensorHardwareVersion: null,
            SensorSoftwareVersion: null,
            SensorFirmwareVersion: null,
            Temperature: null,
            RelativeHumidity: null,
            AtmosphericPressure: null);
        var semantics = new Dictionary<string, Semantic>
        {
            ["colorRed"] = CreateColorSemantic(0, "colorRed"),
            ["colorGreen"] = CreateColorSemantic(1, "colorGreen"),
            ["colorBlue"] = CreateColorSemantic(2, "colorBlue"),
        };
        GenericBuffer[] buffers =
        [
            GenericBuffer.Create(new byte[] { 65, 71, 80 }),
            GenericBuffer.Create(new byte[] { 61, 66, 73 }),
            GenericBuffer.Create(new byte[] { 60, 63, 55 }),
        ];
        var chunk = new Data3dChunk(data3d, 3, semantics, buffers);
        MethodInfo method = typeof(E57PointCloudReader).GetMethod(
            "ExtractColors",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("ExtractColors was not found.");

        byte[] colors = (byte[])method.Invoke(null, [chunk])!;

        Assert.Equal(
            new byte[]
            {
                65, 61, 60,
                71, 66, 63,
                80, 73, 55,
            },
            colors);
    }

    private static Semantic CreateColorSemantic(int index, string name)
    {
        return new Semantic(
            index,
            name,
            new E57Integer(new XElement(name), 0, 255, 0));
    }
}
