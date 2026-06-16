using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;
using ScanToBIMStudio.Services;
using Microsoft.Win32;
using ScanToBIMStudio.Views;
using System.IO;

namespace ScanToBIMStudio.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class LoadAiPlanCommand : IExternalCommand
    {
        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            Document? document = commandData.Application.ActiveUIDocument?.Document;
            if (document == null)
            {
                TaskDialog.Show("Scan to BIM", "Open a Revit document first.");
                return Result.Failed;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "ScanToBIM plans (*_ai_revit_action_plan.json;*_normalized_room_shell_plan.json)|*_ai_revit_action_plan.json;*_normalized_room_shell_plan.json|JSON files (*.json)|*.json",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true)
            {
                return Result.Cancelled;
            }

            try
            {
                byte[] exactPlanBytes = File.ReadAllBytes(dialog.FileName);
                AiRevitActionPlan plan = AiRevitActionPlan.Load(dialog.FileName);
                ActionPlanValidationResult validation =
                    new RevitActionPlanValidator().Validate(plan);
                if (!validation.IsValid)
                {
                    message = string.Join(Environment.NewLine, validation.Errors);
                    TaskDialog.Show("Scan to BIM", message);
                    ScanToBimSession.Clear();
                    return Result.Failed;
                }
                IReadOnlyList<string> preflightErrors =
                    new RevitExecutionPreflightService().Validate(document, plan);
                if (preflightErrors.Count > 0)
                {
                    message = string.Join(Environment.NewLine, preflightErrors);
                    TaskDialog.Show(
                        "Scan to BIM",
                        "Plan preflight failed:\n" + message);
                    ScanToBimSession.Clear();
                    return Result.Failed;
                }

                ApprovedExecutionSnapshot? approvedSnapshot = null;
                if (plan.IsNormalizedRoomShell)
                {
                    var viewModel = new TopologyReviewViewModel(plan);
                    var reviewWindow = new TopologyReviewWindow(viewModel);
                    if (reviewWindow.ShowDialog() != true)
                    {
                        ScanToBimSession.Clear();
                        return Result.Cancelled;
                    }
                    approvedSnapshot = new RoomShellApprovalService().BuildSnapshot(
                        plan,
                        exactPlanBytes);
                    if (approvedSnapshot.RoomBlocked)
                    {
                        TaskDialog.Show(
                            "Scan to BIM",
                            "This room remains review-only because a required inferred wall is not approved.");
                        ScanToBimSession.Clear();
                        return Result.Cancelled;
                    }
                    if (reviewWindow.ReviewResult ==
                        TopologyReviewResult.AddedToDrawQueue)
                    {
                        ContinuityDrawQueueResult queueResult =
                            new ContinuityDrawQueueService().AddReviewedPlan(
                                dialog.FileName,
                                plan);
                        ScanToBimSession.Clear();
                        TaskDialog.Show(
                            "Scan to BIM",
                            "Reviewed room added to the continuity draw queue.\n\n" +
                            $"Queue: {queueResult.QueuePath}\n" +
                            $"Reviewed plan: {queueResult.ReviewedPlanPath}\n" +
                            $"Entries: {queueResult.EntryCount}\n" +
                            $"Status: {queueResult.QueueStatus}");
                        return Result.Succeeded;
                    }
                }
                string executionIdentity = approvedSnapshot?.Identity ??
                    ActionPlanExecutionIdentity.ComputeBytes(exactPlanBytes);
                var ledger = new RevitExecutionLedgerService();
                bool alreadyExecuted =
                    ledger.HasSuccessfulExecution(document, executionIdentity);

                ScanToBimSession.ActionPlanPath = dialog.FileName;
                ScanToBimSession.ActionPlan = plan;
                ScanToBimSession.ExecutionIdentity = executionIdentity;
                ScanToBimSession.ExactPlanBytes = exactPlanBytes;
                ScanToBimSession.ApprovedSnapshot = approvedSnapshot;
                ScanToBimSession.DocumentRuntimeId = document.GetHashCode();
                RevitPlanPreview preview = new RevitPlanPreviewService().Build(plan);
                string duplicateText = alreadyExecuted
                    ? "\n\nThis action plan has already been executed in the active document. " +
                      "Create Approved will ask whether to draw it again."
                    : "\n\nUse Create from AI Plan to confirm or cancel.";
                TaskDialog.Show(
                    "Scan to BIM",
                    preview.ToDisplayText(plan.MessageToUser) + duplicateText);
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                ScanToBimSession.Clear();
                message = ex.Message;
                TaskDialog.Show("Scan to BIM", "Could not load action plan:\n" + ex.Message);
                return Result.Failed;
            }
        }
    }
}


