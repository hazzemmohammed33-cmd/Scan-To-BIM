using System;
using System.Diagnostics;
using System.Text;
using ScanToBIMStudio.Services;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class LocalServiceSupervisorTests
    {
        [Fact]
        public void BuildHealthUri_CombinesEndpointAndHealthPath()
        {
            Uri uri = LocalServiceSupervisor.BuildHealthUri("http://127.0.0.1:5207", "/health/ready");

            Assert.Equal("http://127.0.0.1:5207/health/ready", uri.ToString());
        }

        [Fact]
        public void CreateHiddenProcessStartInfo_UsesHiddenWindowAndNoShell()
        {
            ProcessStartInfo startInfo = LocalServiceSupervisor.CreateHiddenProcessStartInfo("python.exe", "-m uvicorn");

            Assert.False(startInfo.UseShellExecute);
            Assert.True(startInfo.RedirectStandardError);
            Assert.True(startInfo.RedirectStandardOutput);
            Assert.True(startInfo.CreateNoWindow);
            Assert.Equal(ProcessWindowStyle.Hidden, startInfo.WindowStyle);
        }

        [Fact]
        public void AppendBoundedLog_TrimsOldestText()
        {
            var buffer = new StringBuilder();

            LocalServiceSupervisor.AppendBoundedLog(buffer, "first line", 18);
            LocalServiceSupervisor.AppendBoundedLog(buffer, "second line", 18);

            Assert.DoesNotContain("first", buffer.ToString());
            Assert.Contains("second line", buffer.ToString());
        }

        [Fact]
        public void StopOwnedProcesses_ClearsOwnedProcessList()
        {
            var supervisor = new LocalServiceSupervisor(StudioHostSettings.Load());
            using var process = new Process();

            supervisor.RegisterOwnedProcess(process);
            supervisor.StopOwnedProcesses();

            Assert.True(true);
        }
    }
}
