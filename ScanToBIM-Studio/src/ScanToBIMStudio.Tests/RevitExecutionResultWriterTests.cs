using ScanToBIMStudio.ScanToBim;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitExecutionResultWriterTests
    {
        [Fact]
        public void Serialize_PreservesStructuredRollbackFailure()
        {
            var result = new RevitExecutionResult
            {
                SourceActionPlan = "office_1_ai_revit_action_plan.json",
                ExecutionIdentity = "abc123",
                ConfirmedByUser = true,
                TransactionStatus = "rolled_back",
                FailedActions =
                {
                    new RevitExecutionFailure
                    {
                        ActionId = "action_0003",
                        Code = "comments_read_only",
                        Reason = "Built-in Comments parameter is read-only."
                    }
                }
            };

            using JsonDocument document = JsonDocument.Parse(
                RevitExecutionResultWriter.Serialize(result));
            JsonElement root = document.RootElement;
            JsonElement failure = root
                .GetProperty("failed_actions")
                .EnumerateArray()
                .Single();

            Assert.Equal("rolled_back", root.GetProperty("transaction_status").GetString());
            Assert.Equal("action_0003", failure.GetProperty("action_id").GetString());
            Assert.Equal("comments_read_only", failure.GetProperty("code").GetString());
            Assert.Contains("read-only", failure.GetProperty("reason").GetString());
        }

        [Fact]
        public void Write_UsesExecutionResultSuffix()
        {
            string directory = Path.Combine(
                Path.GetTempPath(),
                "scan-to-bim-result-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string planPath = Path.Combine(
                directory,
                "office_1_ai_revit_action_plan.json");
            try
            {
                string outputPath = RevitExecutionResultWriter.Write(
                    planPath,
                    new RevitExecutionResult());

                Assert.EndsWith(
                    "office_1_revit_execution_result.json",
                    outputPath);
                Assert.True(File.Exists(outputPath));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}

