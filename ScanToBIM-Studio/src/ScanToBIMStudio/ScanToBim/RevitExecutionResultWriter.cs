using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitExecutionFailure
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = "$run";

        [JsonPropertyName("code")]
        public string Code { get; set; } = "execution_failed";

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;
    }

    public sealed class RevitExecutionResult
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = "1.0";

        [JsonPropertyName("artifact_type")]
        public string ArtifactType { get; set; } = "revit_execution_result";

        [JsonPropertyName("source_action_plan")]
        public string SourceActionPlan { get; set; } = string.Empty;

        [JsonPropertyName("execution_identity")]
        public string ExecutionIdentity { get; set; } = string.Empty;

        [JsonPropertyName("confirmed_by_user")]
        public bool ConfirmedByUser { get; set; }

        [JsonPropertyName("transaction_status")]
        public string TransactionStatus { get; set; } = "not_started";

        [JsonPropertyName("created_elements")]
        public List<CreatedRevitElement> CreatedElements { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("skipped_actions")]
        public List<string> SkippedActions { get; set; } = new List<string>();

        [JsonPropertyName("failed_actions")]
        public List<RevitExecutionFailure> FailedActions { get; set; } =
            new List<RevitExecutionFailure>();

        [JsonPropertyName("warnings")]
        public List<string> Warnings { get; set; } = new List<string>();
    }

    public static class RevitExecutionResultWriter
    {
        public static string Serialize(RevitExecutionResult result)
        {
            return JsonSerializer.Serialize(result, AiRevitActionPlan.JsonOptions);
        }

        public static string Write(string actionPlanPath, RevitExecutionResult result)
        {
            const string suffix = "_ai_revit_action_plan.json";
            string outputPath = actionPlanPath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                ? actionPlanPath.Substring(0, actionPlanPath.Length - suffix.Length) +
                  "_revit_execution_result.json"
                : Path.Combine(
                    Path.GetDirectoryName(actionPlanPath) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(actionPlanPath) +
                    "_revit_execution_result.json");
            File.WriteAllText(
                outputPath,
                Serialize(result));
            return outputPath;
        }
    }
}

