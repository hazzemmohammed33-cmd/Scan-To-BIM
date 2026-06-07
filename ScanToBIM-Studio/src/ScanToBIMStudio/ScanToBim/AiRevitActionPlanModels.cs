using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class AiRevitActionPlan
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = string.Empty;

        [JsonPropertyName("artifact_type")]
        public string ArtifactType { get; set; } = string.Empty;

        [JsonPropertyName("message_to_user")]
        public string MessageToUser { get; set; } = string.Empty;

        [JsonPropertyName("needs_user_confirmation")]
        public bool NeedsUserConfirmation { get; set; }

        [JsonPropertyName("coordinate_status")]
        public CoordinateStatus CoordinateStatus { get; set; } = new CoordinateStatus();

        [JsonPropertyName("actions")]
        public List<AiRevitAction> Actions { get; set; } = new List<AiRevitAction>();

        public static AiRevitActionPlan Load(string path)
        {
            string json = File.ReadAllText(path);
            AiRevitActionPlan? plan = JsonSerializer.Deserialize<AiRevitActionPlan>(
                json,
                JsonOptions);
            return plan ?? throw new InvalidDataException("Action plan JSON was empty.");
        }

        public void Save(string path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }

        internal static JsonSerializerOptions JsonOptions { get; } =
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                WriteIndented = true
            };
    }

    public sealed class AiRevitAction
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = string.Empty;

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;

        [JsonPropertyName("parameters")]
        public AiRevitParameters Parameters { get; set; } = new AiRevitParameters();
    }

    public sealed class AiRevitParameters
    {
        [JsonPropertyName("candidate_id")]
        public string? CandidateId { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("rule_status")]
        public string? RuleStatus { get; set; }

        [JsonPropertyName("revit")]
        public RevitTarget Revit { get; set; } = new RevitTarget();

        [JsonPropertyName("geometry_for_revit")]
        public RevitGeometry Geometry { get; set; } = new RevitGeometry();

        [JsonPropertyName("projection")]
        public ProjectionPolicy Projection { get; set; } = new ProjectionPolicy();

        [JsonPropertyName("inference")]
        public InferenceStatus Inference { get; set; } = new InferenceStatus();

        [JsonPropertyName("coordinate_status")]
        public CoordinateStatus CoordinateStatus { get; set; } = new CoordinateStatus();
    }

    public sealed class RevitTarget
    {
        [JsonPropertyName("target_category")]
        public string? TargetCategory { get; set; }

        [JsonPropertyName("target_type")]
        public string? TargetType { get; set; }

        [JsonPropertyName("level")]
        public string? Level { get; set; }

        [JsonPropertyName("base_offset_m")]
        public double BaseOffsetM { get; set; }
    }

    public sealed class RevitGeometry
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }

        [JsonPropertyName("centerline")]
        public List<List<double>> Centerline { get; set; } = new List<List<double>>();

        [JsonPropertyName("profile_bounds")]
        public ProfileBounds? ProfileBounds { get; set; }

        [JsonPropertyName("elevation_m")]
        public double? ElevationM { get; set; }

        [JsonPropertyName("height_m")]
        public double? HeightM { get; set; }

        [JsonPropertyName("thickness_m")]
        public double? ThicknessM { get; set; }
    }

    public sealed class ProfileBounds
    {
        [JsonPropertyName("min")]
        public List<double> Min { get; set; } = new List<double>();

        [JsonPropertyName("max")]
        public List<double> Max { get; set; } = new List<double>();
    }

    public sealed class ProjectionPolicy
    {
        [JsonPropertyName("mode")]
        public string? Mode { get; set; }
    }

    public sealed class InferenceStatus
    {
        [JsonPropertyName("has_inferred_geometry")]
        public bool HasInferredGeometry { get; set; }

        [JsonPropertyName("inferred_geometry_allowed")]
        public bool InferredGeometryAllowed { get; set; }
    }

    public sealed class CoordinateStatus
    {
        [JsonPropertyName("source")]
        public string? Source { get; set; }

        [JsonPropertyName("allow_local_placement_for_demo")]
        public bool AllowLocalPlacementForDemo { get; set; }
    }
}

