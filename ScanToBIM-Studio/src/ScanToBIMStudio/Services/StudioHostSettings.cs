using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ScanToBIMStudio.Services
{
    public sealed class StudioHostSettings
    {
        public StudioUiSettings StudioUi { get; set; } = new StudioUiSettings();
        public StudioServiceSettings Services { get; set; } = new StudioServiceSettings();
        public StudioJobsSettings Jobs { get; set; } = new StudioJobsSettings();
        public StudioRevitContentSettings RevitContent { get; set; } = new StudioRevitContentSettings();

        public static StudioHostSettings Load(string? settingsPath = null)
        {
            string resolvedPath = string.IsNullOrWhiteSpace(settingsPath)
                ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StudioHostSettings.json")
                : Path.GetFullPath(settingsPath);

            StudioHostSettings settings = File.Exists(resolvedPath)
                ? JsonSerializer.Deserialize<StudioHostSettings>(
                    File.ReadAllText(resolvedPath),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new StudioHostSettings()
                : new StudioHostSettings();

            settings.ApplyEnvironmentOverrides();
            settings.Normalize();
            return settings;
        }

        private void ApplyEnvironmentOverrides()
        {
            string? developerUrl = Environment.GetEnvironmentVariable("SCAN_TO_BIM_STUDIO_DEV_SERVER");
            if (!string.IsNullOrWhiteSpace(developerUrl))
            {
                StudioUi.AllowDeveloperServer = true;
                StudioUi.Mode = "Developer";
                StudioUi.DeveloperServerUrl = developerUrl;
            }

            string? apiEndpoint = Environment.GetEnvironmentVariable("SCAN_TO_BIM_PIPELINE_API");
            if (!string.IsNullOrWhiteSpace(apiEndpoint))
            {
                Services.PipelineApi.Endpoint = apiEndpoint;
            }

            string? sidecarEndpoint = Environment.GetEnvironmentVariable("SCAN_TO_BIM_OLLAMA_REVIT_SIDECAR");
            if (!string.IsNullOrWhiteSpace(sidecarEndpoint))
            {
                Services.OllamaRevitSidecar.Endpoint = sidecarEndpoint;
            }

            string? jobsRoot = Environment.GetEnvironmentVariable("SCAN_TO_BIM_JOBS_ROOT");
            if (!string.IsNullOrWhiteSpace(jobsRoot))
            {
                Jobs.RootDirectory = jobsRoot;
            }

            string? familyRoots = Environment.GetEnvironmentVariable("SCAN_TO_BIM_REVIT_FAMILY_ROOTS");
            if (!string.IsNullOrWhiteSpace(familyRoots))
            {
                RevitContent.FamilySearchRoots = SplitPathList(familyRoots)
                    .Concat(RevitContent.FamilySearchRoots)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }

        private void Normalize()
        {
            StudioUi.Mode = string.IsNullOrWhiteSpace(StudioUi.Mode) ? "Packaged" : StudioUi.Mode.Trim();
            StudioUi.VirtualHostName = string.IsNullOrWhiteSpace(StudioUi.VirtualHostName)
                ? "scan-to-bim-studio.local"
                : StudioUi.VirtualHostName.Trim();
            StudioUi.PackagedDirectory = string.IsNullOrWhiteSpace(StudioUi.PackagedDirectory)
                ? "StudioUi"
                : StudioUi.PackagedDirectory.Trim();
            StudioUi.EntryPath = string.IsNullOrWhiteSpace(StudioUi.EntryPath)
                ? "index.html"
                : StudioUi.EntryPath.TrimStart('/', '\\');
            StudioUi.DeveloperServerUrl = string.IsNullOrWhiteSpace(StudioUi.DeveloperServerUrl)
                ? "http://localhost:5173"
                : StudioUi.DeveloperServerUrl.Trim();

            Services.PipelineApi.Normalize(
                "http://localhost:5055",
                "/health/ready",
                30);
            Services.OllamaRevitSidecar.Normalize(
                "http://127.0.0.1:8765",
                "/health",
                30);
            RevitContent.Normalize();
        }

        private static IEnumerable<string> SplitPathList(string value)
        {
            return value
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item));
        }
    }

    public sealed class StudioUiSettings
    {
        public string Mode { get; set; } = "Packaged";
        public string VirtualHostName { get; set; } = "scan-to-bim-studio.local";
        public string PackagedDirectory { get; set; } = "StudioUi";
        public string EntryPath { get; set; } = "index.html";
        public bool AllowDeveloperServer { get; set; }
        public string DeveloperServerUrl { get; set; } = "http://localhost:5173";

        public bool UseDeveloperServer =>
            AllowDeveloperServer && string.Equals(Mode, "Developer", StringComparison.OrdinalIgnoreCase);
    }

    public sealed class StudioServiceSettings
    {
        public LocalServiceSettings PipelineApi { get; set; } = new LocalServiceSettings
        {
            Endpoint = "http://localhost:5055",
            HealthPath = "/health/ready"
        };

        public LocalServiceSettings OllamaRevitSidecar { get; set; } = new LocalServiceSettings
        {
            Endpoint = "http://127.0.0.1:8765",
            HealthPath = "/health",
            Model = "qwen3:8b",
            AutoStart = true,
            ExecutablePath = "python",
            Arguments = "-m uvicorn ml.ollama_revit_sidecar:app --host 127.0.0.1 --port 8765"
        };
    }

    public sealed class LocalServiceSettings
    {
        public string Endpoint { get; set; } = string.Empty;
        public string HealthPath { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int StartupTimeoutSeconds { get; set; } = 30;
        public bool ReuseExisting { get; set; } = true;
        public bool AutoStart { get; set; }
        public string ExecutablePath { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
        public string WorkingDirectory { get; set; } = string.Empty;
        public int MaxLogCharacters { get; set; } = 8000;

        public void Normalize(string endpoint, string healthPath, int timeoutSeconds)
        {
            Endpoint = string.IsNullOrWhiteSpace(Endpoint) ? endpoint : Endpoint.Trim();
            HealthPath = string.IsNullOrWhiteSpace(HealthPath) ? healthPath : HealthPath.Trim();
            StartupTimeoutSeconds = StartupTimeoutSeconds <= 0 ? timeoutSeconds : StartupTimeoutSeconds;
            MaxLogCharacters = MaxLogCharacters <= 0 ? 8000 : MaxLogCharacters;
        }
    }

    public sealed class StudioJobsSettings
    {
        public string RootDirectory { get; set; } = string.Empty;
    }

    public sealed class StudioRevitContentSettings
    {
        public List<string> FamilySearchRoots { get; set; } = new List<string>();

        public void Normalize()
        {
            FamilySearchRoots = FamilySearchRoots
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path =>
                {
                    try
                    {
                        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim()));
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
