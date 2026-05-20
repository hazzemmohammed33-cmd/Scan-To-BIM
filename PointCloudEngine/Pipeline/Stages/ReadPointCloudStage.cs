using System.IO;
using System.Collections.Generic;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class ReadPointCloudStage : IPipelineStage
    {
        public string Name => "Read input point cloud";

        public void Execute(PipelineContext context)
        {
            string inputPath = Path.GetFullPath(context.Config.InputFilePath);
            context.Logger.Info($"  Reading: {inputPath}");
            var warnings = new List<string>();
            PointCloudInputFormat resolvedFormat = E57PointCloudReader.ResolveFormat(inputPath, context.Config.InputFormat);

            PointCloud cloud = E57PointCloudReader.Read(
                inputPath,
                warning =>
                {
                    warnings.Add(warning);
                    context.Logger.Info($"  Warning: {warning}");
                });

            context.InputCloud = cloud;

            context.Logger.Info($"  Loaded {cloud.Count:N0} points.");
            if (cloud.Count > 0)
            {
                context.Logger.Info($"  Bounding box: {cloud.GetBoundingBox()}");
            }

            context.IngestReportPath ??= context.ResolveArtifactPath(ArtifactSchemas.IngestReportSuffix);
            var report = new IngestReport
            {
                InputPath = inputPath,
                InputFormat = resolvedFormat.ToString().ToLowerInvariant(),
                SourceId = context.Config.Registration.SourceScanId ?? cloud.Metadata?.SourceId ?? "scan-001",
                InputPointCount = cloud.Count,
                HasRgb = cloud.Metadata?.HasRgb ?? false,
                HasIntensity = cloud.Metadata?.HasIntensity ?? false,
                MethodIds = resolvedFormat == PointCloudInputFormat.E57
                    ? ["io.e57_input"]
                    : [],
                Warnings = warnings
            };
            IngestReportWriter.Write(context.IngestReportPath, report);
            context.Logger.Info($"  Saved ingest report: {context.IngestReportPath}");
        }
    }
}
