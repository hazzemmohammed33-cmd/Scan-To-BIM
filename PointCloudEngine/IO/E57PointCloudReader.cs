using System;
using System.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.IO
{
    public static class E57PointCloudReader
    {
        public static PointCloud Read(string filePath, Action<string>? warningSink = null)
        {
            string extension = Path.GetExtension(filePath);
            if (!extension.Equals(".e57", StringComparison.OrdinalIgnoreCase))
            {
                return XyzFileHandler.ReadXyz(filePath, warningSink);
            }

            throw new NotSupportedException(
                "E57 input is configured as the preferred AEC exchange format, but the deterministic E57 reader adapter is not wired yet. Convert to XYZ or add the documented E57 library adapter before running .e57 files directly.");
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
    }
}
