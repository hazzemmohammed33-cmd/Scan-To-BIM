using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;

namespace ScanToBIMStudio.Services
{
    public sealed class StudioUiLocator
    {
        private readonly StudioHostSettings _settings;
        private readonly string _assemblyDirectory;
        private readonly string _localAppDataDirectory;

        public StudioUiLocator(
            StudioHostSettings settings,
            string? assemblyDirectory = null,
            string? localAppDataDirectory = null)
        {
            _settings = settings;
            _assemblyDirectory = assemblyDirectory
                ?? Path.GetDirectoryName(typeof(StudioUiLocator).Assembly.Location)
                ?? throw new InvalidOperationException("Unable to resolve the add-in assembly directory.");
            _localAppDataDirectory = localAppDataDirectory
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ScanToBIMStudio");
        }

        public string VirtualHostName => _settings.StudioUi.VirtualHostName;

        public UiSourceResolution ResolveUiSource()
        {
            if (ShouldUseDeveloperServer())
            {
                return UiSourceResolution.ForDeveloperServer(_settings.StudioUi.DeveloperServerUrl);
            }

            string[] checkedPaths = GetPackagedIndexCandidates().ToArray();
            foreach (string indexPath in checkedPaths)
            {
                if (File.Exists(indexPath))
                {
                    return UiSourceResolution.ForPackaged(indexPath, checkedPaths);
                }
            }

            throw new FileNotFoundException(
                "Packaged Studio UI was not found. Checked paths: " + string.Join(" | ", checkedPaths),
                checkedPaths.FirstOrDefault() ?? string.Empty);
        }

        public bool ShouldUseDeveloperServer()
        {
            if (!_settings.StudioUi.AllowDeveloperServer)
            {
                return false;
            }

            if (string.Equals(_settings.StudioUi.Mode, "Developer", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.Equals(_settings.StudioUi.Mode, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return ProbeDeveloperServer();
        }

        public IEnumerable<string> GetPackagedIndexCandidates()
        {
            yield return Path.Combine(_assemblyDirectory, _settings.StudioUi.PackagedDirectory, _settings.StudioUi.EntryPath);
            yield return Path.Combine(_localAppDataDirectory, "StudioUi", _settings.StudioUi.EntryPath);
        }

        public string GetPackagedRootFromIndex(string indexPath)
        {
            string? packagedRoot = Path.GetDirectoryName(indexPath);
            if (!string.IsNullOrWhiteSpace(packagedRoot))
            {
                return packagedRoot;
            }

            throw new FileNotFoundException("Unable to resolve packaged Studio UI root.", indexPath);
        }

        private bool ProbeDeveloperServer()
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(800) };
                HttpResponseMessage response = client
                    .GetAsync(_settings.StudioUi.DeveloperServerUrl, HttpCompletionOption.ResponseHeadersRead)
                    .GetAwaiter()
                    .GetResult();
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }
    }

        public sealed class UiSourceResolution
    {
        private UiSourceResolution(
            string sourceMode,
            Uri sourceUri,
            string selectedPath,
            string packagedRootPath,
            IReadOnlyList<string> checkedPaths)
        {
            SourceMode = sourceMode;
            SourceUri = sourceUri;
            SelectedPath = selectedPath;
            PackagedRootPath = packagedRootPath;
            CheckedPaths = checkedPaths;
        }

        public string SourceMode { get; }
        public Uri SourceUri { get; }
        public string SelectedPath { get; }
        public string PackagedRootPath { get; }
        public IReadOnlyList<string> CheckedPaths { get; }

        public static UiSourceResolution ForDeveloperServer(string developerServerUrl)
        {
            return new UiSourceResolution(
                "dev_server",
                new Uri(developerServerUrl),
                developerServerUrl,
                string.Empty,
                Array.Empty<string>());
        }

        public static UiSourceResolution ForPackaged(string indexPath, IReadOnlyList<string> checkedPaths)
        {
            string root = Path.GetDirectoryName(indexPath)
                ?? throw new FileNotFoundException("Unable to resolve packaged Studio UI root.", indexPath);
            return new UiSourceResolution(
                "packaged",
                new Uri($"https://scan-to-bim-studio.local/{Path.GetFileName(indexPath)}?desktop=1#/workspace"),
                indexPath,
                root,
                checkedPaths);
        }
    }
}
