using System.Collections.Generic;
using PointCloudEngine.Features;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Returns <see cref="SegmentLabel.Unknown"/> for every segment until a trained model is integrated.
    /// </summary>
    public sealed class PlaceholderSegmentClassifier : ISegmentClassifier
    {
        public string Name => "placeholder";

        public IReadOnlyList<SegmentClassification> Classify(IReadOnlyList<SegmentFeatures> features)
        {
            var list = new List<SegmentClassification>(features.Count);
            foreach (SegmentFeatures f in features)
            {
                list.Add(new SegmentClassification
                {
                    SegmentIndex = f.SegmentIndex,
                    Label = SegmentLabel.Unknown,
                    Confidence = 0f,
                    Source = Name
                });
            }

            return list;
        }
    }
}
