using ScanToBIMStudio.ScanToBim;
using System.Linq;
using System.Text;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RoomShellApprovalServiceTests
    {
        [Fact]
        public void BuildSnapshot_BlocksRoomWhenRequiredWallIsPending()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));

            Assert.True(snapshot.RoomBlocked);
            Assert.Empty(snapshot.ExecutableActions);
            Assert.Equal("review_required_incomplete_shell", snapshot.ShellStatus);
        }

        [Fact]
        public void BuildSnapshot_IncludesPendingOptionalOpeningAndReadyFamily()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            AiRevitAction west = plan.Actions.Single(item => item.ActionId == "wall_west");
            west.Parameters.Approval.State = "approved";
            AiRevitAction family =
                plan.Actions.Single(item => item.ActionId == "family_door");
            family.Parameters.ExecutionState = "ready";

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));

            Assert.False(snapshot.RoomBlocked);
            Assert.Contains(
                snapshot.ExecutableActions,
                item => item.ActionId == "opening_door");
            Assert.Contains(
                snapshot.ExecutableActions,
                item => item.ActionId == "family_door");
            Assert.Contains("opening_door", snapshot.ApprovedActionIds);
            Assert.Contains("family_door", snapshot.ApprovedActionIds);
            Assert.DoesNotContain("opening_door", snapshot.RejectedActionIds);
            Assert.DoesNotContain("family_door", snapshot.DeferredActionIds);
        }

        [Fact]
        public void SnapshotIdentity_ChangesWithApprovalState()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            byte[] bytes = Encoding.UTF8.GetBytes("{\"plan\":1}");
            string pending = RoomShellApprovalService.ComputeSnapshotIdentity(
                bytes,
                plan.Actions);
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";

            string approved = RoomShellApprovalService.ComputeSnapshotIdentity(
                bytes,
                plan.Actions);

            Assert.NotEqual(pending, approved);
        }

        [Fact]
        public void BuildSnapshot_ExecutesApprovedOpeningWithoutFamilyContent()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            plan.Actions.Single(item => item.ActionId == "opening_door")
                .Parameters.Approval.State = "approved";

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));

            Assert.Contains(
                snapshot.ExecutableActions,
                item => item.ActionId == "opening_door");
            Assert.DoesNotContain(
                snapshot.ExecutableActions,
                item => item.ActionId == "family_door");
            Assert.Contains("family_door", snapshot.DeferredActionIds);
        }

        [Fact]
        public void BuildSnapshot_IncludesReadyFamilyForPendingExecutableOpening()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            AiRevitAction family =
                plan.Actions.Single(item => item.ActionId == "family_door");
            family.Parameters.ExecutionState = "ready";

            ApprovedExecutionSnapshot pending =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));
            Assert.Contains(
                pending.ExecutableActions,
                item => item.ActionId == "family_door");

            plan.Actions.Single(item => item.ActionId == "opening_door")
                .Parameters.Approval.State = "approved";
            ApprovedExecutionSnapshot approved =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));

            Assert.Contains(
                approved.ExecutableActions,
                item => item.ActionId == "family_door");
            Assert.DoesNotContain("family_door", approved.DeferredActionIds);
        }

        [Fact]
        public void BuildSnapshot_ContinuityResolvedPlanExecutesOpeningsAndHostedFamilies()
        {
            AiRevitActionPlan source = RoomShellPlanFixture.CreatePlan();
            source.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            source.Actions.Single(item => item.ActionId == "family_door")
                .Parameters.ExecutionState = "ready";
            var plan = new AiRevitActionPlan
            {
                SchemaVersion = "1.0",
                ArtifactType = "continuity_resolved_plan",
                NeedsUserConfirmation = true,
                CoordinateStatus = source.CoordinateStatus
            };
            plan.CanonicalActions = source.Actions.ToList();
            byte[] exactBytes = Encoding.UTF8.GetBytes("{\"plan\":1}");

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    exactBytes);

            Assert.False(snapshot.RoomBlocked);
            Assert.Contains(
                snapshot.ExecutableActions,
                item => item.ActionId == "opening_door");
            Assert.Contains(
                snapshot.ExecutableActions,
                item => item.ActionId == "family_door");
            Assert.Equal(
                RoomShellApprovalService.ComputeSnapshotIdentity(
                    exactBytes,
                    plan.CanonicalActions,
                    plan.CoordinateStatus.MatrixIdentity),
                snapshot.Identity);
        }

        [Fact]
        public void BuildSnapshot_RejectsExplicitlyRejectedOpeningAndDefersFamily()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            plan.Actions.Single(item => item.ActionId == "opening_door")
                .Parameters.Approval.State = "rejected";
            AiRevitAction family =
                plan.Actions.Single(item => item.ActionId == "family_door");
            family.Parameters.ExecutionState = "ready";

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));

            Assert.DoesNotContain(
                snapshot.ExecutableActions,
                item => item.ActionId == "opening_door");
            Assert.DoesNotContain(
                snapshot.ExecutableActions,
                item => item.ActionId == "family_door");
            Assert.Contains("opening_door", snapshot.RejectedActionIds);
            Assert.Contains("family_door", snapshot.DeferredActionIds);
        }

        [Fact]
        public void BuildSnapshot_OrdersStructuralActionsBeforeCeiling()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            plan.Actions.Add(RoomShellPlanFixture.Column());
            plan.Actions.Add(RoomShellPlanFixture.Beam());

            ApprovedExecutionSnapshot snapshot =
                new RoomShellApprovalService().BuildSnapshot(
                    plan,
                    Encoding.UTF8.GetBytes("{}"));
            var ids = snapshot.ExecutableActions
                .Select(item => item.ActionId)
                .ToList();

            Assert.True(ids.IndexOf("column_01") < ids.IndexOf("ceiling"));
            Assert.True(ids.IndexOf("beam_01") < ids.IndexOf("ceiling"));
        }

        [Fact]
        public void SnapshotIdentity_ChangesWithTransformOrConsolidation()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            byte[] bytes = Encoding.UTF8.GetBytes("{\"plan\":1}");
            string first = RoomShellApprovalService.ComputeSnapshotIdentity(
                bytes,
                plan.Actions,
                "transform-a");
            plan.Actions[0].SupersededActionIds.Add("old-floor");
            string second = RoomShellApprovalService.ComputeSnapshotIdentity(
                bytes,
                plan.Actions,
                "transform-b");

            Assert.NotEqual(first, second);
        }

        [Fact]
        public void SnapshotIdentity_RemainsStableFromLoadThroughConfirmation()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.CoordinateStatus.MatrixIdentity = "configured-transform";
            plan.Actions.Single(item => item.ActionId == "wall_west")
                .Parameters.Approval.State = "approved";
            byte[] exactBytes = Encoding.UTF8.GetBytes("{\"plan\":1}");

            ApprovedExecutionSnapshot loaded =
                new RoomShellApprovalService().BuildSnapshot(plan, exactBytes);
            string confirmationIdentity =
                RoomShellApprovalService.ComputeSnapshotIdentity(
                    exactBytes,
                    plan.Actions,
                    plan.CoordinateStatus.MatrixIdentity);

            Assert.Equal(loaded.Identity, confirmationIdentity);
        }
    }
}
