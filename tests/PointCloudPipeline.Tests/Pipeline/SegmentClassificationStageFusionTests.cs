using System.Collections.Generic;
using System.Reflection;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Pipeline;
using PointCloudEngine.Pipeline.Stages;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class SegmentClassificationStageFusionTests
{
    [Fact]
    public void BuildFinalClassifications_RandLaWindowOverridesGeometryWall()
    {
        SegmentFeatures wallLikeWindow = WindowFeature(0, 0.0f);
        var context = Context(wallLikeWindow);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            new SegmentClassification
            {
                SegmentIndex = wallLikeWindow.SegmentIndex,
                Label = SegmentLabel.Wall,
                Confidence = 0.72f,
                Source = "geometric_rule"
            });
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Window, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_window_overrides_geometry_wall", results[0].FusionOutcome);
        Assert.Equal("plausible_window", results[0].GeometryPlausibilityStatus);
    }

    [Fact]
    public void BuildFinalClassifications_RetainsGeometryWindowNearAcceptedRandLaWindow()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures nearbyGeometryWindow = WindowFeature(1, 0.42f);
        SegmentFeatures isolatedGeometryWindow = WindowFeature(2, 2.0f);

        var context = Context(randLaWindow, nearbyGeometryWindow, isolatedGeometryWindow);
        Dictionary<int, SegmentClassification> tierB = TierBWindowClassifications(
            randLaWindow,
            nearbyGeometryWindow,
            isolatedGeometryWindow);
        var prediction = Prediction();
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1),
            UnavailableVote(2)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.Window, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal(SegmentLabel.Window, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("geometry_window_near_learned_window", results[1].FusionOutcome);
        Assert.Equal(SegmentLabel.ReviewRequired, results[2].Label);
        Assert.Equal("geometry_window_without_learned_neighbor", results[2].FusionOutcome);
    }

    private static IReadOnlyList<SegmentClassification> BuildFinal(
        PipelineContext context,
        IReadOnlyDictionary<int, SegmentClassification> tierB,
        TierBThresholds thresholds,
        RandLaScenePrediction prediction,
        IReadOnlyList<RandLaSegmentVote> votes)
    {
        MethodInfo method = typeof(SegmentClassificationStage).GetMethod(
            "BuildFinalClassifications",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (IReadOnlyList<SegmentClassification>)method.Invoke(
            null,
            new object?[] { context, tierB, thresholds, prediction, votes })!;
    }

    private static PipelineContext Context(params SegmentFeatures[] features) => new(
        new PipelineConfig
        {
            InputFilePath = "room.txt"
        },
        new ConsolePipelineLogger())
    {
        SegmentFeatures = features
    };

    private static Dictionary<int, SegmentClassification> TierBWindowClassifications(params SegmentFeatures[] features)
    {
        var classifications = new Dictionary<int, SegmentClassification>();
        foreach (SegmentFeatures feature in features)
        {
            classifications[feature.SegmentIndex] = new SegmentClassification
            {
                SegmentIndex = feature.SegmentIndex,
                Label = SegmentLabel.Window,
                Confidence = 0.66f,
                Source = "geometric_rule"
            };
        }

        return classifications;
    }

    private static Dictionary<int, SegmentClassification> TierBClassifications(params SegmentClassification[] classifications)
    {
        var bySegment = new Dictionary<int, SegmentClassification>();
        foreach (SegmentClassification classification in classifications)
        {
            bySegment[classification.SegmentIndex] = classification;
        }

        return bySegment;
    }

    private static RandLaScenePrediction Prediction(int pointCount = 3) => new()
    {
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        PointCount = pointCount
    };

    private static RandLaSegmentVote AcceptedWindowVote(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 100,
        MappedPredictionCount = 100,
        CoverageRatio = 1.0f,
        WinningRawClassId = 5,
        WinningRawClassName = "window",
        WinningLabel = SegmentLabel.Window,
        WinningVoteRatio = 0.92f,
        MeanConfidence = 0.91f,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "accepted",
        Accepted = true
    };

    private static RandLaSegmentVote UnavailableVote(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        Status = "unavailable",
        RejectionReason = "no learned predictions matched segment points"
    };

    private static SegmentFeatures WindowFeature(int segmentIndex, float xOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.75f,
        Verticality = 0.8f,
        NormalZ = 0.0f,
        AreaM2 = 0.8f,
        MinX = xOffset,
        MaxX = xOffset + 0.05f,
        MinY = 0.0f,
        MaxY = 0.8f,
        MinZ = 0.8f,
        MaxZ = 1.7f,
        SizeX = 0.05f,
        SizeY = 0.8f,
        SizeZ = 0.9f
    };
}
