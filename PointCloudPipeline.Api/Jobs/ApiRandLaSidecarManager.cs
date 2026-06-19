using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using PointCloudEngine.Classification;
using PointCloudEngine.Pipeline;

namespace PointCloudPipeline.Api.Jobs
{
    internal static class ApiRandLaSidecarManager
    {
        public static void EnsureSidecarAvailable(PipelineContext context)
        {
            if (!context.Config.ShouldAttemptRandLa)
            {
                return;
            }

            Uri healthUri = BuildHealthUri(context.Config.RandLaEndpoint);
            Uri predictUri = BuildLoopbackUri(context.Config.RandLaEndpoint);
            IPipelineLogger log = context.Logger;
            context.SidecarAvailable = false;

            if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2), out RandLaWorkerHealth? existingHealth))
            {
                if (!WorkerHealthMatchesConfig(existingHealth, context, out string mismatchReason))
                {
                    log.Info($"WARNING: Existing RandLA worker health check passed, but worker config is incompatible: {mismatchReason}");
                }
                else if (TryProbePredictRoute(predictUri, TimeSpan.FromSeconds(2), out string predictProbeStatus))
                {
                    context.SidecarAvailable = true;
                    ApplyHealth(context, existingHealth);
                    log.Info("RandLA worker health check succeeded (existing process).");
                    return;
                }
                else
                {
                    log.Info($"WARNING: Existing RandLA worker health check passed, but predict route is incompatible: {predictProbeStatus}");
                }
            }

            TimeSpan pollInterval = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollIntervalSeconds);
            TimeSpan pollTimeout = TimeSpan.FromSeconds(context.Config.Sidecar.HealthPollTimeoutSeconds);

            if (!context.Config.RandLaEndpoint.IsLoopback)
            {
                log.Info($"RandLA endpoint {context.Config.RandLaEndpoint} is not loopback; auto-launch skipped and endpoint will only be polled.");
                if (PollUntilReady(healthUri, predictUri, context, pollInterval, pollTimeout, out RandLaWorkerHealth? remoteHealth))
                {
                    context.SidecarAvailable = true;
                    ApplyHealth(context, remoteHealth);
                    log.Info("RandLA worker became reachable while polling non-loopback endpoint.");
                    return;
                }

                WarnTierBOnly(context);
                return;
            }

            string condaEnv = context.Config.Sidecar.CondaEnvName;
            string condaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(context.Config.Sidecar.CondaExecutable);
            int launchPort = context.Config.RandLaEndpoint.Port > 0
                ? context.Config.RandLaEndpoint.Port
                : context.Config.Sidecar.SidecarPort;
            string arguments = $"run -n {condaEnv} uvicorn ml.randla_worker:app --host 127.0.0.1 --port {launchPort}";
            string repoRoot = ResolveRepositoryRoot();
            log.Info($"RandLA worker launch port resolved from effective RandLA endpoint: {launchPort}");

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = condaExecutable,
                    Arguments = arguments,
                    WorkingDirectory = repoRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                string checkpointRoot = RandLaRuntimeResolver.ResolveCheckpointRoot(repoRoot, context.Config.Sidecar.CheckpointRoot);
                string checkpointArea = RandLaRuntimeResolver.ResolveCheckpointArea(checkpointRoot, context.Config.Sidecar.CheckpointArea);
                string tf1CondaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(context.Config.Sidecar.Tf1CondaExecutable);

                psi.Environment["RANDLA_CHECKPOINT_ROOT"] = checkpointRoot;
                psi.Environment["RANDLA_CHECKPOINT_AREA"] = checkpointArea;
                psi.Environment["RANDLA_BACKEND"] = context.Config.Sidecar.Backend;
                psi.Environment["RANDLA_TF1_CONDA_EXE"] = tf1CondaExecutable;
                psi.Environment["RANDLA_TF1_ENV_NAME"] = context.Config.Sidecar.Tf1EnvName;
                psi.Environment["RANDLA_MULTIBLOCK_PROFILE"] = context.Config.Sidecar.RandLaMultiblockProfile;
                psi.Environment["RANDLA_MULTIBLOCK_COVERAGE_TARGET"] = context.Config.Sidecar.RandLaMultiblockCoverageTarget.ToString(System.Globalization.CultureInfo.InvariantCulture);
                psi.Environment["RANDLA_MULTIBLOCK_MAX_BLOCKS"] = context.Config.Sidecar.RandLaMultiblockMaxBlocks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                psi.Environment["RANDLA_MULTIBLOCK_CENTER_VOXEL_SIZE"] = context.Config.Sidecar.RandLaMultiblockCenterVoxelSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
                psi.Environment["RANDLA_MULTIBLOCK_MIN_NEW_POINTS"] = context.Config.Sidecar.RandLaMultiblockMinNewPoints.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(context.Config.Sidecar.CheckpointSnapshot))
                {
                    psi.Environment["RANDLA_CHECKPOINT_SNAPSHOT"] = context.Config.Sidecar.CheckpointSnapshot!;
                }

                psi.Environment["RANDLA_LABEL_SPACE"] = context.Config.RandLa.LabelSpace;
                psi.Environment["RANDLA_MAX_POINTS_PER_PASS"] = context.Config.RandLa.MaxPointsPerPass.ToString(System.Globalization.CultureInfo.InvariantCulture);

                Process? proc = Process.Start(psi);
                if (proc != null)
                {
                    _ = Task.Run(() => DrainStream(proc.StandardOutput));
                    _ = Task.Run(() => DrainStream(proc.StandardError));
                }

                log.Info($"Started RandLA worker: {condaExecutable} {arguments}");
            }
            catch (Exception ex)
            {
                log.Info($"WARNING: Failed to start RandLA worker process: {ex.Message}");
            }

            if (PollUntilReady(healthUri, predictUri, context, pollInterval, pollTimeout, out RandLaWorkerHealth? launchedHealth))
            {
                context.SidecarAvailable = true;
                ApplyHealth(context, launchedHealth);
                log.Info("RandLA worker became reachable after launch/poll.");
                return;
            }

            WarnTierBOnly(context);
        }

        private static void DrainStream(StreamReader reader)
        {
            try
            {
                while (reader.ReadLine() != null)
                {
                }
            }
            catch
            {
                // The worker process owns its output; drained best-effort to avoid blocking.
            }
        }

        private static bool PollUntilReady(
            Uri healthUri,
            Uri predictUri,
            PipelineContext context,
            TimeSpan pollInterval,
            TimeSpan pollTimeout,
            out RandLaWorkerHealth? health)
        {
            health = null;
            DateTime deadline = DateTime.UtcNow.Add(pollTimeout);
            while (DateTime.UtcNow < deadline)
            {
                if (TryPollHealth(healthUri, TimeSpan.FromSeconds(2), out health) &&
                    WorkerHealthMatchesConfig(health, context, out _) &&
                    TryProbePredictRoute(predictUri, TimeSpan.FromSeconds(2), out _))
                {
                    return true;
                }

                TimeSpan remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    break;
                }

                Thread.Sleep(remaining < pollInterval ? remaining : pollInterval);
            }

            return false;
        }

        private static bool TryPollHealth(Uri healthUri, TimeSpan timeout, out RandLaWorkerHealth? health)
        {
            health = null;
            try
            {
                using var client = new HttpClient { Timeout = timeout };
                using HttpResponseMessage response = client.GetAsync(healthUri).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    return false;
                }

                string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                health = JsonSerializer.Deserialize<RandLaWorkerHealth>(
                    body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool WorkerHealthMatchesConfig(
            RandLaWorkerHealth? health,
            PipelineContext context,
            out string reason)
        {
            string expectedBackend = context.Config.Sidecar.Backend;
            string actualBackend = string.IsNullOrWhiteSpace(health?.Backend)
                ? "randla_worker"
                : health!.Backend!;
            if (!string.Equals(actualBackend, expectedBackend, StringComparison.OrdinalIgnoreCase))
            {
                reason = $"backend '{actualBackend}' does not match requested backend '{expectedBackend}'";
                return false;
            }

            string expectedArea = context.Config.Sidecar.CheckpointArea;
            string actualArea = health?.CheckpointArea ?? string.Empty;
            if (!RandLaRuntimeResolver.CheckpointAreasMatch(actualArea, expectedArea))
            {
                reason = $"checkpoint area '{actualArea}' does not match requested area '{expectedArea}'";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private static bool TryProbePredictRoute(Uri predictUri, TimeSpan timeout, out string status)
        {
            status = string.Empty;
            try
            {
                using var client = new HttpClient { Timeout = timeout };
                using var content = new StringContent("{}", Encoding.UTF8, "application/json");
                using HttpResponseMessage response = client.PostAsync(predictUri, content).GetAwaiter().GetResult();
                if (response.StatusCode == HttpStatusCode.NotFound ||
                    response.StatusCode == HttpStatusCode.MethodNotAllowed)
                {
                    status = $"{(int)response.StatusCode} {response.ReasonPhrase}";
                    return false;
                }

                status = $"{(int)response.StatusCode} {response.ReasonPhrase}";
                return true;
            }
            catch (Exception ex)
            {
                status = ex.Message;
                return false;
            }
        }

        private static void ApplyHealth(PipelineContext context, RandLaWorkerHealth? health)
        {
            if (health == null)
            {
                return;
            }

            context.ActiveCheckpointArea = health.CheckpointArea;
            context.ActiveCheckpointSnapshot = health.CheckpointSnapshot;
            context.SidecarBackend = string.IsNullOrWhiteSpace(health.Backend) ? "randla_worker" : health.Backend;
            if (!string.IsNullOrWhiteSpace(health.Detail))
            {
                context.Logger.Info($"RandLA worker detail: {health.Detail}");
            }

            context.Logger.Info($"RandLA worker checkpoint: {health.CheckpointArea}/{health.CheckpointSnapshot} ({health.CheckpointFormat})");
        }

        private static Uri BuildHealthUri(Uri predictEndpoint)
        {
            var builder = new UriBuilder(BuildLoopbackUri(predictEndpoint))
            {
                Path = "/health",
                Query = string.Empty
            };

            return builder.Uri;
        }

        private static Uri BuildLoopbackUri(Uri endpoint)
        {
            var builder = new UriBuilder(endpoint)
            {
                Host = endpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    ? "127.0.0.1"
                    : endpoint.Host
            };

            return builder.Uri;
        }

        private static string ResolveWorkerPath(string repoRoot, string path)
        {
            return Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(repoRoot, path));
        }

        private static string ResolveRepositoryRoot()
        {
            string current = AppContext.BaseDirectory;
            while (!string.IsNullOrWhiteSpace(current))
            {
                if (File.Exists(Path.Combine(current, "PointCloudPipeline.slnx")))
                {
                    return current;
                }

                string? parent = Directory.GetParent(current)?.FullName;
                if (string.IsNullOrWhiteSpace(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                current = parent;
            }

            return Directory.GetCurrentDirectory();
        }

        private static void WarnTierBOnly(PipelineContext context)
        {
            context.LearnedInferenceDegraded = true;
            context.LearnedInferenceDegradedReason = "RandLA worker unavailable - Tier-B only.";
            context.Logger.Info($"WARNING: {context.LearnedInferenceDegradedReason}");
        }
    }
}
