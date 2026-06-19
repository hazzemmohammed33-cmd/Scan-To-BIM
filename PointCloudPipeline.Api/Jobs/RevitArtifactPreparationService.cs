using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using PointCloudEngine.Pipeline;
using PointCloudPipeline.Api.Chat;

namespace PointCloudPipeline.Api.Jobs
{
    public sealed class RevitArtifactPreparationService
    {
        private readonly ApiJobOptions _options;
        private readonly ILogger<RevitArtifactPreparationService> _logger;

        public RevitArtifactPreparationService(
            ApiJobOptions options,
            ILogger<RevitArtifactPreparationService> logger)
        {
            _options = options;
            _logger = logger;
        }

        public async Task PrepareAsync(
            PipelineContext context,
            ProcessingDirectives processingDirectives,
            CancellationToken cancellationToken)
        {
            string reviewPath = context.ResolveArtifactPath("ai_revit_review.json");
            if (!File.Exists(reviewPath))
            {
                _logger.LogWarning("No review handoff found at {Path}", reviewPath);
                return;
            }

            string actionPlanPath = context.ResolveArtifactPath("ai_revit_action_plan.json");
            if (!File.Exists(actionPlanPath))
            {
                bool sidecarSucceeded = await TrySidecarPlanAsync(reviewPath, actionPlanPath, processingDirectives, cancellationToken);
                if (!sidecarSucceeded)
                {
                    var fallbackArgs = new List<string>
                    {
                        "--input", reviewPath,
                        "--output", actionPlanPath,
                        "--reason", "ai_planner_unavailable"
                    };
                    AppendDirectiveArgs(fallbackArgs, processingDirectives);

                    await RunPythonScriptAsync(
                        "execution/revit_action_plan_fallback.py",
                        fallbackArgs,
                        cancellationToken);
                }
            }

            string normalizedPlanPath = context.ResolveArtifactPath("normalized_room_shell_plan.json");
            var topologyArgs = new List<string>
            {
                "--action-plan", actionPlanPath,
                "--review-handoff", reviewPath,
                "--output", normalizedPlanPath
            };

            if (!string.IsNullOrWhiteSpace(_options.ProjectContextPath))
            {
                topologyArgs.Add("--project-context");
                topologyArgs.Add(ResolveRepositoryRelativePath(_options.ProjectContextPath));
            }

            try
            {
                await RunPythonScriptAsync(
                    "execution/room_shell_topology.py",
                    topologyArgs,
                    cancellationToken);
            }
            catch (Exception ex) when (ex.Message.Contains("floor") || ex.Message.Contains("ceiling") || ex.Message.Contains("topology"))
            {
                _logger.LogError(ex, "Topology generation failed for job at {OutputDirectory}", context.Config.OutputDirectory);
                throw new InvalidOperationException(
                    $"Topology generation failed: {ex.Message}. One floor and one ceiling candidate are required; check *_ai_revit_review.json for candidates.", ex);
            }

            await RunPythonScriptAsync(
                "execution/revit_execution_preview.py",
                new[]
                {
                    "--action-plan", normalizedPlanPath,
                    "--output", context.ResolveArtifactPath("revit_execution_preview.json")
                },
                cancellationToken);
        }

        private async Task<bool> TrySidecarPlanAsync(
            string reviewPath,
            string actionPlanPath,
            ProcessingDirectives processingDirectives,
            CancellationToken cancellationToken)
        {
            const string SidecarUrl = "http://127.0.0.1:8765/ai/plan-file";
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
                var requestBody = new
                {
                    input_path = reviewPath,
                    output_path = actionPlanPath,
                    force = false,
                    user_instructions = processingDirectives.OriginalInstruction ?? "",
                    excluded_categories = ExcludedCategories(processingDirectives).ToList(),
                    selected_model = string.IsNullOrWhiteSpace(processingDirectives.SelectedModel)
                        ? null
                        : processingDirectives.SelectedModel.Trim(),
                };
                string bodyJson = JsonSerializer.Serialize(requestBody);
                using var content = new StringContent(bodyJson, System.Text.Encoding.UTF8, "application/json");
                using var response = await http.PostAsync(SidecarUrl, content, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("AI sidecar wrote action plan to {Path}", actionPlanPath);
                    return true;
                }

                string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning(
                    "AI sidecar returned {Status}: {Error}; falling back to deterministic plan",
                    (int)response.StatusCode,
                    errorBody.Length > 200 ? errorBody[..200] : errorBody);
                return false;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                _logger.LogInformation("AI sidecar not reachable ({Reason}); using deterministic fallback", ex.Message);
                return false;
            }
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
                RedirectStandardError = true,
                RedirectStandardOutput = true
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

        private static void AppendDirectiveArgs(
            List<string> arguments,
            ProcessingDirectives processingDirectives)
        {
            if (!string.IsNullOrWhiteSpace(processingDirectives.OriginalInstruction))
            {
                arguments.Add("--user-instructions");
                arguments.Add(processingDirectives.OriginalInstruction);
            }

            foreach (string category in ExcludedCategories(processingDirectives))
            {
                arguments.Add("--exclude-category");
                arguments.Add(category);
            }
        }

        private static IEnumerable<string> ExcludedCategories(ProcessingDirectives processingDirectives)
        {
            foreach (string element in processingDirectives.ExcludedElements)
            {
                string normalized = element.Trim().ToLowerInvariant();
                switch (normalized)
                {
                    case "walls":
                    case "wall":
                        yield return "Wall";
                        break;
                    case "floors":
                    case "floor":
                        yield return "Floor";
                        break;
                    case "ceilings":
                    case "ceiling":
                        yield return "Ceiling";
                        break;
                    case "doors":
                    case "door":
                        yield return "Door";
                        break;
                    case "windows":
                    case "window":
                        yield return "Window";
                        break;
                    case "columns":
                    case "column":
                        yield return "Column";
                        break;
                    case "beams":
                    case "beam":
                        yield return "Beam";
                        break;
                    case "structural":
                    case "structural elements":
                        yield return "Column";
                        yield return "Beam";
                        break;
                    case "hvac":
                    case "hvaccandidate":
                    case "hvac candidates":
                        yield return "HvacCandidate";
                        break;
                }
            }
        }

        private string ResolveScriptPath(string relativeScriptPath)
        {
            string root = ResolveScriptsRoot();
            string scriptPath = Path.GetFullPath(Path.Combine(root, relativeScriptPath));

            if (!File.Exists(scriptPath))
            {
                throw new FileNotFoundException($"Required Revit artifact script was not found: {scriptPath}", scriptPath);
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
            var candidates = new[]
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory
            };

            foreach (string candidate in candidates)
            {
                var directory = new DirectoryInfo(candidate);
                while (directory is not null)
                {
                    string scriptPath = Path.Combine(
                        directory.FullName,
                        "execution",
                        "revit_action_plan_fallback.py");
                    if (File.Exists(scriptPath))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            throw new DirectoryNotFoundException(
                "Could not locate repository root. Configure ApiJobs:ScriptsRootDirectory.");
        }
    }
}
