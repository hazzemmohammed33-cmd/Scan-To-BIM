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
            context.Logger.Info($"  Color boundary: {(config.EnableColorBoundary ? $"{config.ColorBoundaryThreshold:F1} RGB distance" : "disabled")}");
            context.Logger.Info($"  Orientation boundary: {(config.EnableOrientationBoundary ? $"horizontal |Nz| >= {config.OrientationHorizontalNormalZMin:F2}, vertical |Nz| <= {config.OrientationVerticalNormalZMax:F2}" : "disabled")}");
            context.Logger.Info($"  Plane boundary: {(config.EnablePlaneBoundary ? $"{config.PlaneOffsetThreshold:F3} m local offset" : "disabled")}");
            context.Logger.Info($"  Cluster size: {config.MinClusterSize} (min) / {config.MaxClusterSize:N0} (max)");
            context.Logger.Info($"  Post-assign: {(config.PostAssignEnabled ? "enabled" : "disabled")}");
            if (config.PostAssignEnabled)
            {
                context.Logger.Info($"  Post-assign K: {config.PostAssignNeighborK}, min normal dot: {config.PostAssignMinNormalDot:F2}, fallback: {config.PostAssignFallbackToNearest}");
            }

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            RegionGrowingResult growResult = RegionGrowingSegmenter.Segment(
                pointsWithNormals,
                kNeighbors: config.KNeighbors,
                angleThresholdDegrees: config.AngleThresholdDegrees,
                minClusterSize: config.MinClusterSize,
                maxClusterSize: config.MaxClusterSize,
                curvatureThreshold: config.CurvatureThreshold,
                enableColorBoundary: config.EnableColorBoundary,
                colorBoundaryThreshold: config.ColorBoundaryThreshold,
                enableOrientationBoundary: config.EnableOrientationBoundary,
                horizontalNormalZMin: config.OrientationHorizontalNormalZMin,
                verticalNormalZMax: config.OrientationVerticalNormalZMax,
                enablePlaneBoundary: config.EnablePlaneBoundary,
                planeOffsetThreshold: config.PlaneOffsetThreshold,
                kdTree: context.GetOrCreateReducedCloudSpatialIndex());

            PostAssignMetrics? postMetrics = null;
            if (config.PostAssignEnabled)
            {
                PointCloud reduced = context.ReducedCloud
                    ?? throw new InvalidOperationException("ReducedCloud is required for post-assign.");
                (growResult, postMetrics) = SegmentationPostAssigner.Apply(
                    pointsWithNormals,
                    reduced.Points,
                    context.GetOrCreateReducedCloudSpatialIndex(),
                    growResult,
                    neighborK: config.PostAssignNeighborK,
                    minNormalDot: config.PostAssignMinNormalDot,
                    fallbackToNearestAssigned: config.PostAssignFallbackToNearest);
            }

            stopwatch.Stop();

            List<List<PointWithNormal>> rawClusters = growResult.Clusters;

            var segments = new List<SegmentCluster>(rawClusters.Count);
            int clusteredPoints = 0;
            for (int i = 0; i < rawClusters.Count; i++)
            {
                segments.Add(new SegmentCluster(i, rawClusters[i]));
                clusteredPoints += rawClusters[i].Count;
            }

            context.Segments = segments;
            context.ReducedPointSegmentAssignments = growResult.PointClusterId;

            context.Logger.Info($"  Discovered regions: {segments.Count:N0}");
            if (pointsWithNormals.Count > 0)
            {
                context.Logger.Info($"  Points clustered: {clusteredPoints:N0} ({((float)clusteredPoints / pointsWithNormals.Count) * 100:F1}%)");
            }

            if (postMetrics != null)
            {
                context.Logger.Info($"  Post-assign: orphans before {postMetrics.OrphansBefore:N0}, assigned {postMetrics.Assigned:N0}, orphans after {postMetrics.OrphansAfter:N0}");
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
