using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PointCloudEngine.Models;

namespace PointCloudEngine.IO
{
    /// <summary>
    /// Reads and writes point cloud data in .xyz format.
    /// Format: one point per line, space-separated "X Y Z" values, optionally
    /// followed by integer "R G B" values in 0..255 or intensity.
    /// </summary>
    public static class XyzFileHandler
    {
        /// <summary>
        /// Reads a .xyz/.txt file and returns a PointCloud.
        /// Skips blank lines and lines starting with # or //.
        /// Accepts either:
        /// - X Y Z
        /// - X Y Z R G B
        /// </summary>
        public static PointCloud ReadXyz(string filePath, Action<string>? warningSink = null)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"Point cloud file not found: {filePath}", filePath);
            }

            List<Point3D> points = new List<Point3D>();
            int skippedLines = 0;
            int lineNumber = 0;
            bool hasRgb = false;
            bool hasIntensity = false;

            foreach (string rawLine in File.ReadLines(filePath))
            {
                lineNumber++;
                string line = rawLine.Trim();

                // Skip blank lines and comments
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//"))
                {
                    skippedLines++;
                    continue;
                }

                // Split by whitespace (handles both spaces and tabs)
                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length < 3)
                {
                    warningSink?.Invoke($"Skipping malformed line {lineNumber}: \"{line}\"");
                    skippedLines++;
                    continue;
                }

                try
                {
                    float x = float.Parse(parts[0], CultureInfo.InvariantCulture);
                    float y = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float z = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    float? intensity = null;
                    byte? r = null;
                    byte? g = null;
                    byte? b = null;

                    if (parts.Length == 4)
                    {
                        intensity = float.Parse(parts[3], CultureInfo.InvariantCulture);
                        hasIntensity = true;
                    }
                    else if (parts.Length >= 6)
                    {
                        r = ParseColorByte(parts[3]);
                        g = ParseColorByte(parts[4]);
                        b = ParseColorByte(parts[5]);
                        hasRgb = true;

                        if (parts.Length >= 7)
                        {
                            intensity = float.Parse(parts[6], CultureInfo.InvariantCulture);
                            hasIntensity = true;
                        }
                    }

                    points.Add(new Point3D(x, y, z, r, g, b, intensity));
                }
                catch (FormatException)
                {
                    warningSink?.Invoke($"Could not parse line {lineNumber}: \"{line}\"");
                    skippedLines++;
                }
            }

            if (skippedLines > 0)
                warningSink?.Invoke($"Skipped {skippedLines} non-data lines.");

            string fullPath = Path.GetFullPath(filePath);
            IReadOnlyDictionary<string, string> coordinateMetadata =
                AlignedSourceCoordinateMetadata(fullPath);
            var metadata = new PointCloudMetadata
            {
                SourceId = CoordinateSourceId(fullPath),
                InputPath = fullPath,
                InputFormat = Path.GetExtension(filePath)
                    .Equals(".txt", StringComparison.OrdinalIgnoreCase)
                    ? "txt"
                    : "xyz",
                HasRgb = hasRgb,
                HasIntensity = hasIntensity,
                ScannerSourceIds = ["scan-001"],
                Extra = coordinateMetadata
            };

            return new PointCloud(points, metadata);
        }

        internal static IReadOnlyDictionary<string, string>
            AlignedSourceCoordinateMetadata(string fullPath)
        {
            string[] parts = fullPath.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            bool alignedDataset = parts.Any(
                part => part.EndsWith(
                    "_Aligned_Version",
                    StringComparison.OrdinalIgnoreCase));
            bool hasAreaFrame = parts.Any(
                part => part.StartsWith(
                    "Area_",
                    StringComparison.OrdinalIgnoreCase));
            if (!alignedDataset || !hasAreaFrame)
            {
                return new Dictionary<string, string>();
            }
            return new Dictionary<string, string>
            {
                ["local_to_project_matrix"] =
                    "[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]",
                ["source_coordinate_system"] = "s3dis-aligned-area-frame",
                ["project_coordinate_system"] = parts.First(
                    part => part.StartsWith(
                        "Area_",
                        StringComparison.OrdinalIgnoreCase)),
                ["coordinate_metadata_source"] =
                    "aligned-source-coordinates"
            };
        }

        private static string CoordinateSourceId(string fullPath)
        {
            string? room = Path.GetFileName(
                Path.GetDirectoryName(fullPath));
            string? area = Path.GetFileName(
                Path.GetDirectoryName(
                    Path.GetDirectoryName(fullPath)));
            return string.IsNullOrWhiteSpace(area) ||
                   string.IsNullOrWhiteSpace(room)
                ? "scan-001"
                : area + "/" + room;
        }

        private static byte ParseRgb(string token, int lineNumber, Action<string>? warningSink)
        {
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            {
                throw new FormatException($"Invalid RGB token '{token}' at line {lineNumber}.");
            }

            if (value < 0 || value > 255)
            {
                warningSink?.Invoke($"RGB value {value} at line {lineNumber} is outside 0..255; clamping.");
                value = Math.Clamp(value, 0, 255);
            }

            return (byte)value;
        }

        /// <summary>
        /// Writes a PointCloud to a .xyz file.
        /// </summary>
        public static void WriteXyz(string filePath, PointCloud cloud)
        {
            using StreamWriter writer = new StreamWriter(filePath);

            // Write a header comment with metadata
            writer.WriteLine($"# Point cloud: {cloud.Count} points");
            writer.WriteLine($"# Generated by PointCloudPipeline");

            foreach (Point3D p in cloud.Points)
            {
                string xyz =
                    $"{p.X.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Y.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Z.ToString("F6", CultureInfo.InvariantCulture)}";

                if (p.HasRgb)
                {
                    xyz += $" {p.R!.Value} {p.G!.Value} {p.B!.Value}";
                    if (p.HasIntensity)
                    {
                        xyz += $" {p.Intensity!.Value.ToString("F6", CultureInfo.InvariantCulture)}";
                    }
                }
                else if (p.HasIntensity)
                {
                    xyz += $" {p.Intensity!.Value.ToString("F6", CultureInfo.InvariantCulture)}";
                }

                writer.WriteLine(xyz);
            }
        }

        private static byte ParseColorByte(string value)
        {
            float parsed = float.Parse(value, CultureInfo.InvariantCulture);
            if (parsed <= 1.0f)
            {
                parsed *= 255.0f;
            }

            return (byte)Math.Clamp((int)MathF.Round(parsed), 0, 255);
        }

        /// <summary>
        /// Writes a collection of PointWithNormal to a .xyz file.
        /// Format: X Y Z Nx Ny Nz
        /// </summary>
        public static void WriteXyzNormals(string filePath, IEnumerable<PointWithNormal> points)
        {
            using StreamWriter writer = new StreamWriter(filePath);
            writer.WriteLine("# Point cloud with normals");
            writer.WriteLine("# Format: X Y Z Nx Ny Nz");

            foreach (var p in points)
            {
                writer.WriteLine(
                    $"{p.X.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Y.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Z.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Nx.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Ny.ToString("F6", CultureInfo.InvariantCulture)} " +
                    $"{p.Nz.ToString("F6", CultureInfo.InvariantCulture)}");
            }
        }

        /// <summary>
        /// Writes region-growing segments to an RGB XYZ file for visualization.
        /// Format: X Y Z R G B
        /// </summary>
        public static void WriteSegmentedXyz(string filePath, IEnumerable<IReadOnlyList<PointWithNormal>> segments)
        {
            using StreamWriter writer = new StreamWriter(filePath);
            writer.WriteLine("# X Y Z R G B - generated by Region Growing");

            Random random = new Random(42);
            foreach (IReadOnlyList<PointWithNormal> segment in segments)
            {
                int rColor = random.Next(50, 255);
                int gColor = random.Next(50, 255);
                int bColor = random.Next(50, 255);

                foreach (PointWithNormal point in segment)
                {
                    writer.WriteLine(
                        $"{point.X.ToString("F6", CultureInfo.InvariantCulture)} " +
                        $"{point.Y.ToString("F6", CultureInfo.InvariantCulture)} " +
                        $"{point.Z.ToString("F6", CultureInfo.InvariantCulture)} " +
                        $"{rColor} {gColor} {bColor}");
                }
            }
        }
    }
}
