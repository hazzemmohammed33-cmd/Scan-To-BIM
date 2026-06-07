using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;
using Microsoft.Win32;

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
                Filter = "AI Revit action plan (*_ai_revit_action_plan.json)|*_ai_revit_action_plan.json|JSON files (*.json)|*.json",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true)
            {
                return Result.Cancelled;
            }

            try
            {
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

                string executionIdentity =
                    ActionPlanExecutionIdentity.ComputeFile(dialog.FileName);
                var ledger = new RevitExecutionLedgerService();
                bool alreadyExecuted =
                    ledger.HasSuccessfulExecution(document, executionIdentity);

                ScanToBimSession.ActionPlanPath = dialog.FileName;
                ScanToBimSession.ActionPlan = plan;
                ScanToBimSession.ExecutionIdentity = executionIdentity;
                ScanToBimSession.DocumentRuntimeId = document.GetHashCode();
                RevitPlanPreview preview = new RevitPlanPreviewService().Build(plan);
                string duplicateText = alreadyExecuted
                    ? "\n\nThis action plan has already been executed in the active document."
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


