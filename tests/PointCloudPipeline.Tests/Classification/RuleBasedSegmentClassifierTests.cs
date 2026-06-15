using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class RuleBasedSegmentClassifierTests
{
    [Fact]
    public void Classify_RestoresBeamLabelForSupportedNearCeilingSpan()
    {
        var classifier = new RuleBasedSegmentClassifier(RoomBands(), Thresholds());
        SegmentFeatures beam = Feature(
            segmentIndex: 1,
            minX: 0.0f,
            maxX: 3.4f,
            minY: 0.20f,
            maxY: 0.45f,
            minZ: 2.35f,
            maxZ: 2.65f,
            linearity: 0.85f,
            planarity: 0.60f,
            normalZ: 0.90f,
            pointCount: 200);
        SegmentFeatures wallA = Wall(2, minX: -0.08f, maxX: 0.02f);
        SegmentFeatures wallB = Wall(3, minX: 3.35f, maxX: 3.45f);

        SegmentClassification result = classifier.Classify(new[] { beam, wallA, wallB })
            .Single(c => c.SegmentIndex == 1);

        Assert.Equal(SegmentLabel.Beam, result.Label);
        Assert.Contains("classify.beam_span_ceiling_context", result.MethodIds);
    }

    [Fact]
    public void Classify_IgnoresBeamSpeckleBelowMinimumPointCount()
    {
        var classifier = new RuleBasedSegmentClassifier(RoomBands(), Thresholds());
        SegmentFeatures beamSpeckle = Feature(
            segmentIndex: 1,
            minX: 0.0f,
            maxX: 3.4f,
            minY: 0.20f,
            maxY: 0.45f,
            minZ: 2.35f,
            maxZ: 2.65f,
            linearity: 0.85f,
            planarity: 0.60f,
            normalZ: 0.90f,
            pointCount: 199);
        SegmentFeatures wallA = Wall(2, minX: -0.08f, maxX: 0.02f);
        SegmentFeatures wallB = Wall(3, minX: 3.35f, maxX: 3.45f);

        SegmentClassification result = classifier.Classify(new[] { beamSpeckle, wallA, wallB })
            .Single(c => c.SegmentIndex == 1);

        Assert.NotEqual(SegmentLabel.Beam, result.Label);
        Assert.DoesNotContain("classify.beam_span_ceiling_context", result.MethodIds);
    }

    [Fact]
    public void Classify_RestoresColumnLabelForVerticalSpanWithBoundarySupport()
    {
        var classifier = new RuleBasedSegmentClassifier(RoomBands(), Thresholds());
        SegmentFeatures column = Feature(
            segmentIndex: 1,
            minX: 0.00f,
            maxX: 0.35f,
            minY: 0.10f,
            maxY: 0.45f,
            minZ: 0.05f,
            maxZ: 2.70f,
            linearity: 0.35f,
            planarity: 0.55f,
            verticality: 0.90f,
            normalZ: 0.0f);
        SegmentFeatures wall = Wall(2, minX: 1.20f, maxX: 1.30f);

        SegmentClassification result = classifier.Classify(new[] { column, wall })
            .Single(c => c.SegmentIndex == 1);

        Assert.Equal(SegmentLabel.Column, result.Label);
        Assert.Contains("classify.column_context_pass", result.MethodIds);
    }

    [Fact]
    public void Classify_PromotesSmallBridgeFragmentBetweenTwoWindowSegments()
    {
        var classifier = new RuleBasedSegmentClassifier(RoomBands(), Thresholds());
        SegmentFeatures leftWindow = WindowFeature(1, xOffset: 0.00f);
        SegmentFeatures bridgeFragment = BridgeFeature(2, xOffset: 0.25f);
        SegmentFeatures rightWindow = WindowFeature(3, xOffset: 0.55f);

        IReadOnlyList<SegmentClassification> results = classifier.Classify(new[]
        {
            leftWindow,
            bridgeFragment,
            rightWindow
        });

        Assert.Equal(SegmentLabel.Window, results.Single(c => c.SegmentIndex == 1).Label);
        Assert.Equal(SegmentLabel.Window, results.Single(c => c.SegmentIndex == 2).Label);
        Assert.Equal(SegmentLabel.Window, results.Single(c => c.SegmentIndex == 3).Label);
    }

    private static TierBThresholds Thresholds() => new()
    {
        ColumnMinHeightM = 1.6f,
        ColumnMinSpanRatio = 0.65f,
        ColumnFinalMinSpanRatio = 0.82f,
        ColumnMaxThicknessM = 0.55f,
        ColumnMinWallSupportCount = 1,
        ColumnWallSupportDistanceM = 0.55f,
        ColumnBoundarySupportEnabled = true,
        BeamMinLengthM = 1.2f,
        BeamMaxCrossSectionM = 0.65f,
        BeamMaxDepthZM = 0.60f,
        BeamMaxCeilingDistanceM = 0.75f,
        BeamMinBottomHeightRatio = 0.60f,
        BeamMinBottomDistanceAboveFloorM = 1.60f,
        BeamWallSpanToleranceM = 0.35f,
        BeamCeilingSideWallDistanceM = 0.45f,
        BeamMinPointCount = 200
    };

    private static ZBands RoomBands() => new()
    {
        Floor = new ZBand { Low = 0.0f, High = 0.15f },
        Ceiling = new ZBand { Low = 2.7f, High = 2.9f }
    };

    private static SegmentFeatures Wall(int segmentIndex, float minX, float maxX) =>
        Feature(
            segmentIndex,
            minX,
            maxX,
            minY: 0.0f,
            maxY: 1.2f,
            minZ: 0.0f,
            maxZ: 2.8f,
            linearity: 0.20f,
            planarity: 0.80f,
            verticality: 0.90f,
            normalZ: 0.0f);

    private static SegmentFeatures WindowFeature(int segmentIndex, float xOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 160,
        HasRgb = true,
        AverageRed = 170f,
        AverageGreen = 205f,
        AverageBlue = 235f,
        RgbStdDev = 28f,
        RgbRange = 92f,
        Planarity = 0.78f,
        Verticality = 0.82f,
        NormalZ = 0.0f,
        AreaM2 = 0.95f,
        MinX = xOffset,
        MaxX = xOffset + 0.06f,
        MinY = 0.0f,
        MaxY = 0.9f,
        MinZ = 0.85f,
        MaxZ = 1.75f,
        SizeX = 0.06f,
        SizeY = 0.9f,
        SizeZ = 0.90f,
        CentroidX = xOffset + 0.03f,
        CentroidY = 0.45f,
        CentroidZ = 1.30f
    };

    private static SegmentFeatures BridgeFeature(int segmentIndex, float xOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 90,
        HasRgb = true,
        AverageRed = 175f,
        AverageGreen = 208f,
        AverageBlue = 236f,
        RgbStdDev = 22f,
        RgbRange = 84f,
        Planarity = 0.70f,
        Verticality = 0.80f,
        NormalZ = 0.02f,
        AreaM2 = 0.18f,
        MinX = xOffset,
        MaxX = xOffset + 0.05f,
        MinY = 0.02f,
        MaxY = 0.88f,
        MinZ = 0.88f,
        MaxZ = 1.72f,
        SizeX = 0.05f,
        SizeY = 0.86f,
        SizeZ = 0.84f,
        CentroidX = xOffset + 0.025f,
        CentroidY = 0.45f,
        CentroidZ = 1.30f
    };

    private static SegmentFeatures Feature(
        int segmentIndex,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float minZ,
        float maxZ,
        float linearity,
        float planarity,
        float verticality = 0.20f,
        float normalZ = 0.0f,
        int pointCount = 100) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = pointCount,
        Linearity = linearity,
        Planarity = planarity,
        Verticality = verticality,
        NormalZ = normalZ,
        AreaM2 = MathF.Max(0.01f, (maxX - minX) * MathF.Max(maxZ - minZ, maxY - minY)),
        MinX = minX,
        MaxX = maxX,
        MinY = minY,
        MaxY = maxY,
        MinZ = minZ,
        MaxZ = maxZ,
        SizeX = maxX - minX,
        SizeY = maxY - minY,
        SizeZ = maxZ - minZ,
        CentroidX = (minX + maxX) * 0.5f,
        CentroidY = (minY + maxY) * 0.5f,
        CentroidZ = (minZ + maxZ) * 0.5f,
        AABBAspectRatio = MathF.Max(maxX - minX, MathF.Max(maxY - minY, maxZ - minZ)) /
                          MathF.Max(0.01f, MathF.Min(maxX - minX, MathF.Min(maxY - minY, maxZ - minZ)))
    };
}
