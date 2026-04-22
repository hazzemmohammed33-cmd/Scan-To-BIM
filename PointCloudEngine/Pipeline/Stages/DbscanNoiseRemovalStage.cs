using System;
using System.Collections.Generic;
using PointCloudEngine.Filters;
using PointCloudEngine.Models;

namespace PointCloudEngine.Pipeline.Stages
{
    /// <summary>
    /// Optional DBSCAN on 3D positions after normal estimation; removes noise points
    /// while keeping <see cref="PipelineContext.ReducedCloud"/> and <see cref="PipelineContext.PointsWithNormals"/> aligned.
    /// </summary>
    public sealed class DbscanNoiseRemovalStage : IPipelineStage
    {
        public string Name => "DBSCAN noise removal (optional)";

        public void Execute(PipelineContext context)
        {
            SpatialFilteringConfig cfg = context.Config.SpatialFiltering;
            if (!cfg.DbscanEnabled)
            {
                return;
            }

            PointCloud? reduced = context.ReducedCloud;
            List<PointWithNormal>? normals = context.PointsWithNormals;
            if (reduced == null || normals == null)
            {
                throw new InvalidOperationException("ReducedCloud and PointsWithNormals are required before DBSCAN filtering.");
            }

            if (reduced.Count != normals.Count)
            {
                throw new InvalidOperationException("ReducedCloud and PointsWithNormals must have the same length before DBSCAN.");
            }

            context.Logger.Info($"  DBSCAN: eps={cfg.DbscanEps:F3} m, minPoints={cfg.DbscanMinPoints}");
            int before = reduced.Count;
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            (PointCloud filteredCloud, List<PointWithNormal> filteredNormals) = DbscanNoiseFilter.FilterCorrelated(
                reduced,
                normals,
                cfg.DbscanEps,
                cfg.DbscanMinPoints);
            stopwatch.Stop();

            context.ReducedCloud = filteredCloud;
            context.PointsWithNormals = filteredNormals;
            context.ReducedCloudSpatialIndex = null;

            context.Logger.Info($"  Points: {before:N0} → {filteredCloud.Count:N0} (noise removed: {before - filteredCloud.Count:N0})");
            context.Logger.Info($"  Time: {stopwatch.ElapsedMilliseconds} ms");
        }
    }
}
