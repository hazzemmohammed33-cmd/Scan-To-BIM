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
        public string Name => "Segment classification";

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

            if (context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Geometry)
            {
                context.Logger.Info("  RandLA skipped: classification mode geometry");
            }
            else if (CanAttemptRandLa(context, out string skipReason))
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
                    context.LearnedInferenceDegraded = true;
                    context.LearnedInferenceDegradedReason = error;
                    context.Logger.Info($"  RandLA unavailable for this run: {error}");
                    if (context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Model)
                    {
                        throw new InvalidOperationException($"Model-only classification requires RandLA evidence: {error}");
                    }
                }
            }
            else
            {
                context.LearnedInferenceDegraded = true;
                context.LearnedInferenceDegradedReason = skipReason;
                context.Logger.Info($"  RandLA skipped: {skipReason}");
                if (context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Model)
                {
                    throw new InvalidOperationException($"Model-only classification requires RandLA evidence: {skipReason}");
                }
            }

            context.SegmentClassifications = context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Model
                ? BuildModelOnlyClassifications(context, prediction, votes)
                : BuildFinalClassifications(
                    context,
                    tierBBySegment,
                    thresholds,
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

        private static IReadOnlyList<SegmentClassification> BuildModelOnlyClassifications(
            PipelineContext context,
            RandLaScenePrediction? prediction,
            IReadOnlyList<RandLaSegmentVote>? votes)
        {
            if (prediction == null)
            {
                throw new InvalidOperationException("Model-only classification requires a RandLA prediction.");
            }

            if (votes == null)
            {
                throw new InvalidOperationException("Model-only classification requires RandLA segment votes.");
            }

            var results = new List<SegmentClassification>(votes.Count);
            foreach (RandLaSegmentVote vote in votes)
            {
                bool hasMappedLabel = vote.WinningLabel.HasValue;
                SegmentLabel label = hasMappedLabel && vote.Accepted
                    ? vote.WinningLabel!.Value
                    : SegmentLabel.ReviewRequired;

                results.Add(new SegmentClassification
                {
                    SegmentIndex = vote.SegmentIndex,
                    Label = label,
                    Confidence = vote.MeanConfidence,
                    Source = "randla_model_only",
                    DecisionTier = "model_only",
                    FusionOutcome = vote.Accepted
                        ? "model_only_accepted"
                        : "model_only_review_required",
                    PromotionStatus = "review_only",
                    ResidualReason = vote.Accepted ? string.Empty : vote.RejectionReason,
                    MethodIds = new[] { "classification.randla_model_only" },
                    LearnedEvidenceStatus = vote.Status,
                    LearnedCoverageRatio = vote.CoverageRatio,
                    LearnedWinningVoteRatio = vote.WinningVoteRatio,
                    LearnedMeanConfidence = vote.MeanConfidence,
                    LearnedWinningRawClassId = vote.WinningRawClassId,
                    LearnedWinningRawClassName = vote.WinningRawClassName,
                    LearnedMappedLabel = vote.WinningLabel,
                    LearnedTopCompetingClasses = vote.TopCompetingClasses,
                    GeometryPlausibilityStatus = "not_applied_model_only",
                    FallbackReason = vote.Accepted ? null : vote.RejectionReason,
                    RandLaLabelSpace = prediction.LabelSpace,
                    CheckpointArea = prediction.CheckpointArea,
                    CheckpointSnapshot = prediction.CheckpointSnapshot,
                    EvidenceSummary = hasMappedLabel
                        ? $"model-only vote: coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}"
                        : $"model-only vote requires review: {vote.RejectionReason}"
                });
            }

            return results;
        }

        private static IReadOnlyList<SegmentClassification> PromoteFinalWindowBridges(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications,
            TierBThresholds thresholds)
        {
            var featureBySegment = features.ToDictionary(feature => feature.SegmentIndex);
            var windowAnchors = classifications
                .Where(classification => classification.Label == SegmentLabel.Window)
                .Select(classification => featureBySegment.TryGetValue(
                    classification.SegmentIndex,
                    out SegmentFeatures? feature)
                    ? feature
                    : null)
                .Where(feature => feature != null)
                .Select(feature => feature!)
                .ToArray();

            if (windowAnchors.Length < 2)
            {
                return classifications;
            }

            return classifications
                .Select(classification =>
                {
                    if (classification.Label == SegmentLabel.Window ||
                        !featureBySegment.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature) ||
                        feature.PointCount > thresholds.WindowSecondaryBridgeMaxPointCount ||
                        Math.Abs(feature.NormalZ) > thresholds.WindowSecondarySmallFragmentMaxAbsNormalZ)
                    {
                        return classification;
                    }

                    var nearbyAnchors = windowAnchors
                        .Where(anchor =>
                            anchor.SegmentIndex != feature.SegmentIndex &&
                            BoundingBoxDistance(feature, anchor) <= thresholds.WindowSecondaryBridgeMaxDistanceM)
                        .ToArray();
                    if (nearbyAnchors.Length < 2)
                    {
                        return classification;
                    }

                    for (int i = 0; i < nearbyAnchors.Length - 1; i++)
                    {
                        for (int j = i + 1; j < nearbyAnchors.Length; j++)
                        {
                            if (!IsCoplanarWindowBridge(
                                feature,
                                nearbyAnchors[i],
                                nearbyAnchors[j],
                                thresholds.WindowSecondaryBridgeMaxDistanceM))
                            {
                                continue;
                            }

                            return WithFinalWindowBridgePromotion(classification);
                        }
                    }

                    return classification;
                })
                .ToArray();
        }

        private static SegmentClassification WithFinalWindowBridgePromotion(
            SegmentClassification classification) => new()
        {
            SegmentIndex = classification.SegmentIndex,
            Label = SegmentLabel.Window,
            Confidence = Math.Max(classification.Confidence, 0.61f),
            Source = "fusion",
            DecisionTier = classification.DecisionTier,
            FusionOutcome = "final_window_bridge_contagion",
            ResidualReason = classification.ResidualReason,
            PromotionStatus = classification.PromotionStatus,
            MethodIds = classification.MethodIds
                .Concat(["classify.final_window_bridge_contagion"])
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            ContextEvidence = classification.ContextEvidence,
            LearnedEvidenceStatus = classification.LearnedEvidenceStatus,
            LearnedCoverageRatio = classification.LearnedCoverageRatio,
            LearnedWinningVoteRatio = classification.LearnedWinningVoteRatio,
            LearnedMeanConfidence = classification.LearnedMeanConfidence,
            LearnedWinningRawClassId = classification.LearnedWinningRawClassId,
            LearnedWinningRawClassName = classification.LearnedWinningRawClassName,
            LearnedMappedLabel = classification.LearnedMappedLabel,
            LearnedTopCompetingClasses = classification.LearnedTopCompetingClasses,
            GeometryPlausibilityStatus = "plausible_final_window_bridge",
            FallbackReason = "small coplanar segment sandwiched between two final window segments",
            RandLaLabelSpace = classification.RandLaLabelSpace,
            CheckpointArea = classification.CheckpointArea,
            CheckpointSnapshot = classification.CheckpointSnapshot,
            EvidenceSummary = "final window bridge contagion: small coplanar segment lies between two final window segments"
        };

        private static IReadOnlyList<SegmentClassification> BuildFinalClassifications(
            PipelineContext context,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            TierBThresholds thresholds,
            RandLaScenePrediction? prediction,
            IReadOnlyList<RandLaSegmentVote>? votes)
        {
            var results = new List<SegmentClassification>(context.SegmentFeatures!.Count);
            IReadOnlyDictionary<int, SegmentFeatures> featuresBySegment = context.SegmentFeatures.ToDictionary(feature => feature.SegmentIndex);
            Dictionary<int, RandLaSegmentVote>? votesBySegment = votes?.ToDictionary(v => v.SegmentIndex, v => v);
            IReadOnlyList<SegmentFeatures> randLaWindowEvidenceAnchors = BuildRandLaWindowEvidenceAnchors(
                context.SegmentFeatures!,
                votes,
                context.Config.RandLa.MinimumCoverageRatio,
                context.Config.RandLa.MinimumMeanConfidence,
                context.Config.RandLa.MinimumWinningVoteRatio);

            foreach (SegmentFeatures feature in context.SegmentFeatures)
            {
                if (!tierBBySegment.TryGetValue(feature.SegmentIndex, out SegmentClassification? tierB))
                {
                    throw new InvalidOperationException($"Missing Tier-B classification for segment {feature.SegmentIndex}.");
                }

                if (votesBySegment != null &&
                    votesBySegment.TryGetValue(feature.SegmentIndex, out RandLaSegmentVote? vote) &&
                    vote.WinningLabel.HasValue)
                {
                    bool modelPriorityAccepted =
                        vote.Accepted ||
                        IsSoftModelPriorityVote(vote, context.Config.RandLa);

                    if (modelPriorityAccepted &&
                        BoardCompletion.TryComplete(feature, vote, out BoardCompletionEvidence boardEvidence))
                    {
                        results.Add(new SegmentClassification
                        {
                            SegmentIndex = feature.SegmentIndex,
                            Label = SegmentLabel.ReviewRequired,
                            Confidence = vote.MeanConfidence,
                            Source = "randla_geometry_completion",
                            FusionOutcome = "board_completed_for_review",
                            LearnedEvidenceStatus = vote.Status,
                            LearnedCoverageRatio = vote.CoverageRatio,
                            LearnedWinningVoteRatio = vote.WinningVoteRatio,
                            LearnedMeanConfidence = vote.MeanConfidence,
                            LearnedWinningRawClassId = vote.WinningRawClassId,
                            LearnedWinningRawClassName = vote.WinningRawClassName,
                            LearnedMappedLabel = vote.WinningLabel,
                            LearnedTopCompetingClasses = vote.TopCompetingClasses,
                            GeometryPlausibilityStatus = "plausible_board_completion",
                            RandLaLabelSpace = prediction?.LabelSpace,
                            CheckpointArea = prediction?.CheckpointArea,
                            CheckpointSnapshot = prediction?.CheckpointSnapshot,
                            EvidenceSummary = $"board completion: {boardEvidence.CompletionReason}; filled_gap_ratio={boardEvidence.FilledGapRatio:F2}; extent=[{boardEvidence.RectangularExtent.MinX:F3},{boardEvidence.RectangularExtent.MinY:F3},{boardEvidence.RectangularExtent.MinZ:F3}]..[{boardEvidence.RectangularExtent.MaxX:F3},{boardEvidence.RectangularExtent.MaxY:F3},{boardEvidence.RectangularExtent.MaxZ:F3}]"
                        });
                        continue;
                    }

                    if (modelPriorityAccepted &&
                        (IsModelPriorityLabel(vote.WinningLabel.Value) ||
                         IsGeometryDoorOrWindowRejectedByModel(tierB.Label, vote.WinningLabel.Value)))
                    {
                        results.Add(BuildModelPriorityClassification(
                            feature,
                            tierB,
                            vote,
                            prediction));
                        continue;
                    }

                    if (vote.Accepted && vote.WinningLabel.Value != SegmentLabel.Clutter)
                    {
                        RandLaGeometryPlausibilityResult plausibility =
                            RandLaGeometryPlausibility.Evaluate(vote.WinningLabel.Value, feature);
                        if (plausibility.IsPlausible)
                        {
                            string fusionOutcome = BuildAcceptedRandLaFusionOutcome(vote.WinningLabel.Value, tierB.Label);
                            results.Add(new SegmentClassification
                            {
                                SegmentIndex = feature.SegmentIndex,
                                Label = vote.WinningLabel.Value,
                                Confidence = vote.MeanConfidence,
                                Source = "randla",
                                FusionOutcome = fusionOutcome,
                                LearnedEvidenceStatus = vote.Status,
                                LearnedCoverageRatio = vote.CoverageRatio,
                                LearnedWinningVoteRatio = vote.WinningVoteRatio,
                                LearnedMeanConfidence = vote.MeanConfidence,
                                LearnedWinningRawClassId = vote.WinningRawClassId,
                                LearnedWinningRawClassName = vote.WinningRawClassName,
                                LearnedMappedLabel = vote.WinningLabel,
                                LearnedTopCompetingClasses = vote.TopCompetingClasses,
                                GeometryPlausibilityStatus = plausibility.Status,
                                RandLaLabelSpace = prediction?.LabelSpace,
                                CheckpointArea = prediction?.CheckpointArea,
                                CheckpointSnapshot = prediction?.CheckpointSnapshot,
                                EvidenceSummary = BuildAcceptedRandLaEvidenceSummary(vote, tierB.Label, fusionOutcome)
                            });
                            continue;
                        }
                    }
                }

                string fallbackReason = "worker unavailable or not requested";
                RandLaSegmentVote? fallbackVote = null;
                if (votesBySegment != null && votesBySegment.TryGetValue(feature.SegmentIndex, out RandLaSegmentVote? rejectedVote))
                {
                    fallbackVote = rejectedVote;
                    fallbackReason = rejectedVote.RejectionReason;
                    if (rejectedVote.Accepted && rejectedVote.WinningLabel.HasValue)
                    {
                        fallbackReason = RandLaGeometryPlausibility
                            .Evaluate(rejectedVote.WinningLabel.Value, feature)
                            .Reason;
                    }
                }
                else if (prediction != null)
                {
                    fallbackReason = "segment vote unavailable after learned response";
                }
                else if (!string.IsNullOrWhiteSpace(context.LearnedInferenceDegradedReason))
                {
                    fallbackReason = $"learned inference unavailable: {context.LearnedInferenceDegradedReason}";
                }

                if (prediction != null &&
                    votesBySegment != null &&
                    tierB.Label == SegmentLabel.Door &&
                    (fallbackVote?.Accepted != true || fallbackVote.WinningLabel != SegmentLabel.Door))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.ReviewRequired,
                        Confidence = Math.Min(tierB.Confidence, 0.58f),
                        Source = "fusion",
                        FusionOutcome = "geometry_door_without_model_support",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = fallbackVote?.WinningLabel == null
                            ? null
                            : RandLaGeometryPlausibility.Evaluate(fallbackVote.WinningLabel.Value, feature).Status,
                        FallbackReason = "geometry door is unsupported by model door evidence",
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = "door rejected: geometry door has no matching model door evidence"
                    });
                    continue;
                }

                if (prediction != null &&
                    fallbackVote != null &&
                    IsStrongRandLaWindowEvidence(
                        fallbackVote,
                        context.Config.RandLa.MinimumCoverageRatio,
                        context.Config.RandLa.MinimumMeanConfidence,
                        context.Config.RandLa.MinimumWinningVoteRatio))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.Window,
                        Confidence = fallbackVote.MeanConfidence,
                        Source = "randla",
                        FusionOutcome = "randla_window_authority",
                        LearnedEvidenceStatus = fallbackVote.Status,
                        LearnedCoverageRatio = fallbackVote.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote.TopCompetingClasses,
                        GeometryPlausibilityStatus = "randla_window_authority",
                        FallbackReason = fallbackReason,
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = $"randla window authority below final override vote: coverage={fallbackVote.CoverageRatio:F2}; vote_ratio={fallbackVote.WinningVoteRatio:F2}; mean_confidence={fallbackVote.MeanConfidence:F2}; mapped_points={fallbackVote.MappedPredictionCount}/{fallbackVote.SegmentPointCount}"
                    });
                    continue;
                }

                if (prediction != null &&
                    votesBySegment != null &&
                    IsGeometryOnlyStructuralLabel(tierB.Label))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.ReviewRequired,
                        Confidence = Math.Min(tierB.Confidence, 0.58f),
                        Source = "fusion",
                        FusionOutcome = "geometry_structural_without_learned_support",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = fallbackVote?.WinningLabel == null
                            ? null
                            : RandLaGeometryPlausibility.Evaluate(fallbackVote.WinningLabel.Value, feature).Status,
                        FallbackReason = "geometry-only beam/column is not supported by accepted RandLA evidence",
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = $"structural review: geometric {tierB.Label} requires accepted RandLA beam/column support"
                    });
                    continue;
                }

                if (prediction != null &&
                    tierB.Label == SegmentLabel.Window &&
                    votesBySegment != null &&
                    randLaWindowEvidenceAnchors.Count > 0 &&
                    !IsNearRandLaWindowEvidence(feature, randLaWindowEvidenceAnchors, thresholds))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.Clutter,
                        Confidence = Math.Min(tierB.Confidence, 0.58f),
                        Source = "fusion",
                        FusionOutcome = "geometry_window_without_learned_neighbor",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = fallbackVote?.WinningLabel == null
                            ? null
                            : RandLaGeometryPlausibility.Evaluate(fallbackVote.WinningLabel.Value, feature).Status,
                        FallbackReason = "geometry-only window is isolated from RandLA window evidence",
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = $"window rejected: no RandLA window evidence within {WindowNeighborhoodDistance(thresholds):F2}m"
                    });
                    continue;
                }

                if (prediction != null &&
                    votesBySegment != null &&
                    TryPromoteSmallWindowBridge(
                        feature,
                        tierB,
                        featuresBySegment,
                        tierBBySegment,
                        randLaWindowEvidenceAnchors,
                        thresholds,
                        out SegmentClassification? bridgeClassification))
                {
                    results.Add(bridgeClassification!);
                    continue;
                }

                if (prediction != null &&
                    tierB.Label == SegmentLabel.Window &&
                    votesBySegment != null &&
                    randLaWindowEvidenceAnchors.Count > 0 &&
                    IsNearRandLaWindowEvidence(feature, randLaWindowEvidenceAnchors, thresholds))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = tierB.Label,
                        Confidence = tierB.Confidence,
                        Source = "fusion",
                        FusionOutcome = "geometry_window_near_learned_window",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = fallbackVote?.WinningLabel == null
                            ? null
                            : RandLaGeometryPlausibility.Evaluate(fallbackVote.WinningLabel.Value, feature).Status,
                        FallbackReason = fallbackReason,
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = $"geometry window retained: RandLA window evidence neighbor within {WindowNeighborhoodDistance(thresholds):F2}m"
                    });
                    continue;
                }

                if (prediction != null &&
                    votesBySegment != null &&
                    randLaWindowEvidenceAnchors.Count > 0 &&
                    !HasAcceptedClutterVote(fallbackVote) &&
                    IsWindowCompletionCandidateLabel(tierB.Label) &&
                    TryFindWindowAnchorCompletionSupport(
                        feature,
                        randLaWindowEvidenceAnchors,
                        thresholds,
                        out SegmentFeatures? completionAnchor,
                        out float completionDistance,
                        out float completionVerticalOverlapRatio,
                        out string completionReason))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.Window,
                        Confidence = Math.Max(tierB.Confidence, 0.62f),
                        Source = "fusion",
                        FusionOutcome = "randla_window_anchor_geometry_completion",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = "plausible_window_anchor_completion",
                        FallbackReason = fallbackReason,
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = $"window anchor completion: anchor_segment={completionAnchor.SegmentIndex}; distance={completionDistance:F2}m; vertical_overlap={completionVerticalOverlapRatio:F2}; reason={completionReason}"
                    });
                    continue;
                }

                if (prediction != null &&
                    votesBySegment != null &&
                    randLaWindowEvidenceAnchors.Count > 0 &&
                    !HasAcceptedClutterVote(fallbackVote) &&
                    IsWindowCompletionCandidateLabel(tierB.Label) &&
                    IsNearRandLaWindowEvidence(feature, randLaWindowEvidenceAnchors, thresholds))
                {
                    results.Add(new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.ReviewRequired,
                        Confidence = Math.Min(Math.Max(tierB.Confidence, 0.50f), 0.58f),
                        Source = "fusion",
                        FusionOutcome = "occluded_window_span_review_required",
                        LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                        LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                        LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                        LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                        LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                        LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                        LearnedMappedLabel = fallbackVote?.WinningLabel,
                        LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                        GeometryPlausibilityStatus = "occluded_window_boundary_insufficient",
                        FallbackReason = "occluded_window_span_uncertain",
                        RandLaLabelSpace = prediction.LabelSpace,
                        CheckpointArea = prediction.CheckpointArea,
                        CheckpointSnapshot = prediction.CheckpointSnapshot,
                        EvidenceSummary = "occluded window review: nearby learned window evidence exists, but strong non-color boundary support is insufficient for completion"
                    });
                    continue;
                }

                results.Add(new SegmentClassification
                {
                    SegmentIndex = tierB.SegmentIndex,
                    Label = tierB.Label,
                    Confidence = tierB.Confidence,
                    Source = "tier_b",
                    FusionOutcome = BuildFallbackOutcome(fallbackVote),
                    LearnedEvidenceStatus = fallbackVote?.Status ?? "unavailable",
                    LearnedCoverageRatio = fallbackVote?.CoverageRatio,
                    LearnedWinningVoteRatio = fallbackVote?.WinningVoteRatio,
                    LearnedMeanConfidence = fallbackVote?.MeanConfidence,
                    LearnedWinningRawClassId = fallbackVote?.WinningRawClassId,
                    LearnedWinningRawClassName = fallbackVote?.WinningRawClassName,
                    LearnedMappedLabel = fallbackVote?.WinningLabel,
                    LearnedTopCompetingClasses = fallbackVote?.TopCompetingClasses ?? Array.Empty<RandLaCompetingClassSummary>(),
                    GeometryPlausibilityStatus = fallbackVote?.WinningLabel == null
                        ? null
                        : RandLaGeometryPlausibility.Evaluate(fallbackVote.WinningLabel.Value, feature).Status,
                    FallbackReason = fallbackReason,
                    RandLaLabelSpace = prediction?.LabelSpace,
                    CheckpointArea = prediction?.CheckpointArea ?? context.ActiveCheckpointArea,
                    CheckpointSnapshot = prediction?.CheckpointSnapshot ?? context.ActiveCheckpointSnapshot,
                    EvidenceSummary = $"tier_b fallback: {fallbackReason}"
                });
            }

            return PromoteFinalWindowBridges(
                context.SegmentFeatures,
                results,
                thresholds);
        }

        private static bool IsWallLikeGeometry(SegmentLabel label) =>
            label == SegmentLabel.Wall ||
            label == SegmentLabel.WallCandidate ||
            label == SegmentLabel.FinishSurface ||
            label == SegmentLabel.FinishSurfaceCandidate;

        private static bool IsModelPriorityLabel(SegmentLabel label) =>
            label == SegmentLabel.Door ||
            label == SegmentLabel.Beam ||
            label == SegmentLabel.Column ||
            label == SegmentLabel.Wall ||
            label == SegmentLabel.Window ||
            label == SegmentLabel.Floor;

        private static bool IsGeometryDoorOrWindowRejectedByModel(SegmentLabel geometryLabel, SegmentLabel learnedLabel) =>
            learnedLabel != SegmentLabel.Clutter &&
            ((geometryLabel == SegmentLabel.Door && learnedLabel != SegmentLabel.Door) ||
             (geometryLabel == SegmentLabel.Window && learnedLabel != SegmentLabel.Window));

        private static bool IsSoftModelPriorityVote(RandLaSegmentVote vote, RandLaInferenceConfig config) =>
            vote.WinningLabel.HasValue &&
            IsModelPriorityLabel(vote.WinningLabel.Value) &&
            vote.WinningLabel.Value != SegmentLabel.Clutter &&
            vote.CoverageRatio >= config.MinimumCoverageRatio &&
            vote.MeanConfidence >= config.MinimumMeanConfidence &&
            vote.WinningVoteRatio >= 0.30f;

        private static bool HasAcceptedClutterVote(RandLaSegmentVote? vote) =>
            vote?.Accepted == true && vote.WinningLabel == SegmentLabel.Clutter;

        private static SegmentClassification BuildModelPriorityClassification(
            SegmentFeatures feature,
            SegmentClassification tierB,
            RandLaSegmentVote vote,
            RandLaScenePrediction? prediction)
        {
            SegmentLabel learnedLabel = vote.WinningLabel!.Value;
            RandLaGeometryPlausibilityResult plausibility =
                RandLaGeometryPlausibility.Evaluate(learnedLabel, feature);
            string fusionOutcome = BuildModelPriorityFusionOutcome(learnedLabel, tierB.Label);

            return new SegmentClassification
            {
                SegmentIndex = feature.SegmentIndex,
                Label = learnedLabel,
                Confidence = vote.MeanConfidence,
                Source = "randla",
                FusionOutcome = fusionOutcome,
                LearnedEvidenceStatus = vote.Status,
                LearnedCoverageRatio = vote.CoverageRatio,
                LearnedWinningVoteRatio = vote.WinningVoteRatio,
                LearnedMeanConfidence = vote.MeanConfidence,
                LearnedWinningRawClassId = vote.WinningRawClassId,
                LearnedWinningRawClassName = vote.WinningRawClassName,
                LearnedMappedLabel = vote.WinningLabel,
                LearnedTopCompetingClasses = vote.TopCompetingClasses,
                GeometryPlausibilityStatus = plausibility.Status,
                FallbackReason = BuildModelPriorityFallbackReason(vote, plausibility),
                RandLaLabelSpace = prediction?.LabelSpace,
                CheckpointArea = prediction?.CheckpointArea,
                CheckpointSnapshot = prediction?.CheckpointSnapshot,
                EvidenceSummary = BuildModelPriorityEvidenceSummary(vote, tierB.Label, fusionOutcome, plausibility)
            };
        }

        private static string BuildModelPriorityFusionOutcome(SegmentLabel learnedLabel, SegmentLabel geometryLabel)
        {
            if (learnedLabel == geometryLabel)
            {
                return "learned_priority_agreement";
            }

            if (geometryLabel == SegmentLabel.Door && learnedLabel != SegmentLabel.Door)
            {
                return "learned_door_rejects_geometry_door";
            }

            if (geometryLabel == SegmentLabel.Window && learnedLabel != SegmentLabel.Window)
            {
                return "learned_window_rejects_geometry_window";
            }

            if (learnedLabel == SegmentLabel.Window && IsWallLikeGeometry(geometryLabel))
            {
                return "learned_window_overrides_geometry_wall";
            }

            return learnedLabel switch
            {
                SegmentLabel.Door => "learned_door_priority_override",
                SegmentLabel.Beam => "learned_beam_priority_override",
                SegmentLabel.Column => "learned_column_priority_override",
                SegmentLabel.Wall => "learned_wall_priority_override",
                SegmentLabel.Window => "learned_window_priority_override",
                SegmentLabel.Floor => "learned_floor_priority_preserved",
                _ => "learned_model_rejects_geometry_false_positive"
            };
        }

        private static string? BuildModelPriorityFallbackReason(
            RandLaSegmentVote vote,
            RandLaGeometryPlausibilityResult plausibility)
        {
            var reasons = new List<string>();
            if (!plausibility.IsPlausible)
            {
                reasons.Add($"accepted model segment label retained; geometry plausibility audit: {plausibility.Reason}");
            }

            if (!vote.Accepted && !string.IsNullOrWhiteSpace(vote.RejectionReason))
            {
                reasons.Add($"soft model-priority label retained below strict vote gate: {vote.RejectionReason}");
            }

            return reasons.Count == 0
                ? null
                : string.Join("; ", reasons);
        }

        private static string BuildModelPriorityEvidenceSummary(
            RandLaSegmentVote vote,
            SegmentLabel geometryLabel,
            string fusionOutcome,
            RandLaGeometryPlausibilityResult plausibility)
        {
            string decision = fusionOutcome switch
            {
                "learned_door_rejects_geometry_door" => "geometry door rejected",
                "learned_window_rejects_geometry_window" => "geometry window rejected",
                _ => "model label retained"
            };

            return $"accepted model segment vote: {decision}; outcome={fusionOutcome}; geometry_label={geometryLabel}; status={vote.Status}; accepted={vote.Accepted}; coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}; geometry_plausibility={plausibility.Status}";
        }

        private static string BuildAcceptedRandLaFusionOutcome(SegmentLabel learnedLabel, SegmentLabel geometryLabel)
        {
            if (learnedLabel == geometryLabel)
            {
                return "learned_and_geometry_agree";
            }

            if (learnedLabel == SegmentLabel.Window && IsWallLikeGeometry(geometryLabel))
            {
                return "learned_window_overrides_geometry_wall";
            }

            if (learnedLabel == SegmentLabel.Wall && geometryLabel == SegmentLabel.Door)
            {
                return "learned_door_rejects_geometry_door";
            }

            if (learnedLabel == SegmentLabel.Wall && geometryLabel == SegmentLabel.Window)
            {
                return "learned_window_rejects_geometry_window";
            }

            return "learned_accepted_after_geometry_check";
        }

        private static string BuildAcceptedRandLaEvidenceSummary(
            RandLaSegmentVote vote,
            SegmentLabel geometryLabel,
            string fusionOutcome)
        {
            string voteSummary = $"coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}";
            return fusionOutcome switch
            {
                "learned_door_rejects_geometry_door" => $"geometry door rejected by accepted randla {vote.WinningLabel}: {voteSummary}",
                "learned_window_rejects_geometry_window" => $"geometry window rejected by accepted randla {vote.WinningLabel}: {voteSummary}",
                _ => $"accepted randla vote over geometry {geometryLabel}: {voteSummary}"
            };
        }

        private static bool IsWindowCompletionCandidateLabel(SegmentLabel label) =>
            IsWallLikeGeometry(label) ||
            label == SegmentLabel.ReviewRequired;

        private static bool IsGeometryOnlyStructuralLabel(SegmentLabel label) =>
            label == SegmentLabel.Beam ||
            label == SegmentLabel.Column;

        private static IReadOnlyList<SegmentFeatures> BuildRandLaWindowEvidenceAnchors(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<RandLaSegmentVote>? votes,
            float minimumCoverageRatio,
            float minimumMeanConfidence,
            float minimumWinningVoteRatio)
        {
            if (votes == null)
            {
                return Array.Empty<SegmentFeatures>();
            }

            float softVoteRatio = Math.Min(minimumWinningVoteRatio, 0.45f);
            var featureByIndex = features.ToDictionary(feature => feature.SegmentIndex, feature => feature);
            return votes
                .Where(vote =>
                    vote.WinningLabel == SegmentLabel.Window &&
                    vote.CoverageRatio >= minimumCoverageRatio &&
                    vote.MeanConfidence >= minimumMeanConfidence &&
                    vote.WinningVoteRatio >= softVoteRatio)
                .Select(vote => featureByIndex.TryGetValue(vote.SegmentIndex, out SegmentFeatures? feature)
                    ? feature
                    : null)
                .Where(feature => feature != null)
                .Select(feature => feature!)
                .ToArray();
        }

        private static bool IsStrongRandLaWindowEvidence(
            RandLaSegmentVote vote,
            float minimumCoverageRatio,
            float minimumMeanConfidence,
            float minimumWinningVoteRatio)
        {
            float softVoteRatio = Math.Min(minimumWinningVoteRatio, 0.45f);
            return vote.WinningLabel == SegmentLabel.Window &&
                   vote.CoverageRatio >= minimumCoverageRatio &&
                   vote.MeanConfidence >= minimumMeanConfidence &&
                   vote.WinningVoteRatio >= softVoteRatio;
        }

        private static bool IsNearRandLaWindowEvidence(
            SegmentFeatures feature,
            IReadOnlyList<SegmentFeatures> randLaWindowEvidenceAnchors,
            TierBThresholds thresholds)
        {
            float maxDistance = WindowNeighborhoodDistance(thresholds);
            foreach (SegmentFeatures anchor in randLaWindowEvidenceAnchors)
            {
                if (anchor.SegmentIndex == feature.SegmentIndex)
                {
                    return true;
                }

                if (BoundingBoxDistance(feature, anchor) <= maxDistance &&
                    RangesOverlap(feature.MinZ, feature.MaxZ, anchor.MinZ, anchor.MaxZ, maxDistance + 0.20f))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryPromoteSmallWindowBridge(
            SegmentFeatures feature,
            SegmentClassification tierB,
            IReadOnlyDictionary<int, SegmentFeatures> featuresBySegment,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            IReadOnlyList<SegmentFeatures> randLaWindowEvidenceAnchors,
            TierBThresholds thresholds,
            out SegmentClassification? classification)
        {
            classification = null;
            if (feature.PointCount > thresholds.WindowSecondaryBridgeMaxPointCount)
            {
                return false;
            }

            if (Math.Abs(feature.NormalZ) > thresholds.WindowSecondarySmallFragmentMaxAbsNormalZ)
            {
                return false;
            }

            float maxGap = thresholds.WindowSecondaryBridgeMaxDistanceM;
            var anchors = new List<SegmentFeatures>();

            foreach (SegmentFeatures anchor in randLaWindowEvidenceAnchors)
            {
                if (anchor.SegmentIndex != feature.SegmentIndex &&
                    BoundingBoxDistance(feature, anchor) <= maxGap)
                {
                    anchors.Add(anchor);
                }
            }

            foreach (SegmentClassification candidate in tierBBySegment.Values)
            {
                if (candidate.SegmentIndex == feature.SegmentIndex || candidate.Label != SegmentLabel.Window)
                {
                    continue;
                }

                if (!featuresBySegment.TryGetValue(candidate.SegmentIndex, out SegmentFeatures? anchorFeature))
                {
                    continue;
                }

                if (BoundingBoxDistance(feature, anchorFeature) <= maxGap)
                {
                    anchors.Add(anchorFeature);
                }
            }

            anchors = anchors
                .DistinctBy(anchor => anchor.SegmentIndex)
                .ToList();

            if (anchors.Count < 2)
            {
                return false;
            }

            for (int i = 0; i < anchors.Count - 1; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    if (!IsCoplanarWindowBridge(feature, anchors[i], anchors[j], maxGap))
                    {
                        continue;
                    }

                    classification = new SegmentClassification
                    {
                        SegmentIndex = tierB.SegmentIndex,
                        Label = SegmentLabel.Window,
                        Confidence = Math.Max(tierB.Confidence, 0.61f),
                        Source = "fusion",
                        FusionOutcome = "geometry_window_bridge_between_window_segments",
                        LearnedEvidenceStatus = "bridge_window_promotion",
                        PromotionStatus = "review_only",
                        GeometryPlausibilityStatus = "plausible_window_bridge",
                        FallbackReason = "small coplanar bridge fragment between window segments",
                        EvidenceSummary = "bridge window promotion: small coplanar fragment lies between two window segments"
                    };
                    return true;
                }
            }

            return false;
        }

        private static bool IsCoplanarWindowBridge(
            SegmentFeatures feature,
            SegmentFeatures a,
            SegmentFeatures b,
            float tolerance)
        {
            bool planeNormalX =
                feature.SizeX <= feature.SizeY &&
                a.SizeX <= a.SizeY &&
                b.SizeX <= b.SizeY;

            float featurePlane = planeNormalX ? feature.CentroidX : feature.CentroidY;
            float aPlane = planeNormalX ? a.CentroidX : a.CentroidY;
            float bPlane = planeNormalX ? b.CentroidX : b.CentroidY;
            if (Math.Abs(featurePlane - aPlane) > tolerance ||
                Math.Abs(featurePlane - bPlane) > tolerance ||
                Math.Abs(aPlane - bPlane) > tolerance)
            {
                return false;
            }

            float featureSpan = planeNormalX ? feature.CentroidY : feature.CentroidX;
            float aSpan = planeNormalX ? a.CentroidY : a.CentroidX;
            float bSpan = planeNormalX ? b.CentroidY : b.CentroidX;
            bool verticallyBracketed =
                IsBetween(feature.CentroidZ, a.CentroidZ, b.CentroidZ, tolerance) &&
                RangesOverlap(
                    planeNormalX ? feature.MinY : feature.MinX,
                    planeNormalX ? feature.MaxY : feature.MaxX,
                    Math.Min(planeNormalX ? a.MinY : a.MinX, planeNormalX ? b.MinY : b.MinX),
                    Math.Max(planeNormalX ? a.MaxY : a.MaxX, planeNormalX ? b.MaxY : b.MaxX),
                    tolerance);
            bool horizontallyBracketed =
                IsBetween(featureSpan, aSpan, bSpan, tolerance) &&
                RangesOverlap(
                    feature.MinZ,
                    feature.MaxZ,
                    Math.Min(a.MinZ, b.MinZ),
                    Math.Max(a.MaxZ, b.MaxZ),
                    tolerance);

            return verticallyBracketed || horizontallyBracketed;
        }

        private static bool IsBetween(float value, float a, float b, float tolerance) =>
            value >= Math.Min(a, b) - tolerance &&
            value <= Math.Max(a, b) + tolerance;

        private static bool TryFindWindowAnchorCompletionSupport(
            SegmentFeatures feature,
            IReadOnlyList<SegmentFeatures> randLaWindowEvidenceAnchors,
            TierBThresholds thresholds,
            out SegmentFeatures anchor,
            out float distance,
            out float verticalOverlapRatio,
            out string reason)
        {
            anchor = null!;
            distance = 0f;
            verticalOverlapRatio = 0f;
            reason = "not_evaluated";

            if (!IsPlausibleWindowCompletionGeometry(feature, thresholds, out reason))
            {
                return false;
            }

            float maxGap = Math.Max(thresholds.WindowNeighborMaxDistanceM, thresholds.WindowInstanceGroupMaxGapM);
            float bestDistance = float.PositiveInfinity;
            float bestOverlap = 0f;
            SegmentFeatures? bestAnchor = null;

            foreach (SegmentFeatures candidateAnchor in randLaWindowEvidenceAnchors)
            {
                if (candidateAnchor.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                if (!HasSideTouchingOpeningSupport(feature, candidateAnchor, maxGap))
                {
                    continue;
                }

                float overlap = VerticalOverlapRatio(feature, candidateAnchor);
                if (overlap < 0.45f)
                {
                    continue;
                }

                float currentDistance = BoundingBoxDistance(feature, candidateAnchor);
                if (currentDistance < bestDistance)
                {
                    bestDistance = currentDistance;
                    bestOverlap = overlap;
                    bestAnchor = candidateAnchor;
                }
            }

            if (bestAnchor == null)
            {
                reason = "no_touching_learned_window_anchor_with_vertical_overlap";
                return false;
            }

            anchor = bestAnchor;
            distance = bestDistance;
            verticalOverlapRatio = bestOverlap;
            reason = "touching_vertical_opening_boundary_seeded_by_randla_window_anchor";
            return true;
        }

        private static bool IsPlausibleWindowCompletionGeometry(
            SegmentFeatures feature,
            TierBThresholds thresholds,
            out string reason)
        {
            float height = Math.Max(0f, feature.SizeZ);
            float width = Math.Max(Math.Max(0f, feature.SizeX), Math.Max(0f, feature.SizeY));
            float thickness = Math.Min(Math.Max(0f, feature.SizeX), Math.Max(0f, feature.SizeY));
            float area = Math.Max(0f, feature.AreaM2);

            if (Math.Abs(feature.NormalZ) > thresholds.StructuralWallRecoveryNormalZAbsMax ||
                feature.Verticality < 0.35f ||
                feature.Planarity < thresholds.WindowColorSurfaceMinPlanarity)
            {
                reason = "candidate_not_vertical_planar_window_boundary";
                return false;
            }

            if (height < thresholds.WindowNeighborMinHeightM ||
                height > thresholds.WindowStrongColorMaxHeightM ||
                width < thresholds.WindowNeighborMinWidthM ||
                width > thresholds.WindowMaxWidthM ||
                area < thresholds.WindowNeighborMinAreaM2 ||
                area > thresholds.WindowStrongColorMaxSegmentAreaM2)
            {
                reason = "candidate_outside_window_extent_envelope";
                return false;
            }

            if (thickness > thresholds.WindowNeighborMaxFrameThicknessM)
            {
                reason = "candidate_too_thick_for_opening_boundary";
                return false;
            }

            if (feature.MinZ <= thresholds.OpeningMinSillHeightM)
            {
                reason = "candidate_too_close_to_floor_for_window_completion";
                return false;
            }

            reason = "candidate_vertical_window_boundary_geometry";
            return true;
        }

        private static bool HasSideTouchingOpeningSupport(
            SegmentFeatures feature,
            SegmentFeatures anchor,
            float maxGap)
        {
            float tolerance = Math.Max(0.05f, maxGap * 0.25f);
            float xGap = AxisGap(feature.MinX, feature.MaxX, anchor.MinX, anchor.MaxX);
            float yGap = AxisGap(feature.MinY, feature.MaxY, anchor.MinY, anchor.MaxY);
            bool xOverlaps = RangesOverlap(feature.MinX, feature.MaxX, anchor.MinX, anchor.MaxX, tolerance);
            bool yOverlaps = RangesOverlap(feature.MinY, feature.MaxY, anchor.MinY, anchor.MaxY, tolerance);

            return (xOverlaps && yGap <= maxGap) ||
                   (yOverlaps && xGap <= maxGap);
        }

        private static float VerticalOverlapRatio(SegmentFeatures feature, SegmentFeatures anchor)
        {
            float overlap = Math.Min(feature.MaxZ, anchor.MaxZ) - Math.Max(feature.MinZ, anchor.MinZ);
            if (overlap <= 0f)
            {
                return 0f;
            }

            float featureHeight = Math.Max(0f, feature.SizeZ);
            float anchorHeight = Math.Max(0f, anchor.SizeZ);
            float referenceHeight = Math.Max(0.001f, Math.Min(featureHeight, anchorHeight));
            return Math.Clamp(overlap / referenceHeight, 0f, 1f);
        }

        private static float WindowNeighborhoodDistance(TierBThresholds thresholds) =>
            Math.Max(
                thresholds.WindowNeighborMaxDistanceM,
                Math.Max(thresholds.WindowInstanceGroupMaxGapM, thresholds.WindowSecondarySmallFragmentMaxDistanceM)) + 0.15f;

        private static bool RangesOverlap(float aMin, float aMax, float bMin, float bMax, float tolerance) =>
            aMin <= bMax + tolerance && bMin <= aMax + tolerance;

        private static float BoundingBoxDistance(SegmentFeatures a, SegmentFeatures b)
        {
            float dx = AxisGap(a.MinX, a.MaxX, b.MinX, b.MaxX);
            float dy = AxisGap(a.MinY, a.MaxY, b.MinY, b.MaxY);
            float dz = AxisGap(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ);
            return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static float AxisGap(float aMin, float aMax, float bMin, float bMax)
        {
            if (aMax < bMin)
            {
                return bMin - aMax;
            }

            if (bMax < aMin)
            {
                return aMin - bMax;
            }

            return 0f;
        }

        private static string BuildFallbackOutcome(RandLaSegmentVote? vote)
        {
            if (vote == null)
            {
                return "geometry_fallback";
            }

            if (vote.Accepted && vote.WinningLabel.HasValue)
            {
                return "geometry_fallback";
            }

            return vote.Status switch
            {
                "below_threshold" => "below_learned_threshold",
                "unmappable" => "invalid_learned_evidence",
                "unavailable" => "geometry_fallback",
                _ => "review_required"
            };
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
            var statusCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (RandLaSegmentVote vote in votes)
            {
                statusCounts.TryGetValue(vote.Status, out int count);
                statusCounts[vote.Status] = count + 1;
            }

            int accepted = statusCounts.GetValueOrDefault("accepted");
            int unavailable = statusCounts.GetValueOrDefault("unavailable");
            int unmappable = statusCounts.GetValueOrDefault("unmappable");
            int belowThreshold = statusCounts.GetValueOrDefault("below_threshold");

            context.Logger.Info(
                "  RandLA segment votes: " +
                $"accepted={accepted:N0}, unavailable={unavailable:N0}, " +
                $"unmappable={unmappable:N0}, below_threshold={belowThreshold:N0}");
        }

        private static void LogCounts(PipelineContext context)
        {
            var counts = new Dictionary<SegmentLabel, int>();
            int randLaCount = 0;
            int modelOnlyCount = 0;
            int tierBCount = 0;
            foreach (SegmentClassification classification in context.SegmentClassifications!)
            {
                counts.TryGetValue(classification.Label, out int count);
                counts[classification.Label] = count + 1;

                if (string.Equals(classification.Source, "randla", StringComparison.OrdinalIgnoreCase))
                {
                    randLaCount++;
                }
                else if (string.Equals(classification.Source, "randla_model_only", StringComparison.OrdinalIgnoreCase))
                {
                    modelOnlyCount++;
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
            context.Logger.Info($"  provenance randla_model_only: {modelOnlyCount:N0}");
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

            if (context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Model &&
                context.ReducedCloud != null &&
                context.RandLaPrediction != null)
            {
                string modelXyzPath = context.ResolveArtifactPath("model_semantic_labels.xyz");
                SemanticFieldArtifactWriter.WriteRandLaPredictionColoredXyz(modelXyzPath, context.ReducedCloud, context.RandLaPrediction);
                context.Logger.Info($"  Saved model-only semantic labels: {modelXyzPath}");
            }

            if (context.Segments == null || context.Segments.Count == 0)
            {
                context.Logger.Info("  Semantic colored XYZ skipped: no segment points available.");
                return;
            }

            string xyzPath = context.ResolveArtifactPath("semantic_labels.xyz");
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
