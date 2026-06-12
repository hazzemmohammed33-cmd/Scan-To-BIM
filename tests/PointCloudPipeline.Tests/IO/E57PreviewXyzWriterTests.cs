using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class E57PreviewXyzWriterTests
{
    [Fact]
    public void WriteXyz_PreservesMonochromeRgbPreview()
    {
        string path = Path.Combine(Path.GetTempPath(), $"e57-preview-{Guid.NewGuid():N}.xyz");
        try
        {
            var points = new List<Point3D>
            {
                new(0f, 0f, 0f, 12, 12, 12),
                new(1f, 1f, 1f, 96, 96, 96),
                new(2f, 2f, 2f, 220, 220, 220),
            };
            var cloud = new PointCloud(points, new PointCloudMetadata { InputFormat = "e57" });

            E57PreviewXyzWriter.WriteXyz(path, cloud);

            string[] dataLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith('#') && !string.IsNullOrWhiteSpace(line))
                .ToArray();

            Assert.Equal(3, dataLines.Length);

            string[] first = dataLines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[] second = dataLines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[] third = dataLines[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal(6, first.Length);
            Assert.Equal(6, second.Length);
            Assert.Equal(6, third.Length);

            Assert.Equal(["0.000000", "0.000000", "0.000000", "12", "12", "12"], first);
            Assert.Equal(["1.000000", "1.000000", "1.000000", "96", "96", "96"], second);
            Assert.Equal(["2.000000", "2.000000", "2.000000", "220", "220", "220"], third);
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
    public void WriteXyz_PreservesColorForNonMonochromeRgbPreview()
    {
        string path = Path.Combine(Path.GetTempPath(), $"e57-preview-{Guid.NewGuid():N}.xyz");
        try
        {
            var points = new List<Point3D>
            {
                new(0f, 0f, 0f, 255, 0, 0),
                new(1f, 1f, 1f, 0, 255, 0),
                new(2f, 2f, 2f, 0, 0, 255),
            };
            var cloud = new PointCloud(points, new PointCloudMetadata { InputFormat = "e57" });

            E57PreviewXyzWriter.WriteXyz(path, cloud);

            string[] dataLines = File.ReadAllLines(path)
                .Where(line => !line.StartsWith('#') && !string.IsNullOrWhiteSpace(line))
                .ToArray();

            Assert.Equal("0.000000 0.000000 0.000000 255 0 0", dataLines[0]);
            Assert.Equal("1.000000 1.000000 1.000000 0 255 0", dataLines[1]);
            Assert.Equal("2.000000 2.000000 2.000000 0 0 255", dataLines[2]);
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
