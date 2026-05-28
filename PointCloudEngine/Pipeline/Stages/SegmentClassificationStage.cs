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
    /// Optional semantic inference step after PCA. The active learned path exports one
    /// reduced scene for the RandLA worker and falls back to Tier-B per segment.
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
            string geometricRulesPath = ResolvePath(Path.Combine("config", "geometric_rules.yaml"));
            TierBThresholds thresholds = File.Exists(geometricRulesPath)
                ? RuleBasedSegmentClassifier.LoadGeometricRuleThresholds(geometricRulesPath)
                : RuleBasedSegmentClassifier.LoadThresholds(thresholdPath);
            context.Logger.Info(File.Exists(geometricRulesPath)
                ? $"  Geometric rules: {geometricRulesPath}"
                : $"  Tier-B thresholds: {thresholdPath}");

            ZBands zBands = ResolveZBands(context);
            var tierBClassifier = new RuleBasedSegmentClassifier(zBands, thresholds);
            context.Logger.Info($"  Tier-B classifier: {tierBClassifier.Name}");

            IReadOnlyList<SegmentClassification> tierBResults = tierBClassifier.Classify(context.SegmentFeatures);
            var tierBBySegment = tierBResults.ToDictionary(c => c.SegmentIndex, c => c);

            RandLaScenePrediction? prediction = null;
            IReadOnlyList<RandLaSegmentVote>? votes = null;

            if (CanAttemptRandLa(context, out string skipReason))
            {
                SceneInteropBundle bundle = ExportSceneBundle(context);
                context.SceneBundle = bundle;
                context.Logger.Info($"  RandLA export: {bundle.SceneDirectory}");
                context.Logger.Info($"  RandLA request metadata: point_count={bundle.PointCount:N0}, geometry_only={bundle.GeometryOnly}, label_space={context.Config.RandLa.LabelSpace}, max_points_per_pass={context.Config.RandLa.MaxPointsPerPass:N0}");

                var sceneClassifier = new RandLaSceneClassifier(context.Config.RandLaEndpoint);
                if (sceneClassifier.TryPredict(
                    bundle,
                    context.Config.Sidecar.CheckpointArea,
                    context.Config.RandLa.LabelSpace,
                    context.Config.RandLa.MaxPointsPerPass,
                    context.Config.RandLa.RequestTimeoutSeconds,
                    out prediction,
                    out string error))
                {
                    context.RandLaPrediction = prediction;
                    context.ActiveCheckpointArea = prediction!.CheckpointArea;
                    context.ActiveCheckpointSnapshot = prediction.CheckpointSnapshot;
                    context.Logger.Info($"  RandLA response: predictions={prediction.Predictions.Count:N0}, label_space={prediction.LabelSpace}, chunked_internally={prediction.ChunkedInternally}");

                    var aggregator = new RandLaSegmentAggregator(
                        context.Config.RandLa.MinimumCoverageRatio,
                        context.Config.RandLa.MinimumWinningVoteRatio,
                        context.Config.RandLa.MinimumMeanConfidence);
                    votes = aggregator.Aggregate(
                        context.Segments!,
                        context.ReducedPointSegmentAssignments!,
                        prediction);
                    LogVoteSummary(context, votes);
                }
                else
                {
                    context.Logger.Info($"  RandLA unavailable for this run: {error}");
                }
            }
            else
            {
                context.Logger.Info($"  RandLA skipped: {skipReason}");
            }

            context.SegmentClassifications = BuildFinalClassifications(
                context,
                tierBBySegment,
                prediction,
                votes);

            context.Logger.Info($"  Predictions: {context.SegmentClassifications.Count:N0} segments");
            LogCounts(context);
            EnsureNoUnknown(context);
            WriteClassificationArtifacts(context);
        }

        private static bool CanAttemptRandLa(PipelineContext context, out string reason)
        {
            if (!context.SidecarAvailable)
            {
                reason = "worker unavailable";
                return false;
            }

            if (context.ReducedCloud == null || context.ReducedCloud.Count == 0)
            {
                reason = "reduced cloud unavailable";
                return false;
            }

            if (context.Segments == null || context.Segments.Count == 0)
            {
                reason = "segments unavailable";
                return false;
            }

            if (context.ReducedPointSegmentAssignments == null ||
                context.ReducedPointSegmentAssignments.Length != context.ReducedCloud.Count)
            {
                reason = "point-to-segment assignment map unavailable";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private static SceneInteropBundle ExportSceneBundle(PipelineContext context)
        {
            PointCloud reducedCloud = context.ReducedCloud
                ?? throw new InvalidOperationException("ReducedCloud is required before exporting the RandLA scene bundle.");

            string bundleDirectory = context.ResolveArtifactPath("scene_bundle");
            return SceneInteropArtifactWriter.WriteReducedSceneBundle(bundleDirectory, reducedCloud);
        }

        private static IReadOnlyList<SegmentClassification> BuildFinalClassifications(
            PipelineContext context,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            RandLaScenePrediction? prediction,
            IReadOnlyList<RandLaSegmentVote>? votes)
        {
            var results = new List<SegmentClassification>(context.SegmentFeatures!.Count);
            Dictionary<int, RandLaSegmentVote>? votesBySegment = votes?.ToDictionary(v => v.SegmentIndex, v => v);

            foreach (SegmentFeatures feature in context.SegmentFeatures)
            {
                if (!tierBBySegment.TryGetValue(feature.SegmentIndex, out SegmentClassification? tierB))
                {
                    throw new InvalidOperationException($"Missing Tier-B classification for segment {feature.SegmentIndex}.");
                }

                if (votesBySegment != null &&
                    votesBySegment.TryGetValue(feature.SegmentIndex, out RandLaSegmentVote? vote) &&
                    vote.Accepted &&
                    vote.WinningLabel.HasValue)
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = feature.SegmentIndex,
                        Label = vote.WinningLabel.Value,
                        Confidence = vote.MeanConfidence,
                        Source = "randla",
                        RandLaLabelSpace = prediction?.LabelSpace,
                        CheckpointArea = prediction?.CheckpointArea,
                        CheckpointSnapshot = prediction?.CheckpointSnapshot,
                        EvidenceSummary = $"accepted randla vote: coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}"
                    });
                    continue;
                }

                string fallbackReason = "worker unavailable or not requested";
                if (votesBySegment != null && votesBySegment.TryGetValue(feature.SegmentIndex, out RandLaSegmentVote? rejectedVote))
                {
                    fallbackReason = rejectedVote.RejectionReason;
                }
                else if (prediction != null)
                {
                    fallbackReason = "segment vote unavailable after learned response";
                }

                results.Add(new SegmentClassification
                {
                    SegmentIndex = tierB.SegmentIndex,
                    Label = tierB.Label,
                    Confidence = tierB.Confidence,
                    Source = "tier_b",
                    RandLaLabelSpace = prediction?.LabelSpace,
                    CheckpointArea = prediction?.CheckpointArea ?? context.ActiveCheckpointArea,
                    CheckpointSnapshot = prediction?.CheckpointSnapshot ?? context.ActiveCheckpointSnapshot,
                    EvidenceSummary = $"tier_b fallback: {fallbackReason}"
                });
            }

            return results;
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

        private static void LogVoteSummary(PipelineContext context, IReadOnlyList<RandLaSegmentVote> votes)
        {
            int accepted = 0;
            int rejected = 0;
            foreach (RandLaSegmentVote vote in votes)
            {
                if (vote.Accepted)
                {
                    accepted++;
                }
                else
                {
                    rejected++;
                }
            }

            context.Logger.Info($"  RandLA segment votes: accepted={accepted:N0}, rejected={rejected:N0}");
        }

        private static void LogCounts(PipelineContext context)
        {
            var counts = new Dictionary<SegmentLabel, int>();
            int randLaCount = 0;
            int tierBCount = 0;
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                counts.TryGetValue(classification.Label, out int count);
                counts[classification.Label] = count + 1;

                if (string.Equals(classification.Source, "randla", StringComparison.OrdinalIgnoreCase))
                {
                    randLaCount++;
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

            context.Logger.Info($"  provenance randla: {randLaCount:N0}");
            context.Logger.Info($"  provenance tier_b: {tierBCount:N0}");
        }

        private static void EnsureNoUnknown(PipelineContext context)
        {
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                if (classification.Label == SegmentLabel.Unknown)
                {
                    throw new InvalidOperationException("Final classification produced Unknown labels.");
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

            string xyzPath = context.ResolveArtifactPath("semantic_candidates.xyz");
            SemanticFieldArtifactWriter.WriteCandidateColoredXyz(xyzPath, context.Segments, classifications);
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
