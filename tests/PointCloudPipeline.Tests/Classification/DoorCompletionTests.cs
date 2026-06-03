using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class DoorCompletionTests
{
    [Fact]
    public void CompleteDoors_RectifiesDoorAndSnapsSmallBottomGapToFloor()
    {
        SegmentFeatures floor = Feature(0, SegmentLabel.Floor, minX: -1f, maxX: 2f, minY: -1f, maxY: 2f, minZ: -0.02f, maxZ: 0f);
        SegmentFeatures door = Feature(4, SegmentLabel.Door, minX: 0.1f, maxX: 0.95f, minY: 0.02f, maxY: 0.09f, minZ: 0.14f, maxZ: 2.08f);

        DoorCompletionArtifact artifact = DoorCompletion.CompleteDoors(
            new[] { floor, door },
            new[]
            {
                Classification(floor, SegmentLabel.Floor),
                Classification(door, SegmentLabel.Door, source: "randla", fusionOutcome: "learned_door_priority_override")
            });

        DoorCompletionCandidate candidate = Assert.Single(artifact.Candidates);
        Assert.Equal(4, candidate.SegmentIndex);
        Assert.Equal("x", candidate.WidthAxis);
        Assert.Equal("y", candidate.PlaneAxis);
        Assert.Equal("learned_door_priority_override", candidate.FusionOutcome);
        Assert.Equal(0f, candidate.CompletedExtent.MinZ, precision: 3);
        Assert.Equal(0.14f, candidate.BottomSnapM, precision: 3);
        Assert.Equal(4, candidate.CompletedCorners.Count);
        Assert.Contains("snapped to detected floor", candidate.CompletionReason);
    }

    [Fact]
    public void CompleteDoors_RejectsDoorSegmentThatIsTooSmallForRectification()
    {
        SegmentFeatures smallPatch = Feature(2, SegmentLabel.Door, minX: 0f, maxX: 0.2f, minY: 0f, maxY: 0.08f, minZ: 0.4f, maxZ: 1.0f);

        DoorCompletionArtifact artifact = DoorCompletion.CompleteDoors(
            new[] { smallPatch },
            new[] { Classification(smallPatch, SegmentLabel.Door) });

        Assert.Empty(artifact.Candidates);
    }

    [Fact]
    public void CompleteDoors_IgnoresNonDoorSegments()
    {
        SegmentFeatures wall = Feature(7, SegmentLabel.Wall, minX: 0f, maxX: 2f, minY: 0f, maxY: 0.08f, minZ: 0f, maxZ: 2.5f);

        DoorCompletionArtifact artifact = DoorCompletion.CompleteDoors(
            new[] { wall },
            new[] { Classification(wall, SegmentLabel.Wall) });

        Assert.Empty(artifact.Candidates);
    }

    private static SegmentClassification Classification(
        SegmentFeatures feature,
        SegmentLabel label,
        string source = "tier_b",
        string fusionOutcome = "not_evaluated") => new()
    {
        SegmentIndex = feature.SegmentIndex,
        Label = label,
        Confidence = 0.90f,
        Source = source,
        FusionOutcome = fusionOutcome
    };

    private static SegmentFeatures Feature(
        int index,
        SegmentLabel label,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float minZ,
        float maxZ)
    {
        _ = label;
        return new SegmentFeatures
        {
            SegmentIndex = index,
            PointCount = 100,
            MinX = minX,
            MaxX = maxX,
            MinY = minY,
            MaxY = maxY,
            MinZ = minZ,
            MaxZ = maxZ,
            SizeX = maxX - minX,
            SizeY = maxY - minY,
            SizeZ = maxZ - minZ,
            Planarity = 0.70f,
            Verticality = 0.80f
        };
    }

}
