using System;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class NormalEstimationStage : IPipelineStage
    {
        public string Name => "Normal estimation";

        public void Execute(PipelineContext context)
        {
            PointCloud reducedCloud = context.ReducedCloud
                ?? throw new InvalidOperationException("ReducedCloud is required before normal estimation.");

            int kNeighbors = context.Config.NormalEstimation.KNeighbors;
            KdTree spatialIndex = context.GetOrCreateReducedCloudSpatialIndex();

            context.Logger.Info($"  K neighbors: {kNeighbors}");
            context.Logger.Info($"  Input points: {reducedCloud.Count:N0}");
            context.Logger.Info("  Reusing filtered-cloud KD-tree for Stage 3 and Stage 4.");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var pointsWithNormals = NormalEstimator.Estimate(
                reducedCloud,
                k: kNeighbors,
                kdTree: spatialIndex,
                progressSink: context.Logger.Info);
            stopwatch.Stop();

            context.PointsWithNormals = pointsWithNormals;

            context.Logger.Info($"  Output normals: {pointsWithNormals.Count:N0}");
            context.Logger.Info($"  Time: {stopwatch.ElapsedMilliseconds} ms");

            if (context.Config.OutputArtifacts.WriteNormals)
            {
                string artifactPath = context.ResolveArtifactPath("normals.xyz");
                XyzFileHandler.WriteXyzNormals(artifactPath, pointsWithNormals);
                context.Logger.Info($"  Saved normals: {artifactPath}");
            }
        }
    }
}
