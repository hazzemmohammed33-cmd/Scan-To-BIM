using System;
using System.Collections.Generic;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Segmentation;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class RegionGrowingStage : IPipelineStage
    {
        public string Name => "Region growing segmentation";

        public void Execute(PipelineContext context)
        {
            List<PointWithNormal> pointsWithNormals = context.PointsWithNormals
                ?? throw new InvalidOperationException("PointsWithNormals are required before segmentation.");

            RegionGrowingConfig config = context.Config.RegionGrowing;

            context.Logger.Info($"  K neighbors: {config.KNeighbors}");
            context.Logger.Info($"  Angle threshold: {config.AngleThresholdDegrees} degrees");
            context.Logger.Info($"  Curvature threshold: {config.CurvatureThreshold}");
            context.Logger.Info($"  Cluster size: {config.MinClusterSize} (min) / {config.MaxClusterSize:N0} (max)");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            List<List<PointWithNormal>> rawClusters = RegionGrowingSegmenter.Segment(
                pointsWithNormals,
                kNeighbors: config.KNeighbors,
                angleThresholdDegrees: config.AngleThresholdDegrees,
                minClusterSize: config.MinClusterSize,
                maxClusterSize: config.MaxClusterSize,
                curvatureThreshold: config.CurvatureThreshold,
                kdTree: context.GetOrCreateReducedCloudSpatialIndex());
            stopwatch.Stop();

            var segments = new List<SegmentCluster>(rawClusters.Count);
            int clusteredPoints = 0;
            for (int i = 0; i < rawClusters.Count; i++)
            {
                segments.Add(new SegmentCluster(i, rawClusters[i]));
                clusteredPoints += rawClusters[i].Count;
            }

            context.Segments = segments;

            context.Logger.Info($"  Discovered regions: {segments.Count:N0}");
            if (pointsWithNormals.Count > 0)
            {
                context.Logger.Info($"  Points clustered: {clusteredPoints:N0} ({((float)clusteredPoints / pointsWithNormals.Count) * 100:F1}%)");
            }
            context.Logger.Info($"  Time: {stopwatch.ElapsedMilliseconds} ms");

            if (context.Config.OutputArtifacts.WriteSegments)
            {
                string artifactPath = context.ResolveArtifactPath("segmented.xyz");
                XyzFileHandler.WriteSegmentedXyz(artifactPath, rawClusters);
                context.Logger.Info($"  Saved segments: {artifactPath}");
            }
        }
    }
}
