using ScanToBIMStudio.ScanToBim;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ScanToBIMStudio.Views
{
    public sealed class TopologyReviewRow : INotifyPropertyChanged
    {
        private string _approvalState = "pending";

        public AiRevitAction Action { get; set; } = new AiRevitAction();
        public string ActionId => Action.ActionId;
        public string Kind { get; set; } = string.Empty;
        public string Provenance { get; set; } = string.Empty;
        public string HostKey { get; set; } = string.Empty;
        public string SourceIds { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Confidence { get; set; } = string.Empty;
        public bool DecisionEnabled { get; set; } = true;
        public string ApprovalState
        {
            get => _approvalState;
            set
            {
                if (_approvalState == value)
                {
                    return;
                }
                _approvalState = value;
                if (DecisionEnabled)
                {
                    Action.Parameters.Approval.State = value;
                }
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public sealed class TopologyReviewViewModel : INotifyPropertyChanged
    {
        public TopologyReviewViewModel(AiRevitActionPlan plan)
        {
            Plan = plan;
            Preview = new RevitPlanPreviewService().Build(plan);
            var decisionActions = plan.Actions
                .Where(item => item.Parameters.Approval.Required)
                .ToList();
            var decisionActionIds = decisionActions
                .Select(item => item.ActionId)
                .ToHashSet(StringComparer.Ordinal);
            var rows = decisionActions
                .Select(item => CreateDecisionRow(item, plan))
                .ToList();
            Items = new ObservableCollection<TopologyReviewRow>(rows);
            Diagnostics = plan.Diagnostics
                .Concat(
                    plan.ReviewItems.Where(
                        item => !decisionActionIds.Contains(item.ActionId)))
                .Select(
                    item =>
                        $"{item.ItemKind}: {item.Reason} " +
                        $"[{string.Join(", ", item.SourceIds)}]")
                .ToList();
            foreach (TopologyReviewRow row in Items)
            {
                row.PropertyChanged += (_, __) =>
                {
                    OnPropertyChanged(nameof(CanConfirm));
                    OnPropertyChanged(nameof(StatusText));
                };
            }
        }

        public AiRevitActionPlan Plan { get; }
        public RevitPlanPreview Preview { get; }
        public ObservableCollection<TopologyReviewRow> Items { get; }
        public IReadOnlyList<string> Diagnostics { get; }
        public IReadOnlyList<string> ApprovalChoices { get; } =
            new[] { "pending", "approved", "rejected" };
        public string CoordinateStatus => Preview.CoordinateStatus;
        public string ElementSummary =>
            $"{Preview.WallCount} walls  |  {Preview.FloorCount} floors  |  " +
            $"{Preview.CeilingCount} ceilings  |  {Preview.DoorCount} doors  |  " +
            $"{Preview.WindowCount} windows  |  {Preview.ColumnCount} columns  |  " +
            $"{Preview.BeamCount} beams";
        public string ReviewSummary =>
            $"{Preview.GeneratedTypeCount} generated/reused types  |  " +
            $"{Preview.FallbackOpeningCount} fallback openings  |  " +
            $"{Preview.PendingApprovalCount} pending approvals  |  " +
            $"{Preview.ReviewOnlyCount} review-only";

        public bool CanConfirm =>
            Items
                .Where(item => item.DecisionEnabled)
                .All(item => item.ApprovalState != "pending") &&
            Items
                .Where(item =>
                    item.DecisionEnabled &&
                    item.Action.Action == "create_wall" &&
                    item.Action.Parameters.RequiredForClosure)
                .All(item => item.ApprovalState == "approved");

        public string StatusText
        {
            get
            {
                int pending = Items.Count(
                    item => item.DecisionEnabled &&
                            item.ApprovalState == "pending");
                int reviewOnlyCount = Diagnostics.Count;
                bool requiredRejected = Items.Any(
                    item => item.DecisionEnabled &&
                            item.Action.Action == "create_wall" &&
                            item.Action.Parameters.RequiredForClosure &&
                            item.ApprovalState == "rejected");
                if (requiredRejected)
                {
                    return "A required inferred wall is rejected. This room remains review-only.";
                }
                string reviewOnly = reviewOnlyCount == 0
                    ? string.Empty
                    : $" {reviewOnlyCount} visible item(s) are review-only and will not execute.";
                return pending == 0
                    ? "All inferred items have decisions. The room is ready to confirm." +
                      reviewOnly
                    : $"{pending} inferred item(s) still require a decision." +
                      reviewOnly;
            }
        }

        private static TopologyReviewRow CreateDecisionRow(
            AiRevitAction item,
            AiRevitActionPlan plan)
        {
            string reason = item.Reason;
            if (item.Action == "create_wall_opening")
            {
                AiRevitAction? family = plan.Actions.FirstOrDefault(
                    candidate =>
                        candidate.Action == "place_hosted_family" &&
                        candidate.Parameters.OpeningActionId == item.ActionId);
                if (family != null)
                {
                    FamilyMatchDecision match = family.Parameters.FamilyMatch;
                    string selected = string.IsNullOrWhiteSpace(match.SelectedType)
                        ? "no suitable loaded family type"
                        : $"{match.SelectedFamily} / {match.SelectedType} " +
                          $"({match.SelectedWidthM:0.###} x {match.SelectedHeightM:0.###} m, " +
                          $"score {match.MatchScore:0.###})";
                    reason +=
                        $" Estimated {match.EstimatedWidthM:0.###} x " +
                        $"{match.EstimatedHeightM:0.###} m, sill " +
                        $"{match.EstimatedSillM:0.###} m; selected {selected}; " +
                        $"raw fallback approved: " +
                        $"{item.Parameters.Fallback.RawOpeningApproved}.";
                }
            }
            return new TopologyReviewRow
            {
                Action = item,
                Kind = item.Action == "create_wall"
                    ? "Wall"
                    : item.Action == "create_beam"
                        ? "Beam"
                        : item.Action == "create_column"
                            ? "Column"
                            : "Opening",
                Provenance = item.Parameters.Provenance ?? string.Empty,
                HostKey = item.Parameters.HostKey ?? string.Empty,
                SourceIds = string.Join(", ", item.SourceIds),
                Reason = reason,
                Confidence = item.Confidence.ToString("0.###"),
                DecisionEnabled = true,
                ApprovalState = item.Parameters.Approval.State
            };
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
