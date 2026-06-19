using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PointCloudEngine.Classification
{
    public sealed class RandLaSceneClassifier
    {
        private static readonly HttpClient HttpClient = new()
        {
            // Per-request cancellation below is the authoritative pipeline timeout.
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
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
            string cancellationError = string.Empty;

            for (int attempt = 1; attempt <= 2; attempt++)
            {
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));

                try
                {
                    using HttpResponseMessage response = HttpClient.PostAsync(_endpoint, content, cts.Token).GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                    {
                        error = $"worker returned {(int)response.StatusCode} {response.ReasonPhrase}";
                        return false;
                    }

                    string body = response.Content.ReadAsStringAsync(cts.Token).GetAwaiter().GetResult();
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

                    RandLaScenePredictionValidationResult validation = parsed.Validate(sceneBundle.PointCount);
                    if (!validation.IsValid)
                    {
                        error = $"worker response failed validation: {validation.Error}";
                        return false;
                    }

                    prediction = parsed;
                    return true;
                }
                catch (Exception ex) when (ex is TaskCanceledException || ex is OperationCanceledException)
                {
                    cancellationError = cts.IsCancellationRequested
                        ? $"worker request timed out after {timeoutSeconds}s"
                        : ex.Message;

                    if (attempt == 2)
                    {
                        error = cancellationError;
                        return false;
                    }

                    Thread.Sleep(TimeSpan.FromSeconds(1));
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is JsonException)
                {
                    error = ex.Message;
                    return false;
                }
            }

            error = string.IsNullOrWhiteSpace(cancellationError)
                ? "worker request failed"
                : cancellationError;
            return false;
        }
    }
}
