using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PointCloudEngine.Models
{
    public sealed class ProjectLocalTransform
    {
        public string TransformId { get; init; } = "project-local-identity";
        public string SourceCoordinateSystem { get; init; } = "source";
        public string ProjectCoordinateSystem { get; init; } = "project-local";
        public string Units { get; init; } = "m";
        public string OriginPolicy { get; init; } = "identity";
        public double[] Matrix4x4 { get; init; } =
        [
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1
        ];

        public void Validate()
        {
            if (Matrix4x4.Length != 16)
            {
                throw new ArgumentException("Project-local transform matrix must contain 16 values.");
            }
            foreach (double value in Matrix4x4)
            {
                if (!double.IsFinite(value))
                {
                    throw new ArgumentException(
                        "Project-local transform matrix values must be finite.");
                }
            }
            const double tolerance = 1e-9;
            if (Math.Abs(Matrix4x4[12]) > tolerance ||
                Math.Abs(Matrix4x4[13]) > tolerance ||
                Math.Abs(Matrix4x4[14]) > tolerance ||
                Math.Abs(Matrix4x4[15] - 1.0) > tolerance)
            {
                throw new ArgumentException(
                    "Project-local transform matrix must be affine.");
            }
            double determinant =
                Matrix4x4[0] * (
                    Matrix4x4[5] * Matrix4x4[10] -
                    Matrix4x4[6] * Matrix4x4[9]) -
                Matrix4x4[1] * (
                    Matrix4x4[4] * Matrix4x4[10] -
                    Matrix4x4[6] * Matrix4x4[8]) +
                Matrix4x4[2] * (
                    Matrix4x4[4] * Matrix4x4[9] -
                    Matrix4x4[5] * Matrix4x4[8]);
            if (!double.IsFinite(determinant) || Math.Abs(determinant) <= tolerance)
            {
                throw new ArgumentException(
                    "Project-local transform matrix must be invertible.");
            }
        }

        public double[] TransformPoint(double x, double y, double z)
        {
            Validate();
            return
            [
                Matrix4x4[0] * x + Matrix4x4[1] * y + Matrix4x4[2] * z + Matrix4x4[3],
                Matrix4x4[4] * x + Matrix4x4[5] * y + Matrix4x4[6] * z + Matrix4x4[7],
                Matrix4x4[8] * x + Matrix4x4[9] * y + Matrix4x4[10] * z + Matrix4x4[11]
            ];
        }

        public double[] TransformVector(double x, double y, double z)
        {
            Validate();
            return
            [
                Matrix4x4[0] * x + Matrix4x4[1] * y + Matrix4x4[2] * z,
                Matrix4x4[4] * x + Matrix4x4[5] * y + Matrix4x4[6] * z,
                Matrix4x4[8] * x + Matrix4x4[9] * y + Matrix4x4[10] * z
            ];
        }

        public string ComputeIdentity()
        {
            Validate();
            string canonical = string.Join(
                ",",
                Array.ConvertAll(
                    Matrix4x4,
                    value => value.ToString("R", CultureInfo.InvariantCulture)));
            byte[] bytes = Encoding.UTF8.GetBytes(canonical);
            using var sha256 = SHA256.Create();
            return Convert.ToHexString(sha256.ComputeHash(bytes)).ToLowerInvariant();
        }

        public static ProjectLocalTransform? FromMetadata(
            PointCloudMetadata? metadata)
        {
            if (metadata == null)
            {
                return null;
            }
            IReadOnlyDictionary<string, string> extra = metadata.Extra;
            if (TryGet(extra, "local_to_project_matrix", out string? matrixText))
            {
                double[] matrix = ParseMatrix(matrixText!);
                var transform = new ProjectLocalTransform
                {
                    TransformId = metadata.SourceId + "-local-to-project",
                    SourceCoordinateSystem = ValueOr(
                        extra,
                        "source_coordinate_system",
                        "scan-local"),
                    ProjectCoordinateSystem = ValueOr(
                        extra,
                        "project_coordinate_system",
                        "project"),
                    Units = metadata.Units,
                    OriginPolicy = "metadata-matrix",
                    Matrix4x4 = matrix
                };
                transform.Validate();
                return transform;
            }
            bool hasOriginX =
                TryDouble(extra, "origin_x_m", out double originX);
            bool hasOriginY =
                TryDouble(extra, "origin_y_m", out double originY);
            bool hasOriginZ =
                TryDouble(extra, "origin_z_m", out double originZ);
            bool hasOrigin = hasOriginX && hasOriginY && hasOriginZ;
            if (!hasOrigin)
            {
                return null;
            }
            double yawDegrees = TryDouble(extra, "yaw_deg", out double yaw)
                ? yaw
                : 0;
            double scale = TryDouble(extra, "scale", out double parsedScale)
                ? parsedScale
                : 1;
            if (!double.IsFinite(scale) || scale <= 0)
            {
                throw new ArgumentException(
                    "Point-cloud metadata scale must be finite and positive.");
            }
            double radians = yawDegrees * Math.PI / 180.0;
            double cosine = Math.Cos(radians) * scale;
            double sine = Math.Sin(radians) * scale;
            var componentTransform = new ProjectLocalTransform
            {
                TransformId = metadata.SourceId + "-local-to-project",
                SourceCoordinateSystem = ValueOr(
                    extra,
                    "source_coordinate_system",
                    "scan-local"),
                ProjectCoordinateSystem = ValueOr(
                    extra,
                    "project_coordinate_system",
                    "project"),
                Units = metadata.Units,
                OriginPolicy = "metadata-origin-yaw-scale",
                Matrix4x4 =
                [
                    cosine, -sine, 0, originX,
                    sine, cosine, 0, originY,
                    0, 0, scale, originZ,
                    0, 0, 0, 1
                ]
            };
            componentTransform.Validate();
            return componentTransform;
        }

        private static double[] ParseMatrix(string text)
        {
            string trimmed = text.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                double[]? values = JsonSerializer.Deserialize<double[]>(trimmed);
                return values ??
                    throw new ArgumentException(
                        "Point-cloud metadata matrix is empty.");
            }
            return Array.ConvertAll(
                trimmed.Split(
                    new[] { ',', ';', ' ' },
                    StringSplitOptions.RemoveEmptyEntries),
                value => double.Parse(
                    value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture));
        }

        private static bool TryDouble(
            IReadOnlyDictionary<string, string> values,
            string key,
            out double value)
        {
            value = 0;
            return TryGet(values, key, out string? text) &&
                double.TryParse(
                    text,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out value) &&
                double.IsFinite(value);
        }

        private static string ValueOr(
            IReadOnlyDictionary<string, string> values,
            string key,
            string fallback)
        {
            return TryGet(values, key, out string? value) &&
                !string.IsNullOrWhiteSpace(value)
                ? value!
                : fallback;
        }

        private static bool TryGet(
            IReadOnlyDictionary<string, string> values,
            string key,
            out string? value)
        {
            foreach (KeyValuePair<string, string> entry in values)
            {
                if (entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    value = entry.Value;
                    return true;
                }
            }
            value = null;
            return false;
        }
    }
}
