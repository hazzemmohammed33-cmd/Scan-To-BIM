using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using ScanToBIMStudio.ScanToBim;
using ScanToBIMStudio.Services;
using System;
using System.IO;

namespace ScanToBIMStudio.Commands
{
    [Transaction(TransactionMode.Manual)]
    public sealed class ResolveAndDrawQueueCommand : IExternalCommand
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
                return Result.Cancelled;
            }

            var dialog = new OpenFileDialog
            {
                Filter = "Continuity draw queue (*_continuity_draw_queue.json;project_continuity_draw_queue.json)|*_continuity_draw_queue.json;project_continuity_draw_queue.json|JSON files (*.json)|*.json",
                CheckFileExists = true
            };
            if (dialog.ShowDialog() != true)
            {
                return Result.Cancelled;
            }

            try
            {
                ContinuityQueueResolveResult resolved =
                    new ContinuityQueueResolverService().Resolve(dialog.FileName);
                byte[] resolvedBytes = File.ReadAllBytes(resolved.ResolvedPlanPath);
                AiRevitActionPlan plan =
                    AiRevitActionPlan.Load(resolved.ResolvedPlanPath);
                if (!plan.IsContinuityResolvedPlan)
                {
                    message = "Resolved queue did not produce a continuity_resolved_plan artifact.";
                    TaskDialog.Show("Scan to BIM", message);
                    return Result.Cancelled;
                }

                ActionPlanValidationResult validation =
                    new RevitActionPlanValidator().Validate(plan);
                if (!validation.IsValid)
                {
                    message = string.Join(Environment.NewLine, validation.Errors);
                    TaskDialog.Show("Scan to BIM", message);
                    return Result.Cancelled;
                }

                IReadOnlyList<string> preflightErrors =
                    new RevitExecutionPreflightService().Validate(document, plan);
                if (preflightErrors.Count > 0)
                {
                    message = string.Join(Environment.NewLine, preflightErrors);
                    TaskDialog.Show(
                        "Scan to BIM",
                        "Continuity-resolved plan preflight failed:\n" + message);
                    return Result.Cancelled;
                }

                string identity =
                    ActionPlanExecutionIdentity.ComputeBytes(resolvedBytes);
                ScanToBimSession.ActionPlanPath = resolved.ResolvedPlanPath;
                ScanToBimSession.ActionPlan = plan;
                ScanToBimSession.ExecutionIdentity = identity;
                ScanToBimSession.ExactPlanBytes = resolvedBytes;
                ScanToBimSession.ApprovedSnapshot = null;
                ScanToBimSession.DocumentRuntimeId = document.GetHashCode();

                return CreateFromAiPlanCommand.ExecuteLoadedSession(
                    document,
                    ref message);
            }
            catch (Exception ex)
            {
                ScanToBimSession.Clear();
                message = ex.Message;
                TaskDialog.Show(
                    "Scan to BIM",
                    "Could not resolve and draw queue:\n" + ex.Message);
                return Result.Cancelled;
            }
        }
    }
}
