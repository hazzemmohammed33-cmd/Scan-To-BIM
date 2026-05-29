using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class BoardCompletionTests
{
    [Fact]
    public void TryComplete_CompletesPartialRawBoardEvidenceWithRectangularWallSupport()
    {
        SegmentFeatures feature = BoardFeature();
        RandLaSegmentVote vote = BoardVote(coverageRatio: 0.72f);

        bool completed = BoardCompletion.TryComplete(feature, vote, out BoardCompletionEvidence evidence);

        Assert.True(completed);
        Assert.Equal(11, evidence.RawClassId);
        Assert.Equal("board", evidence.RawClassName);
        Assert.Equal("completed_for_review", evidence.ReviewStatus);
        Assert.Equal(feature.MinX, evidence.RectangularExtent.MinX);
        Assert.Equal(feature.MaxZ, evidence.RectangularExtent.MaxZ);
        Assert.InRange(evidence.FilledGapRatio, 0.27f, 0.29f);
    }

    [Fact]
    public void TryComplete_RejectsBoardEvidenceWithoutPlanarWallSupport()
    {
        SegmentFeatures feature = BoardFeature(planarity: 0.10f, verticality: 0.10f);
        RandLaSegmentVote vote = BoardVote(coverageRatio: 0.80f);

        bool completed = BoardCompletion.TryComplete(feature, vote, out BoardCompletionEvidence evidence);

        Assert.False(completed);
        Assert.Contains("failed planar", evidence.CompletionReason);
    }

    [Fact]
    public void TryComplete_RejectsNonBoardRawEvidence()
    {
        SegmentFeatures feature = BoardFeature();
        RandLaSegmentVote vote = BoardVote(rawClassId: 7, rawClassName: "table");

        bool completed = BoardCompletion.TryComplete(feature, vote, out BoardCompletionEvidence evidence);

        Assert.False(completed);
        Assert.Contains("not a board", evidence.CompletionReason);
    }

    private static SegmentFeatures BoardFeature(float planarity = 0.70f, float verticality = 0.80f) => new()
    {
        SegmentIndex = 4,
        PointCount = 200,
        Planarity = planarity,
        Verticality = verticality,
        MinX = 1.0f,
        MaxX = 2.8f,
        MinY = 0.05f,
        MaxY = 0.12f,
        MinZ = 1.1f,
        MaxZ = 1.9f,
        SizeX = 1.8f,
        SizeY = 0.07f,
        SizeZ = 0.8f
    };

    private static RandLaSegmentVote BoardVote(
        float coverageRatio = 0.75f,
        int rawClassId = 11,
        string rawClassName = "board") => new()
    {
        SegmentIndex = 4,
        SegmentPointCount = 200,
        MappedPredictionCount = 150,
        CoverageRatio = coverageRatio,
        WinningRawClassId = rawClassId,
        WinningRawClassName = rawClassName,
        WinningLabel = SegmentLabel.Clutter,
        WinningVoteRatio = 0.90f,
        MeanConfidence = 0.86f,
        Accepted = true,
        Status = "accepted"
    };
}
