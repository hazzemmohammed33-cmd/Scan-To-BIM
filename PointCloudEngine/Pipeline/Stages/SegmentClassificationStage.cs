using System;
using System.Collections.Generic;
using System.Diagnostics;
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

            if (context.Config.DenseBimNet.Enabled)
            {
                RunDenseBlockClassification(context, tierBClassifier, thresholds);
                FinalizeClassification(context);
                return;
            }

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
            FinalizeClassification(context);
        }

        private static void RunDenseBlockClassification(
            PipelineContext context,
            RuleBasedSegmentClassifier tierBClassifier,
            TierBThresholds thresholds)
        {
            IReadOnlyList<SegmentFeatures> features = context.SegmentFeatures
                ?? throw new InvalidOperationException("Segment features are required before dense classification.");
            PointCloud reducedCloud = context.ReducedCloud
                ?? throw new InvalidOperationException("Reduced cloud is required before dense classification.");

            IReadOnlyList<SegmentClassification> tierBFallback = tierBClassifier.Classify(features);
            var merger = new SemanticPredictionMerger(context.Config.DenseBimNet);

            if (!context.SidecarAvailable)
            {
                context.Logger.Info("  Dense BIM-Net skipped: sidecar unavailable; preserving Tier-B classifications.");
                context.DenseSemanticField = merger.CreateUnavailableField(reducedCloud, DenseResidualReasons.SidecarUnavailable);
                context.SegmentClassifications = tierBFallback;
                WriteDenseArtifacts(context);
                return;
            }

            IReadOnlyList<DenseSceneBlock> blocks = DenseBlockGrid.Enumerate(reducedCloud, context.Config.DenseBimNet);
            var nonEmptyBlocks = blocks.Where(b => !b.IsEmpty).ToList();
            context.Logger.Info($"  Dense blocks: {blocks.Count:N0} total, {nonEmptyBlocks.Count:N0} non-empty");

            var classifier = new BimNetBlockSemanticClassifier(context.Config.DenseBimNet.Endpoint);
            var predictions = new List<DenseBlockPrediction>(nonEmptyBlocks.Count);
            var stopwatch = Stopwatch.StartNew();
            foreach (DenseSceneBlock block in nonEmptyBlocks)
            {
                if (!classifier.TryPredict(block, timeoutSeconds: 30, out DenseBlockPrediction? prediction, out string error))
                {
                    stopwatch.Stop();
                    context.DenseBimNetUnavailableForRun = true;
                    context.Logger.Info($"  Dense BIM-Net failed on {block.BlockId}: {error}; preserving Tier-B classifications.");
                    context.DenseSemanticField = merger.CreateUnavailableField(reducedCloud, DenseResidualReasons.SidecarUnavailable);
                    context.DenseSemanticField.Statistics.TotalBlocks = blocks.Count;
                    context.DenseSemanticField.Statistics.NonEmptyBlocks = nonEmptyBlocks.Count;
                    context.DenseSemanticField.Statistics.ElapsedInferenceMs = stopwatch.ElapsedMilliseconds;
                    context.SegmentClassifications = tierBFallback;
                    WriteDenseArtifacts(context);
                    return;
                }

                predictions.Add(prediction!);
            }

            stopwatch.Stop();

            ISet<int> hvacPointIndices = BuildHvacPointIndexSet(context, thresholds);
            DenseSemanticField field = merger.Merge(reducedCloud, predictions, stopwatch.ElapsedMilliseconds, hvacPointIndices);
            field.Statistics.TotalBlocks = blocks.Count;
            field.Statistics.NonEmptyBlocks = nonEmptyBlocks.Count;
            context.DenseSemanticField = field;

            context.Logger.Info(
                $"  Dense merge: covered={field.Statistics.CoveredPointCount:N0}, merged={field.Statistics.MergedPointCount:N0}, residual={field.Statistics.ResidualPointCount:N0}, elapsed={field.Statistics.ElapsedInferenceMs:N0} ms");
            foreach (SemanticArchitecturalCandidate candidate in field.SemanticCandidates.Take(8))
            {
                context.Logger.Info($"  Candidate {candidate.CandidateId}: {candidate.Label}, points={candidate.PointCount:N0}, status={candidate.CoherenceStatus}");
            }

            context.SegmentClassifications = ProjectDenseFieldToSegments(context, field, tierBFallback);
            WriteDenseArtifacts(context);
        }

        private static void FinalizeClassification(PipelineContext context)
        {
            context.Logger.Info($"  Predictions: {context.SegmentClassifications!.Count:N0} segments");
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

        private static ISet<int> BuildHvacPointIndexSet(PipelineContext context, TierBThresholds thresholds)
        {
            var hvacPointIndices = new HashSet<int>();
            if (context.SegmentFeatures == null || context.Segments == null || context.ReducedCloud == null)
            {
                return hvacPointIndices;
            }

            Dictionary<PointKey, int> reducedPointLookup = BuildReducedPointLookup(context.ReducedCloud);
            Dictionary<int, SegmentCluster> segmentsByIndex = BuildSegmentLookup(context.Segments);
            foreach (SegmentFeatures feature in context.SegmentFeatures)
            {
                if (!RuleBasedSegmentClassifier.IsHvacCandidate(feature, thresholds) ||
                    !segmentsByIndex.TryGetValue(feature.SegmentIndex, out SegmentCluster? segment))
                {
                    continue;
                }

                foreach (PointWithNormal point in segment.Points)
                {
                    if (reducedPointLookup.TryGetValue(PointKey.From(point), out int pointIndex))
                    {
                        hvacPointIndices.Add(pointIndex);
                    }
                }
            }

            return hvacPointIndices;
        }

        private static IReadOnlyList<SegmentClassification> ProjectDenseFieldToSegments(
            PipelineContext context,
            DenseSemanticField field,
            IReadOnlyList<SegmentClassification> tierBFallback)
        {
            if (context.Segments == null || context.ReducedCloud == null || context.SegmentFeatures == null)
            {
                return tierBFallback;
            }

            Dictionary<int, SegmentClassification> fallbackBySegment = tierBFallback.ToDictionary(c => c.SegmentIndex);
            Dictionary<PointKey, int> reducedPointLookup = BuildReducedPointLookup(context.ReducedCloud);
            Dictionary<int, DensePointSemanticRecord> denseByPoint = field.Points.ToDictionary(p => p.PointIndex);
            var results = new List<SegmentClassification>(context.SegmentFeatures.Count);

            foreach (SegmentFeatures feature in context.SegmentFeatures)
            {
                SegmentClassification fallback = fallbackBySegment[feature.SegmentIndex];
                SegmentCluster? segment = context.Segments.FirstOrDefault(s => s.Index == feature.SegmentIndex);
                if (segment == null || fallback.Label == SegmentLabel.HvacCandidate)
                {
                    results.Add(fallback);
                    continue;
                }

                var votes = new Dictionary<SegmentLabel, SegmentVote>();
                foreach (PointWithNormal point in segment.Points)
                {
                    if (!reducedPointLookup.TryGetValue(PointKey.From(point), out int pointIndex) ||
                        !denseByPoint.TryGetValue(pointIndex, out DensePointSemanticRecord? densePoint) ||
                        densePoint.IsResidual ||
                        densePoint.SegmentLabel == null)
                    {
                        continue;
                    }

                    SegmentLabel label = densePoint.SegmentLabel.Value;
                    if (!votes.TryGetValue(label, out SegmentVote? vote))
                    {
                        vote = new SegmentVote(label);
                        votes[label] = vote;
                    }

                    vote.Add(densePoint.Confidence);
                }

                if (votes.Count == 0)
                {
                    results.Add(fallback);
                    continue;
                }

                SegmentVote winner = votes.Values
                    .OrderByDescending(v => v.Count)
                    .ThenByDescending(v => v.AverageConfidence)
                    .First();
                results.Add(new SegmentClassification
                {
                    SegmentIndex = feature.SegmentIndex,
                    Label = winner.Label,
                    Confidence = winner.AverageConfidence,
                    Source = "dense_bimnet"
                });
            }

            return results;
        }

        private static Dictionary<PointKey, int> BuildReducedPointLookup(PointCloud reducedCloud)
        {
            var lookup = new Dictionary<PointKey, int>();
            for (int i = 0; i < reducedCloud.Points.Count; i++)
            {
                lookup.TryAdd(PointKey.From(reducedCloud.Points[i]), i);
            }

            return lookup;
        }

        private static void LogCounts(PipelineContext context)
        {
            var counts = new Dictionary<SegmentLabel, int>();
            int tierACount = 0;
            int tierBCount = 0;
            int denseCount = 0;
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
                else if (string.Equals(classification.Source, "dense_bimnet", StringComparison.OrdinalIgnoreCase))
                {
                    denseCount++;
                }
            }

            foreach (KeyValuePair<SegmentLabel, int> pair in counts)
            {
                context.Logger.Info($"  {pair.Key}: {pair.Value:N0}");
            }

            context.Logger.Info($"  provenance tier_a: {tierACount:N0}");
            context.Logger.Info($"  provenance tier_b: {tierBCount:N0}");
            context.Logger.Info($"  provenance dense_bimnet: {denseCount:N0}");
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

        private static void WriteDenseArtifacts(PipelineContext context)
        {
            DenseSemanticField? field = context.DenseSemanticField;
            if (field == null)
            {
                return;
            }

            string fieldPath = context.ResolveArtifactPath("dense_semantic_field.json");
            SemanticFieldArtifactWriter.WriteSemanticFieldJson(fieldPath, field);
            context.Logger.Info($"  Saved dense semantic field: {fieldPath}");

            string xyzPath = context.ResolveArtifactPath("dense_semantic_labels.xyz");
            SemanticFieldArtifactWriter.WriteSemanticColoredXyz(xyzPath, field);
            context.Logger.Info($"  Saved dense semantic labels: {xyzPath}");

            string residualPath = context.ResolveArtifactPath("dense_residual_routing.json");
            SemanticFieldArtifactWriter.WriteResidualRoutingJson(residualPath, field);
            context.Logger.Info($"  Saved dense residual routing: {residualPath}");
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

        private sealed class SegmentVote
        {
            public SegmentVote(SegmentLabel label)
            {
                Label = label;
            }

            public SegmentLabel Label { get; }
            public int Count { get; private set; }
            private float ConfidenceSum { get; set; }
            public float AverageConfidence => Count == 0 ? 0f : ConfidenceSum / Count;

            public void Add(float confidence)
            {
                ConfidenceSum += confidence;
                Count++;
            }
        }

        private readonly struct PointKey : IEquatable<PointKey>
        {
            private const double Scale = 1_000_000.0;

            private PointKey(long x, long y, long z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            private long X { get; }
            private long Y { get; }
            private long Z { get; }

            public static PointKey From(Point3D point)
            {
                return new PointKey(
                    (long)Math.Round(point.X * Scale),
                    (long)Math.Round(point.Y * Scale),
                    (long)Math.Round(point.Z * Scale));
            }

            public static PointKey From(PointWithNormal point)
            {
                return new PointKey(
                    (long)Math.Round(point.X * Scale),
                    (long)Math.Round(point.Y * Scale),
                    (long)Math.Round(point.Z * Scale));
            }

            public bool Equals(PointKey other) => X == other.X && Y == other.Y && Z == other.Z;
            public override bool Equals(object? obj) => obj is PointKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        }
    }
}
