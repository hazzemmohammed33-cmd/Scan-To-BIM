using PointCloudEngine.Classification;
using PointCloudEngine.Models;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class RandLaSegmentAggregatorTests
{
    [Fact]
    public void Aggregate_EmitsAcceptedLearnedEvidenceWithRawAndMappedWinner()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        RandLaSegmentVote vote = aggregator.Aggregate(
            Segments(1),
            new[] { 0, 0, 0, 0 },
            Prediction(4,
                Point(0, classId: 2, confidence: 0.90f),
                Point(1, classId: 2, confidence: 0.80f),
                Point(2, classId: 3, confidence: 0.75f),
                Point(3, classId: 2, confidence: 0.85f)))
            .Single();

        Assert.True(vote.Accepted);
        Assert.Equal("accepted", vote.Status);
        Assert.Equal(1.0f, vote.CoverageRatio);
        Assert.Equal(2, vote.WinningRawClassId);
        Assert.Equal("wall", vote.WinningRawClassName);
        Assert.Equal(SegmentLabel.Wall, vote.WinningLabel);
        Assert.Equal("Area_1", vote.CheckpointArea);
        Assert.Equal("snap-26001", vote.CheckpointSnapshot);
        Assert.Collection(
            vote.TopCompetingClasses,
            first => Assert.Equal("wall", first.RawClassName),
            second => Assert.Equal("beam", second.RawClassName));
    }

    [Fact]
    public void Aggregate_EmitsUnavailableEvidenceForSegmentsWithoutPredictions()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        IReadOnlyList<RandLaSegmentVote> votes = aggregator.Aggregate(
            Segments(2),
            new[] { 0, 0, -1, -1 },
            Prediction(4,
                Point(0, classId: 2, confidence: 0.90f),
                Point(1, classId: 2, confidence: 0.80f),
                Point(2, classId: 12, confidence: 0.75f),
                Point(3, classId: 12, confidence: 0.75f)));

        Assert.Equal("accepted", votes[0].Status);
        Assert.Equal("unavailable", votes[1].Status);
        Assert.False(votes[1].Accepted);
        Assert.Equal("no learned predictions matched segment points", votes[1].RejectionReason);
    }

    [Fact]
    public void Aggregate_RejectsBelowThresholdEvidence()
    {
        var aggregator = new RandLaSegmentAggregator(0.75f, 0.80f, 0.90f);

        RandLaSegmentVote vote = aggregator.Aggregate(
            Segments(1),
            new[] { 0, 0, 0, 0 },
            Prediction(4,
                Point(0, classId: 2, confidence: 0.95f),
                Point(1, classId: 2, confidence: 0.95f),
                Point(2, classId: 3, confidence: 0.95f),
                Point(3, classId: 3, confidence: 0.95f)))
            .Single();

        Assert.False(vote.Accepted);
        Assert.Equal("below_threshold", vote.Status);
        Assert.Contains("winning vote", vote.RejectionReason);
    }

    [Fact]
    public void Aggregate_EmitsUnmappableEvidenceForUnknownRawWinner()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        RandLaSegmentVote vote = aggregator.Aggregate(
            Segments(1),
            new[] { 0, 0 },
            Prediction(2, Point(0, classId: 99, confidence: 0.90f), Point(1, classId: 99, confidence: 0.95f)))
            .Single();

        Assert.False(vote.Accepted);
        Assert.Equal("unmappable", vote.Status);
        Assert.Equal(99, vote.WinningRawClassId);
        Assert.Null(vote.WinningLabel);
    }

    [Theory]
    [InlineData(7, "table")]
    [InlineData(8, "chair")]
    [InlineData(9, "sofa")]
    [InlineData(10, "bookcase")]
    public void Aggregate_MapsRawFurnitureToClutterAndPreservesRawClassName(int rawClassId, string rawClassName)
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        RandLaSegmentVote vote = aggregator.Aggregate(
            Segments(1),
            new[] { 0, 0, 0 },
            Prediction(3,
                Point(0, classId: rawClassId, confidence: 0.95f),
                Point(1, classId: rawClassId, confidence: 0.90f),
                Point(2, classId: 12, confidence: 0.80f)))
            .Single();

        Assert.True(vote.Accepted);
        Assert.Equal(SegmentLabel.Clutter, vote.WinningLabel);
        Assert.Equal(rawClassId, vote.WinningRawClassId);
        Assert.Equal(rawClassName, vote.WinningRawClassName);
        Assert.Contains(vote.TopCompetingClasses, c => c.RawClassName == rawClassName);
    }

    [Fact]
    public void Aggregate_RejectsPointCountMismatch()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);
        RandLaScenePrediction prediction = Prediction(99, Point(0, classId: 2, confidence: 0.90f));

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => aggregator.Aggregate(Segments(1), new[] { 0 }, prediction));

        Assert.Contains("point_count", ex.Message);
    }

    [Fact]
    public void Aggregate_RejectsDuplicatePredictionPointIndex()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => aggregator.Aggregate(
                Segments(1),
                new[] { 0, 0 },
                Prediction(2, Point(0, classId: 2, confidence: 0.90f), Point(0, classId: 3, confidence: 0.80f))));

        Assert.Contains("duplicate point_index", ex.Message);
    }

    [Fact]
    public void Aggregate_RejectsOutOfRangeSegmentAssignment()
    {
        var aggregator = new RandLaSegmentAggregator(0.50f, 0.60f, 0.70f);

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => aggregator.Aggregate(
                Segments(1),
                new[] { 0, 5 },
                Prediction(2, Point(0, classId: 2, confidence: 0.90f), Point(1, classId: 2, confidence: 0.80f))));

        Assert.Contains("references segment 5", ex.Message);
    }

    private static RandLaPointPrediction Point(int index, int classId, float confidence) =>
        new() { PointIndex = index, ClassId = classId, Confidence = confidence };

    private static RandLaScenePrediction Prediction(params RandLaPointPrediction[] predictions) =>
        Prediction(pointCount: predictions.Length == 0 ? 0 : predictions.Max(point => point.PointIndex) + 1, predictions: predictions);

    private static RandLaScenePrediction Prediction(int pointCount, params RandLaPointPrediction[] predictions)
    {
        return new RandLaScenePrediction
        {
            SchemaVersion = "1.1.0",
            LabelSpace = "s3dis13",
            PointCount = pointCount,
            CheckpointArea = "Area_1",
            CheckpointSnapshot = "snap-26001",
            Predictions = predictions
        };
    }

    private static IReadOnlyList<SegmentCluster> Segments(int count) =>
        Enumerable.Range(0, count)
            .Select(index => new SegmentCluster(index, new[] { new PointWithNormal(index, 0, 0, 0, 0, 1) }))
            .ToArray();
}
