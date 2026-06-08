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

        [Fact]
        public void Serialize_PreservesTopologyOutcomeCollections()
        {
            var result = new RevitExecutionResult
            {
                RoomId = "office_1",
                ShellStatus = "closed_host_ready",
                ApprovedActions = { "wall_west", "opening_door" },
                RejectedActions = { "opening_window" },
                DeferredActions = { "family_door" },
                CoordinateStatus = "configured",
                TransformIdentity = new string('c', 64),
                CreatedOpenings =
                {
                    new CreatedRevitElement { ActionId = "opening_door" }
                },
                CreatedHostedFamilies =
                {
                    new CreatedRevitElement { ActionId = "family_window" }
                },
                CreatedColumns =
                {
                    new CreatedRevitElement
                    {
                        ActionId = "column_01",
                        CanonicalActionId = "column_01",
                        SupersededActionIds = { "column_legacy" }
                    }
                },
                CreatedBeams =
                {
                    new CreatedRevitElement { ActionId = "beam_01" }
                },
                Consolidations =
                {
                    new ConsolidationRecord
                    {
                        CanonicalActionId = "column_01",
                        SourceActionIds = { "column_01", "column_legacy" },
                        SupersededActionIds = { "column_legacy" },
                        MergedSourceIds = { "segment_a", "segment_b" },
                        Rule = "column_overlap",
                        EffectiveOverlapToleranceM = 0.02
                    }
                },
                FamilySizingDecisions =
                {
                    new RevitFamilySizingResult
                    {
                        ActionId = "family_window",
                        SourceIds = { "window_1", "window_2" },
                        HostKey = "wall:east",
                        EstimatedWidthM = 1.2,
                        EstimatedHeightM = 1.5,
                        SelectedFamily = "M_Window-Casement-Double",
                        SelectedType = "1200 x 1500mm",
                        SelectedWidthM = 1.2,
                        SelectedHeightM = 1.5,
                        RoundedWidthM = 1.2,
                        RoundedHeightM = 1.5,
                        ActualDimensionsM = { 1.2, 1.5 },
                        Realization = "reuse_generated",
                        GeneratedTypeName =
                            "ScanToBIM_Window_1200x1500mm",
                        MatchScore = 0,
                        RawOpeningFallbackUsed = false
                    }
                }
            };

            using JsonDocument document = JsonDocument.Parse(
                RevitExecutionResultWriter.Serialize(result));
            JsonElement root = document.RootElement;

            Assert.Equal("office_1", root.GetProperty("room_id").GetString());
            Assert.Equal(
                "closed_host_ready",
                root.GetProperty("shell_status").GetString());
            Assert.Single(root.GetProperty("created_openings").EnumerateArray());
            Assert.Single(
                root.GetProperty("created_hosted_families").EnumerateArray());
            JsonElement sizing = root
                .GetProperty("family_sizing_decisions")
                .EnumerateArray()
                .Single();
            Assert.Equal(
                "1200 x 1500mm",
                sizing.GetProperty("selected_type").GetString());
            Assert.False(
                sizing.GetProperty("raw_opening_fallback_used").GetBoolean());
            Assert.Equal(2, root.GetProperty("approved_actions").GetArrayLength());
            Assert.Single(root.GetProperty("rejected_actions").EnumerateArray());
            Assert.Single(root.GetProperty("deferred_actions").EnumerateArray());
            Assert.Single(root.GetProperty("created_columns").EnumerateArray());
            Assert.Single(root.GetProperty("created_beams").EnumerateArray());
            Assert.Single(root.GetProperty("consolidations").EnumerateArray());
            Assert.Equal(
                "configured",
                root.GetProperty("coordinate_status").GetString());
            Assert.Equal(
                "reuse_generated",
                sizing.GetProperty("realization").GetString());
        }
    }
}

