using System.IO;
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

            PointCloud cloud = XyzFileHandler.ReadXyz(
                inputPath,
                warning => context.Logger.Info($"  Warning: {warning}"));

            context.InputCloud = cloud;

            context.Logger.Info($"  Loaded {cloud.Count:N0} points.");
            if (cloud.Count > 0)
            {
                context.Logger.Info($"  Bounding box: {cloud.GetBoundingBox()}");
            }
        }
    }
}
