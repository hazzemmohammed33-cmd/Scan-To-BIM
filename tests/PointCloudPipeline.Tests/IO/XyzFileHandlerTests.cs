using PointCloudEngine.IO;
using PointCloudEngine.Models;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class XyzFileHandlerTests
{
    [Fact]
    public void ReadXyz_RecognizesAlignedS3disAreaCoordinates()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            "Stanford3dDataset_v1.2_Aligned_Version",
            "Area_1",
            "office_1");
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "office_1.txt");
        try
        {
            File.WriteAllText(path, "12 5 0 255 255 255");

            PointCloud cloud = XyzFileHandler.ReadXyz(path);
            ProjectLocalTransform? transform =
                ProjectLocalTransform.FromMetadata(cloud.Metadata);

            Assert.NotNull(transform);
            Assert.Equal("metadata-matrix", transform!.OriginPolicy);
            Assert.Equal("s3dis-aligned-area-frame", transform.SourceCoordinateSystem);
            Assert.Equal("Area_1", transform.ProjectCoordinateSystem);
            Assert.Equal("Area_1/office_1", cloud.Metadata!.SourceId);
        }
        finally
        {
            Directory.Delete(
                Path.Combine(
                    Path.GetTempPath(),
                    "Stanford3dDataset_v1.2_Aligned_Version"),
                recursive: true);
        }
    }

    [Fact]
    public void ReadXyz_DoesNotInventTransformForGenericTextInput()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "scan-to-bim-generic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "room.txt");
        try
        {
            File.WriteAllText(path, "1 2 3");

            PointCloud cloud = XyzFileHandler.ReadXyz(path);

            Assert.Null(ProjectLocalTransform.FromMetadata(cloud.Metadata));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
