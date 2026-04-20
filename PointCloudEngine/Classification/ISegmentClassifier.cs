using System.Collections.Generic;
using PointCloudEngine.Features;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Segment-level classifier contract for classical ML now and learned
    /// inference later. Training stays outside the active pipeline; this
    /// contract is only for inference-time prediction.
    /// </summary>
    public interface ISegmentClassifier
    {
        string Name { get; }

        IReadOnlyList<SegmentClassification> Classify(
            IReadOnlyList<SegmentFeatures> features);
    }
}
