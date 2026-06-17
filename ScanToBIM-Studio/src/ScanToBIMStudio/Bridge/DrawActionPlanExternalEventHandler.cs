using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;

namespace ScanToBIMStudio.Bridge
{
    public sealed class DrawActionPlanExternalEventHandler : IExternalEventHandler
    {
        private readonly DrawActionPlanRequestQueue _queue;

        public DrawActionPlanExternalEventHandler(DrawActionPlanRequestQueue queue)
        {
            _queue = queue;
        }

        public event Action<HostNotification>? NotificationReady;

        public string GetName() => "Scan-to-BIM Draw Action Plan";

        public void Execute(UIApplication app)
        {
            DrawActionPlanRequest? request = _queue.TryConsume();
            if (request == null)
            {
                return;
            }

            try
            {
                Notify(HostNotifications.DrawState(
                    request.RequestId,
                    "executing",
                    "executing",
                    "Creating Revit elements from reviewed normalized shell plan."));

                Document? document = app.ActiveUIDocument?.Document;
                if (document == null)
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "no_active_document",
                        "Open a Revit document before creating elements."));
                    return;
                }

                if (request.DocumentRuntimeId != document.GetHashCode())
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "active_document_changed",
                        "The active Revit document changed. Review the plan again before drawing."));
                    return;
                }

                if (!File.Exists(request.ActionPlanPath))
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "action_plan_missing",
                        "The reviewed normalized shell plan no longer exists."));
                    return;
                }

                byte[] currentBytes = File.ReadAllBytes(request.ActionPlanPath);
                string currentIdentity = ActionPlanExecutionIdentity.ComputeBytes(currentBytes);
                if (!string.Equals(currentIdentity, request.ActionPlanIdentity, StringComparison.Ordinal))
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "action_plan_changed",
                        "The reviewed normalized shell plan changed after Draw was queued. Save/review again before drawing."));
                    return;
                }

                AiRevitActionPlan plan = AiRevitActionPlan.Load(request.ActionPlanPath);
                RevitActionPlanExecutionService.ApplyLowestAvailableLevel(
                    document,
                    plan);
                ActionPlanValidationResult validation = new RevitActionPlanValidator().Validate(plan);
                if (!validation.IsValid)
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "plan_validation_failed",
                        string.Join(Environment.NewLine, validation.Errors)));
                    return;
                }

                IReadOnlyList<string> preflightErrors =
                    new RevitExecutionPreflightService().Validate(document, plan);
                if (preflightErrors.Count > 0)
                {
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "rejected",
                        "preflight_failed",
                        string.Join(Environment.NewLine, preflightErrors)));
                    return;
                }

                ApprovedExecutionSnapshot? approvedSnapshot = null;
                string executionIdentity = currentIdentity;
                if (plan.IsNormalizedRoomShell ||
                    plan.IsContinuityResolvedPlan)
                {
                    approvedSnapshot = new RoomShellApprovalService().BuildSnapshot(
                        plan,
                        currentBytes);
                    if (approvedSnapshot.RoomBlocked)
                    {
                        Notify(HostNotifications.DrawState(
                            request.RequestId,
                            "rejected",
                            "unresolved_approvals",
                            plan.IsContinuityResolvedPlan
                                ? "The continuity-resolved draw plan is incomplete. Resolve the queue again."
                                : "The reviewed room shell still has required approvals pending."));
                        return;
                    }

                    executionIdentity = approvedSnapshot.Identity;
                }

                ScanToBimSession.ActionPlanPath = request.ActionPlanPath;
                ScanToBimSession.ActionPlan = plan;
                ScanToBimSession.ExecutionIdentity = executionIdentity;
                ScanToBimSession.ExactPlanBytes = currentBytes;
                ScanToBimSession.ApprovedSnapshot = approvedSnapshot;
                ScanToBimSession.DocumentRuntimeId = document.GetHashCode();

                string message = string.Empty;
                Result result = new RevitActionPlanExecutionService()
                    .ExecuteLoadedSession(
                        document,
                        ref message,
                        new RevitActionPlanExecutionOptions
                        {
                            RequireUserConfirmation = false,
                            ShowDialogs = true,
                            UseLowestAvailableLevel = true
                        });
                if (result == Result.Succeeded)
                {
                    string resultPath = RevitExecutionResultWriter.ResultPathFor(
                        request.ActionPlanPath);
                    Notify(HostNotifications.DrawState(
                        request.RequestId,
                        "succeeded",
                        "succeeded",
                        "Created Revit elements from the reviewed normalized shell plan.",
                        resultPath));
                    return;
                }

                Notify(HostNotifications.DrawState(
                    request.RequestId,
                    "failed",
                    "execution_failed",
                    string.IsNullOrWhiteSpace(message)
                        ? "Revit element creation was cancelled or failed."
                        : message));
            }
            catch (Exception ex)
            {
                Notify(HostNotifications.DrawState(
                    request.RequestId,
                    "failed",
                    "execution_exception",
                    ex.Message));
            }
            finally
            {
                _queue.Complete();
            }
        }

        private void Notify(HostNotification notification) =>
            NotificationReady?.Invoke(notification);
    }
}
