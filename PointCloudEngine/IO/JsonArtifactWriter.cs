using System.IO;
using System.Text.Json;

namespace PointCloudEngine.IO
{
    public static class JsonArtifactWriter
    {
        public static JsonSerializerOptions Options { get; } = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        public static void Write<T>(string filePath, T artifact)
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, JsonSerializer.Serialize(artifact, Options));
        }
    }
}
