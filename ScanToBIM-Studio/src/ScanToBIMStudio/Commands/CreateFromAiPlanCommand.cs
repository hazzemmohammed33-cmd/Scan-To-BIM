using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ScanToBIMStudio.ScanToBim;
using ScanToBIMStudio.Services;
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
            if (document == null)
            {
                TaskDialog.Show("Scan to BIM", "Open a Revit document first.");
                return Result.Cancelled;
            }

            return new RevitActionPlanExecutionService()
                .ExecuteLoadedSession(document, ref message);
        }

        internal static Result ExecuteLoadedSession(
            Document document,
            ref string message)
        {
            return ExecuteLoadedSession(
                document,
                ref message,
                new RevitActionPlanExecutionOptions());
        }

        internal static Result ExecuteLoadedSession(
            Document document,
            ref string message,
            RevitActionPlanExecutionOptions options)
        {
            AiRevitActionPlan? plan = ScanToBimSession.ActionPlan;
            string? planPath = ScanToBimSession.ActionPlanPath;
            string? executionIdentity = ScanToBimSession.ExecutionIdentity;
            if (plan == null ||
                string.IsNullOrWhiteSpace(planPath) ||
                string.IsNullOrWhiteSpace(executionIdentity))
            {
                ShowDialog(
                    options,
                    "Scan to BIM",
                    "Load and validate an action plan first.");
                return Result.Cancelled;
            }
            string sourcePlanPath = planPath!;
            string loadedIdentity = executionIdentity!;
            byte[]? loadedPlanBytes = ScanToBimSession.ExactPlanBytes;
            ApprovedExecutionSnapshot? approvedSnapshot =
                ScanToBimSession.ApprovedSnapshot;
            bool isShellExecutablePlan =
                plan.IsNormalizedRoomShell ||
                plan.IsContinuityResolvedPlan;
            if (ScanToBimSession.DocumentRuntimeId != document.GetHashCode())
            {
                ScanToBimSession.Clear();
                ShowDialog(
                    options,
                    "Scan to BIM",
                    "The active document changed. Load the action plan again.");
                return Result.Cancelled;
            }
            if (!File.Exists(sourcePlanPath) ||
                (isShellExecutablePlan
                    ? loadedPlanBytes == null ||
                      !File.ReadAllBytes(sourcePlanPath).SequenceEqual(loadedPlanBytes)
                    : ActionPlanExecutionIdentity.ComputeFile(sourcePlanPath) != loadedIdentity))
            {
                ScanToBimSession.Clear();
                ShowDialog(
                    options,
                    "Scan to BIM",
                    "The loaded action-plan file changed. Load and validate it again.");
                return Result.Cancelled;
            }

            if (options.UseLowestAvailableLevel)
            {
                try
                {
                    RevitActionPlanExecutionService.ApplyLowestAvailableLevel(
                        document,
                        plan);
                }
                catch (Exception ex)
                {
                    message = ex.Message;
                    ShowDialog(options, "Scan to BIM", message);
                    return Result.Cancelled;
                }
            }

            ActionPlanValidationResult validation = new RevitActionPlanValidator().Validate(plan);
            if (!validation.IsValid)
            {
                message = string.Join(Environment.NewLine, validation.Errors);
                ShowDialog(options, "Scan to BIM", message);
                return Result.Cancelled;
            }

            if (plan.IsNormalizedRoomShell)
            {
                ContinuityDirectCreationGuard guard =
                    new ContinuityDrawQueueService().EvaluateDirectCreationGuard(
                        sourcePlanPath,
                        plan.RoomId);
                if (guard.ShouldBlockDirectCreation)
                {
                    message =
                        (guard.Reason ??
                         "This reviewed room should be drawn through continuity queue resolution.") +
                        "\n\nQueue: " + guard.QueuePath;
                    ShowDialog(options, "Scan to BIM", message);
                    return Result.Cancelled;
                }
            }

            var metadata = new RevitSourceMetadataService();
            var ledger = new RevitExecutionLedgerService();
            if (isShellExecutablePlan)
            {
                if (string.Equals(
                    plan.SchemaVersion,
                    "1.1",
                    StringComparison.Ordinal))
                {
                    metadata.EnsureTopologySchemaV4();
                }
                else
                {
                    metadata.EnsureTopologySchema();
                }
                if (approvedSnapshot == null || approvedSnapshot.RoomBlocked)
                {
                    ShowDialog(
                        options,
                        "Scan to BIM",
                        plan.IsContinuityResolvedPlan
                            ? "The continuity-resolved draw plan is incomplete. Resolve the queue again."
                            : "The reviewed room shell is incomplete. Load and review it again.");
                    return Result.Cancelled;
                }
            }
            else
            {
                metadata.EnsureSchema();
            }
            ledger.EnsureSchema();
            bool redrawApproved = false;
            if (ledger.HasSuccessfulExecution(document, loadedIdentity))
            {
                if (!options.ShowDialogs)
                {
                    message =
                        "This action plan has already been created in the active document.";
                    return Result.Cancelled;
                }
                TaskDialogResult redraw = TaskDialog.Show(
                    "Redraw Scan to BIM Elements",
                    "This action plan has already been created in the active document.\n\n" +
                    "Draw another copy of all approved elements?",
                    TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No);
                if (redraw != TaskDialogResult.Yes)
                {
                    return Result.Cancelled;
                }
                redrawApproved = true;
            }

            IReadOnlyList<string> preflightErrors =
                new RevitExecutionPreflightService().Validate(document, plan);
            if (preflightErrors.Count > 0)
            {
                message = string.Join(Environment.NewLine, preflightErrors);
                ShowDialog(
                    options,
                    "Scan to BIM",
                    "Creation preflight failed:\n" + message);
                return Result.Cancelled;
            }

            if (options.RequireUserConfirmation)
            {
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
            }

            var result = new RevitExecutionResult
            {
                SourceActionPlan = sourcePlanPath,
                ExecutionIdentity = loadedIdentity,
                ConfirmedByUser = options.RequireUserConfirmation,
                RoomId = plan.RoomId,
                ShellStatus = approvedSnapshot?.ShellStatus,
                ApprovedActions = approvedSnapshot?.ApprovedActionIds.ToList() ??
                    new List<string>(),
                RejectedActions = approvedSnapshot?.RejectedActionIds.ToList() ??
                    new List<string>(),
                DeferredActions = approvedSnapshot?.DeferredActionIds.ToList() ??
                    new List<string>(),
                CoordinateStatus = plan.CoordinateStatus.Status ??
                    plan.CoordinateStatus.Source,
                TransformIdentity = plan.CoordinateStatus.MatrixIdentity,
                Consolidations = plan.Consolidations.ToList()
            };
            var creation = new RevitElementCreationService();
            Transaction? transaction = null;
            try
            {
                if (!File.Exists(sourcePlanPath))
                {
                    ScanToBimSession.Clear();
                    ShowDialog(
                        options,
                        "Scan to BIM",
                        "The loaded action-plan file no longer exists. Load it again.");
                    return Result.Cancelled;
                }
                byte[] currentBytes = File.ReadAllBytes(sourcePlanPath);
                string currentIdentity = isShellExecutablePlan
                    ? RoomShellApprovalService.ComputeSnapshotIdentity(
                        currentBytes,
                        plan.IsContinuityResolvedPlan
                            ? plan.CanonicalActions
                            : plan.Actions,
                        plan.CoordinateStatus.MatrixIdentity)
                    : ActionPlanExecutionIdentity.ComputeBytes(currentBytes);
                if (!string.Equals(currentIdentity, loadedIdentity, StringComparison.Ordinal))
                {
                    ScanToBimSession.Clear();
                    ShowDialog(
                        options,
                        "Scan to BIM",
                        "The action-plan file changed while confirmation was open. " +
                        "Load and validate it again.");
                    return Result.Cancelled;
                }
                if (ledger.HasSuccessfulExecution(document, loadedIdentity) &&
                    !redrawApproved)
                {
                    if (!options.ShowDialogs)
                    {
                        message =
                            "This action plan was executed before this request completed.";
                        return Result.Cancelled;
                    }
                    TaskDialogResult redraw = TaskDialog.Show(
                        "Redraw Scan to BIM Elements",
                        "This action plan was executed while confirmation was open.\n\n" +
                        "Draw another copy of all approved elements?",
                        TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No);
                    if (redraw != TaskDialogResult.Yes)
                    {
                        return Result.Cancelled;
                    }
                    redrawApproved = true;
                }

                transaction = new Transaction(document, "Create from AI Revit plan");
                transaction.Start();
                if (isShellExecutablePlan)
                {
                    ExecuteNormalizedRoom(
                        document,
                        plan,
                        approvedSnapshot!,
                        sourcePlanPath,
                        loadedIdentity,
                        creation,
                        metadata,
                        result);
                }
                else
                {
                    IReadOnlyList<AiRevitAction> executableActions =
                        plan.IsContinuityResolvedPlan
                            ? plan.CanonicalActions
                            : plan.Actions;
                    foreach (AiRevitAction action in executableActions)
                    {
                        if (!action.Action.StartsWith("create_", StringComparison.Ordinal))
                        {
                            result.SkippedActions.Add(action.ActionId);
                            continue;
                        }
                        ExecuteLegacyAction(
                            document,
                            plan,
                            action,
                            sourcePlanPath,
                            loadedIdentity,
                            creation,
                            result);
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
                    ShowDialog(
                        options,
                        "Scan to BIM",
                        $"Created {result.CreatedElements.Count} elements.\nResult: {resultPath}");
                }
                catch (Exception writeException)
                {
                    message =
                        "Elements were committed, but the execution-result JSON " +
                        "could not be written: " + writeException.Message;
                    ShowDialog(options, "Scan to BIM", message);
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
                ShowDialog(
                    options,
                    "Scan to BIM",
                    "Creation failed and was rolled back:\n" + ex.Message);
                return Result.Cancelled;
            }
            finally
            {
                transaction?.Dispose();
            }
        }

        private static void ShowDialog(
            RevitActionPlanExecutionOptions options,
            string title,
            string text)
        {
            if (options.ShowDialogs)
            {
                TaskDialog.Show(title, text);
            }
        }

        private static void ExecuteLegacyAction(
            Document document,
            AiRevitActionPlan plan,
            AiRevitAction action,
            string sourcePlanPath,
            string loadedIdentity,
            RevitElementCreationService creation,
            RevitExecutionResult result)
        {
            try
            {
                if (action.Action == "create_column" ||
                    action.Action == "create_beam")
                {
                    var structuralService = new RevitStructuralFamilyService();
                    var metadata = new RevitSourceMetadataService();
                    Level level = RevitElementCreationService.ResolveLevel(
                        document,
                        action.Parameters.Revit.Level);
                    StructuralFamilyPlacement placement =
                        structuralService.TryCreate(
                            document,
                            level,
                            action,
                            plan.CoordinateStatus);
                    if (!placement.Created)
                    {
                        if (!result.DeferredActions.Contains(action.ActionId))
                        {
                            result.DeferredActions.Add(action.ActionId);
                        }
                        result.Warnings.Add(
                            placement.DeferredReason ??
                            $"Optional structural action '{action.ActionId}' was deferred.");
                        return;
                    }
                    bool commentsWritten = metadata.Write(
                        placement.Instance!,
                        action,
                        sourcePlanPath,
                        loadedIdentity,
                        plan,
                        plan.SourceActionPlanIdentity);
                    if (!commentsWritten)
                    {
                        result.Warnings.Add(
                            $"Structural element '{action.ActionId}' has audit metadata, but Comments was unavailable.");
                    }
                    CreatedRevitElement structural =
                        RevitElementCreationService.Describe(
                            placement.Instance!,
                            action);
                    result.CreatedElements.Add(structural);
                    if (action.Action == "create_column")
                    {
                        result.CreatedColumns.Add(structural);
                    }
                    else
                    {
                        result.CreatedBeams.Add(structural);
                    }
                    result.FamilySizingDecisions.Add(
                        DescribeStructuralSizing(action));
                    return;
                }

                result.CreatedElements.Add(
                    creation.Create(
                        document,
                        action,
                        sourcePlanPath,
                        loadedIdentity,
                        plan));
            }
            catch (Exception actionException)
            {
                ThrowActionError(action, actionException);
            }
        }

        private static void ExecuteNormalizedRoom(
            Document document,
            AiRevitActionPlan plan,
            ApprovedExecutionSnapshot snapshot,
            string sourcePlanPath,
            string loadedIdentity,
            RevitElementCreationService creation,
            RevitSourceMetadataService metadata,
            RevitExecutionResult result)
        {
            var hosts = new Dictionary<string, Wall>(StringComparer.Ordinal);
            IEnumerable<AiRevitAction> baseActions = snapshot.ExecutableActions
                .Where(item =>
                    item.Action == "create_floor" ||
                    item.Action == "create_wall");
            foreach (AiRevitAction action in baseActions)
            {
                try
                {
                    CreatedRevitElement created = creation.Create(
                        document,
                        action,
                        sourcePlanPath,
                        loadedIdentity,
                        plan);
                    result.CreatedElements.Add(created);
                    if (action.Action == "create_wall")
                    {
                        hosts[action.Parameters.HostKey ?? string.Empty] =
                            (Wall)document.GetElement(new ElementId(created.ElementId));
                    }
                }
                catch (Exception ex)
                {
                    ThrowActionError(action, ex);
                }
            }

            NormalizeWallJoins(document, hosts.Values);
            var openingService = new RevitOpeningCreationService();
            var familyService = new RevitHostedFamilyService();
            foreach (AiRevitAction openingAction in snapshot.ExecutableActions
                .Where(item => item.Action == "create_wall_opening"))
            {
                if (!hosts.TryGetValue(
                    openingAction.Parameters.HostKey ?? string.Empty,
                    out Wall? host))
                {
                    throw new RevitActionExecutionException(
                        openingAction.ActionId,
                        "opening_host_missing",
                        "Approved opening host wall was not created.",
                        new InvalidOperationException("Opening host missing."));
                }
                AiRevitAction? familyAction = snapshot.ExecutableActions
                    .FirstOrDefault(item =>
                        item.Action == "place_hosted_family" &&
                        item.Parameters.OpeningActionId == openingAction.ActionId);
                HostedFamilyPlacement placement = new HostedFamilyPlacement();
                if (familyAction != null)
                {
                    using (var familyAttempt = new SubTransaction(document))
                    {
                        familyAttempt.Start();
                        try
                        {
                            Level level = RevitElementCreationService.ResolveLevel(
                                document,
                                familyAction.Parameters.Revit.Level ??
                                openingAction.Parameters.Revit.Level);
                            placement = familyService.TryCreate(
                                document,
                                host,
                                level,
                                familyAction,
                                openingAction,
                                plan.CoordinateStatus);
                            if (!placement.Created)
                            {
                                familyAttempt.RollBack();
                            }
                            else
                            {
                                bool commentsWritten = metadata.Write(
                                    placement.Instance!,
                                    familyAction,
                                    sourcePlanPath,
                                    loadedIdentity,
                                    plan,
                                    plan.SourceActionPlanIdentity);
                                if (!commentsWritten)
                                {
                                    result.Warnings.Add(
                                        $"Hosted family '{familyAction.ActionId}' has Extensible Storage audit metadata, but its Comments parameter was unavailable.");
                                }
                                familyAttempt.Commit();
                            }
                        }
                        catch (RevitMetadataException)
                        {
                            if (familyAttempt.GetStatus() ==
                                TransactionStatus.Started)
                            {
                                familyAttempt.RollBack();
                            }
                            throw;
                        }
                        catch (Exception familyException)
                        {
                            if (familyAttempt.GetStatus() ==
                                TransactionStatus.Started)
                            {
                                familyAttempt.RollBack();
                            }
                            placement.DeferredReason =
                                $"Hosted family '{familyAction.ActionId}' could not be placed and was routed to review: {familyException.Message}";
                        }
                    }
                }
                if (placement.Created)
                {
                    try
                    {
                        CreatedRevitElement created =
                            RevitElementCreationService.Describe(
                                placement.Instance!,
                                familyAction!);
                        result.CreatedElements.Add(created);
                        result.CreatedHostedFamilies.Add(created);
                        result.FamilySizingDecisions.Add(
                            DescribeSizing(
                                familyAction!,
                                openingAction,
                                rawOpeningFallbackUsed: false));
                        result.DeferredActions.Remove(familyAction!.ActionId);
                    }
                    catch (Exception ex)
                    {
                        ThrowActionError(openingAction, ex);
                    }
                    continue;
                }

                bool rawFallbackApproved =
                    openingAction.Parameters.Fallback.AllowRawOpening &&
                    (
                        openingAction.Parameters.Fallback.RawOpeningApproved ||
                        (
                            openingAction.Parameters.Fallback
                                .AuthorizedByCandidateApproval &&
                            RoomShellApprovalService.IsApproved(
                                openingAction.Parameters.Approval)
                        )
                    );
                if (!rawFallbackApproved)
                {
                    if (!result.DeferredActions.Contains(openingAction.ActionId))
                    {
                        result.DeferredActions.Add(openingAction.ActionId);
                    }
                    if (familyAction != null &&
                        !result.DeferredActions.Contains(familyAction.ActionId))
                    {
                        result.DeferredActions.Add(familyAction.ActionId);
                    }
                    result.Warnings.Add(
                        placement.DeferredReason ??
                        $"Opening '{openingAction.ActionId}' was not cut because raw fallback is not approved.");
                    continue;
                }

                using (var fallbackAttempt = new SubTransaction(document))
                {
                    fallbackAttempt.Start();
                    try
                    {
                        Opening opening = openingService.Create(
                            document,
                            host,
                            openingAction,
                            plan.CoordinateStatus);
                        bool commentsWritten = metadata.Write(
                            opening,
                            openingAction,
                            sourcePlanPath,
                            loadedIdentity,
                            plan,
                            plan.SourceActionPlanIdentity);
                        if (!commentsWritten)
                        {
                            result.Warnings.Add(
                                $"Opening '{openingAction.ActionId}' has Extensible Storage audit metadata; Revit does not expose a writable instance Comments parameter for this element.");
                        }
                        fallbackAttempt.Commit();
                        CreatedRevitElement created =
                            RevitElementCreationService.Describe(
                                opening,
                                openingAction);
                        result.CreatedElements.Add(created);
                        result.CreatedOpenings.Add(created);
                        if (familyAction != null)
                        {
                            result.FamilySizingDecisions.Add(
                                DescribeSizing(
                                    familyAction,
                                    openingAction,
                                    rawOpeningFallbackUsed: true));
                        }
                        if (familyAction != null &&
                            !result.DeferredActions.Contains(familyAction.ActionId))
                        {
                            result.DeferredActions.Add(familyAction.ActionId);
                        }
                        if (!string.IsNullOrWhiteSpace(placement.DeferredReason))
                        {
                            result.Warnings.Add(placement.DeferredReason!);
                        }
                    }
                    catch (RevitMetadataException)
                    {
                        if (fallbackAttempt.GetStatus() ==
                            TransactionStatus.Started)
                        {
                            fallbackAttempt.RollBack();
                        }
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (fallbackAttempt.GetStatus() ==
                            TransactionStatus.Started)
                        {
                            fallbackAttempt.RollBack();
                        }
                        if (!result.DeferredActions.Contains(
                            openingAction.ActionId))
                        {
                            result.DeferredActions.Add(
                                openingAction.ActionId);
                        }
                        result.Warnings.Add(
                            $"Optional opening '{openingAction.ActionId}' was deferred: {ex.Message}");
                    }
                }
            }

            var structuralService = new RevitStructuralFamilyService();
            foreach (AiRevitAction structuralAction in snapshot.ExecutableActions
                .Where(
                    item =>
                        item.Action == "create_column" ||
                        item.Action == "create_beam"))
            {
                using (var optionalAttempt = new SubTransaction(document))
                {
                    optionalAttempt.Start();
                    try
                    {
                        Level level = RevitElementCreationService.ResolveLevel(
                            document,
                            structuralAction.Parameters.Revit.Level);
                        StructuralFamilyPlacement placement =
                            structuralService.TryCreate(
                                document,
                                level,
                                structuralAction,
                                plan.CoordinateStatus);
                        if (!placement.Created)
                        {
                            optionalAttempt.RollBack();
                            result.DeferredActions.Add(
                                structuralAction.ActionId);
                            result.Warnings.Add(
                                placement.DeferredReason ??
                                $"Optional structural action '{structuralAction.ActionId}' was deferred.");
                            continue;
                        }
                        bool commentsWritten = metadata.Write(
                            placement.Instance!,
                            structuralAction,
                            sourcePlanPath,
                            loadedIdentity,
                            plan,
                            plan.SourceActionPlanIdentity);
                        if (!commentsWritten)
                        {
                            result.Warnings.Add(
                                $"Structural element '{structuralAction.ActionId}' has audit metadata, but Comments was unavailable.");
                        }
                        optionalAttempt.Commit();
                        CreatedRevitElement created =
                            RevitElementCreationService.Describe(
                                placement.Instance!,
                                structuralAction);
                        result.CreatedElements.Add(created);
                        if (structuralAction.Action == "create_column")
                        {
                            result.CreatedColumns.Add(created);
                        }
                        else
                        {
                            result.CreatedBeams.Add(created);
                        }
                        result.FamilySizingDecisions.Add(
                            DescribeStructuralSizing(structuralAction));
                    }
                    catch (RevitMetadataException)
                    {
                        if (optionalAttempt.GetStatus() ==
                            TransactionStatus.Started)
                        {
                            optionalAttempt.RollBack();
                        }
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (optionalAttempt.GetStatus() ==
                            TransactionStatus.Started)
                        {
                            optionalAttempt.RollBack();
                        }
                        if (!result.DeferredActions.Contains(
                            structuralAction.ActionId))
                        {
                            result.DeferredActions.Add(
                                structuralAction.ActionId);
                        }
                        result.Warnings.Add(
                            $"Optional structural action '{structuralAction.ActionId}' was deferred: {ex.Message}");
                    }
                }
            }

            foreach (AiRevitAction ceiling in snapshot.ExecutableActions
                .Where(item => item.Action == "create_ceiling"))
            {
                try
                {
                    result.CreatedElements.Add(
                        creation.Create(
                            document,
                            ceiling,
                            sourcePlanPath,
                            loadedIdentity,
                            plan));
                }
                catch (Exception ex)
                {
                    ThrowActionError(ceiling, ex);
                }
            }
        }

        private static void ThrowActionError(
            AiRevitAction action,
            Exception actionException)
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

        private static RevitFamilySizingResult DescribeSizing(
            AiRevitAction familyAction,
            AiRevitAction openingAction,
            bool rawOpeningFallbackUsed)
        {
            FamilyMatchDecision match = familyAction.Parameters.FamilyMatch;
            return new RevitFamilySizingResult
            {
                ActionId = familyAction.ActionId,
                SourceIds = new List<string>(familyAction.SourceIds),
                HostKey = familyAction.Parameters.HostKey,
                EstimatedWidthM = match.EstimatedWidthM ??
                    openingAction.Parameters.Opening.WidthM,
                EstimatedHeightM = match.EstimatedHeightM ??
                    openingAction.Parameters.Opening.HeightM,
                EstimatedSillM = match.EstimatedSillM ??
                    openingAction.Parameters.Opening.BaseOrSillM,
                SelectedFamily = match.SelectedFamily,
                SelectedType = match.SelectedType,
                SelectedWidthM = match.SelectedWidthM,
                SelectedHeightM = match.SelectedHeightM,
                RoundedWidthM =
                    openingAction.Parameters.Opening.RoundedWidthM,
                RoundedHeightM =
                    openingAction.Parameters.Opening.RoundedHeightM,
                ActualDimensionsM =
                    new List<double>(match.ActualDimensionsM),
                Realization = match.Realization,
                GeneratedTypeName = match.GeneratedTypeName,
                MatchScore = match.MatchScore,
                RawOpeningFallbackUsed = rawOpeningFallbackUsed
            };
        }

        private static void NormalizeWallJoins(
            Document document,
            IEnumerable<Wall> walls)
        {
            const double snapToleranceM = 0.25;
            double snapToleranceFt =
                RevitProjectionService.ToFeet(snapToleranceM);
            List<Wall> wallList = walls.ToList();
            foreach (Wall wall in wallList)
            {
                try
                {
                    WallUtils.AllowWallJoinAtEnd(wall, 0);
                    WallUtils.AllowWallJoinAtEnd(wall, 1);
                }
                catch
                {
                }
            }

            SnapWallEndpointPass(
                CollectWallEndpoints(wallList),
                snapToleranceFt);
            document.Regenerate();
            SnapWallEndpointPass(
                CollectWallEndpoints(wallList),
                snapToleranceFt);
            document.Regenerate();
        }

        private static void SnapWallEndpointPass(
            List<WallEndpoint> endpoints,
            double snapToleranceFt)
        {
            for (int i = 0; i < endpoints.Count; i++)
            {
                WallEndpoint seed = endpoints[i];
                if (seed.Processed)
                {
                    continue;
                }

                List<WallEndpoint> cluster = CollectEndpointCluster(
                    endpoints,
                    i,
                    snapToleranceFt);
                if (cluster.Count < 2)
                {
                    continue;
                }

                XYZ target = ResolveJoinTarget(cluster);
                foreach (WallEndpoint endpoint in cluster)
                {
                    SnapWallEndpoint(endpoint, target, snapToleranceFt);
                }
            }
        }

        private static List<WallEndpoint> CollectEndpointCluster(
            List<WallEndpoint> endpoints,
            int seedIndex,
            double snapToleranceFt)
        {
            var cluster = new List<WallEndpoint>();
            var queue = new Queue<int>();
            endpoints[seedIndex].Processed = true;
            queue.Enqueue(seedIndex);
            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();
                WallEndpoint current = endpoints[currentIndex];
                cluster.Add(current);
                for (int i = 0; i < endpoints.Count; i++)
                {
                    WallEndpoint candidate = endpoints[i];
                    if (candidate.Processed ||
                        candidate.Point.DistanceTo(current.Point) > snapToleranceFt)
                    {
                        continue;
                    }

                    candidate.Processed = true;
                    queue.Enqueue(i);
                }
            }

            return cluster;
        }

        private static List<WallEndpoint> CollectWallEndpoints(
            IEnumerable<Wall> walls)
        {
            var endpoints = new List<WallEndpoint>();
            foreach (Wall wall in walls)
            {
                LocationCurve? location = wall.Location as LocationCurve;
                if (location == null)
                {
                    continue;
                }

                Line? line = location.Curve as Line;
                if (line == null)
                {
                    continue;
                }

                double dx = Math.Abs(
                    line.GetEndPoint(1).X - line.GetEndPoint(0).X);
                double dy = Math.Abs(
                    line.GetEndPoint(1).Y - line.GetEndPoint(0).Y);
                bool isHorizontal = dx >= dy;
                endpoints.Add(
                    new WallEndpoint(
                        wall,
                        0,
                        line.GetEndPoint(0),
                        isHorizontal));
                endpoints.Add(
                    new WallEndpoint(
                        wall,
                        1,
                        line.GetEndPoint(1),
                        isHorizontal));
            }
            return endpoints;
        }

        private static XYZ ResolveJoinTarget(
            IReadOnlyCollection<WallEndpoint> cluster)
        {
            List<WallEndpoint> horizontal = cluster
                .Where(item => item.IsHorizontal)
                .ToList();
            List<WallEndpoint> vertical = cluster
                .Where(item => !item.IsHorizontal)
                .ToList();
            double x = vertical.Count > 0
                ? vertical.Average(item => item.Point.X)
                : cluster.Average(item => item.Point.X);
            double y = horizontal.Count > 0
                ? horizontal.Average(item => item.Point.Y)
                : cluster.Average(item => item.Point.Y);
            double z = cluster.Average(item => item.Point.Z);
            return new XYZ(x, y, z);
        }

        private static void SnapWallEndpoint(
            WallEndpoint endpoint,
            XYZ target,
            double snapToleranceFt)
        {
            LocationCurve? location = endpoint.Wall.Location as LocationCurve;
            if (location == null)
            {
                return;
            }

            Line? line = location.Curve as Line;
            if (line == null)
            {
                return;
            }

            XYZ other = line.GetEndPoint(endpoint.EndIndex == 0 ? 1 : 0);
            XYZ snapped = endpoint.IsHorizontal
                ? new XYZ(target.X, other.Y, other.Z)
                : new XYZ(other.X, target.Y, other.Z);
            if (other.DistanceTo(snapped) <= snapToleranceFt / 2.0 ||
                endpoint.Point.DistanceTo(snapped) <= 1e-9)
            {
                return;
            }

            location.Curve = endpoint.EndIndex == 0
                ? Line.CreateBound(snapped, other)
                : Line.CreateBound(other, snapped);
            endpoint.Point = snapped;
        }

        private sealed class WallEndpoint
        {
            public WallEndpoint(
                Wall wall,
                int endIndex,
                XYZ point,
                bool isHorizontal)
            {
                Wall = wall;
                EndIndex = endIndex;
                Point = point;
                IsHorizontal = isHorizontal;
            }

            public Wall Wall { get; }
            public int EndIndex { get; }
            public XYZ Point { get; set; }
            public bool IsHorizontal { get; }
            public bool Processed { get; set; }
        }

        private static RevitFamilySizingResult DescribeStructuralSizing(
            AiRevitAction action)
        {
            FamilyMatchDecision match = action.Parameters.FamilyMatch;
            List<double> estimated = match.EstimatedDimensionsM;
            List<double> rounded = match.RoundedTargetDimensionsM;
            return new RevitFamilySizingResult
            {
                ActionId = action.ActionId,
                SourceIds = new List<string>(action.SourceIds),
                EstimatedWidthM =
                    estimated.Count > 0 ? estimated[0] : null,
                EstimatedHeightM =
                    estimated.Count > 1 ? estimated[1] : null,
                RoundedWidthM =
                    rounded.Count > 0 ? rounded[0] : null,
                RoundedHeightM =
                    rounded.Count > 1 ? rounded[1] : null,
                SelectedFamily = match.SelectedFamily,
                SelectedType = match.SelectedType,
                SelectedWidthM = match.SelectedWidthM,
                SelectedHeightM = match.SelectedHeightM,
                ActualDimensionsM =
                    new List<double>(match.ActualDimensionsM),
                MatchScore = match.MatchScore,
                Realization = match.Realization,
                GeneratedTypeName = match.GeneratedTypeName
            };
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



