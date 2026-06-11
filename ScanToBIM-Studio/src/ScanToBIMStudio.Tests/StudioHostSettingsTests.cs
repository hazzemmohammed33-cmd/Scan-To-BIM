using System;
using System.IO;
using ScanToBIMStudio.Services;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class StudioHostSettingsTests
    {
        [Fact]
        public void Load_ReadsPackagedDefaultsFromJson()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(
                    path,
                    @"{
  ""StudioUi"": {
    ""Mode"": ""Packaged"",
    ""VirtualHostName"": ""scan-to-bim-studio.test"",
    ""PackagedDirectory"": ""StudioUi"",
    ""EntryPath"": ""index.html"",
    ""AllowDeveloperServer"": false
  },
  ""Services"": {
    ""PipelineApi"": {
      ""Endpoint"": ""http://127.0.0.1:5300"",
      ""HealthPath"": ""/health/ready"",
      ""StartupTimeoutSeconds"": 12,
      ""ReuseExisting"": true
    }
  }
}");

                StudioHostSettings settings = StudioHostSettings.Load(path);

                Assert.Equal("Packaged", settings.StudioUi.Mode);
                Assert.Equal("scan-to-bim-studio.test", settings.StudioUi.VirtualHostName);
                Assert.False(settings.StudioUi.UseDeveloperServer);
                Assert.Equal("http://127.0.0.1:5300", settings.Services.PipelineApi.Endpoint);
                Assert.Equal(12, settings.Services.PipelineApi.StartupTimeoutSeconds);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void Load_EnvironmentOverridesTakePrecedence()
        {
            string path = Path.GetTempFileName();
            string? previousDev = Environment.GetEnvironmentVariable("SCAN_TO_BIM_STUDIO_DEV_SERVER");
            string? previousApi = Environment.GetEnvironmentVariable("SCAN_TO_BIM_PIPELINE_API");
            string? previousSidecar = Environment.GetEnvironmentVariable("SCAN_TO_BIM_OLLAMA_REVIT_SIDECAR");
            try
            {
                File.WriteAllText(path, "{}");
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_STUDIO_DEV_SERVER", "http://localhost:5174");
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_PIPELINE_API", "http://127.0.0.1:5400");
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_OLLAMA_REVIT_SIDECAR", "http://127.0.0.1:8766");

                StudioHostSettings settings = StudioHostSettings.Load(path);

                Assert.True(settings.StudioUi.UseDeveloperServer);
                Assert.Equal("Developer", settings.StudioUi.Mode);
                Assert.Equal("http://localhost:5174", settings.StudioUi.DeveloperServerUrl);
                Assert.Equal("http://127.0.0.1:5400", settings.Services.PipelineApi.Endpoint);
                Assert.Equal("http://127.0.0.1:8766", settings.Services.OllamaRevitSidecar.Endpoint);
            }
            finally
            {
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_STUDIO_DEV_SERVER", previousDev);
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_PIPELINE_API", previousApi);
                Environment.SetEnvironmentVariable("SCAN_TO_BIM_OLLAMA_REVIT_SIDECAR", previousSidecar);
                File.Delete(path);
            }
        }

        [Fact]
        public void Load_MissingFileUsesSafeLocalDefaults()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.json");

            StudioHostSettings settings = StudioHostSettings.Load(path);

            Assert.Equal("Packaged", settings.StudioUi.Mode);
            Assert.Equal("scan-to-bim-studio.local", settings.StudioUi.VirtualHostName);
            Assert.False(settings.StudioUi.UseDeveloperServer);
            Assert.Equal("http://localhost:5055", settings.Services.PipelineApi.Endpoint);
            Assert.Equal("/health/ready", settings.Services.PipelineApi.HealthPath);
        }
    }
}
