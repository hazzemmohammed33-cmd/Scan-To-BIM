using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Segmentation
{
    /// <summary>
    /// Output of region growing: per-cluster point lists and a parallel
    /// per-point cluster id array (-1 = never assigned to a kept cluster).
    /// </summary>
    public sealed class RegionGrowingResult
    {
        public RegionGrowingResult(
            List<List<PointWithNormal>> clusters,
            int[] pointClusterId)
        {
            Clusters = clusters;
            PointClusterId = pointClusterId;
        }

        public List<List<PointWithNormal>> Clusters { get; }
        public int[] PointClusterId { get; }
    }
}
