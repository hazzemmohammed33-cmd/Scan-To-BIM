using PointCloudEngine.Models;
using PointCloudEngine.Segmentation;
using Xunit;

namespace PointCloudPipeline.Tests.Segmentation;

public sealed class RegionGrowingSegmenterTests
{
    [Fact]
    public void Segment_SplitsClearVerticalAndHorizontalSurfaceBoundary()
    {
        var points = new List<PointWithNormal>
        {
            Vertical(0.00f, 0.00f, 0.00f),
            Vertical(0.04f, 0.00f, 0.00f),
            Horizontal(0.08f, 0.00f, 0.00f),
            Horizontal(0.12f, 0.00f, 0.00f)
        };

        RegionGrowingResult result = RegionGrowingSegmenter.Segment(
            points,
            kNeighbors: 4,
            angleThresholdDegrees: 100.0f,
            minClusterSize: 1,
            maxClusterSize: 100,
            curvatureThreshold: 1.0f,
            enableColorBoundary: false,
            enableOrientationBoundary: true,
            horizontalNormalZMin: 0.65f,
            verticalNormalZMax: 0.45f);

        Assert.Equal(2, result.Clusters.Count);
        Assert.Contains(result.Clusters, cluster => cluster.All(p => MathF.Abs(p.Nz) <= 0.45f));
        Assert.Contains(result.Clusters, cluster => cluster.All(p => MathF.Abs(p.Nz) >= 0.65f));
    }

    [Fact]
    public void Segment_CanDisableOrientationBoundaryForLegacyBehavior()
    {
        var points = new List<PointWithNormal>
        {
            Vertical(0.00f, 0.00f, 0.00f),
            Vertical(0.04f, 0.00f, 0.00f),
            Horizontal(0.08f, 0.00f, 0.00f),
            Horizontal(0.12f, 0.00f, 0.00f)
        };

        RegionGrowingResult result = RegionGrowingSegmenter.Segment(
            points,
            kNeighbors: 4,
            angleThresholdDegrees: 100.0f,
            minClusterSize: 1,
            maxClusterSize: 100,
            curvatureThreshold: 1.0f,
            enableColorBoundary: false,
            enableOrientationBoundary: false);

        Assert.Single(result.Clusters);
    }

    private static PointWithNormal Vertical(float x, float y, float z) =>
        new(x, y, z, nx: 1f, ny: 0f, nz: 0f, curvature: 0f);

    private static PointWithNormal Horizontal(float x, float y, float z) =>
        new(x, y, z, nx: 0f, ny: 0f, nz: 1f, curvature: 0f);
}
