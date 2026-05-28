using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace PointCloudEngine.Classification
{
    public sealed class RandLaSceneClassifier
    {
        private readonly Uri _endpoint;

        public RandLaSceneClassifier(Uri endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public bool TryPredict(
            SceneInteropBundle sceneBundle,
            string checkpointArea,
            string labelSpace,
            int maxPointsPerPass,
            int timeoutSeconds,
            out RandLaScenePrediction? prediction,
            out string error)
        {
            prediction = null;
            error = string.Empty;

            if (sceneBundle == null)
            {
                error = "scene bundle cannot be null";
                return false;
            }

            if (timeoutSeconds <= 0)
            {
                error = "timeout must be greater than 0";
                return false;
            }

            var request = new RandLaSceneRequest
            {
                SceneDir = sceneBundle.SceneDirectory,
                SceneXyzPath = sceneBundle.SceneXyzPath,
                SceneMetadataPath = sceneBundle.SceneMetadataPath,
                SceneRgbPath = sceneBundle.SceneRgbPath,
                LabelSpace = string.IsNullOrWhiteSpace(labelSpace) ? null : labelSpace,
                MaxPointsPerPass = maxPointsPerPass > 0 ? maxPointsPerPass : null,
                CheckpointArea = string.IsNullOrWhiteSpace(checkpointArea) ? null : checkpointArea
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
                    error = $"worker returned {(int)response.StatusCode} {response.ReasonPhrase}";
                    return false;
                }

                string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                RandLaScenePrediction? parsed = JsonSerializer.Deserialize<RandLaScenePrediction>(
                    body,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                if (parsed == null)
                {
                    error = "worker response was empty";
                    return false;
                }

                if (parsed.PointCount != sceneBundle.PointCount)
                {
                    error = $"worker point_count {parsed.PointCount} did not match scene bundle point_count {sceneBundle.PointCount}";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(parsed.LabelSpace))
                {
                    error = "worker response missing label_space";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(parsed.CheckpointArea) || string.IsNullOrWhiteSpace(parsed.CheckpointSnapshot))
                {
                    error = "worker response missing checkpoint identity";
                    return false;
                }

                if (parsed.Predictions == null)
                {
                    error = "worker response missing predictions";
                    return false;
                }

                var seen = new HashSet<int>();
                foreach (RandLaPointPrediction pointPrediction in parsed.Predictions)
                {
                    if (pointPrediction.PointIndex < 0 || pointPrediction.PointIndex >= sceneBundle.PointCount)
                    {
                        error = $"worker point_index {pointPrediction.PointIndex} is outside the reduced scene range";
                        return false;
                    }

                    if (!seen.Add(pointPrediction.PointIndex))
                    {
                        error = $"worker response contains duplicate point_index {pointPrediction.PointIndex}";
                        return false;
                    }

                    if (!float.IsFinite(pointPrediction.Confidence))
                    {
                        error = $"worker confidence for point {pointPrediction.PointIndex} is non-finite";
                        return false;
                    }
                }

                prediction = parsed;
                return true;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
