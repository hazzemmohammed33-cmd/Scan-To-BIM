using System;
using System.IO;
using ScanToBIMStudio.Services;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class StudioUiLocatorTests
    {
        [Fact]
        public void ResolveUiSource_PrefersPackagedUiNextToAddinAssembly()
        {
            string assemblyDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "addin");
            string packagedDir = Path.Combine(assemblyDir, "StudioUi");
            Directory.CreateDirectory(packagedDir);
            File.WriteAllText(Path.Combine(packagedDir, "index.html"), "<html />");

            var settings = new StudioHostSettings();
            settings.StudioUi.Mode = "Packaged";
            settings.StudioUi.AllowDeveloperServer = false;

            var locator = new StudioUiLocator(settings, assemblyDir, Path.Combine(Path.GetTempPath(), "unused"));

            UiSourceResolution resolution = locator.ResolveUiSource();

            Assert.Equal("packaged", resolution.SourceMode);
            Assert.Equal(Path.Combine(packagedDir, "index.html"), resolution.SelectedPath);
            Assert.Equal(packagedDir, resolution.PackagedRootPath);
            Assert.Equal("https://scan-to-bim-studio.local/index.html?desktop=1#/workspace", resolution.SourceUri.ToString());
            Assert.Contains(Path.Combine(packagedDir, "index.html"), resolution.CheckedPaths);
        }

        [Fact]
        public void ResolveUiSource_FallsBackToLocalAppDataPackagedUi()
        {
            string assemblyDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "addin");
            string localAppData = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "LocalAppData", "ScanToBIMStudio");
            string packagedDir = Path.Combine(localAppData, "StudioUi");
            Directory.CreateDirectory(packagedDir);
            File.WriteAllText(Path.Combine(packagedDir, "index.html"), "<html />");

            var settings = new StudioHostSettings();
            settings.StudioUi.Mode = "Packaged";
            settings.StudioUi.AllowDeveloperServer = false;

            var locator = new StudioUiLocator(settings, assemblyDir, localAppData);

            UiSourceResolution resolution = locator.ResolveUiSource();

            Assert.Equal("packaged", resolution.SourceMode);
            Assert.Equal(Path.Combine(packagedDir, "index.html"), resolution.SelectedPath);
            Assert.Equal(packagedDir, resolution.PackagedRootPath);
            Assert.Equal("https://scan-to-bim-studio.local/index.html?desktop=1#/workspace", resolution.SourceUri.ToString());
            Assert.Equal(2, resolution.CheckedPaths.Count);
        }

        [Fact]
        public void ResolveUiSource_ThrowsClearErrorWhenPackagedUiMissing()
        {
            string assemblyDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "addin");
            string localAppData = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "LocalAppData", "ScanToBIMStudio");

            var settings = new StudioHostSettings();
            settings.StudioUi.Mode = "Packaged";
            settings.StudioUi.AllowDeveloperServer = false;

            var locator = new StudioUiLocator(settings, assemblyDir, localAppData);

            FileNotFoundException ex = Assert.Throws<FileNotFoundException>(() => locator.ResolveUiSource());

            Assert.Contains(Path.Combine(assemblyDir, "StudioUi", "index.html"), ex.Message);
            Assert.Contains(Path.Combine(localAppData, "StudioUi", "index.html"), ex.Message);
        }
    }
}
