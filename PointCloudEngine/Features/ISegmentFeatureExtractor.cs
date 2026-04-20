using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Features
{
    /// <summary>
    /// Feature extraction contract for the post-segmentation stage.
    /// Keeps descriptor generation decoupled from segmentation and
    /// from whatever classifier consumes the descriptors later.
    /// </summary>
    public interface ISegmentFeatureExtractor
    {
        string Name { get; }

        IReadOnlyList<SegmentFeatures> Extract(
            IReadOnlyList<SegmentCluster> segments);
    }
}
