using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ScanToBIMStudio.Services
{
    public sealed class LocalServiceSupervisor
    {
        private readonly StudioHostSettings _settings;
        private readonly HttpClient _httpClient;
        private readonly List<Process> _ownedProcesses = new();

        public LocalServiceSupervisor(StudioHostSettings settings, HttpClient? httpClient = null)
        {
            _settings = settings;
            _httpClient = httpClient ?? new HttpClient();
        }

        public static Uri BuildHealthUri(string endpoint, string healthPath)
        {
            return new Uri(new Uri(endpoint.TrimEnd('/') + "/"), healthPath.TrimStart('/'));
        }

        public static ProcessStartInfo CreateHiddenProcessStartInfo(string fileName, string arguments)
        {
            return new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
        }

        public static void AppendBoundedLog(StringBuilder buffer, string? line, int maxCharacters)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            buffer.AppendLine(line);
            if (buffer.Length > maxCharacters)
            {
                buffer.Remove(0, buffer.Length - maxCharacters);
            }
        }

        public bool ShouldReuseCompatible(ServiceOwnershipCandidate candidate)
        {
            return candidate.IsHealthy && candidate.Endpoint.Equals(BuildEndpoint(candidate.Endpoint.ToString()));
        }

        public void RegisterOwnedProcess(Process process)
        {
            if (!_ownedProcesses.Contains(process))
            {
                _ownedProcesses.Add(process);
            }
        }

        public void StopOwnedProcesses()
        {
            foreach (Process process in _ownedProcesses.ToArray())
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                }
                catch
                {
                    // Best-effort shutdown.
                }
            }

            _ownedProcesses.Clear();
        }

        public Uri PipelineApiHealthUri =>
            BuildHealthUri(_settings.Services.PipelineApi.Endpoint, _settings.Services.PipelineApi.HealthPath);

        public Uri OllamaSidecarHealthUri =>
            BuildHealthUri(_settings.Services.OllamaRevitSidecar.Endpoint, _settings.Services.OllamaRevitSidecar.HealthPath);

        public async Task<LocalServiceInstance> ProbePipelineApiAsync(CancellationToken cancellationToken)
        {
            return await ProbeAsync(
                "pipeline_api",
                _settings.Services.PipelineApi,
                cancellationToken);
        }

        public async Task<LocalServiceInstance> ProbeOllamaSidecarAsync(CancellationToken cancellationToken)
        {
            return await ProbeAsync(
                "ollama_revit_sidecar",
                _settings.Services.OllamaRevitSidecar,
                cancellationToken);
        }

        public async Task<LocalServiceInstance> EnsurePipelineApiAsync(CancellationToken cancellationToken)
        {
            return await EnsureAsync(
                "pipeline_api",
                _settings.Services.PipelineApi,
                cancellationToken);
        }

        public async Task<LocalServiceInstance> EnsureOllamaSidecarAsync(CancellationToken cancellationToken)
        {
            return await EnsureAsync(
                "ollama_revit_sidecar",
                _settings.Services.OllamaRevitSidecar,
                cancellationToken);
        }

        private async Task<LocalServiceInstance> EnsureAsync(
            string serviceName,
            LocalServiceSettings service,
            CancellationToken cancellationToken)
        {
            LocalServiceInstance existing = await ProbeAsync(serviceName, service, cancellationToken);
            if (existing.State == StudioServiceState.Ready && service.ReuseExisting)
            {
                return existing;
            }

            if (!service.AutoStart || string.IsNullOrWhiteSpace(service.ExecutablePath))
            {
                return existing;
            }

            ProcessStartInfo startInfo = CreateHiddenProcessStartInfo(
                service.ExecutablePath,
                service.Arguments);
            if (!string.IsNullOrWhiteSpace(service.WorkingDirectory))
            {
                startInfo.WorkingDirectory = service.WorkingDirectory;
            }

            var logBuffer = new StringBuilder();
            Process process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, args) =>
                AppendBoundedLog(logBuffer, args.Data, service.MaxLogCharacters);
            process.ErrorDataReceived += (_, args) =>
                AppendBoundedLog(logBuffer, args.Data, service.MaxLogCharacters);

            try
            {
                if (!process.Start())
                {
                    return CreateServiceInstance(
                        serviceName,
                        service,
                        StudioServiceState.Failed,
                        StudioServiceOwnership.Studio,
                        "Configured process did not start.");
                }

                RegisterOwnedProcess(process);
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                process.Dispose();
                return CreateServiceInstance(
                    serviceName,
                    service,
                    StudioServiceState.Failed,
                    StudioServiceOwnership.Studio,
                    "Could not start service: " + ex.Message);
            }

            DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(service.StartupTimeoutSeconds);
            while (DateTimeOffset.UtcNow < deadline && !cancellationToken.IsCancellationRequested)
            {
                if (process.HasExited)
                {
                    return CreateServiceInstance(
                        serviceName,
                        service,
                        StudioServiceState.Failed,
                        StudioServiceOwnership.Studio,
                        $"Service process exited with code {process.ExitCode}. {logBuffer}");
                }

                LocalServiceInstance launched = await ProbeAsync(serviceName, service, cancellationToken);
                if (launched.State == StudioServiceState.Ready)
                {
                    launched.Ownership = StudioServiceOwnership.Studio;
                    launched.ProcessId = process.Id;
                    return launched;
                }

                await Task.Delay(500, cancellationToken);
            }

            return CreateServiceInstance(
                serviceName,
                service,
                StudioServiceState.Failed,
                StudioServiceOwnership.Studio,
                $"Service did not become ready within {service.StartupTimeoutSeconds} seconds. {logBuffer}");
        }

        private async Task<LocalServiceInstance> ProbeAsync(
            string serviceName,
            LocalServiceSettings service,
            CancellationToken cancellationToken)
        {
            Uri healthUri = BuildHealthUri(service.Endpoint, service.HealthPath);
            try
            {
                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(service.StartupTimeoutSeconds));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    timeout.Token);
                using HttpResponseMessage response = await _httpClient.GetAsync(healthUri, linked.Token);
                return CreateServiceInstance(
                    serviceName,
                    service,
                    response.IsSuccessStatusCode ? StudioServiceState.Ready : StudioServiceState.Failed,
                    StudioServiceOwnership.External,
                    response.IsSuccessStatusCode
                        ? "Service is ready."
                        : $"Health check returned {(int)response.StatusCode}.");
            }
            catch (OperationCanceledException)
            {
                return CreateServiceInstance(
                    serviceName,
                    service,
                    StudioServiceState.Failed,
                    StudioServiceOwnership.External,
                    "Health check timed out.");
            }
            catch (Exception ex)
            {
                return CreateServiceInstance(
                    serviceName,
                    service,
                    StudioServiceState.Degraded,
                    StudioServiceOwnership.External,
                    ex.Message);
            }
        }

        private static LocalServiceInstance CreateServiceInstance(
            string serviceName,
            LocalServiceSettings service,
            StudioServiceState state,
            StudioServiceOwnership ownership,
            string detail)
        {
            return new LocalServiceInstance
            {
                Service = serviceName,
                Endpoint = new Uri(service.Endpoint),
                State = state,
                Ownership = ownership,
                Detail = detail
            };
        }

        private Uri BuildEndpoint(string endpoint)
        {
            return new Uri(endpoint.TrimEnd('/') + "/");
        }
    }

    public sealed class ServiceOwnershipCandidate
    {
        public ServiceOwnershipCandidate(Uri endpoint, bool isHealthy, string? healthDetail = null)
        {
            Endpoint = endpoint;
            IsHealthy = isHealthy;
            HealthDetail = healthDetail;
        }

        public Uri Endpoint { get; }
        public bool IsHealthy { get; }
        public string? HealthDetail { get; }
    }
}
