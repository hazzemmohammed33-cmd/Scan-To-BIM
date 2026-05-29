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
            normalZ: 0.90f);
        SegmentFeatures wallA = Wall(2, minX: -0.08f, maxX: 0.02f);
        SegmentFeatures wallB = Wall(3, minX: 3.35f, maxX: 3.45f);

        SegmentClassification result = classifier.Classify(new[] { beam, wallA, wallB })
            .Single(c => c.SegmentIndex == 1);

        Assert.Equal(SegmentLabel.Beam, result.Label);
        Assert.Contains("classify.beam_span_ceiling_context", result.MethodIds);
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
        BeamCeilingSideWallDistanceM = 0.45f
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
        float normalZ = 0.0f) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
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
