using System.Text.Json.Nodes;
using PointCloudPipeline.Api.RevitReview;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class RevitReviewServiceTests
{
    [Fact]
    public void ApplyApprovedDecision_PromotesReviewActionToCreatableAction()
    {
        var action = new JsonObject
        {
            ["action_id"] = "review_wall_001",
            ["action"] = "review",
            ["source_ids"] = new JsonArray("segment_000001"),
            ["parameters"] = new JsonObject()
        };
        var candidate = new JsonObject
        {
            ["category"] = "Wall",
            ["revit"] = new JsonObject
            {
                ["level"] = "Level 1",
                ["target_type"] = "Basic Wall"
            },
            ["geometry_for_revit"] = new JsonObject
            {
                ["kind"] = "wall_centerline"
            },
            ["projection"] = new JsonObject
            {
                ["mode"] = "project_centerline_to_wall_base_plane"
            }
        };

        RevitReviewService.ApplyApprovedDecisionForTesting(
            action,
            candidate,
            new RevitReviewDecision
            {
                SourceId = "segment_000001",
                Decision = "approve",
                Reason = "accepted by reviewer"
            });

        var plan = new JsonObject
        {
            ["actions"] = new JsonArray(action)
        };

        Assert.Equal("create_wall", action["action"]!.GetValue<string>());
        Assert.Equal(
            "approved",
            action["parameters"]!["approval"]!["state"]!.GetValue<string>());
        Assert.Equal(0, RevitReviewService.CountRemainingReviewForTesting(plan));
    }

    [Fact]
    public void HasCreatableActions_AllowsDrawingReviewedPlanWithRemainingReviewActions()
    {
        var plan = new JsonObject
        {
            ["actions"] = new JsonArray(
                new JsonObject
                {
                    ["action_id"] = "wall_001",
                    ["action"] = "create_wall",
                    ["source_ids"] = new JsonArray("segment_000001"),
                    ["parameters"] = new JsonObject()
                },
                new JsonObject
                {
                    ["action_id"] = "review_001",
                    ["action"] = "review",
                    ["source_ids"] = new JsonArray("segment_000002"),
                    ["parameters"] = new JsonObject
                    {
                        ["approval"] = new JsonObject
                        {
                            ["required"] = true,
                            ["state"] = "pending"
                        }
                    }
                })
        };

        Assert.True(RevitReviewService.HasCreatableActionsForTesting(plan));
        Assert.Equal(1, RevitReviewService.CountRemainingReviewForTesting(plan));
    }
}
