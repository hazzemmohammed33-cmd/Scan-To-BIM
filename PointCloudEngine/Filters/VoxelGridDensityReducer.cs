using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Filters
{
    public sealed class VoxelGridDensityReducer : IDensityReducer
    {
        public string Name => "Voxel Grid";

        public PointCloud Reduce(PointCloud input, DensityReductionConfig config)
        {
            return VoxelGridFilter.Apply(input, config.VoxelSize);
        }
    }
}
