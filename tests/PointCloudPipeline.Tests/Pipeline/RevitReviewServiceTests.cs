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

    [Fact]
    public void BuildReviewQueue_IncludesOnlyPendingRequiredActions()
    {
        JsonObject plan = NormalizedPlan(
            RequiredAction("opening_001", "create_wall_opening", "pending"),
            RequiredAction("opening_002", "create_wall_opening", "approved"),
            RequiredAction("beam_001", "create_beam", "rejected"));
        plan["diagnostics"] = new JsonArray(
            new JsonObject
            {
                ["item_kind"] = "opening",
                ["reason"] = "Duplicate opening retained as advisory evidence.",
                ["source_ids"] = new JsonArray("segment_000004"),
                ["confidence"] = 0.72
            });

        RevitReviewQueueResponse queue =
            RevitReviewService.BuildReviewQueueForTesting(plan, "D:/room.json", "abc123");

        Assert.Equal(1, queue.PendingCount);
        Assert.Single(queue.Items);
        Assert.Equal("opening_001", queue.Items[0].ActionId);
        Assert.Single(queue.Diagnostics);
    }

    [Fact]
    public void CountNormalizedBlocking_TreatsOptionalRejectionAsResolved()
    {
        JsonObject optionalRejected = RequiredAction(
            "opening_001",
            "create_wall_opening",
            "rejected");
        JsonObject closureRejected = RequiredAction(
            "wall_001",
            "create_wall",
            "rejected",
            requiredForClosure: true);
        JsonObject pending = RequiredAction("beam_001", "create_beam", "pending");
        JsonObject plan = NormalizedPlan(optionalRejected, closureRejected, pending);

        Assert.Equal(2, RevitReviewService.CountNormalizedBlockingForTesting(plan));
    }

    private static JsonObject NormalizedPlan(params JsonObject[] actions) =>
        new()
        {
            ["schema_version"] = "1.1",
            ["artifact_type"] = "normalized_room_shell_plan",
            ["needs_user_confirmation"] = true,
            ["actions"] = new JsonArray(actions),
            ["diagnostics"] = new JsonArray()
        };

    private static JsonObject RequiredAction(
        string actionId,
        string action,
        string state,
        bool requiredForClosure = false) =>
        new()
        {
            ["action_id"] = actionId,
            ["action"] = action,
            ["source_ids"] = new JsonArray($"source_{actionId}"),
            ["confidence"] = 0.9,
            ["reason"] = "Review this deterministic proposal.",
            ["parameters"] = new JsonObject
            {
                ["provenance"] = "inferred",
                ["required_for_closure"] = requiredForClosure,
                ["approval"] = new JsonObject
                {
                    ["required"] = true,
                    ["state"] = state
                }
            }
        };
}
