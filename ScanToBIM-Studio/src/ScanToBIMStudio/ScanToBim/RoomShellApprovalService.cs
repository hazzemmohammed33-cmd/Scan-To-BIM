using System.Text;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class ApprovedExecutionSnapshot
    {
        public string Identity { get; set; } = string.Empty;
        public List<AiRevitAction> ExecutableActions { get; set; } =
            new List<AiRevitAction>();
        public List<string> ApprovedActionIds { get; set; } = new List<string>();
        public List<string> RejectedActionIds { get; set; } = new List<string>();
        public List<string> DeferredActionIds { get; set; } = new List<string>();
        public bool RoomBlocked { get; set; }
        public string ShellStatus { get; set; } = string.Empty;
    }

    public sealed class RoomShellApprovalService
    {
        private static readonly Dictionary<string, int> ActionOrder =
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["create_floor"] = 0,
                ["create_wall"] = 1,
                ["place_hosted_family"] = 2,
                ["create_column"] = 3,
                ["create_beam"] = 4,
                ["create_wall_opening"] = 5,
                ["create_ceiling"] = 6
            };

        public ApprovedExecutionSnapshot BuildSnapshot(
            AiRevitActionPlan plan,
            byte[] exactPlanBytes)
        {
            if (!plan.IsNormalizedRoomShell &&
                !plan.IsContinuityResolvedPlan)
            {
                return new ApprovedExecutionSnapshot
                {
                    Identity = ActionPlanExecutionIdentity.ComputeBytes(exactPlanBytes),
                    ExecutableActions = plan.Actions
                        .Where(item => item.Action.StartsWith("create_", StringComparison.Ordinal))
                        .ToList(),
                    ApprovedActionIds = plan.Actions
                        .Where(item => item.Action.StartsWith("create_", StringComparison.Ordinal))
                        .Select(item => item.ActionId)
                        .ToList(),
                    ShellStatus = "legacy_action_plan"
                };
            }

            List<AiRevitAction> actions = plan.IsContinuityResolvedPlan
                ? plan.CanonicalActions
                : plan.Actions;
            var snapshot = new ApprovedExecutionSnapshot();
            bool blocked = actions.Any(
                item => item.Action == "create_wall" &&
                        item.Parameters.RequiredForClosure &&
                        item.Parameters.Approval.Required &&
                        !IsApproved(item.Parameters.Approval));
            snapshot.RoomBlocked = blocked;
            snapshot.ShellStatus = blocked
                ? "review_required_incomplete_shell"
                : "closed_host_ready";

            HashSet<string> executableOpeningIds = actions
                .Where(item =>
                    item.Action == "create_wall_opening" &&
                    IsExecutable(item))
                .Select(item => item.ActionId)
                .ToHashSet(StringComparer.Ordinal);
            foreach (AiRevitAction action in actions)
            {
                bool familyDependencyExecutable =
                    action.Action != "place_hosted_family" ||
                    executableOpeningIds.Contains(
                        action.Parameters.OpeningActionId ?? string.Empty);
                bool familyReady =
                    action.Action != "place_hosted_family" ||
                    string.Equals(
                        action.Parameters.ExecutionState,
                        "ready",
                        StringComparison.OrdinalIgnoreCase);
                if (IsExplicitlyRejected(action.Parameters.Approval))
                {
                    snapshot.RejectedActionIds.Add(action.ActionId);
                }
                else if (IsExecutableAction(action.Action) &&
                         familyDependencyExecutable &&
                         familyReady)
                {
                    snapshot.ApprovedActionIds.Add(action.ActionId);
                }

                if (action.Action == "place_hosted_family" &&
                    (!familyDependencyExecutable ||
                     !familyReady))
                {
                    snapshot.DeferredActionIds.Add(action.ActionId);
                }
            }

            if (!blocked)
            {
                snapshot.ExecutableActions = actions
                    .Where(item =>
                        IsExecutable(item) &&
                        (item.Action != "place_hosted_family" ||
                         executableOpeningIds.Contains(
                             item.Parameters.OpeningActionId ?? string.Empty)))
                    .OrderBy(item => ActionOrder.TryGetValue(item.Action, out int order) ? order : 99)
                    .ThenBy(item => item.ActionId, StringComparer.Ordinal)
                    .ToList();
            }
            snapshot.Identity = ComputeSnapshotIdentity(
                exactPlanBytes,
                actions,
                plan.CoordinateStatus.MatrixIdentity);
            return snapshot;
        }

        public static bool IsApproved(InferenceApproval approval) =>
            !approval.Required ||
            string.Equals(
                approval.State,
                "approved",
                StringComparison.OrdinalIgnoreCase);

        private static bool IsExplicitlyRejected(InferenceApproval approval) =>
            string.Equals(
                approval.State,
                "rejected",
                StringComparison.OrdinalIgnoreCase);

        public static string ComputeSnapshotIdentity(
            byte[] exactPlanBytes,
            IEnumerable<AiRevitAction> actions,
            string? transformIdentity = null)
        {
            var builder = new StringBuilder();
            builder.Append("transform=");
            builder.Append(transformIdentity ?? string.Empty);
            builder.Append(';');
            foreach (AiRevitAction action in actions.OrderBy(item => item.ActionId))
            {
                builder.Append(action.ActionId);
                builder.Append('=');
                builder.Append(action.Parameters.Approval.State.ToLowerInvariant());
                builder.Append(';');
                builder.Append("canonical=");
                builder.Append(action.CanonicalActionId ?? action.ActionId);
                builder.Append(';');
                builder.Append("superseded=");
                builder.Append(
                    string.Join(
                        ",",
                        action.SupersededActionIds.OrderBy(
                            item => item,
                            StringComparer.Ordinal)));
                builder.Append(';');
            }
            byte[] approvalBytes = Encoding.UTF8.GetBytes(builder.ToString());
            byte[] combined = new byte[exactPlanBytes.Length + approvalBytes.Length];
            Buffer.BlockCopy(exactPlanBytes, 0, combined, 0, exactPlanBytes.Length);
            Buffer.BlockCopy(
                approvalBytes,
                0,
                combined,
                exactPlanBytes.Length,
                approvalBytes.Length);
            return ActionPlanExecutionIdentity.ComputeBytes(combined);
        }

        private static bool IsExecutable(AiRevitAction action)
        {
            if (!IsExecutableAction(action.Action) ||
                IsExplicitlyRejected(action.Parameters.Approval))
            {
                return false;
            }
            if (action.Action == "place_hosted_family")
            {
                return string.Equals(
                    action.Parameters.ExecutionState,
                    "ready",
                    StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }

        private static bool IsExecutableAction(string action) =>
            action == "create_floor" ||
            action == "create_wall" ||
            action == "create_wall_opening" ||
            action == "place_hosted_family" ||
            action == "create_column" ||
            action == "create_beam" ||
            action == "create_ceiling";
    }
}
