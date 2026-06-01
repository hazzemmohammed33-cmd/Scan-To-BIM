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

        public RandLaScenePredictionValidationResult Validate(int expectedPointCount)
        {
            if (SchemaVersion != "1.1.0")
            {
                return RandLaScenePredictionValidationResult.Invalid(
                    $"unsupported schema_version '{SchemaVersion}'");
            }

            if (expectedPointCount < 0)
            {
                return RandLaScenePredictionValidationResult.Invalid("expected point count cannot be negative");
            }

            if (PointCount != expectedPointCount)
            {
                return RandLaScenePredictionValidationResult.Invalid(
                    $"point_count {PointCount} did not match expected point_count {expectedPointCount}");
            }

            if (string.IsNullOrWhiteSpace(LabelSpace))
            {
                return RandLaScenePredictionValidationResult.Invalid("missing label_space");
            }

            if (string.IsNullOrWhiteSpace(CheckpointArea) ||
                string.IsNullOrWhiteSpace(CheckpointSnapshot))
            {
                return RandLaScenePredictionValidationResult.Invalid("missing checkpoint identity");
            }

            if (Predictions == null)
            {
                return RandLaScenePredictionValidationResult.Invalid("missing predictions");
            }

            if (Predictions.Count != expectedPointCount)
            {
                return RandLaScenePredictionValidationResult.Invalid(
                    $"prediction count {Predictions.Count} did not match expected point_count {expectedPointCount}");
            }

            var seen = new HashSet<int>();
            foreach (RandLaPointPrediction prediction in Predictions)
            {
                if (prediction.PointIndex < 0 || prediction.PointIndex >= expectedPointCount)
                {
                    return RandLaScenePredictionValidationResult.Invalid(
                        $"point_index {prediction.PointIndex} is outside the scene range");
                }

                if (!seen.Add(prediction.PointIndex))
                {
                    return RandLaScenePredictionValidationResult.Invalid(
                        $"duplicate point_index {prediction.PointIndex}");
                }

                if (!float.IsFinite(prediction.Confidence) ||
                    prediction.Confidence < 0f ||
                    prediction.Confidence > 1f)
                {
                    return RandLaScenePredictionValidationResult.Invalid(
                        $"confidence for point {prediction.PointIndex} must be finite and in the range [0, 1]");
                }
            }

            return RandLaScenePredictionValidationResult.Valid(Predictions.Count);
        }
    }

    public sealed class RandLaScenePredictionValidationResult
    {
        private RandLaScenePredictionValidationResult(bool isValid, string error, int validatedPredictionCount)
        {
            IsValid = isValid;
            Error = error;
            ValidatedPredictionCount = validatedPredictionCount;
        }

        public bool IsValid { get; }
        public string Error { get; }
        public int ValidatedPredictionCount { get; }

        public static RandLaScenePredictionValidationResult Valid(int validatedPredictionCount) =>
            new(true, string.Empty, validatedPredictionCount);

        public static RandLaScenePredictionValidationResult Invalid(string error) =>
            new(false, error, 0);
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
