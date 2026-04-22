using System;
using PointCloudEngine.Classification;

namespace PointCloudEngine.Pipeline.Stages
{
    /// <summary>
    /// Optional inference step after PCA. Uses <see cref="PlaceholderSegmentClassifier"/> until a real model is wired.
    /// </summary>
    public sealed class SegmentClassificationStage : IPipelineStage
    {
        public string Name => "Segment classification (optional)";

        public void Execute(PipelineContext context)
        {
            if (!context.Config.FeatureExtraction.RunSegmentClassification)
            {
                return;
            }

            if (context.SegmentFeatures == null || context.SegmentFeatures.Count == 0)
            {
                context.Logger.Info("  Skipped: no segment features (enable PCA or provide segments).");
                return;
            }

            var classifier = new PlaceholderSegmentClassifier();
            context.Logger.Info($"  Classifier: {classifier.Name} (no model — all Unknown)");
            context.SegmentClassifications = classifier.Classify(context.SegmentFeatures);
            context.Logger.Info($"  Predictions: {context.SegmentClassifications.Count:N0} segments");
        }
    }
}
