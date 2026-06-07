using ScanToBIMStudio.ScanToBim;
using System.IO;
using System.Text;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class ActionPlanExecutionIdentityTests
    {
        [Fact]
        public void ComputeBytes_IsStableAndByteSensitive()
        {
            byte[] first = Encoding.UTF8.GetBytes("{\"a\":1}");
            byte[] same = Encoding.UTF8.GetBytes("{\"a\":1}");
            byte[] changed = Encoding.UTF8.GetBytes("{\"a\":2}");

            string firstIdentity = ActionPlanExecutionIdentity.ComputeBytes(first);

            Assert.Equal(firstIdentity, ActionPlanExecutionIdentity.ComputeBytes(same));
            Assert.NotEqual(
                firstIdentity,
                ActionPlanExecutionIdentity.ComputeBytes(changed));
            Assert.Equal(64, firstIdentity.Length);
            Assert.Equal(firstIdentity.ToLowerInvariant(), firstIdentity);
        }

        [Fact]
        public void ComputeFile_IsPathIndependentAndDetectsChangesAfterLoad()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "scan-to-bim-identity-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string original = Path.Combine(directory, "original.json");
            string copy = Path.Combine(directory, "copy.json");
            try
            {
                File.WriteAllText(original, "{\"a\":1}", Encoding.UTF8);
                File.Copy(original, copy);

                string loadedIdentity = ActionPlanExecutionIdentity.ComputeFile(original);

                Assert.Equal(
                    loadedIdentity,
                    ActionPlanExecutionIdentity.ComputeFile(copy));

                File.WriteAllText(original, "{\"a\":2}", Encoding.UTF8);

                Assert.NotEqual(
                    loadedIdentity,
                    ActionPlanExecutionIdentity.ComputeFile(original));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}

