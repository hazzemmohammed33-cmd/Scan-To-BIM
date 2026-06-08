using PointCloudEngine.Models;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class ProjectLocalTransformTests
{
    [Fact]
    public void FromMetadata_ParsesOriginYawScaleAndTransformsPoint()
    {
        var metadata = new PointCloudMetadata
        {
            SourceId = "room-a",
            InputPath = "room-a.e57",
            Extra = new Dictionary<string, string>
            {
                ["origin_x_m"] = "12",
                ["origin_y_m"] = "5",
                ["origin_z_m"] = "0",
                ["yaw_deg"] = "0",
                ["scale"] = "1"
            }
        };

        ProjectLocalTransform transform =
            ProjectLocalTransform.FromMetadata(metadata)!;
        double[] point = transform.TransformPoint(5, 0, 0);

        Assert.Equal(17, point[0], 9);
        Assert.Equal(5, point[1], 9);
        Assert.Equal(64, transform.ComputeIdentity().Length);
    }

    [Fact]
    public void FromMetadata_ParsesCanonicalMatrix()
    {
        var metadata = new PointCloudMetadata
        {
            Extra = new Dictionary<string, string>
            {
                ["local_to_project_matrix"] =
                    "[1,0,0,3,0,1,0,4,0,0,1,0,0,0,0,1]"
            }
        };

        ProjectLocalTransform transform =
            ProjectLocalTransform.FromMetadata(metadata)!;

        Assert.Equal(new[] { 3.0, 4.0, 0.0 }, transform.TransformPoint(0, 0, 0));
    }

    [Fact]
    public void Validate_RejectsNonInvertibleMatrix()
    {
        var transform = new ProjectLocalTransform
        {
            Matrix4x4 =
            [
                0, 0, 0, 0,
                0, 0, 0, 0,
                0, 0, 0, 0,
                0, 0, 0, 1
            ]
        };

        Assert.Throws<ArgumentException>(() => transform.Validate());
    }
}
