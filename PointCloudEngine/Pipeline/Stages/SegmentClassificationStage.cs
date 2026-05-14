using System;
using System.Collections.Generic;
using System.IO;
using PointCloudEngine.Classification;

namespace PointCloudEngine.Pipeline.Stages
{
    /// <summary>
    /// Optional inference step after PCA. T2 wires the deterministic Tier-B classifier.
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

            string preflightPath = context.PreflightReportPath
                ?? throw new InvalidOperationException("Preflight report is required before Tier-B classification.");
            PreflightReport preflight = RuleBasedSegmentClassifier.LoadPreflightReport(preflightPath);
            string thresholdPath = ResolvePath(context.Config.FeatureExtraction.TierBThresholdsPath);
            TierBThresholds thresholds = RuleBasedSegmentClassifier.LoadThresholds(thresholdPath);

            var classifier = new RuleBasedSegmentClassifier(preflight.ZBands, thresholds);
            context.Logger.Info($"  Classifier: {classifier.Name}");
            context.Logger.Info($"  Preflight report: {preflightPath}");
            context.Logger.Info($"  Tier-B thresholds: {thresholdPath}");

            context.SegmentClassifications = classifier.Classify(context.SegmentFeatures);
            context.Logger.Info($"  Predictions: {context.SegmentClassifications.Count:N0} segments");
            LogCounts(context);
            EnsureNoUnknown(context);
        }

        private static void LogCounts(PipelineContext context)
        {
            var counts = new Dictionary<SegmentLabel, int>();
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                counts.TryGetValue(classification.Label, out int count);
                counts[classification.Label] = count + 1;
            }

            foreach (KeyValuePair<SegmentLabel, int> pair in counts)
            {
                context.Logger.Info($"  {pair.Key}: {pair.Value:N0}");
            }
        }

        private static void EnsureNoUnknown(PipelineContext context)
        {
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                if (classification.Label == SegmentLabel.Unknown)
                {
                    throw new InvalidOperationException("Tier-B classification produced Unknown labels.");
                }
            }
        }

        private static string ResolvePath(string path)
        {
            if (Path.IsPathRooted(path))
            {
                return Path.GetFullPath(path);
            }

            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    string candidate = Path.Combine(directory.FullName, path);
                    if (File.Exists(candidate))
                    {
                        return Path.GetFullPath(candidate);
                    }

                    directory = directory.Parent;
                }
            }

            return Path.GetFullPath(path);
        }
    }
}
