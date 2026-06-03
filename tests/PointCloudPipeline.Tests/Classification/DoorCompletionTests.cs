using System.Linq;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Models;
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
    public void CompleteDoors_UsesModelDoorPointsInsideWallSegment()
    {
        SegmentFeatures wall = Feature(9, SegmentLabel.Wall, minX: 0f, maxX: 2f, minY: 0f, maxY: 0.12f, minZ: 0f, maxZ: 2.5f);
        var cloud = new PointCloud(new List<Point3D>
        {
            new(0.20f, 0.04f, 0.05f),
            new(0.95f, 0.05f, 0.05f),
            new(0.95f, 0.05f, 2.05f),
            new(0.20f, 0.04f, 2.05f)
        });
        int[] assignments = { 9, 9, 9, 9 };
        var prediction = new RandLaScenePrediction
        {
            LabelSpace = "s3dis13",
            PointCount = 4,
            CheckpointArea = "Area_1",
            CheckpointSnapshot = "snap-26001",
            Predictions = new[]
            {
                new RandLaPointPrediction { PointIndex = 0, ClassId = 6, Confidence = 0.8f },
                new RandLaPointPrediction { PointIndex = 1, ClassId = 6, Confidence = 0.8f },
                new RandLaPointPrediction { PointIndex = 2, ClassId = 6, Confidence = 0.8f },
                new RandLaPointPrediction { PointIndex = 3, ClassId = 6, Confidence = 0.8f }
            }
        };

        DoorCompletionArtifact artifact = DoorCompletion.CompleteDoors(
            new[] { wall },
            new[] { Classification(wall, SegmentLabel.Wall, source: "randla", fusionOutcome: "learned_wall_priority_override") },
            cloud,
            assignments,
            prediction);

        DoorCompletionCandidate candidate = Assert.Single(artifact.Candidates);
        Assert.Equal(9, candidate.SegmentIndex);
        Assert.Equal("randla_point_priority", candidate.Source);
        Assert.Equal("learned_wall_priority_override", candidate.FusionOutcome);
        Assert.Equal(0.20f, candidate.CompletedExtent.MinX, precision: 3);
        Assert.Equal(0.95f, candidate.CompletedExtent.MaxX, precision: 3);
    }

    [Fact]
    public void CompleteDoors_SplitsSeparatedModelDoorPointClustersInOneWallSegment()
    {
        SegmentFeatures wall = Feature(9, SegmentLabel.Wall, minX: 0f, maxX: 4f, minY: 0f, maxY: 0.12f, minZ: 0f, maxZ: 2.5f);
        List<Point3D> points = DoorGrid(0.20f, 0.90f)
            .Concat(DoorGrid(2.20f, 2.95f))
            .ToList();
        var cloud = new PointCloud(points);
        int[] assignments = Enumerable.Repeat(9, points.Count).ToArray();
        var prediction = new RandLaScenePrediction
        {
            LabelSpace = "s3dis13",
            PointCount = points.Count,
            CheckpointArea = "Area_1",
            CheckpointSnapshot = "snap-26001",
            Predictions = Enumerable.Range(0, points.Count)
                .Select(i => new RandLaPointPrediction { PointIndex = i, ClassId = 6, Confidence = 0.8f })
                .ToArray()
        };

        DoorCompletionArtifact artifact = DoorCompletion.CompleteDoors(
            new[] { wall },
            new[] { Classification(wall, SegmentLabel.Wall, source: "randla", fusionOutcome: "learned_wall_priority_override") },
            cloud,
            assignments,
            prediction);

        Assert.Equal(2, artifact.Candidates.Count);
        Assert.All(artifact.Candidates, candidate => Assert.Equal("randla_point_priority", candidate.Source));
        Assert.Contains(artifact.Candidates, candidate => candidate.PointClusterIndex == 0);
        Assert.Contains(artifact.Candidates, candidate => candidate.PointClusterIndex == 1);
        Assert.DoesNotContain(artifact.Candidates, candidate => candidate.WidthM > 1.2f);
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

    private static IEnumerable<Point3D> DoorGrid(float minX, float maxX)
    {
        for (int xi = 0; xi <= 4; xi++)
        {
            float x = minX + (maxX - minX) * xi / 4f;
            for (int zi = 0; zi <= 5; zi++)
            {
                float z = 0.05f + 2.0f * zi / 5f;
                yield return new Point3D(x, 0.05f, z);
            }
        }
    }
}
