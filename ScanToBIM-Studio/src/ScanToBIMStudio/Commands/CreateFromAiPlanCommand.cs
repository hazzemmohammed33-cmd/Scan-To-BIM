using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;
using System.IO;

namespace ScanToBIMStudio.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class CreateFromAiPlanCommand : IExternalCommand
    {
        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            try
            {
                return ExecuteCore(commandData, ref message, elements);
            }
            catch (Exception ex)
            {
                message = ex.Message;
                TaskDialog.Show(
                    "Scan to BIM",
                    "Creation preparation failed:\n" + ex.Message);
                return Result.Cancelled;
            }
        }

        private static Result ExecuteCore(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            Document? document = commandData.Application.ActiveUIDocument?.Document;
            AiRevitActionPlan? plan = ScanToBimSession.ActionPlan;
            string? planPath = ScanToBimSession.ActionPlanPath;
            string? executionIdentity = ScanToBimSession.ExecutionIdentity;
            if (document == null ||
                plan == null ||
                string.IsNullOrWhiteSpace(planPath) ||
                string.IsNullOrWhiteSpace(executionIdentity))
            {
                TaskDialog.Show("Scan to BIM", "Load and validate an action plan first.");
                return Result.Cancelled;
            }
            string sourcePlanPath = planPath!;
            string loadedIdentity = executionIdentity!;
            if (ScanToBimSession.DocumentRuntimeId != document.GetHashCode())
            {
                ScanToBimSession.Clear();
                TaskDialog.Show(
                    "Scan to BIM",
                    "The active document changed. Load the action plan again.");
                return Result.Cancelled;
            }
            if (!File.Exists(sourcePlanPath) ||
                ActionPlanExecutionIdentity.ComputeFile(sourcePlanPath) != loadedIdentity)
            {
                ScanToBimSession.Clear();
                TaskDialog.Show(
                    "Scan to BIM",
                    "The loaded action-plan file changed. Load and validate it again.");
                return Result.Cancelled;
            }

            ActionPlanValidationResult validation = new RevitActionPlanValidator().Validate(plan);
            if (!validation.IsValid)
            {
                message = string.Join(Environment.NewLine, validation.Errors);
                TaskDialog.Show("Scan to BIM", message);
                return Result.Cancelled;
            }

            var metadata = new RevitSourceMetadataService();
            var ledger = new RevitExecutionLedgerService();
            metadata.EnsureSchema();
            ledger.EnsureSchema();
            if (ledger.HasSuccessfulExecution(document, loadedIdentity))
            {
                TaskDialog.Show(
                    "Scan to BIM",
                    "This action plan has already been executed in the active document.");
                return Result.Cancelled;
            }

            IReadOnlyList<string> preflightErrors =
                new RevitExecutionPreflightService().Validate(document, plan);
            if (preflightErrors.Count > 0)
            {
                message = string.Join(Environment.NewLine, preflightErrors);
                TaskDialog.Show("Scan to BIM", "Creation preflight failed:\n" + message);
                return Result.Cancelled;
            }

            RevitPlanPreview preview = new RevitPlanPreviewService().Build(plan);
            TaskDialogResult confirmation = TaskDialog.Show(
                "Confirm Scan to BIM Creation",
                preview.ToDisplayText(plan.MessageToUser) +
                "\n\nCreate all listed native elements in one atomic transaction?",
                TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No);
            if (confirmation != TaskDialogResult.Yes)
            {
                return Result.Cancelled;
            }

            var result = new RevitExecutionResult
            {
                SourceActionPlan = sourcePlanPath,
                ExecutionIdentity = loadedIdentity,
                ConfirmedByUser = true
            };
            var creation = new RevitElementCreationService();
            Transaction? transaction = null;
            try
            {
                if (!File.Exists(sourcePlanPath))
                {
                    ScanToBimSession.Clear();
                    TaskDialog.Show(
                        "Scan to BIM",
                        "The loaded action-plan file no longer exists. Load it again.");
                    return Result.Cancelled;
                }
                string currentIdentity =
                    ActionPlanExecutionIdentity.ComputeFile(sourcePlanPath);
                if (!string.Equals(
                    currentIdentity,
                    loadedIdentity,
                    StringComparison.Ordinal))
                {
                    ScanToBimSession.Clear();
                    TaskDialog.Show(
                        "Scan to BIM",
                        "The action-plan file changed while confirmation was open. " +
                        "Load and validate it again.");
                    return Result.Cancelled;
                }
                if (ledger.HasSuccessfulExecution(document, loadedIdentity))
                {
                    TaskDialog.Show(
                        "Scan to BIM",
                        "This action plan was executed while confirmation was open.");
                    return Result.Cancelled;
                }

                transaction = new Transaction(document, "Create from AI Revit plan");
                transaction.Start();
                foreach (AiRevitAction action in plan.Actions)
                {
                    if (!action.Action.StartsWith("create_", StringComparison.Ordinal))
                    {
                        result.SkippedActions.Add(action.ActionId);
                        continue;
                    }
                    try
                    {
                        result.CreatedElements.Add(
                            creation.Create(
                                document,
                                action,
                                sourcePlanPath,
                                loadedIdentity));
                    }
                    catch (Exception actionException)
                    {
                        string code = actionException is RevitMetadataException metadataError
                            ? metadataError.Code
                            : "action_execution_failed";
                        throw new RevitActionExecutionException(
                            action.ActionId,
                            code,
                            actionException.Message,
                            actionException);
                    }
                }
                ledger.RecordSuccessfulExecution(
                    document,
                    loadedIdentity,
                    sourcePlanPath,
                    result.CreatedElements);
                TransactionStatus commitStatus = transaction.Commit();
                if (commitStatus != TransactionStatus.Committed)
                {
                    throw new InvalidOperationException(
                        $"Revit transaction did not commit (status: {commitStatus}).");
                }
                result.TransactionStatus = "committed";

                try
                {
                    string resultPath =
                        RevitExecutionResultWriter.Write(sourcePlanPath, result);
                    TaskDialog.Show(
                        "Scan to BIM",
                        $"Created {result.CreatedElements.Count} elements.\nResult: {resultPath}");
                }
                catch (Exception writeException)
                {
                    message =
                        "Elements were committed, but the execution-result JSON " +
                        "could not be written: " + writeException.Message;
                    TaskDialog.Show("Scan to BIM", message);
                }
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                if (transaction != null && transaction.GetStatus() == TransactionStatus.Started)
                {
                    transaction.RollBack();
                }
                result.CreatedElements.Clear();
                result.TransactionStatus = "rolled_back";
                if (ex is RevitActionExecutionException actionError)
                {
                    result.FailedActions.Add(
                        new RevitExecutionFailure
                        {
                            ActionId = actionError.ActionId,
                            Code = actionError.Code,
                            Reason = actionError.Message
                        });
                }
                else
                {
                    result.FailedActions.Add(
                        new RevitExecutionFailure
                        {
                            ActionId = "$run",
                            Code = "transaction_failed",
                            Reason = ex.Message
                        });
                }
                try
                {
                    RevitExecutionResultWriter.Write(sourcePlanPath, result);
                }
                catch (Exception writeException)
                {
                    result.Warnings.Add(
                        "Could not write rollback result: " + writeException.Message);
                }
                message = ex.Message;
                TaskDialog.Show("Scan to BIM", "Creation failed and was rolled back:\n" + ex.Message);
                return Result.Cancelled;
            }
            finally
            {
                transaction?.Dispose();
            }
        }
    }

    internal sealed class RevitActionExecutionException : InvalidOperationException
    {
        public RevitActionExecutionException(
            string actionId,
            string code,
            string message,
            Exception innerException)
            : base(message, innerException)
        {
            ActionId = string.IsNullOrWhiteSpace(actionId) ? "$run" : actionId;
            Code = code;
        }

        public string ActionId { get; }
        public string Code { get; }
    }
}


