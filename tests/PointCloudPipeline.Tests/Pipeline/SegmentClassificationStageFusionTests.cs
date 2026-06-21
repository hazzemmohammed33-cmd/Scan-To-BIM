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
        Assert.Equal(SegmentLabel.Clutter, results[2].Label);
        Assert.Equal("geometry_window_without_learned_neighbor", results[2].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_RoutesGeometryWindowFarFromSoftRandLaWindowEvidenceToClutter()
    {
        SegmentFeatures softRandLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures farGeometryWindow = DoorImplausibleWindowFeature(1, 4.0f);

        var context = Context(softRandLaWindow, farGeometryWindow);
        Dictionary<int, SegmentClassification> tierB = TierBWindowClassifications(softRandLaWindow, farGeometryWindow);
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            BelowVoteWindowVote(0),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.Window, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_priority_agreement", results[0].FusionOutcome);
        Assert.Equal(SegmentLabel.Clutter, results[1].Label);
        Assert.Equal("geometry_window_without_learned_neighbor", results[1].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesSoftRandLaWindowWhenVoteIsMixedButConfident()
    {
        SegmentFeatures mixedWindowWall = WindowFeature(0, 0.0f);
        var context = Context(mixedWindowWall);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(mixedWindowWall, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            BelowThresholdWindowVote(0, voteRatio: 0.35f, meanConfidence: 0.82f)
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
        Assert.Equal("below_threshold", results[0].LearnedEvidenceStatus);
        Assert.Contains("soft model-priority", results[0].FallbackReason);
    }

    [Fact]
    public void BuildFinalClassifications_DoesNotPromoteThinFragmentsWithoutDirectWindowEvidence()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures thinFrame = ThinWindowFrameFeature(1, xOffset: 0.04f, yOffset: 0.82f);

        var context = Context(randLaWindow, thinFrame);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(thinFrame, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction();
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.ReviewRequired, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("occluded_window_span_review_required", results[1].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_AcceptedRandLaClutterNearWindowDoesNotBecomeOcclusionReview()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures clutterBackedContinuation = BlindCoveredContinuationFeature(1, yOffset: 0.82f);

        var context = Context(randLaWindow, clutterBackedContinuation);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(clutterBackedContinuation, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedVote(1, SegmentLabel.Clutter, rawClassId: 12, rawClassName: "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.FinishSurfaceCandidate, results[1].Label);
        Assert.Equal("tier_b", results[1].Source);
        Assert.Equal("geometry_fallback", results[1].FusionOutcome);
        Assert.Equal("accepted", results[1].LearnedEvidenceStatus);
        Assert.Equal(SegmentLabel.Clutter, results[1].LearnedMappedLabel);
    }

    [Fact]
    public void BuildFinalClassifications_CompletesTouchingBlindCoveredWindowContinuation()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures blindCoveredContinuation = BlindCoveredContinuationFeature(1, yOffset: 0.82f);

        var context = Context(randLaWindow, blindCoveredContinuation);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(blindCoveredContinuation, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.Window, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("randla_window_anchor_geometry_completion", results[1].FusionOutcome);
        Assert.Equal("plausible_window_anchor_completion", results[1].GeometryPlausibilityStatus);
        Assert.Contains("anchor_segment=0", results[1].EvidenceSummary);
    }

    [Fact]
    public void BuildFinalClassifications_PromotesSmallBridgeFragmentBetweenTwoWindowSegments()
    {
        SegmentFeatures leftWindow = SideBySideWindowFeature(0, yOffset: 0.0f);
        SegmentFeatures bridgeFragment = SideBySideWindowFeature(1, yOffset: 0.90f, pointCount: 90);
        SegmentFeatures rightWindow = SideBySideWindowFeature(2, yOffset: 1.20f);

        var context = Context(leftWindow, bridgeFragment, rightWindow);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(leftWindow, SegmentLabel.Window),
            Classification(bridgeFragment, SegmentLabel.Clutter),
            Classification(rightWindow, SegmentLabel.Window));
        var prediction = Prediction(pointCount: 3);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1),
            AcceptedWindowVote(2)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.Window, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("geometry_window_bridge_between_window_segments", results[1].FusionOutcome);
        Assert.Equal("plausible_window_bridge", results[1].GeometryPlausibilityStatus);
    }

    [Fact]
    public void BuildFinalClassifications_PromotesVerticalBridgeBetweenUpperAndLowerWindows()
    {
        SegmentFeatures lowerWindow = VerticalStackWindowFeature(0, minZ: 0.80f, maxZ: 1.55f);
        SegmentFeatures bridgeFragment = VerticalStackWindowFeature(1, minZ: 1.58f, maxZ: 1.72f, pointCount: 90);
        SegmentFeatures upperWindow = VerticalStackWindowFeature(2, minZ: 1.75f, maxZ: 2.20f);

        var context = Context(lowerWindow, bridgeFragment, upperWindow);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(lowerWindow, SegmentLabel.Window),
            Classification(bridgeFragment, SegmentLabel.Wall),
            Classification(upperWindow, SegmentLabel.Window));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1),
            AcceptedWindowVote(2)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 3),
            votes);

        Assert.Equal(SegmentLabel.Window, results[1].Label);
        Assert.Equal("geometry_window_bridge_between_window_segments", results[1].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_FinalWindowBridgeOverridesAcceptedWallAndClutter()
    {
        SegmentFeatures lowerWindow = VerticalStackWindowFeature(0, minZ: 0.80f, maxZ: 1.55f);
        SegmentFeatures wallStrip = VerticalStackWindowFeature(1, minZ: 1.56f, maxZ: 1.66f, pointCount: 88);
        SegmentFeatures clutterStrip = VerticalStackWindowFeature(2, minZ: 1.67f, maxZ: 1.78f, pointCount: 430);
        SegmentFeatures upperWindow = VerticalStackWindowFeature(3, minZ: 1.79f, maxZ: 2.20f);

        var context = Context(lowerWindow, wallStrip, clutterStrip, upperWindow);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(lowerWindow, SegmentLabel.Window),
            Classification(wallStrip, SegmentLabel.Wall),
            Classification(clutterStrip, SegmentLabel.Clutter),
            Classification(upperWindow, SegmentLabel.Window));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedVote(1, SegmentLabel.Wall, rawClassId: 2, rawClassName: "wall"),
            AcceptedVote(2, SegmentLabel.Clutter, rawClassId: 12, rawClassName: "clutter"),
            AcceptedWindowVote(3)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 4),
            votes);

        Assert.Equal(SegmentLabel.Window, results[1].Label);
        Assert.Contains(
            results[1].FusionOutcome,
            new[] { "geometry_window_bridge_between_window_segments", "final_window_bridge_contagion" });
        Assert.Equal(SegmentLabel.Window, results[2].Label);
        Assert.Contains(
            results[2].FusionOutcome,
            new[] { "geometry_window_bridge_between_window_segments", "final_window_bridge_contagion" });
    }

    [Fact]
    public void BuildFinalClassifications_DoesNotCompleteNearbyFragmentWithoutVerticalOverlap()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures upperFragment = UpperContinuationFragmentFeature(1, yOffset: 0.82f);

        var context = Context(randLaWindow, upperFragment);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(upperFragment, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.ReviewRequired, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("occluded_window_span_review_required", results[1].FusionOutcome);
    }

    [Theory]
    [InlineData(SegmentLabel.Beam)]
    [InlineData(SegmentLabel.Column)]
    public void BuildFinalClassifications_RoutesGeometryOnlyBeamAndColumnToReviewWhenRandLaDoesNotSupportThem(SegmentLabel geometricLabel)
    {
        SegmentFeatures feature = StructuralFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            new SegmentClassification
            {
                SegmentIndex = feature.SegmentIndex,
                Label = geometricLabel,
                Confidence = 0.74f,
                Source = "geometric_rule"
            });
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            UnavailableVote(0)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.ReviewRequired, results[0].Label);
        Assert.Equal("fusion", results[0].Source);
        Assert.Equal("geometry_structural_without_learned_support", results[0].FusionOutcome);
        Assert.Equal("geometry-only beam/column is not supported by accepted RandLA evidence", results[0].FallbackReason);
    }

    [Fact]
    public void BuildFinalClassifications_RejectsGeometryOnlyDoorWhenRandLaWallAccepted()
    {
        SegmentFeatures feature = WallFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Door));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Wall, rawClassId: 2, rawClassName: "wall")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Wall, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_door_rejects_geometry_door", results[0].FusionOutcome);
        Assert.Contains("geometry door rejected", results[0].EvidenceSummary);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesAcceptedRandLaDoorWhenGeometryMisses()
    {
        SegmentFeatures feature = DoorFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Wall));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedDoorVote(0)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Door, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_door_priority_override", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_ModelDoorBelowThresholdDoesNotRelabelGeoSegment()
    {
        SegmentFeatures feature = DoorImplausibleWindowFeature(0, 0.0f);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Wall));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            BelowThresholdVote(0, SegmentLabel.Door, rawClassId: 6, rawClassName: "door")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Wall, results[0].Label);
        Assert.Equal("tier_b", results[0].Source);
        Assert.Equal("below_learned_threshold", results[0].FusionOutcome);
        Assert.Equal("below_threshold", results[0].LearnedEvidenceStatus);
        Assert.Equal("implausible_geometry", results[0].GeometryPlausibilityStatus);
        Assert.Contains("winning vote ratio 0.35 below 0.70", results[0].FallbackReason);
    }

    [Fact]
    public void BuildFinalClassifications_ModelBeamBelowThresholdDoesNotRelabelGeoSegment()
    {
        SegmentFeatures feature = WallFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.FinishSurface));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            BelowThresholdVote(0, SegmentLabel.Beam, rawClassId: 3, rawClassName: "beam")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.FinishSurface, results[0].Label);
        Assert.Equal("tier_b", results[0].Source);
        Assert.Equal("below_learned_threshold", results[0].FusionOutcome);
        Assert.Equal("below_threshold", results[0].LearnedEvidenceStatus);
        Assert.Equal("implausible_geometry", results[0].GeometryPlausibilityStatus);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesAcceptedRandLaBeamWhenGeometryMisses()
    {
        SegmentFeatures feature = BeamFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.FinishSurface));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Beam, rawClassId: 3, rawClassName: "beam")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Beam, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_beam_priority_override", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_IgnoresAcceptedRandLaBeamBelowMinimumPointCount()
    {
        SegmentFeatures feature = BeamFeature(0, pointCount: 199);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.FinishSurface));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Beam, rawClassId: 3, rawClassName: "beam")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds { BeamMinPointCount = 200 },
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.FinishSurface, results[0].Label);
        Assert.Equal("tier_b", results[0].Source);
        Assert.Contains("point count 199 below minimum 200", results[0].FallbackReason);
    }

    [Fact]
    public void BuildModelOnlyClassifications_RoutesBeamBelowMinimumPointCountToReview()
    {
        SegmentFeatures feature = BeamFeature(0, pointCount: 199);
        var context = Context(feature);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Beam, rawClassId: 3, rawClassName: "beam")
        };

        MethodInfo method = typeof(SegmentClassificationStage).GetMethod(
            "BuildModelOnlyClassifications",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var results = (IReadOnlyList<SegmentClassification>)method.Invoke(
            null,
            new object?[]
            {
                context,
                new TierBThresholds { BeamMinPointCount = 200 },
                Prediction(pointCount: 1),
                votes
            })!;

        Assert.Single(results);
        Assert.Equal(SegmentLabel.ReviewRequired, results[0].Label);
        Assert.Equal("beam_below_minimum_point_count", results[0].FusionOutcome);
        Assert.Contains("point count 199 below minimum 200", results[0].FallbackReason);
    }

    [Fact]
    public void RemoveLowPointCountBeamLabels_ReclassifiesBeamAsClutterBeforeArtifacts()
    {
        SegmentFeatures lowSupportBeam = BeamFeature(0, pointCount: 199);
        SegmentFeatures supportedBeam = BeamFeature(1, pointCount: 200);
        SegmentClassification[] classifications =
        {
            Classification(lowSupportBeam, SegmentLabel.Beam),
            Classification(supportedBeam, SegmentLabel.Beam)
        };

        MethodInfo method = typeof(SegmentClassificationStage).GetMethod(
            "RemoveLowPointCountBeamLabels",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var results = (IReadOnlyList<SegmentClassification>)method.Invoke(
            null,
            new object?[]
            {
                new[] { lowSupportBeam, supportedBeam },
                classifications,
                200
            })!;

        SegmentClassification removed = results.Single(result => result.SegmentIndex == 0);
        Assert.Equal(SegmentLabel.Clutter, removed.Label);
        Assert.Equal("classification_filter", removed.Source);
        Assert.Equal("beam_removed_below_minimum_point_count", removed.FusionOutcome);
        Assert.Contains("classification.beam_min_point_count_filter", removed.MethodIds);
        Assert.Contains("point count 199 below minimum 200", removed.FallbackReason);

        Assert.Equal(
            SegmentLabel.Beam,
            results.Single(result => result.SegmentIndex == 1).Label);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesAcceptedRandLaColumnWhenGeometryMisses()
    {
        SegmentFeatures feature = ColumnFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.FinishSurface));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Column, rawClassId: 4, rawClassName: "column")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Column, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_column_priority_override", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_RecoversAdjacentColumnFragmentsFromWallAndReview()
    {
        SegmentFeatures anchor = ColumnFeature(0);
        SegmentFeatures wallFragment = ColumnFragmentFeature(1, xOffset: 0.30f);
        SegmentFeatures reviewFragment = ColumnFragmentFeature(2, xOffset: 0.58f);
        var context = Context(anchor, wallFragment, reviewFragment);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(anchor, SegmentLabel.Column),
            Classification(wallFragment, SegmentLabel.Wall),
            Classification(reviewFragment, SegmentLabel.ReviewRequired));
        RandLaSegmentVote[] votes =
        {
            UnavailableVote(0),
            UnavailableVote(1),
            UnavailableVote(2)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(),
            votes);

        Assert.All(results, result => Assert.Equal(SegmentLabel.Column, result.Label));
        Assert.Contains(
            results,
            result => result.SegmentIndex == 1 &&
                      result.FusionOutcome == "column_fragment_recovery_from_adjacent_vertical_segments");
        Assert.Contains(
            results,
            result => result.SegmentIndex == 2 &&
                      result.EvidenceSummary!.Contains("member_ids=0,1,2"));
    }

    [Fact]
    public void BuildFinalClassifications_DoesNotRecoverOpeningReviewAsColumnFragment()
    {
        SegmentFeatures anchor = ColumnFeature(0);
        SegmentFeatures openingJamb = ColumnFragmentFeature(1, xOffset: 0.30f);
        var context = Context(anchor, openingJamb);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(anchor, SegmentLabel.Column),
            OpeningReviewClassification(openingJamb));
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Column, rawClassId: 4, rawClassName: "column"),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(),
            votes);

        Assert.Equal(SegmentLabel.Column, results.Single(result => result.SegmentIndex == 0).Label);
        Assert.Equal(SegmentLabel.ReviewRequired, results.Single(result => result.SegmentIndex == 1).Label);
    }

    [Fact]
    public void BuildFinalClassifications_RandLaClutterDoesNotOverrideGeometryWall()
    {
        SegmentFeatures feature = WallFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Wall));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Clutter, rawClassId: 12, rawClassName: "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Wall, results[0].Label);
        Assert.Equal("tier_b", results[0].Source);
        Assert.Equal("geometry_fallback", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesAcceptedRandLaFloorWhenGeometryMisses()
    {
        SegmentFeatures feature = FloorFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Clutter));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Floor, rawClassId: 1, rawClassName: "floor")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Floor, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_floor_priority_preserved", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_PreservesGeometryFloorWhenRandLaUnavailable()
    {
        SegmentFeatures feature = FloorFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Floor));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            UnavailableVote(0)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Floor, results[0].Label);
        Assert.Equal("tier_b", results[0].Source);
        Assert.Equal("geometry_fallback", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_RoutesGeometryDoorWithoutModelSupportToReview()
    {
        SegmentFeatures feature = WallFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Door));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            UnavailableVote(0)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.ReviewRequired, results[0].Label);
        Assert.Equal("fusion", results[0].Source);
        Assert.Equal("geometry_door_without_model_support", results[0].FusionOutcome);
        Assert.Equal("geometry door is unsupported by model door evidence", results[0].FallbackReason);
    }

    [Fact]
    public void BuildFinalClassifications_RoutesGeometryDoorWithBelowThresholdModelDoorToReview()
    {
        SegmentFeatures feature = DoorFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Door));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            BelowThresholdVote(0, SegmentLabel.Door, rawClassId: 6, rawClassName: "door")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.ReviewRequired, results[0].Label);
        Assert.Equal("fusion", results[0].Source);
        Assert.Equal("geometry_door_without_model_support", results[0].FusionOutcome);
        Assert.Equal("below_threshold", results[0].LearnedEvidenceStatus);
    }

    [Fact]
    public void BuildFinalClassifications_RejectsGeometryWindowWhenRandLaWallAccepted()
    {
        SegmentFeatures feature = WallFeature(0);
        var context = Context(feature);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(feature, SegmentLabel.Window));
        var prediction = Prediction(pointCount: 1);
        RandLaSegmentVote[] votes =
        {
            AcceptedVote(0, SegmentLabel.Wall, rawClassId: 2, rawClassName: "wall")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Single(results);
        Assert.Equal(SegmentLabel.Wall, results[0].Label);
        Assert.Equal("randla", results[0].Source);
        Assert.Equal("learned_window_rejects_geometry_window", results[0].FusionOutcome);
    }

    [Fact]
    public void BuildFinalClassifications_RoutesWeakOccludedWindowContinuationToReview()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures weakContinuation = ThinWindowFrameFeature(1, xOffset: 0.04f, yOffset: 0.82f);

        var context = Context(randLaWindow, weakContinuation);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(weakContinuation, SegmentLabel.FinishSurfaceCandidate));
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            UnavailableVote(1)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        Assert.Equal(SegmentLabel.ReviewRequired, results[1].Label);
        Assert.Equal("fusion", results[1].Source);
        Assert.Equal("occluded_window_span_review_required", results[1].FusionOutcome);
        Assert.Equal("occluded_window_span_uncertain", results[1].FallbackReason);
    }

    [Fact]
    public void BuildFinalClassifications_DoesNotRouteAcceptedCeilingEvidenceToWindowReview()
    {
        SegmentFeatures randLaWindow = WindowFeature(0, 0.0f);
        SegmentFeatures ceilingCandidateNearWindow = ThinWindowFrameFeature(1, xOffset: 0.04f, yOffset: 0.82f);

        var context = Context(randLaWindow, ceilingCandidateNearWindow);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(randLaWindow, SegmentLabel.Window),
            Classification(ceilingCandidateNearWindow, SegmentLabel.CeilingCandidate));
        var prediction = Prediction(pointCount: 2);
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedVote(1, SegmentLabel.Ceiling, rawClassId: 0, rawClassName: "ceiling")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            prediction,
            votes);

        SegmentClassification ceiling = results.Single(result => result.SegmentIndex == 1);
        Assert.Equal(SegmentLabel.CeilingCandidate, ceiling.Label);
        Assert.Equal("tier_b", ceiling.Source);
        Assert.Equal("geometry_fallback", ceiling.FusionOutcome);
        Assert.Equal(SegmentLabel.Ceiling, ceiling.LearnedMappedLabel);
    }

    [Fact]
    public void BuildFinalClassifications_CompletesWholeSegmentsInsideLearnedSeedRectangle()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures firstCap = VerticalRectangleFeature(1, 1.5f, 3f, 5f, 6f);
        SegmentFeatures secondCap = VerticalRectangleFeature(2, 3f, 4.5f, 5f, 6f);
        SegmentFeatures enclosedClutter = VerticalRectangleFeature(3, 1f, 5f, 4.1f, 4.9f, pointCount: 600);
        SegmentFeatures lateralFragment = VerticalRectangleFeature(4, 8f, 10f, 4.1f, 4.9f, pointCount: 600);

        var context = Context(seed, firstCap, secondCap, enclosedClutter, lateralFragment);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Wall),
            Classification(firstCap, SegmentLabel.FinishSurfaceCandidate),
            OpeningReviewClassification(secondCap),
            Classification(enclosedClutter, SegmentLabel.Wall),
            Classification(lateralFragment, SegmentLabel.FinishSurfaceCandidate));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            UnavailableVote(2),
            AcceptedVote(3, SegmentLabel.Clutter, 12, "clutter"),
            UnavailableVote(4)
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 5),
            votes);

        SegmentClassification completed = results.Single(result => result.SegmentIndex == 3);
        Assert.Equal(SegmentLabel.Window, completed.Label);
        Assert.Equal("window_vertical_rectangle_completion", completed.FusionOutcome);
        Assert.Contains("classify.window_vertical_rectangle_completion", completed.MethodIds);
        Assert.Contains("anchor_id=segment_000000", completed.EvidenceSummary);
        Assert.Contains("cap_ids=segment_000001,segment_000002", completed.EvidenceSummary);
        Assert.NotEqual(
            SegmentLabel.Window,
            results.Single(result => result.SegmentIndex == 4).Label);
    }

    [Fact]
    public void BuildFinalClassifications_MergesLowerCoplanarWindowSeedsBeforeCompletingRectangle()
    {
        SegmentFeatures mainSeed = VerticalRectangleFeature(0, 0f, 1f, 2f, 4f);
        SegmentFeatures lowerExtension = VerticalRectangleFeature(1, 1.05f, 1.4f, 2f, 4f, pointCount: 120);
        SegmentFeatures mainCap = VerticalRectangleFeature(2, 0.2f, 0.8f, 5f, 5.4f, pointCount: 80);
        SegmentFeatures edgeCap = VerticalRectangleFeature(3, 0.85f, 1.35f, 5f, 5.4f, pointCount: 80);
        SegmentFeatures enclosedWall = VerticalRectangleFeature(4, 1.0f, 1.35f, 4.15f, 4.8f, pointCount: 600);
        SegmentFeatures lateralFragment = VerticalRectangleFeature(5, 1.75f, 2.1f, 4.15f, 4.8f, pointCount: 600);

        var context = Context(mainSeed, lowerExtension, mainCap, edgeCap, enclosedWall, lateralFragment);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(mainSeed, SegmentLabel.Wall),
            Classification(lowerExtension, SegmentLabel.Window),
            Classification(mainCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(edgeCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(enclosedWall, SegmentLabel.Wall),
            Classification(lateralFragment, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedWindowVote(2),
            AcceptedWindowVote(3),
            AcceptedVote(4, SegmentLabel.Wall, 2, "wall"),
            AcceptedVote(5, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 5),
            votes);

        SegmentClassification completed = results.Single(result => result.SegmentIndex == 4);
        Assert.Equal(SegmentLabel.Window, completed.Label);
        Assert.Equal("window_vertical_rectangle_completion", completed.FusionOutcome);
        Assert.Contains("seed_member_ids=segment_000000,segment_000001", completed.EvidenceSummary);
        Assert.Contains("cap_ids=segment_000002,segment_000003", completed.EvidenceSummary);
        Assert.NotEqual(
            SegmentLabel.Window,
            results.Single(result => result.SegmentIndex == 5).Label);
    }

    [Fact]
    public void BuildFinalClassifications_MergesGeometryRetainedLowerWindowSeedsBeforeCompletingRectangle()
    {
        SegmentFeatures learnedSeed = VerticalRectangleFeature(0, 0f, 1f, 2f, 4f);
        SegmentFeatures retainedGeometryWindow = VerticalRectangleFeature(1, 1.05f, 1.4f, 2f, 4f, pointCount: 120);
        SegmentFeatures mainCap = VerticalRectangleFeature(2, 0.2f, 0.8f, 5f, 5.4f, pointCount: 80);
        SegmentFeatures edgeCap = VerticalRectangleFeature(3, 0.85f, 1.35f, 5f, 5.4f, pointCount: 80);
        SegmentFeatures enclosedClutter = VerticalRectangleFeature(4, 1.0f, 1.35f, 4.15f, 4.8f, pointCount: 600);

        var context = Context(learnedSeed, retainedGeometryWindow, mainCap, edgeCap, enclosedClutter);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(learnedSeed, SegmentLabel.Wall),
            Classification(retainedGeometryWindow, SegmentLabel.Window),
            Classification(mainCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(edgeCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(enclosedClutter, SegmentLabel.Clutter));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedVote(1, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedWindowVote(2),
            AcceptedWindowVote(3),
            AcceptedVote(4, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 5),
            votes);

        SegmentClassification retained = results.Single(result => result.SegmentIndex == 1);
        Assert.Equal(SegmentLabel.Window, retained.Label);
        Assert.Equal("geometry_window_near_learned_window", retained.FusionOutcome);

        SegmentClassification completed = results.Single(result => result.SegmentIndex == 4);
        Assert.Equal(SegmentLabel.Window, completed.Label);
        Assert.Equal("window_vertical_rectangle_completion", completed.FusionOutcome);
        Assert.Contains("seed_member_ids=segment_000000,segment_000001", completed.EvidenceSummary);
    }

    [Fact]
    public void BuildFinalClassifications_UsesCandidateWidthForExactHorizontalContainmentBoundary()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures cap = VerticalRectangleFeature(1, 1.5f, 4.5f, 5f, 6f);
        SegmentFeatures exactBoundary = VerticalRectangleFeature(2, -0.2f, 0.8f, 3f, 5f, pointCount: 600);
        SegmentFeatures belowBoundary = VerticalRectangleFeature(3, -0.201f, 0.799f, 3f, 5f, pointCount: 600);

        var context = Context(seed, cap, exactBoundary, belowBoundary);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Wall),
            Classification(cap, SegmentLabel.FinishSurfaceCandidate),
            Classification(exactBoundary, SegmentLabel.Wall),
            Classification(belowBoundary, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedVote(3, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 4),
            votes);

        Assert.Equal(
            "window_vertical_rectangle_completion",
            results.Single(result => result.SegmentIndex == 2).FusionOutcome);
        Assert.Equal(
            SegmentLabel.Wall,
            results.Single(result => result.SegmentIndex == 3).Label);
    }

    [Fact]
    public void BuildFinalClassifications_RejectsCapBelowRequiredUnionCoverage()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures cap = VerticalRectangleFeature(1, 2f, 4f, 5f, 6f);
        SegmentFeatures enclosed = VerticalRectangleFeature(2, 1f, 5f, 4.1f, 4.9f, pointCount: 600);

        var context = Context(seed, cap, enclosed);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Wall),
            Classification(cap, SegmentLabel.FinishSurfaceCandidate),
            Classification(enclosed, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(),
            votes);

        Assert.NotEqual(SegmentLabel.Window, results.Single(result => result.SegmentIndex == 2).Label);
    }

    [Fact]
    public void BuildFinalClassifications_RejectsCapBeyondHalfSeedHeight()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures cap = VerticalRectangleFeature(1, 1.5f, 4.5f, 5.01f, 6f);
        SegmentFeatures enclosed = VerticalRectangleFeature(2, 1f, 5f, 4.1f, 4.9f, pointCount: 600);

        var context = Context(seed, cap, enclosed);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Wall),
            Classification(cap, SegmentLabel.FinishSurfaceCandidate),
            Classification(enclosed, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(),
            votes);

        Assert.NotEqual(SegmentLabel.Window, results.Single(result => result.SegmentIndex == 2).Label);
    }

    [Fact]
    public void BuildFinalClassifications_ExcludesOffPlaneHorizontalAndThickSegments()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures cap = VerticalRectangleFeature(1, 1.5f, 4.5f, 5f, 6f);
        SegmentFeatures offPlane = VerticalRectangleFeature(
            2, 1f, 5f, 3f, 5f, planeOffset: 0.20f, pointCount: 600);
        SegmentFeatures horizontal = VerticalRectangleFeature(
            3, 1f, 5f, 3f, 5f, normalZ: 0.90f, pointCount: 600);
        SegmentFeatures thick = VerticalRectangleFeature(
            4, 1f, 5f, 3f, 5f, thickness: 0.30f, pointCount: 600);

        var context = Context(seed, cap, offPlane, horizontal, thick);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Wall),
            Classification(cap, SegmentLabel.FinishSurfaceCandidate),
            Classification(offPlane, SegmentLabel.Wall),
            Classification(horizontal, SegmentLabel.Wall),
            Classification(thick, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedVote(3, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedVote(4, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 5),
            votes);

        Assert.All(
            results.Where(result => result.SegmentIndex >= 2),
            result => Assert.NotEqual(SegmentLabel.Window, result.Label));
    }

    [Fact]
    public void BuildFinalClassifications_KeepsAdjacentWindowCorridorsSeparate()
    {
        SegmentFeatures firstSeed = VerticalRectangleFeature(0, 0f, 2f, 1f, 3f);
        SegmentFeatures firstCap = VerticalRectangleFeature(1, 0.5f, 1.5f, 4f, 4.5f);
        SegmentFeatures firstMember = VerticalRectangleFeature(2, 0.25f, 1.75f, 3.1f, 3.9f, pointCount: 600);
        SegmentFeatures secondSeed = VerticalRectangleFeature(3, 3f, 5f, 1f, 3f);
        SegmentFeatures secondCap = VerticalRectangleFeature(4, 3.5f, 4.5f, 4f, 4.5f);
        SegmentFeatures secondMember = VerticalRectangleFeature(5, 3.25f, 4.75f, 3.1f, 3.9f, pointCount: 600);
        SegmentFeatures betweenWindows = VerticalRectangleFeature(6, 2.1f, 2.9f, 2f, 4f, pointCount: 600);

        var context = Context(
            firstSeed,
            firstCap,
            firstMember,
            secondSeed,
            secondCap,
            secondMember,
            betweenWindows);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(firstSeed, SegmentLabel.Wall),
            Classification(firstCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(firstMember, SegmentLabel.Wall),
            Classification(secondSeed, SegmentLabel.Wall),
            Classification(secondCap, SegmentLabel.FinishSurfaceCandidate),
            Classification(secondMember, SegmentLabel.Wall),
            Classification(betweenWindows, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            AcceptedWindowVote(0),
            AcceptedWindowVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedWindowVote(3),
            AcceptedWindowVote(4),
            AcceptedVote(5, SegmentLabel.Clutter, 12, "clutter"),
            AcceptedVote(6, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(pointCount: 7),
            votes);

        Assert.Equal(
            "window_vertical_rectangle_completion",
            results.Single(result => result.SegmentIndex == 2).FusionOutcome);
        Assert.Equal(
            "window_vertical_rectangle_completion",
            results.Single(result => result.SegmentIndex == 5).FusionOutcome);
        Assert.NotEqual(
            SegmentLabel.Window,
            results.Single(result => result.SegmentIndex == 6).Label);
    }

    [Fact]
    public void BuildFinalClassifications_RequiresStrongLearnedWindowSeed()
    {
        SegmentFeatures seed = VerticalRectangleFeature(0, 0f, 6f, 2f, 4f);
        SegmentFeatures reviewCap = VerticalRectangleFeature(1, 1.5f, 4.5f, 5f, 6f);
        SegmentFeatures enclosed = VerticalRectangleFeature(2, 1f, 5f, 4.1f, 4.9f);

        var context = Context(seed, reviewCap, enclosed);
        Dictionary<int, SegmentClassification> tierB = TierBClassifications(
            Classification(seed, SegmentLabel.Window),
            OpeningReviewClassification(reviewCap),
            Classification(enclosed, SegmentLabel.Wall));
        RandLaSegmentVote[] votes =
        {
            UnavailableVote(0),
            UnavailableVote(1),
            AcceptedVote(2, SegmentLabel.Clutter, 12, "clutter")
        };

        IReadOnlyList<SegmentClassification> results = BuildFinal(
            context,
            tierB,
            new TierBThresholds(),
            Prediction(),
            votes);

        Assert.NotEqual(SegmentLabel.Window, results.Single(result => result.SegmentIndex == 2).Label);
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

    private static SegmentClassification Classification(SegmentFeatures feature, SegmentLabel label) => new()
    {
        SegmentIndex = feature.SegmentIndex,
        Label = label,
        Confidence = 0.66f,
        Source = "geometric_rule"
    };

    private static SegmentClassification OpeningReviewClassification(SegmentFeatures feature) => new()
    {
        SegmentIndex = feature.SegmentIndex,
        Label = SegmentLabel.ReviewRequired,
        Confidence = 0.58f,
        Source = "geometric_rule",
        ContextEvidence = new StructuralContextEvidence
        {
            ReviewSubtype = "opening_review"
        }
    };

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

    private static RandLaSegmentVote BelowVoteWindowVote(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 90,
        MappedPredictionCount = 90,
        CoverageRatio = 0.90f,
        WinningRawClassId = 5,
        WinningRawClassName = "window",
        WinningLabel = SegmentLabel.Window,
        WinningVoteRatio = 0.50f,
        MeanConfidence = 0.86f,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "below_threshold",
        Accepted = false,
        RejectionReason = "winning vote ratio 0.50 below 0.60"
    };

    private static RandLaSegmentVote BelowThresholdWindowVote(
        int segmentIndex,
        float voteRatio,
        float meanConfidence) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 100,
        MappedPredictionCount = 100,
        CoverageRatio = 1.0f,
        WinningRawClassId = 5,
        WinningRawClassName = "window",
        WinningLabel = SegmentLabel.Window,
        WinningVoteRatio = voteRatio,
        MeanConfidence = meanConfidence,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "below_threshold",
        Accepted = false,
        RejectionReason = $"winning vote ratio {voteRatio:F2} below 0.55"
    };

    private static RandLaSegmentVote BelowThresholdVote(
        int segmentIndex,
        SegmentLabel label,
        int rawClassId,
        string rawClassName) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 100,
        MappedPredictionCount = 100,
        CoverageRatio = 1.0f,
        WinningRawClassId = rawClassId,
        WinningRawClassName = rawClassName,
        WinningLabel = label,
        WinningVoteRatio = 0.35f,
        MeanConfidence = 0.42f,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "below_threshold",
        Accepted = false,
        RejectionReason = "winning vote ratio 0.35 below 0.70"
    };

    private static RandLaSegmentVote AcceptedDoorVote(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 100,
        MappedPredictionCount = 100,
        CoverageRatio = 1.0f,
        WinningRawClassId = 6,
        WinningRawClassName = "door",
        WinningLabel = SegmentLabel.Door,
        WinningVoteRatio = 1.0f,
        MeanConfidence = 0.96f,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "accepted",
        Accepted = true
    };

    private static RandLaSegmentVote AcceptedVote(
        int segmentIndex,
        SegmentLabel label,
        int rawClassId,
        string rawClassName) => new()
    {
        SegmentIndex = segmentIndex,
        SegmentPointCount = 100,
        MatchedPredictionCount = 100,
        MappedPredictionCount = 100,
        CoverageRatio = 1.0f,
        WinningRawClassId = rawClassId,
        WinningRawClassName = rawClassName,
        WinningLabel = label,
        WinningVoteRatio = 0.94f,
        MeanConfidence = 0.93f,
        LabelSpace = "s3dis13",
        CheckpointArea = "Area_1",
        CheckpointSnapshot = "snap-26001",
        Status = "accepted",
        Accepted = true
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
        SizeZ = 0.9f,
        CentroidX = xOffset + 0.025f,
        CentroidY = 0.4f,
        CentroidZ = 1.25f
    };

    private static SegmentFeatures VerticalRectangleFeature(
        int segmentIndex,
        float horizontalMin,
        float horizontalMax,
        float minZ,
        float maxZ,
        float planeOffset = 0f,
        float thickness = 0.05f,
        float normalZ = 0f,
        int pointCount = 100) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = pointCount,
        Planarity = 0.75f,
        Verticality = 0.8f,
        NormalZ = normalZ,
        AreaM2 = (horizontalMax - horizontalMin) * (maxZ - minZ),
        MinX = planeOffset,
        MaxX = planeOffset + thickness,
        MinY = horizontalMin,
        MaxY = horizontalMax,
        MinZ = minZ,
        MaxZ = maxZ,
        SizeX = thickness,
        SizeY = horizontalMax - horizontalMin,
        SizeZ = maxZ - minZ
    };

    private static SegmentFeatures DoorImplausibleWindowFeature(int segmentIndex, float xOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.75f,
        Verticality = 0.8f,
        NormalZ = 0.0f,
        AreaM2 = 0.6f,
        MinX = xOffset,
        MaxX = xOffset + 0.05f,
        MinY = 0.0f,
        MaxY = 0.8f,
        MinZ = 0.9f,
        MaxZ = 1.6f,
        SizeX = 0.05f,
        SizeY = 0.8f,
        SizeZ = 0.7f
    };

    private static SegmentFeatures ThinWindowFrameFeature(int segmentIndex, float xOffset, float yOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 60,
        Planarity = 0.6f,
        Verticality = 0.75f,
        NormalZ = 0.0f,
        AreaM2 = 0.18f,
        MinX = xOffset,
        MaxX = xOffset + 0.04f,
        MinY = yOffset,
        MaxY = yOffset + 0.12f,
        MinZ = 0.8f,
        MaxZ = 1.7f,
        SizeX = 0.04f,
        SizeY = 0.12f,
        SizeZ = 0.9f
    };

    private static SegmentFeatures BlindCoveredContinuationFeature(int segmentIndex, float yOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 120,
        Planarity = 0.78f,
        Verticality = 0.82f,
        NormalZ = 0.0f,
        AreaM2 = 0.72f,
        MinX = 0.0f,
        MaxX = 0.05f,
        MinY = yOffset,
        MaxY = yOffset + 0.80f,
        MinZ = 0.8f,
        MaxZ = 1.7f,
        SizeX = 0.05f,
        SizeY = 0.80f,
        SizeZ = 0.9f
    };

    private static SegmentFeatures UpperContinuationFragmentFeature(int segmentIndex, float yOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 120,
        Planarity = 0.78f,
        Verticality = 0.82f,
        NormalZ = 0.0f,
        AreaM2 = 0.72f,
        MinX = 0.0f,
        MaxX = 0.05f,
        MinY = yOffset,
        MaxY = yOffset + 0.80f,
        MinZ = 2.15f,
        MaxZ = 2.55f,
        SizeX = 0.05f,
        SizeY = 0.80f,
        SizeZ = 0.40f
    };

    private static SegmentFeatures StructuralFeature(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.7f,
        Linearity = 0.6f,
        Verticality = 0.7f,
        NormalZ = 0.0f,
        AreaM2 = 0.8f,
        MinX = 0.0f,
        MaxX = 0.35f,
        MinY = 0.0f,
        MaxY = 2.0f,
        MinZ = 0.4f,
        MaxZ = 2.8f,
        SizeX = 0.35f,
        SizeY = 2.0f,
        SizeZ = 2.4f
    };

    private static SegmentFeatures WallFeature(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.78f,
        Verticality = 0.82f,
        NormalZ = 0.0f,
        AreaM2 = 2.4f,
        MinX = 0.0f,
        MaxX = 0.10f,
        MinY = 0.0f,
        MaxY = 2.0f,
        MinZ = 0.0f,
        MaxZ = 2.4f,
        SizeX = 0.10f,
        SizeY = 2.0f,
        SizeZ = 2.4f
    };

    private static SegmentFeatures DoorFeature(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.70f,
        Verticality = 0.85f,
        NormalZ = 0.0f,
        AreaM2 = 1.9f,
        MinX = 0.0f,
        MaxX = 0.08f,
        MinY = 0.0f,
        MaxY = 0.9f,
        MinZ = 0.0f,
        MaxZ = 2.1f,
        SizeX = 0.08f,
        SizeY = 0.9f,
        SizeZ = 2.1f
    };

    private static SegmentFeatures BeamFeature(int segmentIndex, int pointCount = 200) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = pointCount,
        Planarity = 0.65f,
        Linearity = 0.72f,
        Verticality = 0.25f,
        NormalZ = 0.2f,
        AreaM2 = 1.2f,
        MinX = 0.0f,
        MaxX = 0.35f,
        MinY = 0.0f,
        MaxY = 2.8f,
        MinZ = 2.2f,
        MaxZ = 2.6f,
        SizeX = 0.35f,
        SizeY = 2.8f,
        SizeZ = 0.4f
    };

    private static SegmentFeatures ColumnFeature(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.68f,
        Linearity = 0.55f,
        Verticality = 0.82f,
        NormalZ = 0.0f,
        AreaM2 = 0.9f,
        MinX = 0.0f,
        MaxX = 0.35f,
        MinY = 0.0f,
        MaxY = 0.40f,
        MinZ = 0.0f,
        MaxZ = 2.7f,
        SizeX = 0.35f,
        SizeY = 0.40f,
        SizeZ = 2.7f
    };

    private static SegmentFeatures ColumnFragmentFeature(int segmentIndex, float xOffset) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 95,
        Planarity = 0.62f,
        Linearity = 0.64f,
        Verticality = 0.80f,
        NormalZ = 0.0f,
        AreaM2 = 0.70f,
        MinX = xOffset,
        MaxX = xOffset + 0.32f,
        MinY = 0.02f,
        MaxY = 0.42f,
        MinZ = 0.0f,
        MaxZ = 2.65f,
        SizeX = 0.32f,
        SizeY = 0.40f,
        SizeZ = 2.65f,
        CentroidX = xOffset + 0.16f,
        CentroidY = 0.22f,
        CentroidZ = 1.32f
    };

    private static SegmentFeatures FloorFeature(int segmentIndex) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = 100,
        Planarity = 0.82f,
        Verticality = 0.05f,
        NormalZ = 0.95f,
        AreaM2 = 4.0f,
        MinX = 0.0f,
        MaxX = 2.0f,
        MinY = 0.0f,
        MaxY = 2.0f,
        MinZ = 0.0f,
        MaxZ = 0.08f,
        SizeX = 2.0f,
        SizeY = 2.0f,
        SizeZ = 0.08f
    };

    private static SegmentFeatures SideBySideWindowFeature(
        int segmentIndex,
        float yOffset,
        int pointCount = 160) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = pointCount,
        Planarity = 0.72f,
        Verticality = 0.78f,
        NormalZ = 0.03f,
        AreaM2 = 0.72f,
        MinX = 0.0f,
        MaxX = 0.05f,
        MinY = yOffset,
        MaxY = yOffset + 0.85f,
        MinZ = 0.82f,
        MaxZ = 1.68f,
        SizeX = 0.05f,
        SizeY = 0.85f,
        SizeZ = 0.86f,
        CentroidX = 0.025f,
        CentroidY = yOffset + 0.425f,
        CentroidZ = 1.25f
    };

    private static SegmentFeatures VerticalStackWindowFeature(
        int segmentIndex,
        float minZ,
        float maxZ,
        int pointCount = 160) => new()
    {
        SegmentIndex = segmentIndex,
        PointCount = pointCount,
        Planarity = 0.76f,
        Verticality = 0.82f,
        NormalZ = 0.02f,
        AreaM2 = 0.85f * (maxZ - minZ),
        MinX = 0.0f,
        MaxX = 0.05f,
        MinY = 0.0f,
        MaxY = 0.85f,
        MinZ = minZ,
        MaxZ = maxZ,
        SizeX = 0.05f,
        SizeY = 0.85f,
        SizeZ = maxZ - minZ,
        CentroidX = 0.025f,
        CentroidY = 0.425f,
        CentroidZ = (minZ + maxZ) * 0.5f
    };
}
