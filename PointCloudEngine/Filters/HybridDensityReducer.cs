using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// Practical Stage 2 extension point for the roadmap's hybrid density reduction:
    /// voxel reduction first, then a minimum-distance pass to preserve cleaner spacing.
    /// </summary>
    public sealed class HybridDensityReducer : IDensityReducer
    {
        public string Name => "Hybrid Voxel + Minimum Distance";

        public PointCloud Reduce(PointCloud input, DensityReductionConfig config)
        {
            PointCloud voxelReduced = VoxelGridFilter.Apply(input, config.VoxelSize);

            if (config.MinimumDistance <= 0)
            {
                return voxelReduced;
            }

            return MinimumDistanceFilter.Apply(voxelReduced, config.MinimumDistance);
        }
    }
}
