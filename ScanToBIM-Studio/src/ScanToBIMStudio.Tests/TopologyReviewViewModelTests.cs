using ScanToBIMStudio.ScanToBim;
using ScanToBIMStudio.Views;
using System.Linq;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class TopologyReviewViewModelTests
    {
        [Fact]
        public void CanConfirm_RequiresDecisionForEveryInferredItem()
        {
            var viewModel =
                new TopologyReviewViewModel(RoomShellPlanFixture.CreatePlan());

            Assert.False(viewModel.CanConfirm);

            foreach (TopologyReviewRow item in viewModel.Items)
            {
                item.ApprovalState = "approved";
            }

            Assert.True(viewModel.CanConfirm);
        }

        [Fact]
        public void CanConfirm_AllowsRejectedOpeningButNotRejectedRequiredWall()
        {
            var viewModel =
                new TopologyReviewViewModel(RoomShellPlanFixture.CreatePlan());
            TopologyReviewRow wall = viewModel.Items.Single(
                item => item.Action.Action == "create_wall");
            TopologyReviewRow opening = viewModel.Items.Single(
                item => item.Action.Action == "create_wall_opening");

            wall.ApprovalState = "approved";
            opening.ApprovalState = "rejected";
            Assert.True(viewModel.CanConfirm);

            wall.ApprovalState = "rejected";
            Assert.False(viewModel.CanConfirm);
            Assert.Contains("review-only", viewModel.StatusText);
        }

        [Fact]
        public void ReviewOnlyEvidence_IsVisibleAndDoesNotRequireDecision()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.ReviewItems.Add(new TopologyReviewItem
            {
                ActionId = "review_window_01",
                ItemKind = "opening",
                SourceIds = new System.Collections.Generic.List<string>
                {
                    "window_source"
                },
                Confidence = 0.82,
                Provenance = "window_occlusion",
                Reason = "Window candidate has an ambiguous host wall.",
                Approval = new InferenceApproval
                {
                    Required = false,
                    State = "review_only"
                }
            });

            var viewModel = new TopologyReviewViewModel(plan);
            Assert.DoesNotContain(
                viewModel.Items,
                item => item.ActionId == "review_window_01");
            Assert.Contains(
                viewModel.Diagnostics,
                item =>
                    item.Contains("window_source") &&
                    item.Contains("ambiguous host wall"));

            foreach (TopologyReviewRow item in viewModel.Items.Where(
                item => item.DecisionEnabled))
            {
                item.ApprovalState = "approved";
            }

            Assert.True(viewModel.CanConfirm);
            Assert.Contains("1 visible item(s)", viewModel.StatusText);
        }
    }
}
