using System;
using System.Collections.Generic;
using System.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;
using Uncodium.E57;

namespace PointCloudEngine.IO
{
    public static class E57PointCloudReader
    {
        private const int E57ChunkSize = 65_536;

        public static PointCloud Read(string filePath, Action<string>? warningSink = null)
        {
            string extension = Path.GetExtension(filePath);
            if (!extension.Equals(".e57", StringComparison.OrdinalIgnoreCase))
            {
                return XyzFileHandler.ReadXyz(filePath, warningSink);
            }

            return ReadE57(filePath, warningSink);
        }

        public static PointCloudInputFormat ResolveFormat(string filePath, PointCloudInputFormat configuredFormat)
        {
            if (configuredFormat != PointCloudInputFormat.Auto)
            {
                return configuredFormat;
            }

            string extension = Path.GetExtension(filePath);
            if (extension.Equals(".e57", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.E57;
            }

            if (extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.Txt;
            }

            return PointCloudInputFormat.Xyz;
        }

        private static PointCloud ReadE57(string filePath, Action<string>? warningSink)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"Point cloud file not found: {filePath}", filePath);
            }

            var logEntries = new List<E57LogEntry>();
            Log log = entry =>
            {
                logEntries.Add(entry);
                warningSink?.Invoke($"E57 {entry.Level}: {entry.Message}");
            };

            using E57File file = E57Reader.Deserialize(filePath, log);

            if (file.Root.Data3d?.Children is not { Length: > 0 } scans)
            {
                throw new InvalidDataException($"E57 file does not contain any Data3D scans: {filePath}");
            }

            var config = new E57ReaderConfig(
                E57ChunkSize,
                false,
                true,
                true,
                false,
                false,
                false);

            var points = new List<Point3D>();
            var scannerSourceIds = new List<string>(scans.Length);
            bool hasRgb = false;
            bool hasIntensity = false;

            foreach (Data3d scan in scans)
            {
                scannerSourceIds.Add(GetScanSourceId(scan, scannerSourceIds.Count));

                foreach (Data3dChunk chunk in scan.EnumerateData(file.Origin, config))
                {
                    int elementCount = chunk.ElementCount;
                    if (elementCount <= 0)
                    {
                        continue;
                    }

                    double[] positions = chunk.ComputePositions(
                        convertSphericalToCartesian: true,
                        applyPose: true);

                    byte[]? colors = null;
                    if (chunk.HasColors)
                    {
                        colors = ExtractColors(chunk);
                        hasRgb = true;
                    }

                    float[]? intensities = null;
                    if (chunk.HasIntensities)
                    {
                        intensities = new float[elementCount];
                        chunk.ExtractIntensities(intensities);
                        hasIntensity = true;
                    }

                    for (int index = 0; index < elementCount; index++)
                    {
                        int positionOffset = index * 3;
                        byte? r = null;
                        byte? g = null;
                        byte? b = null;

                        if (colors is not null)
                        {
                            int colorOffset = index * 3;
                            r = colors[colorOffset];
                            g = colors[colorOffset + 1];
                            b = colors[colorOffset + 2];
                        }

                        float? intensity = intensities is null ? null : intensities[index];
                        points.Add(new Point3D(
                            (float)positions[positionOffset],
                            (float)positions[positionOffset + 1],
                            (float)positions[positionOffset + 2],
                            r,
                            g,
                            b,
                            intensity));
                    }
                }
            }

            var metadata = new PointCloudMetadata
            {
                SourceId = file.Root.Guid ?? Path.GetFileNameWithoutExtension(filePath),
                InputPath = Path.GetFullPath(filePath),
                InputFormat = "e57",
                HasRgb = hasRgb,
                HasIntensity = hasIntensity,
                ScannerSourceIds = scannerSourceIds,
                Extra = new Dictionary<string, string>
                {
                    ["e57_scan_count"] = scans.Length.ToString(),
                    ["e57_format_name"] = file.Root.FormatName ?? "ASTM E57 3D Imaging Data File"
                }
            };

            if (logEntries.Count > 0)
            {
                warningSink?.Invoke($"E57 reader emitted {logEntries.Count} log entr{(logEntries.Count == 1 ? "y" : "ies")}.");
            }

            return new PointCloud(points, metadata);
        }

        private static byte[] ExtractColors(Data3dChunk chunk)
        {
            byte[] red = GetColorChannel(chunk, "colorRed");
            byte[] green = GetColorChannel(chunk, "colorGreen");
            byte[] blue = GetColorChannel(chunk, "colorBlue");
            var colors = new byte[chunk.ElementCount * 3];

            for (int index = 0; index < chunk.ElementCount; index++)
            {
                int colorOffset = index * 3;
                colors[colorOffset] = red[index];
                colors[colorOffset + 1] = green[index];
                colors[colorOffset + 2] = blue[index];
            }

            return colors;
        }

        private static byte[] GetColorChannel(Data3dChunk chunk, string semanticName)
        {
            if (!chunk.Semantics.TryGetValue(semanticName, out Semantic? semantic))
            {
                throw new InvalidDataException($"E57 color semantic is missing: {semanticName}");
            }

            if (chunk.Buffers[semantic.Index] is not GenericBuffer<byte> buffer)
            {
                throw new InvalidDataException(
                    $"E57 color semantic {semanticName} is not an 8-bit channel.");
            }

            return buffer.Buffer.ToArray();
        }

        private static string GetScanSourceId(Data3d scan, int scanIndex)
        {
            if (!string.IsNullOrWhiteSpace(scan.Guid))
            {
                return scan.Guid;
            }

            if (!string.IsNullOrWhiteSpace(scan.Name))
            {
                return scan.Name;
            }

            return $"scan-{scanIndex + 1:D3}";
        }
    }
}
