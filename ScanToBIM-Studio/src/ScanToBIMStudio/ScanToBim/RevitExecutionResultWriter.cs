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

    public sealed class RevitFamilySizingResult
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("host_key")]
        public string? HostKey { get; set; }

        [JsonPropertyName("estimated_width_m")]
        public double? EstimatedWidthM { get; set; }

        [JsonPropertyName("estimated_height_m")]
        public double? EstimatedHeightM { get; set; }

        [JsonPropertyName("estimated_sill_m")]
        public double? EstimatedSillM { get; set; }

        [JsonPropertyName("selected_family")]
        public string? SelectedFamily { get; set; }

        [JsonPropertyName("selected_type")]
        public string? SelectedType { get; set; }

        [JsonPropertyName("selected_width_m")]
        public double? SelectedWidthM { get; set; }

        [JsonPropertyName("selected_height_m")]
        public double? SelectedHeightM { get; set; }

        [JsonPropertyName("rounded_width_m")]
        public double? RoundedWidthM { get; set; }

        [JsonPropertyName("rounded_height_m")]
        public double? RoundedHeightM { get; set; }

        [JsonPropertyName("actual_dimensions_m")]
        public List<double> ActualDimensionsM { get; set; } =
            new List<double>();

        [JsonPropertyName("realization")]
        public string? Realization { get; set; }

        [JsonPropertyName("generated_type_name")]
        public string? GeneratedTypeName { get; set; }

        [JsonPropertyName("match_score")]
        public double? MatchScore { get; set; }

        [JsonPropertyName("raw_opening_fallback_used")]
        public bool RawOpeningFallbackUsed { get; set; }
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

        [JsonPropertyName("room_id")]
        public string? RoomId { get; set; }

        [JsonPropertyName("shell_status")]
        public string? ShellStatus { get; set; }

        [JsonPropertyName("coordinate_status")]
        public string? CoordinateStatus { get; set; }

        [JsonPropertyName("transform_identity")]
        public string? TransformIdentity { get; set; }

        [JsonPropertyName("confirmed_by_user")]
        public bool ConfirmedByUser { get; set; }

        [JsonPropertyName("transaction_status")]
        public string TransactionStatus { get; set; } = "not_started";

        [JsonPropertyName("created_elements")]
        public List<CreatedRevitElement> CreatedElements { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("skipped_actions")]
        public List<string> SkippedActions { get; set; } = new List<string>();

        [JsonPropertyName("approved_actions")]
        public List<string> ApprovedActions { get; set; } = new List<string>();

        [JsonPropertyName("rejected_actions")]
        public List<string> RejectedActions { get; set; } = new List<string>();

        [JsonPropertyName("deferred_actions")]
        public List<string> DeferredActions { get; set; } = new List<string>();

        [JsonPropertyName("created_openings")]
        public List<CreatedRevitElement> CreatedOpenings { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("created_hosted_families")]
        public List<CreatedRevitElement> CreatedHostedFamilies { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("created_columns")]
        public List<CreatedRevitElement> CreatedColumns { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("created_beams")]
        public List<CreatedRevitElement> CreatedBeams { get; set; } =
            new List<CreatedRevitElement>();

        [JsonPropertyName("consolidations")]
        public List<ConsolidationRecord> Consolidations { get; set; } =
            new List<ConsolidationRecord>();

        [JsonPropertyName("family_sizing_decisions")]
        public List<RevitFamilySizingResult> FamilySizingDecisions { get; set; } =
            new List<RevitFamilySizingResult>();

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
            string outputPath = ResultPathFor(actionPlanPath);
            File.WriteAllText(
                outputPath,
                Serialize(result));
            return outputPath;
        }

        public static string ResultPathFor(string actionPlanPath)
        {
            string[] suffixes =
            {
                "_ai_revit_action_plan.json",
                "_normalized_room_shell_plan.json"
            };
            string? suffix = suffixes.FirstOrDefault(
                item => actionPlanPath.EndsWith(
                    item,
                    StringComparison.OrdinalIgnoreCase));
            string outputPath = suffix != null
                ? actionPlanPath.Substring(0, actionPlanPath.Length - suffix.Length) +
                  "_revit_execution_result.json"
                : Path.Combine(
                    Path.GetDirectoryName(actionPlanPath) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(actionPlanPath) +
                    "_revit_execution_result.json");
            return outputPath;
        }
    }
}

