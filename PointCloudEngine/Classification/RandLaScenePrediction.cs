using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace PointCloudEngine.Classification
{
    public sealed class SceneInteropBundle
    {
        public required string SceneDirectory { get; init; }
        public required string SceneXyzPath { get; init; }
        public required string SceneMetadataPath { get; init; }
        public string? SceneRgbPath { get; init; }
        public int PointCount { get; init; }
        public bool RgbAvailable { get; init; }
        public bool GeometryOnly { get; init; }
        public string InteropContractVersion { get; init; } = "1.1.0";
    }

    public sealed class RandLaSceneRequest
    {
        [JsonPropertyName("scene_dir")]
        public required string SceneDir { get; init; }

        [JsonPropertyName("scene_xyz_path")]
        public required string SceneXyzPath { get; init; }

        [JsonPropertyName("scene_metadata_path")]
        public required string SceneMetadataPath { get; init; }

        [JsonPropertyName("scene_rgb_path")]
        public string? SceneRgbPath { get; init; }

        [JsonPropertyName("label_space")]
        public string? LabelSpace { get; init; }

        [JsonPropertyName("max_points_per_pass")]
        public int? MaxPointsPerPass { get; init; }

        [JsonPropertyName("checkpoint_area")]
        public string? CheckpointArea { get; init; }
    }

    public sealed class RandLaPointPrediction
    {
        [JsonPropertyName("point_index")]
        public int PointIndex { get; init; }

        [JsonPropertyName("class_id")]
        public int ClassId { get; init; }

        [JsonPropertyName("confidence")]
        public float Confidence { get; init; }
    }

    public sealed class RandLaScenePrediction
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; init; } = "1.1.0";

        [JsonPropertyName("label_space")]
        public string LabelSpace { get; init; } = string.Empty;

        [JsonPropertyName("point_count")]
        public int PointCount { get; init; }

        [JsonPropertyName("checkpoint_area")]
        public string CheckpointArea { get; init; } = string.Empty;

        [JsonPropertyName("checkpoint_snapshot")]
        public string CheckpointSnapshot { get; init; } = string.Empty;

        [JsonPropertyName("chunked_internally")]
        public bool ChunkedInternally { get; init; }

        [JsonPropertyName("predictions")]
        public IReadOnlyList<RandLaPointPrediction> Predictions { get; init; } = new List<RandLaPointPrediction>();
    }

    public sealed class RandLaWorkerHealth
    {
        [JsonPropertyName("status")]
        public string Status { get; init; } = string.Empty;

        [JsonPropertyName("checkpoint_area")]
        public string CheckpointArea { get; init; } = string.Empty;

        [JsonPropertyName("checkpoint_snapshot")]
        public string CheckpointSnapshot { get; init; } = string.Empty;

        [JsonPropertyName("checkpoint_format")]
        public string CheckpointFormat { get; init; } = string.Empty;

        [JsonPropertyName("rgb_supported")]
        public bool RgbSupported { get; init; }

        [JsonPropertyName("backend")]
        public string? Backend { get; init; }

        [JsonPropertyName("detail")]
        public string? Detail { get; init; }
    }
}
