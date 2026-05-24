using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text;
using PointCloudEngine.Classification;
using PointCloudEngine.Models;

namespace PointCloudEngine.IO
{
    public static class SceneInteropArtifactWriter
    {
        public static SceneInteropBundle WriteReducedSceneBundle(
            string sceneDirectory,
            PointCloud reducedCloud)
        {
            if (string.IsNullOrWhiteSpace(sceneDirectory))
                throw new ArgumentException("Scene directory cannot be empty.", nameof(sceneDirectory));
            if (reducedCloud == null)
                throw new ArgumentNullException(nameof(reducedCloud));

            Directory.CreateDirectory(sceneDirectory);

            string sceneXyzPath = Path.Combine(sceneDirectory, "scene.xyz");
            string sceneRgbPath = Path.Combine(sceneDirectory, "scene.rgb.csv");
            string sceneMetadataPath = Path.Combine(sceneDirectory, "scene.metadata.json");
            bool rgbAvailable = reducedCloud.HasColor;

            using (StreamWriter writer = new StreamWriter(sceneXyzPath))
            {
                for (int i = 0; i < reducedCloud.Points.Count; i++)
                {
                    Point3D point = reducedCloud.Points[i];
                    writer.WriteLine(
                        $"{point.X.ToString("F6", CultureInfo.InvariantCulture)} " +
                        $"{point.Y.ToString("F6", CultureInfo.InvariantCulture)} " +
                        $"{point.Z.ToString("F6", CultureInfo.InvariantCulture)}");
                }
            }

            if (rgbAvailable)
            {
                using StreamWriter rgbWriter = new StreamWriter(sceneRgbPath, false, new UTF8Encoding(false));
                rgbWriter.WriteLine("point_index,r,g,b");
                for (int i = 0; i < reducedCloud.Points.Count; i++)
                {
                    Point3D point = reducedCloud.Points[i];
                    rgbWriter.WriteLine($"{i},{point.R},{point.G},{point.B}");
                }
            }

            var metadata = new
            {
                interop_contract_version = "1.1.0",
                point_count = reducedCloud.Count,
                rgb_available = rgbAvailable,
                geometry_only = !rgbAvailable,
                created_utc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                source = "PointCloudPipeline reduced scene export"
            };

            File.WriteAllText(
                sceneMetadataPath,
                JsonSerializer.Serialize(
                    metadata,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    }));

            return new SceneInteropBundle
            {
                SceneDirectory = sceneDirectory,
                SceneXyzPath = sceneXyzPath,
                SceneMetadataPath = sceneMetadataPath,
                SceneRgbPath = rgbAvailable ? sceneRgbPath : null,
                PointCount = reducedCloud.Count,
                RgbAvailable = rgbAvailable,
                GeometryOnly = !rgbAvailable
            };
        }
    }
}
