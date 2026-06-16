using ScanToBIMStudio.Services;
using System.IO;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class ContinuityQueueResolverServiceTests
    {
        [Fact]
        public void DefaultResolvedPath_ReplacesQueueSuffix()
        {
            string path = Path.Combine(
                "C:\\work",
                "project_continuity_draw_queue.json");

            string resolved =
                ContinuityQueueResolverService.DefaultResolvedPath(path);

            Assert.Equal(
                Path.Combine("C:\\work", "project_continuity_resolved_plan.json"),
                resolved);
        }

        [Fact]
        public void FindRepositoryRoot_FindsElementContinuityScript()
        {
            string root = Path.Combine(
                Path.GetTempPath(),
                "ScanToBIMStudioTests",
                Path.GetRandomFileName());
            string nested = Path.Combine(root, ".tmp", "queues");
            Directory.CreateDirectory(Path.Combine(root, "execution"));
            Directory.CreateDirectory(nested);
            File.WriteAllText(
                Path.Combine(root, "execution", "element_continuity.py"),
                string.Empty);
            try
            {
                Assert.Equal(
                    root,
                    ContinuityQueueResolverService.FindRepositoryRoot(nested));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
