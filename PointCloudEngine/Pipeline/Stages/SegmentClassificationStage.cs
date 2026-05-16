using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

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

            string thresholdPath = ResolvePath(context.Config.FeatureExtraction.TierBThresholdsPath);
            TierBThresholds thresholds = RuleBasedSegmentClassifier.LoadThresholds(thresholdPath);
            context.Logger.Info($"  Tier-B thresholds: {thresholdPath}");
            context.Logger.Info("  Placeholder classifier path is disabled.");

            ZBands zBands = ResolveZBands(context);
            var tierBClassifier = new RuleBasedSegmentClassifier(zBands, thresholds);
            context.Logger.Info($"  Classifier: {tierBClassifier.Name}");

            var classifications = new List<SegmentClassification>(context.SegmentFeatures.Count);
            var segmentsByIndex = BuildSegmentLookup(context.Segments);
            var tierA = new BimNetSegmentClassifier(context.Config.BimNetEndpoint);

            foreach (SegmentFeatures feature in context.SegmentFeatures)
            {
                SegmentClassification tierB = ClassifyWithTierB(tierBClassifier, feature);
                if (!CanUseTierA(context, feature, thresholds, segmentsByIndex, out SegmentCluster? cluster, out string reason))
                {
                    context.Logger.Info($"  Segment {feature.SegmentIndex}: Tier-B ({reason})");
                    classifications.Add(tierB);
                    continue;
                }

                if (!tierA.TryPredict(cluster!, timeoutSeconds: 5, out int classId, out float confidence, out string error))
                {
                    context.TierAConsecutiveFailures++;
                    if (context.TierAConsecutiveFailures >= 3)
                    {
                        context.TierADisabledForRun = true;
                    }

                    context.Logger.Info($"  Segment {feature.SegmentIndex}: Tier-B (Tier-A unavailable: {error})");
                    classifications.Add(tierB);
                    continue;
                }

                if (!BimNetLabelMapper.TryMap(classId, out SegmentLabel mappedLabel))
                {
                    context.TierAConsecutiveFailures = 0;
                    context.Logger.Info($"  Segment {feature.SegmentIndex}: Tier-B (unknown Tier-A class id {classId})");
                    classifications.Add(tierB);
                    continue;
                }

                if (confidence < context.Config.TierAConfidenceThreshold)
                {
                    context.TierAConsecutiveFailures = 0;
                    context.Logger.Info($"  Segment {feature.SegmentIndex}: Tier-B (Tier-A confidence {confidence:F3} below {context.Config.TierAConfidenceThreshold:F3})");
                    classifications.Add(tierB);
                    continue;
                }

                context.TierAConsecutiveFailures = 0;
                classifications.Add(new SegmentClassification
                {
                    SegmentIndex = feature.SegmentIndex,
                    Label = mappedLabel,
                    Confidence = confidence,
                    Source = "tier_a"
                });
            }

            context.SegmentClassifications = classifications;
            context.Logger.Info($"  Predictions: {context.SegmentClassifications.Count:N0} segments");
            LogCounts(context);
            EnsureNoUnknown(context);
            WriteClassificationArtifacts(context);
        }

        private static SegmentClassification ClassifyWithTierB(
            RuleBasedSegmentClassifier tierB,
            SegmentFeatures feature)
        {
            return tierB.Classify(new[] { feature })[0];
        }

        private static Dictionary<int, SegmentCluster> BuildSegmentLookup(IReadOnlyList<SegmentCluster>? segments)
        {
            if (segments == null)
            {
                return new Dictionary<int, SegmentCluster>();
            }

            return segments.ToDictionary(s => s.Index, s => s);
        }

        private static bool CanUseTierA(
            PipelineContext context,
            SegmentFeatures feature,
            TierBThresholds thresholds,
            Dictionary<int, SegmentCluster> segmentsByIndex,
            out SegmentCluster? cluster,
            out string reason)
        {
            cluster = null;
            reason = string.Empty;

            if (context.TierADisabledForRun)
            {
                reason = "Tier-A disabled for run";
                return false;
            }

            if (!context.SidecarAvailable)
            {
                reason = "sidecar unavailable";
                return false;
            }

            if (feature.PointCount < 64)
            {
                reason = "point count < 64";
                return false;
            }

            float volume = Math.Max(0f, feature.SizeX) * Math.Max(0f, feature.SizeY) * Math.Max(0f, feature.SizeZ);
            if (!float.IsFinite(volume) || volume <= 1e-6f)
            {
                reason = "degenerate bounds";
                return false;
            }

            if (RuleBasedSegmentClassifier.IsHvacCandidate(feature, thresholds))
            {
                reason = "HVAC candidate";
                return false;
            }

            if (!segmentsByIndex.TryGetValue(feature.SegmentIndex, out cluster))
            {
                reason = "segment points unavailable";
                return false;
            }

            reason = "Tier-A eligible";
            return true;
        }

        private static ZBands ResolveZBands(PipelineContext context)
        {
            string? configuredPath = context.Config.FeatureExtraction.PreflightArtifactPath;
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                string resolvedConfigured = ResolvePath(configuredPath);
                if (!File.Exists(resolvedConfigured))
                {
                    throw new InvalidOperationException(
                        $"Configured preflight artifact path is invalid or missing: {resolvedConfigured}");
                }

                context.Logger.Info($"  Preflight report (configured): {resolvedConfigured}");
                return RuleBasedSegmentClassifier.LoadPreflightReport(resolvedConfigured).ZBands;
            }

            if (!string.IsNullOrWhiteSpace(context.PreflightReportPath) && File.Exists(context.PreflightReportPath))
            {
                context.Logger.Info($"  Preflight report (runtime): {context.PreflightReportPath}");
                return RuleBasedSegmentClassifier.LoadPreflightReport(context.PreflightReportPath).ZBands;
            }

            context.Logger.Info("  Preflight report: not configured; continuing without preflight artifact context.");
            return CreateNoPreflightBands();
        }

        private static ZBands CreateNoPreflightBands()
        {
            return new ZBands
            {
                Floor = new ZBand
                {
                    Low = -10000f,
                    High = -9998f
                },
                Ceiling = new ZBand
                {
                    Low = 9998f,
                    High = 10000f
                }
            }.Validate();
        }

        private static void LogCounts(PipelineContext context)
        {
            var counts = new Dictionary<SegmentLabel, int>();
            int tierACount = 0;
            int tierBCount = 0;
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                counts.TryGetValue(classification.Label, out int count);
                counts[classification.Label] = count + 1;

                if (string.Equals(classification.Source, "tier_a", StringComparison.OrdinalIgnoreCase))
                {
                    tierACount++;
                }
                else if (string.Equals(classification.Source, "tier_b", StringComparison.OrdinalIgnoreCase))
                {
                    tierBCount++;
                }
            }

            foreach (KeyValuePair<SegmentLabel, int> pair in counts)
            {
                context.Logger.Info($"  {pair.Key}: {pair.Value:N0}");
            }

            context.Logger.Info($"  provenance tier_a: {tierACount:N0}");
            context.Logger.Info($"  provenance tier_b: {tierBCount:N0}");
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

        private static void WriteClassificationArtifacts(PipelineContext context)
        {
            IReadOnlyList<SegmentClassification> classifications = context.SegmentClassifications
                ?? throw new InvalidOperationException("Segment classifications are required before writing classification artifacts.");

            string csvPath = context.ResolveArtifactPath("segment_classifications.csv");
            SegmentClassificationArtifactWriter.WriteCsv(csvPath, classifications);
            context.Logger.Info($"  Saved segment classifications: {csvPath}");

            if (context.Segments == null || context.Segments.Count == 0)
            {
                context.Logger.Info("  Semantic colored XYZ skipped: no segment points available.");
                return;
            }

            string xyzPath = context.ResolveArtifactPath("semantic_labels.xyz");
            SegmentClassificationArtifactWriter.WriteSemanticColoredXyz(xyzPath, context.Segments, classifications);
            context.Logger.Info($"  Saved semantic labels: {xyzPath}");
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
