using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using PointCloudPipeline.Api.Jobs;

namespace PointCloudPipeline.Api.RevitReview
{
    public sealed class RevitReviewService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly ApiJobOptions _options;
        private readonly ILogger<RevitReviewService> _logger;

        public RevitReviewService(
            IOptions<ApiJobOptions> options,
            ILogger<RevitReviewService> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public async Task<RevitReviewResponse> ConfirmAsync(
            JobRecord job,
            RevitReviewRequest request,
            CancellationToken cancellationToken)
        {
            string outputDirectory = Path.GetFullPath(job.OutputDirectory);
            if (IsNormalizedPlanRequest(request))
            {
                return await ConfirmNormalizedPlanAsync(
                    job,
                    request,
                    outputDirectory,
                    cancellationToken);
            }

            if (request.Decisions.Count == 0)
            {
                throw new InvalidOperationException("At least one review decision is required.");
            }

            string sourceActionPlanPath = ResolveRequestedOrArtifactPath(
                outputDirectory,
                request.SourceActionPlanPath,
                job.Artifacts,
                JobArtifactKind.AiRevitActionPlanJson);
            string sourceReviewPath = ResolveRequestedOrArtifactPath(
                outputDirectory,
                request.SourceReviewHandoffPath,
                job.Artifacts,
                JobArtifactKind.AiRevitReviewJson);

            string sourceIdentity = ComputeIdentity(sourceActionPlanPath);
            if (!string.IsNullOrWhiteSpace(request.SourcePlanIdentity) &&
                !string.Equals(request.SourcePlanIdentity, sourceIdentity, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Source action plan identity changed; refresh the review before saving.");
            }

            JsonObject actionPlan = ReadJsonObject(sourceActionPlanPath, "action plan");
            JsonObject reviewHandoff = ReadJsonObject(sourceReviewPath, "review handoff");
            Dictionary<string, JsonObject> candidatesBySource = CandidateIndex(reviewHandoff);
            Dictionary<string, JsonObject> actionsById = ActionIndex(actionPlan);

            int approved = 0;
            int rejected = 0;
            int reclassified = 0;
            var warnings = new List<string>();
            string timestamp = DateTimeOffset.UtcNow.ToString("O");

            foreach (RevitReviewDecision decision in request.Decisions)
            {
                JsonObject? action = FindAction(decision, actionsById);
                JsonObject? candidate = FindCandidate(decision, action, candidatesBySource);
                if (action is null)
                {
                    warnings.Add($"Skipped decision with unknown action/source: {decision.ActionId}{decision.SourceId}");
                    continue;
                }

                string normalizedDecision = NormalizeDecision(decision);
                if (normalizedDecision == "reject" || normalizedDecision == "ignore" ||
                    string.Equals(decision.NewLabel, "Clutter", StringComparison.OrdinalIgnoreCase))
                {
                    MarkRejected(action, decision, timestamp);
                    rejected++;
                    continue;
                }

                if (normalizedDecision == "approve" || normalizedDecision == "approved")
                {
                    HydrateActionFromCandidate(action, candidate);
                    PromoteApprovedReviewAction(action, candidate, decision);
                    MarkApproved(action, decision, timestamp);
                    approved++;
                    continue;
                }

                if (normalizedDecision == "reclassify" && !string.IsNullOrWhiteSpace(decision.NewLabel))
                {
                    HydrateActionFromCandidate(action, candidate);
                    ApplyReclassification(action, candidate, decision, timestamp);
                    reclassified++;
                    continue;
                }

                warnings.Add($"Skipped unsupported decision for {ActionId(action)}: {decision.Decision}");
            }

            AddReviewMetadata(actionPlan, request, sourceIdentity, timestamp);
            AddReviewMetadata(reviewHandoff, request, ComputeIdentity(sourceReviewPath), timestamp);

            string reviewedActionPlanPath = ReviewedPath(sourceActionPlanPath);
            string reviewedReviewPath = ReviewedPath(sourceReviewPath);
            string reviewedNormalizedPath = ReviewedSiblingPath(sourceActionPlanPath, "normalized_room_shell_plan_reviewed.json");
            string reviewedPreviewPath = ReviewedSiblingPath(sourceActionPlanPath, "revit_execution_preview_reviewed.json");

            AtomicWriteJson(reviewedActionPlanPath, actionPlan);
            AtomicWriteJson(reviewedReviewPath, reviewHandoff);

            await RunTopologyAsync(reviewedActionPlanPath, reviewedReviewPath, reviewedNormalizedPath, cancellationToken);
            await RunPreviewAsync(reviewedNormalizedPath, reviewedPreviewPath, cancellationToken);

            string reviewedIdentity = ComputeIdentity(reviewedActionPlanPath);
            int remainingReview = CountRemainingReview(actionPlan);
            bool drawReady =
                HasCreatableActions(actionPlan) &&
                File.Exists(reviewedNormalizedPath) &&
                File.Exists(reviewedPreviewPath);

            UpsertArtifact(job, "ai_revit_review_reviewed.json", reviewedReviewPath);
            UpsertArtifact(job, "ai_revit_action_plan_reviewed.json", reviewedActionPlanPath, reviewedIdentity);
            UpsertArtifact(job, "normalized_room_shell_plan_reviewed.json", reviewedNormalizedPath);
            UpsertArtifact(job, "revit_execution_preview_reviewed.json", reviewedPreviewPath);
            UpsertArtifact(job, JobArtifactKind.ReviewedActionPlan, reviewedActionPlanPath, reviewedIdentity);

            return new RevitReviewResponse
            {
                JobId = job.Id,
                ReviewedPlanPath = reviewedActionPlanPath,
                ReviewedPlanIdentity = reviewedIdentity,
                ReviewedReviewHandoffPath = reviewedReviewPath,
                ReviewedNormalizedRoomShellPlanPath = reviewedNormalizedPath,
                ExecutionPreviewPath = reviewedPreviewPath,
                UnresolvedRequiredCount = remainingReview,
                DrawEligible = drawReady,
                Counts = new RevitReviewCounts
                {
                    Approved = approved,
                    Rejected = rejected,
                    Reclassified = reclassified,
                    RemainingReview = remainingReview,
                    DrawReady = drawReady
                },
                Warnings = warnings
            };
        }

        public RevitReviewQueueResponse GetQueue(JobRecord job)
        {
            string outputDirectory = Path.GetFullPath(job.OutputDirectory);
            ArtifactRecord? reviewed = job.Artifacts.FirstOrDefault(artifact =>
                string.Equals(
                    artifact.Kind,
                    "normalized_room_shell_plan_reviewed.json",
                    StringComparison.OrdinalIgnoreCase));
            string sourcePath = reviewed?.Path
                ?? ResolveRequestedOrArtifactPath(
                    outputDirectory,
                    string.Empty,
                    job.Artifacts,
                    JobArtifactKind.NormalizedRoomShellPlanJson);
            EnsureInside(outputDirectory, sourcePath);
            JsonObject plan = ReadJsonObject(sourcePath, "normalized room shell plan");
            return BuildReviewQueue(plan, sourcePath, ComputeIdentity(sourcePath));
        }

        private async Task<RevitReviewResponse> ConfirmNormalizedPlanAsync(
            JobRecord job,
            RevitReviewRequest request,
            string outputDirectory,
            CancellationToken cancellationToken)
        {
            string sourcePath = ResolveRequestedOrArtifactPath(
                outputDirectory,
                request.SourceActionPlanPath,
                job.Artifacts,
                JobArtifactKind.NormalizedRoomShellPlanJson);
            string sourceIdentity = ComputeIdentity(sourcePath);
            if (!string.IsNullOrWhiteSpace(request.SourcePlanIdentity) &&
                !string.Equals(
                    request.SourcePlanIdentity,
                    sourceIdentity,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Source normalized plan identity changed; refresh the review before saving.");
            }

            string reviewedPath = ReviewedPath(sourcePath);
            string previewPath = ReviewedNormalizedSiblingPath(sourcePath);
            var decisions = request.Decisions.Select(decision => new
            {
                action_id = decision.ActionId,
                state = NormalizedApprovalState(decision)
            });
            await RunReviewPlanAsync(
                sourcePath,
                reviewedPath,
                sourceIdentity,
                decisions,
                cancellationToken);
            await RunPreviewAsync(reviewedPath, previewPath, cancellationToken);

            JsonObject reviewedPlan = ReadJsonObject(reviewedPath, "reviewed normalized plan");
            int remainingReview = CountNormalizedBlocking(reviewedPlan);
            bool drawReady = remainingReview == 0 && File.Exists(previewPath);
            int approved = request.Decisions.Count(
                decision => NormalizedApprovalState(decision) == "approved");
            int rejected = request.Decisions.Count(
                decision => NormalizedApprovalState(decision) == "rejected");
            string reviewedIdentity = ComputeIdentity(reviewedPath);

            UpsertArtifact(
                job,
                "normalized_room_shell_plan_reviewed.json",
                reviewedPath,
                reviewedIdentity);
            UpsertArtifact(
                job,
                "revit_execution_preview_reviewed.json",
                previewPath);
            UpsertArtifact(
                job,
                JobArtifactKind.ReviewedActionPlan,
                reviewedPath,
                reviewedIdentity);

            return new RevitReviewResponse
            {
                JobId = job.Id,
                ReviewedPlanPath = reviewedPath,
                ReviewedPlanIdentity = reviewedIdentity,
                ReviewedNormalizedRoomShellPlanPath = reviewedPath,
                ExecutionPreviewPath = previewPath,
                UnresolvedRequiredCount = remainingReview,
                DrawEligible = drawReady,
                Counts = new RevitReviewCounts
                {
                    Approved = approved,
                    Rejected = rejected,
                    RemainingReview = remainingReview,
                    DrawReady = drawReady
                }
            };
        }

        private async Task RunReviewPlanAsync(
            string sourcePath,
            string outputPath,
            string sourceIdentity,
            object decisions,
            CancellationToken cancellationToken)
        {
            await RunPythonScriptAsync(
                "execution/revit_action_plan_review.py",
                new[]
                {
                    "--source-plan", sourcePath,
                    "--output", outputPath,
                    "--expected-source-identity", sourceIdentity,
                    "--decisions-json", JsonSerializer.Serialize(decisions)
                },
                cancellationToken);
        }

        private async Task RunTopologyAsync(
            string actionPlanPath,
            string reviewPath,
            string outputPath,
            CancellationToken cancellationToken)
        {
            var args = new List<string>
            {
                "--action-plan", actionPlanPath,
                "--review-handoff", reviewPath,
                "--output", outputPath
            };

            if (!string.IsNullOrWhiteSpace(_options.ProjectContextPath))
            {
                args.Add("--project-context");
                args.Add(ResolveRepositoryRelativePath(_options.ProjectContextPath));
            }

            await RunPythonScriptAsync("execution/room_shell_topology.py", args, cancellationToken);
        }

        private async Task RunPreviewAsync(string actionPlanPath, string outputPath, CancellationToken cancellationToken)
        {
            await RunPythonScriptAsync(
                "execution/revit_execution_preview.py",
                new[] { "--action-plan", actionPlanPath, "--output", outputPath },
                cancellationToken);
        }

        private static RevitReviewQueueResponse BuildReviewQueue(
            JsonObject plan,
            string sourcePath,
            string sourceIdentity)
        {
            if (!string.Equals(
                    plan["artifact_type"]?.GetValue<string>(),
                    "normalized_room_shell_plan",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Review queue requires artifact_type 'normalized_room_shell_plan'.");
            }

            var items = new List<RevitReviewQueueItem>();
            if (plan["actions"] is JsonArray actions)
            {
                foreach (JsonNode? node in actions)
                {
                    if (node is not JsonObject action ||
                        action["parameters"]?["approval"] is not JsonObject approval ||
                        approval["required"]?.GetValue<bool>() is not true ||
                        !string.Equals(
                            approval["state"]?.GetValue<string>() ?? "pending",
                            "pending",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    items.Add(new RevitReviewQueueItem
                    {
                        ActionId = action["action_id"]?.GetValue<string>() ?? string.Empty,
                        Action = action["action"]?.GetValue<string>() ?? string.Empty,
                        SourceIds = SourceIds(action).ToArray(),
                        Reason = action["reason"]?.GetValue<string>() ?? string.Empty,
                        Confidence = action["confidence"]?.GetValue<double>() ?? 0,
                        Provenance = action["parameters"]?["provenance"]?.GetValue<string>()
                            ?? string.Empty,
                        ApprovalState = approval["state"]?.GetValue<string>() ?? "pending",
                        RequiredForClosure =
                            action["parameters"]?["required_for_closure"]?.GetValue<bool>()
                            ?? false
                    });
                }
            }

            var diagnostics = new List<RevitReviewDiagnostic>();
            if (plan["diagnostics"] is JsonArray diagnosticNodes)
            {
                foreach (JsonNode? node in diagnosticNodes)
                {
                    if (node is not JsonObject diagnostic)
                    {
                        continue;
                    }

                    diagnostics.Add(new RevitReviewDiagnostic
                    {
                        ItemKind = diagnostic["item_kind"]?.GetValue<string>() ?? string.Empty,
                        Reason = diagnostic["reason"]?.GetValue<string>() ?? string.Empty,
                        SourceIds = SourceIds(diagnostic).ToArray(),
                        Confidence = diagnostic["confidence"]?.GetValue<double>() ?? 0
                    });
                }
            }

            return new RevitReviewQueueResponse
            {
                SourcePlanPath = sourcePath,
                SourcePlanIdentity = sourceIdentity,
                PendingCount = items.Count,
                Items = items,
                Diagnostics = diagnostics
            };
        }

        private static int CountNormalizedBlocking(JsonObject plan)
        {
            if (plan["actions"] is not JsonArray actions)
            {
                return 0;
            }

            return actions.Count(node =>
            {
                if (node is not JsonObject action ||
                    action["parameters"]?["approval"] is not JsonObject approval ||
                    approval["required"]?.GetValue<bool>() is not true)
                {
                    return false;
                }

                string state = approval["state"]?.GetValue<string>() ?? "pending";
                if (string.Equals(state, "pending", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                bool requiredForClosure =
                    action["parameters"]?["required_for_closure"]?.GetValue<bool>() ?? false;
                return requiredForClosure &&
                    string.Equals(state, "rejected", StringComparison.OrdinalIgnoreCase);
            });
        }

        private static bool IsNormalizedPlanRequest(RevitReviewRequest request) =>
            string.Equals(
                request.SourcePlanKind,
                "normalized_room_shell_plan",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                request.SourcePlanKind,
                "normalized_room_shell_plan.json",
                StringComparison.OrdinalIgnoreCase);

        private static string NormalizedApprovalState(RevitReviewDecision decision)
        {
            string state = !string.IsNullOrWhiteSpace(decision.State)
                ? decision.State
                : NormalizeDecision(decision) switch
                {
                    "approve" or "approved" => "approved",
                    "reject" or "rejected" or "ignore" => "rejected",
                    _ => string.Empty
                };
            state = state.Trim().ToLowerInvariant();
            if (state is not ("approved" or "rejected"))
            {
                throw new InvalidOperationException(
                    $"Normalized review decision for '{decision.ActionId}' must be approved or rejected.");
            }
            if (string.IsNullOrWhiteSpace(decision.ActionId))
            {
                throw new InvalidOperationException(
                    "Normalized review decisions require action_id.");
            }
            return state;
        }

        private async Task RunPythonScriptAsync(
            string relativeScriptPath,
            IEnumerable<string> arguments,
            CancellationToken cancellationToken)
        {
            string scriptPath = ResolveScriptPath(relativeScriptPath);
            var startInfo = new ProcessStartInfo
            {
                FileName = string.IsNullOrWhiteSpace(_options.PythonExecutable)
                    ? "python"
                    : _options.PythonExecutable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add(scriptPath);
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                throw new InvalidOperationException($"Failed to start Python process for {relativeScriptPath}.");
            }

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"{relativeScriptPath} failed with exit code {process.ExitCode}. {stderr}".Trim());
            }

            if (!string.IsNullOrWhiteSpace(stdout))
            {
                _logger.LogInformation("{Script} wrote {Output}", relativeScriptPath, stdout.Trim());
            }
        }

        private string ResolveScriptPath(string relativeScriptPath)
        {
            string root = ResolveScriptsRoot();
            string scriptPath = Path.GetFullPath(Path.Combine(root, relativeScriptPath));
            if (!File.Exists(scriptPath))
            {
                throw new FileNotFoundException($"Required review script was not found: {scriptPath}", scriptPath);
            }

            return scriptPath;
        }

        private string ResolveRepositoryRelativePath(string configuredPath)
        {
            string resolvedPath = Path.IsPathRooted(configuredPath)
                ? Path.GetFullPath(configuredPath)
                : Path.GetFullPath(Path.Combine(ResolveScriptsRoot(), configuredPath));
            if (!File.Exists(resolvedPath))
            {
                throw new FileNotFoundException($"Configured Revit artifact path was not found: {resolvedPath}", resolvedPath);
            }

            return resolvedPath;
        }

        private string ResolveScriptsRoot()
        {
            return string.IsNullOrWhiteSpace(_options.ScriptsRootDirectory)
                ? FindRepositoryRoot()
                : Path.GetFullPath(_options.ScriptsRootDirectory);
        }

        private static string FindRepositoryRoot()
        {
            var candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string candidate in candidates)
            {
                var directory = new DirectoryInfo(candidate);
                while (directory is not null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "execution", "room_shell_topology.py")))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            throw new DirectoryNotFoundException("Could not locate repository root. Configure ApiJobs:ScriptsRootDirectory.");
        }

        private static string ResolveRequestedOrArtifactPath(
            string outputDirectory,
            string requestedPath,
            IEnumerable<ArtifactRecord> artifacts,
            string artifactKind)
        {
            string? candidate = string.IsNullOrWhiteSpace(requestedPath)
                ? artifacts.FirstOrDefault(artifact =>
                    string.Equals(artifact.Kind, artifactKind, StringComparison.OrdinalIgnoreCase))?.Path
                : requestedPath;
            if (string.IsNullOrWhiteSpace(candidate))
            {
                throw new FileNotFoundException($"Required artifact is not available: {artifactKind}");
            }

            string fullPath = Path.GetFullPath(candidate);
            EnsureInside(outputDirectory, fullPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"Artifact file does not exist: {fullPath}", fullPath);
            }

            return fullPath;
        }

        private static void EnsureInside(string root, string path)
        {
            string relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                throw new InvalidOperationException("Requested artifact path is outside the job output directory.");
            }
        }

        private static JsonObject ReadJsonObject(string path, string description)
        {
            JsonNode? node = JsonNode.Parse(File.ReadAllText(path));
            return node as JsonObject
                ?? throw new InvalidOperationException($"{description} JSON must be an object.");
        }

        private static Dictionary<string, JsonObject> ActionIndex(JsonObject actionPlan)
        {
            var result = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
            if (actionPlan["actions"] is not JsonArray actions)
            {
                throw new InvalidOperationException("Action plan does not contain an actions array.");
            }

            foreach (JsonNode? node in actions)
            {
                if (node is JsonObject action)
                {
                    string id = action["action_id"]?.GetValue<string>() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        result[id] = action;
                    }
                }
            }

            return result;
        }

        private static Dictionary<string, JsonObject> CandidateIndex(JsonObject reviewHandoff)
        {
            var result = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
            if (reviewHandoff["candidates"] is not JsonArray candidates)
            {
                return result;
            }

            foreach (JsonNode? node in candidates)
            {
                if (node is not JsonObject candidate)
                {
                    continue;
                }

                foreach (string source in SourceIds(candidate))
                {
                    result[source] = candidate;
                }
            }

            return result;
        }

        private static JsonObject? FindAction(RevitReviewDecision decision, Dictionary<string, JsonObject> actionsById)
        {
            if (!string.IsNullOrWhiteSpace(decision.ActionId) &&
                actionsById.TryGetValue(decision.ActionId, out JsonObject? byAction))
            {
                return byAction;
            }

            if (string.IsNullOrWhiteSpace(decision.SourceId))
            {
                return null;
            }

            return actionsById.Values.FirstOrDefault(action =>
                SourceIds(action).Contains(decision.SourceId, StringComparer.OrdinalIgnoreCase));
        }

        private static JsonObject? FindCandidate(
            RevitReviewDecision decision,
            JsonObject? action,
            Dictionary<string, JsonObject> candidatesBySource)
        {
            if (!string.IsNullOrWhiteSpace(decision.SourceId) &&
                candidatesBySource.TryGetValue(decision.SourceId, out JsonObject? byDecision))
            {
                return byDecision;
            }

            if (action is null)
            {
                return null;
            }

            foreach (string source in SourceIds(action))
            {
                if (candidatesBySource.TryGetValue(source, out JsonObject? candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void HydrateActionFromCandidate(JsonObject action, JsonObject? candidate)
        {
            if (candidate is null)
            {
                return;
            }

            JsonObject parameters = Parameters(action);
            CopyIfMissing(parameters, candidate, "candidate_id", "id");
            CopyIfMissing(parameters, candidate, "category");
            CopyIfMissing(parameters, candidate, "rule_status");
            CopyIfMissing(parameters, candidate, "revit");
            CopyIfMissing(parameters, candidate, "geometry_for_revit");
            CopyIfMissing(parameters, candidate, "projection");
            CopyIfMissing(parameters, candidate, "inference");
            CopyIfMissing(parameters, candidate, "coordinate_status");
            if (action["confidence"] is null && candidate["confidence"] is not null)
            {
                action["confidence"] = candidate["confidence"]!.DeepClone();
            }
        }

        private static void ApplyReclassification(
            JsonObject action,
            JsonObject? candidate,
            RevitReviewDecision decision,
            string timestamp)
        {
            string previousLabel = Parameters(action)["category"]?.GetValue<string>()
                ?? candidate?["category"]?.GetValue<string>()
                ?? string.Empty;
            string newLabel = decision.NewLabel.Trim();
            JsonObject parameters = Parameters(action);
            parameters["category"] = newLabel;
            parameters["approval"] = new JsonObject
            {
                ["required"] = false,
                ["state"] = "approved"
            };
            if (decision.ConfidenceOverride is not null)
            {
                action["confidence"] = decision.ConfidenceOverride.Value;
            }

            action["action"] = LabelToAction(newLabel);
            if (action["action"]?.GetValue<string>() == "ignore")
            {
                parameters["approval"] = new JsonObject
                {
                    ["required"] = false,
                    ["state"] = "rejected"
                };
            }

            AppendAudit(action, new JsonObject
            {
                ["review_status"] = action["action"]?.GetValue<string>() == "ignore" ? "rejected" : "reclassified",
                ["review_source"] = "user",
                ["review_timestamp"] = timestamp,
                ["previous_label"] = previousLabel,
                ["new_label"] = newLabel,
                ["user_reason"] = string.IsNullOrWhiteSpace(decision.Reason)
                    ? "User manually reclassified in Review BIM UI"
                    : decision.Reason
            });
        }

        private static void PromoteApprovedReviewAction(
            JsonObject action,
            JsonObject? candidate,
            RevitReviewDecision decision)
        {
            string actionName = action["action"]?.GetValue<string>() ?? string.Empty;
            if (!string.Equals(actionName, "review", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            JsonObject parameters = Parameters(action);
            string label =
                FirstNonBlank(
                    decision.NewLabel,
                    parameters["category"]?.GetValue<string>(),
                    candidate?["category"]?.GetValue<string>(),
                    candidate?["label"]?.GetValue<string>());
            string promotedAction = LabelToAction(label);
            if (string.Equals(promotedAction, "ignore", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            action["action"] = promotedAction;
            if (string.IsNullOrWhiteSpace(parameters["category"]?.GetValue<string>()))
            {
                parameters["category"] = label;
            }
        }

        private static string FirstNonBlank(params string?[] values)
        {
            foreach (string? value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return string.Empty;
        }

        private static void MarkApproved(JsonObject action, RevitReviewDecision decision, string timestamp)
        {
            Parameters(action)["approval"] = new JsonObject
            {
                ["required"] = false,
                ["state"] = "approved"
            };
            AppendAudit(action, new JsonObject
            {
                ["review_status"] = "approved",
                ["review_source"] = "user",
                ["review_timestamp"] = timestamp,
                ["user_reason"] = decision.Reason
            });
        }

        private static void MarkRejected(JsonObject action, RevitReviewDecision decision, string timestamp)
        {
            action["action"] = "ignore";
            Parameters(action)["approval"] = new JsonObject
            {
                ["required"] = false,
                ["state"] = "rejected"
            };
            AppendAudit(action, new JsonObject
            {
                ["review_status"] = "rejected",
                ["review_source"] = "user",
                ["review_timestamp"] = timestamp,
                ["new_label"] = string.IsNullOrWhiteSpace(decision.NewLabel) ? "Clutter" : decision.NewLabel,
                ["user_reason"] = decision.Reason
            });
        }

        private static string LabelToAction(string label)
        {
            return label.Trim().ToLowerInvariant() switch
            {
                "wall" or "wallcandidate" => "create_wall",
                "floor" or "floorcandidate" => "create_floor",
                "ceiling" or "ceilingcandidate" => "create_ceiling",
                "column" => "create_column",
                "beam" => "create_beam",
                "door" or "window" => "create_wall_opening",
                "clutter" => "ignore",
                _ => "review"
            };
        }

        private static string NormalizeDecision(RevitReviewDecision decision)
        {
            if (!string.IsNullOrWhiteSpace(decision.Decision))
            {
                return decision.Decision.Trim().ToLowerInvariant();
            }

            return decision.State.Trim().ToLowerInvariant() switch
            {
                "approved" => "approve",
                "rejected" => "reject",
                var value => value
            };
        }

        private static JsonObject Parameters(JsonObject action)
        {
            if (action["parameters"] is JsonObject parameters)
            {
                return parameters;
            }

            parameters = new JsonObject();
            action["parameters"] = parameters;
            return parameters;
        }

        private static IEnumerable<string> SourceIds(JsonObject action)
        {
            if (action["source_ids"] is not JsonArray sources)
            {
                yield break;
            }

            foreach (JsonNode? source in sources)
            {
                string? value = source?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    yield return value;
                }
            }
        }

        private static void CopyIfMissing(JsonObject destination, JsonObject source, string key, string? sourceKey = null)
        {
            sourceKey ??= key;
            if (destination[key] is null && source[sourceKey] is not null)
            {
                destination[key] = source[sourceKey]!.DeepClone();
            }
        }

        private static void AppendAudit(JsonObject action, JsonObject entry)
        {
            JsonArray audit;
            if (action["review_audit"] is JsonArray existing)
            {
                audit = existing;
            }
            else
            {
                audit = new JsonArray();
                action["review_audit"] = audit;
            }

            var sourceIds = new JsonArray();
            foreach (string sourceId in SourceIds(action))
            {
                sourceIds.Add(sourceId);
            }

            entry["source_ids"] = sourceIds;
            audit.Add(entry);
        }

        private static void AddReviewMetadata(
            JsonObject artifact,
            RevitReviewRequest request,
            string sourceIdentity,
            string timestamp)
        {
            artifact["review_status"] = "user_reviewed";
            artifact["review_source"] = "user";
            artifact["review_timestamp"] = timestamp;
            artifact["source_artifact_identity"] = sourceIdentity;
            artifact["user_review_decisions"] = JsonSerializer.SerializeToNode(request.Decisions, JsonOptions);
        }

        private static int CountRemainingReview(JsonObject actionPlan)
        {
            if (actionPlan["actions"] is not JsonArray actions)
            {
                return 0;
            }

            int count = 0;
            foreach (JsonNode? node in actions)
            {
                if (node is not JsonObject action)
                {
                    continue;
                }

                string actionName = action["action"]?.GetValue<string>() ?? string.Empty;
                JsonObject parameters = Parameters(action);
                JsonObject? approval = parameters["approval"] as JsonObject;
                string state = approval?["state"]?.GetValue<string>() ?? "pending";
                bool required = approval?["required"]?.GetValue<bool>() ?? actionName == "review";
                if (actionName == "review" || (required && state != "approved"))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool HasCreatableActions(JsonObject actionPlan)
        {
            if (actionPlan["actions"] is not JsonArray actions)
            {
                return false;
            }

            foreach (JsonNode? node in actions)
            {
                if (node is not JsonObject action)
                {
                    continue;
                }

                string actionName = action["action"]?.GetValue<string>() ?? string.Empty;
                if (actionName.StartsWith("create_", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static int CountRemainingReviewForTesting(JsonObject actionPlan) =>
            CountRemainingReview(actionPlan);

        internal static bool HasCreatableActionsForTesting(JsonObject actionPlan) =>
            HasCreatableActions(actionPlan);

        internal static RevitReviewQueueResponse BuildReviewQueueForTesting(
            JsonObject plan,
            string sourcePath,
            string sourceIdentity) =>
            BuildReviewQueue(plan, sourcePath, sourceIdentity);

        internal static int CountNormalizedBlockingForTesting(JsonObject plan) =>
            CountNormalizedBlocking(plan);

        internal static void ApplyApprovedDecisionForTesting(
            JsonObject action,
            JsonObject? candidate,
            RevitReviewDecision decision)
        {
            HydrateActionFromCandidate(action, candidate);
            PromoteApprovedReviewAction(action, candidate, decision);
            MarkApproved(action, decision, "2026-06-10T00:00:00.0000000+00:00");
        }

        private static string ActionId(JsonObject action) => action["action_id"]?.GetValue<string>() ?? "unknown";

        private static string ReviewedPath(string sourcePath)
        {
            return Path.Combine(
                Path.GetDirectoryName(sourcePath) ?? string.Empty,
                Path.GetFileNameWithoutExtension(sourcePath) + "_reviewed" + Path.GetExtension(sourcePath));
        }

        private static string ReviewedSiblingPath(string sourceActionPlanPath, string reviewedSuffix)
        {
            string fileName = Path.GetFileName(sourceActionPlanPath);
            const string actionPlanSuffix = "_ai_revit_action_plan.json";
            string prefix = fileName.EndsWith(actionPlanSuffix, StringComparison.OrdinalIgnoreCase)
                ? fileName[..^actionPlanSuffix.Length]
                : Path.GetFileNameWithoutExtension(fileName);
            return Path.Combine(Path.GetDirectoryName(sourceActionPlanPath) ?? string.Empty, $"{prefix}_{reviewedSuffix}");
        }

        private static string ReviewedNormalizedSiblingPath(string normalizedPlanPath)
        {
            const string normalizedSuffix = "_normalized_room_shell_plan.json";
            string fileName = Path.GetFileName(normalizedPlanPath);
            string prefix = fileName.EndsWith(normalizedSuffix, StringComparison.OrdinalIgnoreCase)
                ? fileName[..^normalizedSuffix.Length]
                : Path.GetFileNameWithoutExtension(fileName);
            return Path.Combine(
                Path.GetDirectoryName(normalizedPlanPath) ?? string.Empty,
                $"{prefix}_revit_execution_preview_reviewed.json");
        }

        private static void AtomicWriteJson(string path, JsonObject payload)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
            string temporary = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, $".{Path.GetFileName(path)}.tmp");
            File.WriteAllText(temporary, payload.ToJsonString(JsonOptions));
            File.Move(temporary, path, overwrite: true);
        }

        private static string ComputeIdentity(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }

        private static void UpsertArtifact(JobRecord job, string kind, string path, string? identity = null)
        {
            job.Artifacts.RemoveAll(artifact => string.Equals(artifact.Kind, kind, StringComparison.OrdinalIgnoreCase));
            var fileInfo = new FileInfo(path);
            job.Artifacts.Add(new ArtifactRecord(kind, path, fileInfo.Exists ? fileInfo.Length : null, identity));
        }
    }
}
