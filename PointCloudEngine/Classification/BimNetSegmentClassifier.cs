using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using PointCloudEngine.Models;

namespace PointCloudEngine.Classification
{
    public sealed class BimNetSegmentClassifier
    {
        private const int GridSize = 96;
        private readonly Uri _endpoint;

        public BimNetSegmentClassifier(Uri endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public bool TryPredict(
            SegmentCluster segment,
            int timeoutSeconds,
            out int classId,
            out float confidence,
            out string labelSpace,
            out string error)
        {
            classId = -1;
            confidence = 0f;
            labelSpace = string.Empty;
            error = string.Empty;

            if (segment == null)
            {
                error = "segment cannot be null";
                return false;
            }

            if (timeoutSeconds <= 0)
            {
                error = "timeout must be greater than 0";
                return false;
            }

            bool[][][] voxelGrid = BuildVoxelGrid(segment);
            var request = new PredictRequest
            {
                SegmentId = segment.Index,
                VoxelGrid = voxelGrid
            };

            string json = JsonSerializer.Serialize(request);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(timeoutSeconds)
            };

            try
            {
                using HttpResponseMessage response = client.PostAsync(_endpoint, content).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    error = $"sidecar returned {(int)response.StatusCode} {response.ReasonPhrase}";
                    return false;
                }

                string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                PredictResponse? parsed = JsonSerializer.Deserialize<PredictResponse>(
                    body,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                if (parsed == null || parsed.Labels == null || parsed.Confidences == null)
                {
                    error = "sidecar response missing labels/confidences";
                    return false;
                }

                if (parsed.Labels.Length == 0 || parsed.Confidences.Length == 0)
                {
                    error = "sidecar response arrays are empty";
                    return false;
                }

                classId = parsed.Labels[0];
                confidence = parsed.Confidences[0];
                labelSpace = parsed.LabelSpace ?? string.Empty;
                if (!float.IsFinite(confidence))
                {
                    error = "sidecar confidence is non-finite";
                    return false;
                }

                return true;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool[][][] BuildVoxelGrid(SegmentCluster segment)
        {
            var grid = new bool[GridSize][][];
            for (int x = 0; x < GridSize; x++)
            {
                grid[x] = new bool[GridSize][];
                for (int y = 0; y < GridSize; y++)
                {
                    grid[x][y] = new bool[GridSize];
                }
            }

            float minX = segment.BoundingBox.Min.X;
            float minY = segment.BoundingBox.Min.Y;
            float minZ = segment.BoundingBox.Min.Z;
            float sizeX = Math.Max(segment.BoundingBox.SizeX, 1e-6f);
            float sizeY = Math.Max(segment.BoundingBox.SizeY, 1e-6f);
            float sizeZ = Math.Max(segment.BoundingBox.SizeZ, 1e-6f);

            foreach (PointWithNormal point in segment.Points)
            {
                int x = Normalize(point.X, minX, sizeX);
                int y = Normalize(point.Y, minY, sizeY);
                int z = Normalize(point.Z, minZ, sizeZ);
                grid[x][y][z] = true;
            }

            return grid;
        }

        private static int Normalize(float value, float min, float range)
        {
            float t = (value - min) / range;
            int idx = (int)Math.Floor(t * (GridSize - 1));
            if (idx < 0) return 0;
            if (idx >= GridSize) return GridSize - 1;
            return idx;
        }

        private sealed class PredictRequest
        {
            [JsonPropertyName("segment_id")]
            public int SegmentId { get; set; }

            [JsonPropertyName("voxel_grid")]
            public bool[][][] VoxelGrid { get; set; } = Array.Empty<bool[][]>();
        }

        private sealed class PredictResponse
        {
            [JsonPropertyName("labels")]
            public int[] Labels { get; set; } = Array.Empty<int>();

            [JsonPropertyName("confidences")]
            public float[] Confidences { get; set; } = Array.Empty<float>();

            [JsonPropertyName("label_space")]
            public string? LabelSpace { get; set; }
        }
    }
}
