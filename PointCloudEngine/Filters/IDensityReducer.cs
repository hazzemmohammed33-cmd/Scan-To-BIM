using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Filters
{
    /// <summary>
    /// Strategy contract for Stage 2 density reduction.
    /// Supports the current voxel implementation and future hybrid variants
    /// without forcing orchestration changes in Program.cs.
    /// </summary>
    public interface IDensityReducer
    {
        string Name { get; }

        PointCloud Reduce(PointCloud input, DensityReductionConfig config);
    }
}
