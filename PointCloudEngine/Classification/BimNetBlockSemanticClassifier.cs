using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using PointCloudEngine.Models;

namespace PointCloudEngine.Classification
{
    public sealed class BimNetBlockSemanticClassifier
    {
        private static readonly HttpClient HttpClient = new();
        private readonly Uri _endpoint;

        public BimNetBlockSemanticClassifier(Uri endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public bool TryPredict(
            DenseSceneBlock block,
            int timeoutSeconds,
            out DenseBlockPrediction? prediction,
            out string error)
        {
            prediction = null;
            error = string.Empty;

            if (block == null)
            {
                error = "block cannot be null";
                return false;
            }

            if (block.IsEmpty)
            {
                error = "block is empty";
                return false;
            }

            if (timeoutSeconds <= 0)
            {
                error = "timeout must be greater than 0";
                return false;
            }

            var request = new DensePredictRequest
            {
                SchemaVersion = "1.0",
                BlockId = block.BlockId,
                VoxelSizeM = block.VoxelSizeM,
                OriginWorld = new DenseOrigin
                {
                    X = block.OriginWorld.X,
                    Y = block.OriginWorld.Y,
                    Z = block.OriginWorld.Z
                },
                VoxelGrid = block.OccupancyGrid
            };

            try
            {
                string json = JsonSerializer.Serialize(request);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
                using HttpResponseMessage response = HttpClient.PostAsync(_endpoint, content, cts.Token).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    error = $"sidecar returned {(int)response.StatusCode} {response.ReasonPhrase}";
                    return false;
                }

                string body = response.Content.ReadAsStringAsync(cts.Token).GetAwaiter().GetResult();
                DensePredictResponse? parsed = JsonSerializer.Deserialize<DensePredictResponse>(
                    body,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                if (parsed == null)
                {
                    error = "sidecar response could not be parsed";
                    return false;
                }

                if (!string.Equals(parsed.SchemaVersion, "1.0", StringComparison.Ordinal))
                {
                    error = $"unsupported dense response schema_version '{parsed.SchemaVersion}'";
                    return false;
                }

                if (!string.Equals(parsed.BlockId, block.BlockId, StringComparison.Ordinal))
                {
                    error = $"response block_id '{parsed.BlockId}' did not match request '{block.BlockId}'";
                    return false;
                }

                if (!ValidateLabels(parsed.Labels, block.GridSize, out error) ||
                    !ValidateConfidences(parsed.Confidences, block.GridSize, out error))
                {
                    return false;
                }

                prediction = new DenseBlockPrediction
                {
                    Block = block,
                    Labels = parsed.Labels,
                    Confidences = parsed.Confidences,
                    ClassNames = ConvertClassNames(parsed.ClassNames)
                };
                return true;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is OperationCanceledException)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool ValidateLabels(int[][][] labels, int gridSize, out string error)
        {
            error = string.Empty;
            if (labels == null || labels.Length != gridSize)
            {
                error = $"labels must have outer length {gridSize}";
                return false;
            }

            for (int x = 0; x < gridSize; x++)
            {
                if (labels[x] == null || labels[x].Length != gridSize)
                {
                    error = $"labels plane {x} must have length {gridSize}";
                    return false;
                }

                for (int y = 0; y < gridSize; y++)
                {
                    if (labels[x][y] == null || labels[x][y].Length != gridSize)
                    {
                        error = $"labels row [{x}][{y}] must have length {gridSize}";
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool ValidateConfidences(float[][][] confidences, int gridSize, out string error)
        {
            error = string.Empty;
            if (confidences == null || confidences.Length != gridSize)
            {
                error = $"confidences must have outer length {gridSize}";
                return false;
            }

            for (int x = 0; x < gridSize; x++)
            {
                if (confidences[x] == null || confidences[x].Length != gridSize)
                {
                    error = $"confidences plane {x} must have length {gridSize}";
                    return false;
                }

                for (int y = 0; y < gridSize; y++)
                {
                    if (confidences[x][y] == null || confidences[x][y].Length != gridSize)
                    {
                        error = $"confidences row [{x}][{y}] must have length {gridSize}";
                        return false;
                    }

                    for (int z = 0; z < gridSize; z++)
                    {
                        float confidence = confidences[x][y][z];
                        if (!float.IsFinite(confidence) || confidence < 0f || confidence > 1f)
                        {
                            error = $"confidence [{x}][{y}][{z}] must be finite and in [0,1]";
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private static IReadOnlyDictionary<int, string> ConvertClassNames(Dictionary<string, string>? classNames)
        {
            var converted = new Dictionary<int, string>();
            if (classNames == null)
            {
                return converted;
            }

            foreach (KeyValuePair<string, string> pair in classNames)
            {
                if (int.TryParse(pair.Key, out int key))
                {
                    converted[key] = pair.Value;
                }
            }

            return converted;
        }

        private sealed class DensePredictRequest
        {
            [JsonPropertyName("schema_version")]
            public string SchemaVersion { get; init; } = "1.0";

            [JsonPropertyName("block_id")]
            public string BlockId { get; init; } = string.Empty;

            [JsonPropertyName("voxel_size_m")]
            public float VoxelSizeM { get; init; }

            [JsonPropertyName("origin_world")]
            public DenseOrigin OriginWorld { get; init; } = new();

            [JsonPropertyName("voxel_grid")]
            public bool[][][] VoxelGrid { get; init; } = Array.Empty<bool[][]>();
        }

        private sealed class DenseOrigin
        {
            [JsonPropertyName("x")]
            public float X { get; init; }

            [JsonPropertyName("y")]
            public float Y { get; init; }

            [JsonPropertyName("z")]
            public float Z { get; init; }
        }

        private sealed class DensePredictResponse
        {
            [JsonPropertyName("schema_version")]
            public string SchemaVersion { get; init; } = string.Empty;

            [JsonPropertyName("block_id")]
            public string BlockId { get; init; } = string.Empty;

            [JsonPropertyName("labels")]
            public int[][][] Labels { get; init; } = Array.Empty<int[][]>();

            [JsonPropertyName("confidences")]
            public float[][][] Confidences { get; init; } = Array.Empty<float[][]>();

            [JsonPropertyName("class_names")]
            public Dictionary<string, string>? ClassNames { get; init; }
        }
    }
}
