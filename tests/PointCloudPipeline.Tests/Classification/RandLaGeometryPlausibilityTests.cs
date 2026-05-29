using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class RandLaGeometryPlausibilityTests
{
    [Theory]
    [InlineData(SegmentLabel.Wall)]
    [InlineData(SegmentLabel.Door)]
    [InlineData(SegmentLabel.Window)]
    public void Evaluate_AcceptsVerticalPlanarLabels(SegmentLabel label)
    {
        SegmentFeatures feature = BaseFeature(
            planarity: 0.7f,
            verticality: 0.8f,
            sizeZ: 2.4f);

        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(label, feature);

        Assert.True(result.IsPlausible, result.Reason);
    }

    [Theory]
    [InlineData(SegmentLabel.Floor)]
    [InlineData(SegmentLabel.Ceiling)]
    public void Evaluate_AcceptsHorizontalPlanarLabels(SegmentLabel label)
    {
        SegmentFeatures feature = BaseFeature(planarity: 0.8f, normalZ: 0.95f, sizeZ: 0.05f);

        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(label, feature);

        Assert.True(result.IsPlausible, result.Reason);
    }

    [Fact]
    public void Evaluate_AcceptsBeamLikeGeometry()
    {
        SegmentFeatures feature = BaseFeature(linearity: 0.7f, sizeX: 4.0f, sizeY: 0.3f, sizeZ: 0.4f);

        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(SegmentLabel.Beam, feature);

        Assert.True(result.IsPlausible, result.Reason);
    }

    [Fact]
    public void Evaluate_AcceptsColumnLikeGeometry()
    {
        SegmentFeatures feature = BaseFeature(sizeX: 0.3f, sizeY: 0.3f, sizeZ: 2.2f);

        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(SegmentLabel.Column, feature);

        Assert.True(result.IsPlausible, result.Reason);
    }

    [Fact]
    public void Evaluate_AcceptsClutterWithoutStructuralShapeGate()
    {
        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(SegmentLabel.Clutter, BaseFeature());

        Assert.True(result.IsPlausible, result.Reason);
    }

    [Fact]
    public void Evaluate_RejectsImplausibleWall()
    {
        SegmentFeatures feature = BaseFeature(planarity: 0.1f, verticality: 0.1f, sizeZ: 0.1f);

        RandLaGeometryPlausibilityResult result = RandLaGeometryPlausibility.Evaluate(SegmentLabel.Wall, feature);

        Assert.False(result.IsPlausible);
        Assert.Equal("implausible_geometry", result.Status);
    }

    private static SegmentFeatures BaseFeature(
        float planarity = 0.5f,
        float linearity = 0.5f,
        float verticality = 0.5f,
        float normalZ = 0.0f,
        float sizeX = 1.0f,
        float sizeY = 1.0f,
        float sizeZ = 1.0f) => new()
    {
        SegmentIndex = 0,
        PointCount = 100,
        Planarity = planarity,
        Linearity = linearity,
        Verticality = verticality,
        NormalZ = normalZ,
        SizeX = sizeX,
        SizeY = sizeY,
        SizeZ = sizeZ
    };
}
