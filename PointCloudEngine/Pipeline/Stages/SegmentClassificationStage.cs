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
                string requestedCheckpointArea = string.IsNullOrWhiteSpace(context.ActiveCheckpointArea)
                    ? context.Config.Sidecar.CheckpointArea
                    : context.ActiveCheckpointArea;
                context.Logger.Info($"  RandLA request checkpoint: {requestedCheckpointArea}");
                if (sceneClassifier.TryPredict(
                    bundle,
                    requestedCheckpointArea,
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

            IReadOnlyList<SegmentClassification> classifications =
                context.Config.FeatureExtraction.ClassificationMode == ClassificationMode.Model
                ? BuildModelOnlyClassifications(context, thresholds, prediction, votes)
                : BuildFinalClassifications(
                    context,
                    tierBBySegment,
                    thresholds,
                    prediction,
                    votes);
            context.SegmentClassifications = RemoveLowPointCountBeamLabels(
                context.SegmentFeatures,
                classifications,
                thresholds.BeamMinPointCount);

            context.Logger.Info($"  Predictions: {context.SegmentClassifications.Count:N0} segments");
            LogCounts(context);
            EnsureNoUnknown(context);
            WriteClassificationArtifacts(context);
        }

        private static IReadOnlyList<SegmentClassification> RemoveLowPointCountBeamLabels(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications,
            int minimumPointCount)
        {
            IReadOnlyDictionary<int, SegmentFeatures> featuresBySegment =
                features.ToDictionary(feature => feature.SegmentIndex);

            return classifications
                .Select(classification =>
                {
                    if (classification.Label != SegmentLabel.Beam ||
                        !featuresBySegment.TryGetValue(
                            classification.SegmentIndex,
                            out SegmentFeatures? feature) ||
                        feature.PointCount >= minimumPointCount)
                    {
                        return classification;
                    }

                    string reason =
                        $"beam point count {feature.PointCount} below minimum {minimumPointCount}";
                    return new SegmentClassification
                    {
                        SegmentIndex = classification.SegmentIndex,
                        Label = SegmentLabel.Clutter,
                        Confidence = classification.Confidence,
                        Source = "classification_filter",
                        DecisionTier = classification.DecisionTier,
                        FusionOutcome = "beam_removed_below_minimum_point_count",
                        ResidualReason = reason,
                        PromotionStatus = "review_only",
                        MethodIds = classification.MethodIds
                            .Concat(["classification.beam_min_point_count_filter"])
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
                        GeometryPlausibilityStatus = "rejected_beam_below_minimum_point_count",
                        FallbackReason = reason,
                        RandLaLabelSpace = classification.RandLaLabelSpace,
                        CheckpointArea = classification.CheckpointArea,
                        CheckpointSnapshot = classification.CheckpointSnapshot,
                        EvidenceSummary =
                            $"beam label removed before artifact output: {reason}; " +
                            $"original_source={classification.Source}; " +
                            $"original_outcome={classification.FusionOutcome}"
                    };
                })
                .ToArray();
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
            TierBThresholds thresholds,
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
                SegmentFeatures? feature = context.SegmentFeatures!
                    .FirstOrDefault(candidate => candidate.SegmentIndex == vote.SegmentIndex);
                bool hasMappedLabel = vote.WinningLabel.HasValue;
                bool beamBelowMinimum =
                    vote.WinningLabel == SegmentLabel.Beam &&
                    (feature == null || feature.PointCount < thresholds.BeamMinPointCount);
                SegmentLabel label = hasMappedLabel && vote.Accepted && !beamBelowMinimum
                    ? vote.WinningLabel!.Value
                    : SegmentLabel.ReviewRequired;
                string rejectionReason = beamBelowMinimum
                    ? $"beam point count {feature?.PointCount ?? 0} below minimum {thresholds.BeamMinPointCount}"
                    : vote.RejectionReason;

                results.Add(new SegmentClassification
                {
                    SegmentIndex = vote.SegmentIndex,
                    Label = label,
                    Confidence = vote.MeanConfidence,
                    Source = "randla_model_only",
                    DecisionTier = "model_only",
                    FusionOutcome = vote.Accepted && !beamBelowMinimum
                        ? "model_only_accepted"
                        : beamBelowMinimum
                            ? "beam_below_minimum_point_count"
                            : "model_only_review_required",
                    PromotionStatus = "review_only",
                    ResidualReason = vote.Accepted && !beamBelowMinimum ? string.Empty : rejectionReason,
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
                    FallbackReason = vote.Accepted && !beamBelowMinimum ? null : rejectionReason,
                    RandLaLabelSpace = prediction.LabelSpace,
                    CheckpointArea = prediction.CheckpointArea,
                    CheckpointSnapshot = prediction.CheckpointSnapshot,
                    EvidenceSummary = beamBelowMinimum
                        ? $"model-only beam ignored: {rejectionReason}"
                        : hasMappedLabel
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
                    bool beamBelowMinimum =
                        vote.WinningLabel == SegmentLabel.Beam &&
                        feature.PointCount < thresholds.BeamMinPointCount;
                    bool modelPriorityAccepted =
                        !beamBelowMinimum &&
                        (vote.Accepted ||
                         IsSoftModelPriorityVote(vote, context.Config.RandLa));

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

                    if (!beamBelowMinimum &&
                        vote.Accepted &&
                        vote.WinningLabel.Value != SegmentLabel.Clutter)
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
                        fallbackReason =
                            rejectedVote.WinningLabel == SegmentLabel.Beam &&
                            feature.PointCount < thresholds.BeamMinPointCount
                                ? $"beam point count {feature.PointCount} below minimum {thresholds.BeamMinPointCount}"
                                : RandLaGeometryPlausibility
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
                    !HasAcceptedRoomShellSurfaceVote(fallbackVote) &&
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
                    !HasAcceptedRoomShellSurfaceVote(fallbackVote) &&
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

            IReadOnlyList<SegmentClassification> bridgeCompleted =
                PromoteFinalWindowBridges(
                context.SegmentFeatures,
                results,
                thresholds);
            IReadOnlyList<SegmentClassification> columnRecovered =
                RecoverColumnFragments(
                    context.SegmentFeatures,
                    tierBBySegment,
                    bridgeCompleted);

            return ApplyWindowVerticalRectangleCompletion(
                context.SegmentFeatures,
                tierBBySegment,
                thresholds,
                randLaWindowEvidenceAnchors,
                columnRecovered,
                results);
        }

        private static IReadOnlyList<SegmentClassification> RecoverColumnFragments(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            IReadOnlyList<SegmentClassification> classifications)
        {
            Dictionary<int, SegmentClassification> resultByIndex =
                classifications.ToDictionary(item => item.SegmentIndex);
            HashSet<int> recovered = new();
            List<SegmentFeatures> eligible = features
                .Where(feature =>
                    resultByIndex.TryGetValue(feature.SegmentIndex, out SegmentClassification? current) &&
                    tierBBySegment.TryGetValue(feature.SegmentIndex, out SegmentClassification? tierB) &&
                    IsColumnFragmentRecoveryCandidate(feature, current, tierB))
                .OrderBy(feature => feature.SegmentIndex)
                .ToList();

            foreach (SegmentFeatures seed in eligible)
            {
                if (recovered.Contains(seed.SegmentIndex))
                {
                    continue;
                }

                var group = new List<SegmentFeatures> { seed };
                var pending = new Queue<SegmentFeatures>();
                pending.Enqueue(seed);
                recovered.Add(seed.SegmentIndex);

                while (pending.Count > 0)
                {
                    SegmentFeatures current = pending.Dequeue();
                    foreach (SegmentFeatures candidate in eligible)
                    {
                        if (recovered.Contains(candidate.SegmentIndex) ||
                            !ColumnFragmentsAreAdjacent(current, candidate))
                        {
                            continue;
                        }

                        group.Add(candidate);
                        pending.Enqueue(candidate);
                        recovered.Add(candidate.SegmentIndex);
                    }
                }

                if (!ShouldPromoteColumnFragmentGroup(group, resultByIndex, tierBBySegment))
                {
                    foreach (SegmentFeatures feature in group)
                    {
                        recovered.Remove(feature.SegmentIndex);
                    }
                    continue;
                }

                foreach (SegmentFeatures feature in group)
                {
                    SegmentClassification original = resultByIndex[feature.SegmentIndex];
                    SegmentClassification tierB = tierBBySegment[feature.SegmentIndex];
                    resultByIndex[feature.SegmentIndex] =
                        BuildColumnFragmentRecoveryClassification(
                            feature,
                            original,
                            tierB,
                            group);
                }
            }

            return classifications
                .Select(classification => resultByIndex[classification.SegmentIndex])
                .ToArray();
        }

        private static bool IsColumnFragmentRecoveryCandidate(
            SegmentFeatures feature,
            SegmentClassification current,
            SegmentClassification tierB)
        {
            if (current.Label is SegmentLabel.Door or
                SegmentLabel.Window or
                SegmentLabel.Beam or
                SegmentLabel.Floor or
                SegmentLabel.Ceiling or
                SegmentLabel.Clutter)
            {
                return false;
            }

            if (string.Equals(
                current.ContextEvidence?.ReviewSubtype,
                "opening_review",
                StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                tierB.ContextEvidence?.ReviewSubtype,
                "opening_review",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!IsColumnRecoverySourceLabel(current.Label) &&
                !IsColumnRecoverySourceLabel(tierB.Label))
            {
                return false;
            }

            float height = Math.Max(feature.SizeZ, feature.MaxZ - feature.MinZ);
            float horizontalA = Math.Max(0f, feature.SizeX);
            float horizontalB = Math.Max(0f, feature.SizeY);
            float maxHorizontal = Math.Max(horizontalA, horizontalB);
            float minHorizontal = Math.Min(horizontalA, horizontalB);
            bool verticalEnough =
                feature.Verticality >= 0.55f ||
                Math.Abs(feature.NormalZ) <= 0.35f ||
                height >= Math.Max(1.20f, maxHorizontal * 2.5f);
            bool elongatedOrColumnSeed =
                feature.Linearity >= 0.45f ||
                current.Label == SegmentLabel.Column ||
                tierB.Label == SegmentLabel.Column;

            return height >= 0.75f &&
                   verticalEnough &&
                   elongatedOrColumnSeed &&
                   minHorizontal <= 0.65f &&
                   maxHorizontal <= 1.10f &&
                   height >= Math.Max(1.0f, maxHorizontal * 1.5f);
        }

        private static bool IsColumnRecoverySourceLabel(SegmentLabel label) =>
            label is SegmentLabel.Column or
                SegmentLabel.ReviewRequired or
                SegmentLabel.Wall or
                SegmentLabel.WallCandidate or
                SegmentLabel.FinishSurface or
                SegmentLabel.FinishSurfaceCandidate;

        private static bool ColumnFragmentsAreAdjacent(SegmentFeatures first, SegmentFeatures second)
        {
            float xyGap = MathF.Sqrt(
                MathF.Pow(AxisGap(first.MinX, first.MaxX, second.MinX, second.MaxX), 2f) +
                MathF.Pow(AxisGap(first.MinY, first.MaxY, second.MinY, second.MaxY), 2f));
            float zGap = AxisGap(first.MinZ, first.MaxZ, second.MinZ, second.MaxZ);
            bool verticalRelationship =
                VerticalOverlapRatio(first, second) >= 0.15f ||
                zGap <= 0.25f;

            return xyGap <= 0.25f &&
                   verticalRelationship &&
                   BoundingBoxDistance(first, second) <= 0.45f;
        }

        private static bool ShouldPromoteColumnFragmentGroup(
            IReadOnlyList<SegmentFeatures> group,
            IReadOnlyDictionary<int, SegmentClassification> currentBySegment,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment)
        {
            if (group.Count < 2)
            {
                return false;
            }

            bool hasColumnAnchor = group.Any(feature =>
                currentBySegment[feature.SegmentIndex].Label == SegmentLabel.Column ||
                tierBBySegment[feature.SegmentIndex].Label == SegmentLabel.Column);
            bool hasReviewOrWallMember = group.Any(feature =>
                currentBySegment[feature.SegmentIndex].Label is SegmentLabel.ReviewRequired or
                    SegmentLabel.Wall or
                    SegmentLabel.WallCandidate or
                    SegmentLabel.FinishSurface or
                    SegmentLabel.FinishSurfaceCandidate ||
                tierBBySegment[feature.SegmentIndex].Label is SegmentLabel.ReviewRequired or
                    SegmentLabel.Wall or
                    SegmentLabel.WallCandidate or
                    SegmentLabel.FinishSurface or
                    SegmentLabel.FinishSurfaceCandidate);
            bool allHighLinearity = group.All(feature => feature.Linearity >= 0.55f);
            float minX = group.Min(feature => feature.MinX);
            float maxX = group.Max(feature => feature.MaxX);
            float minY = group.Min(feature => feature.MinY);
            float maxY = group.Max(feature => feature.MaxY);
            float minZ = group.Min(feature => feature.MinZ);
            float maxZ = group.Max(feature => feature.MaxZ);
            float footprintX = maxX - minX;
            float footprintY = maxY - minY;
            float maxFootprint = Math.Max(footprintX, footprintY);
            float minFootprint = Math.Min(footprintX, footprintY);
            float combinedHeight = maxZ - minZ;

            return hasReviewOrWallMember &&
                   (hasColumnAnchor || allHighLinearity) &&
                   combinedHeight >= 1.40f &&
                   minFootprint <= 0.70f &&
                   maxFootprint <= 1.15f &&
                   combinedHeight >= Math.Max(1.60f, maxFootprint * 1.75f);
        }

        private static SegmentClassification BuildColumnFragmentRecoveryClassification(
            SegmentFeatures feature,
            SegmentClassification original,
            SegmentClassification tierB,
            IReadOnlyList<SegmentFeatures> group)
        {
            string memberIds = string.Join(
                ",",
                group.Select(item => item.SegmentIndex).OrderBy(index => index));
            float nearestDistance = group
                .Where(item => item.SegmentIndex != feature.SegmentIndex)
                .Select(item => BoundingBoxDistance(feature, item))
                .DefaultIfEmpty(0f)
                .Min();
            return new SegmentClassification
            {
                SegmentIndex = original.SegmentIndex,
                Label = SegmentLabel.Column,
                Confidence = Math.Max(original.Confidence, 0.64f),
                Source = "fusion",
                DecisionTier = original.DecisionTier,
                FusionOutcome = "column_fragment_recovery_from_adjacent_vertical_segments",
                ResidualReason = original.ResidualReason,
                PromotionStatus = original.PromotionStatus,
                MethodIds = original.MethodIds
                    .Concat(new[] { "classify.column_fragment_recovery" })
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                ContextEvidence = original.ContextEvidence,
                LearnedEvidenceStatus = original.LearnedEvidenceStatus,
                LearnedCoverageRatio = original.LearnedCoverageRatio,
                LearnedWinningVoteRatio = original.LearnedWinningVoteRatio,
                LearnedMeanConfidence = original.LearnedMeanConfidence,
                LearnedWinningRawClassId = original.LearnedWinningRawClassId,
                LearnedWinningRawClassName = original.LearnedWinningRawClassName,
                LearnedMappedLabel = original.LearnedMappedLabel,
                LearnedTopCompetingClasses = original.LearnedTopCompetingClasses,
                GeometryPlausibilityStatus = "plausible_column_fragment_group",
                FallbackReason = "adjacent vertical structural fragments form a column footprint",
                RandLaLabelSpace = original.RandLaLabelSpace,
                CheckpointArea = original.CheckpointArea,
                CheckpointSnapshot = original.CheckpointSnapshot,
                EvidenceSummary =
                    $"column fragment recovery: member_ids={memberIds}; original_label={original.Label}; tier_b_label={tierB.Label}; nearest_distance={nearestDistance:F2}m; " +
                    $"height={feature.SizeZ:F2}m; size=[{feature.SizeX:F2},{feature.SizeY:F2},{feature.SizeZ:F2}]"
            };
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

        private static bool HasAcceptedRoomShellSurfaceVote(RandLaSegmentVote? vote) =>
            vote?.Accepted == true &&
            (vote.WinningLabel == SegmentLabel.Floor ||
             vote.WinningLabel == SegmentLabel.Ceiling);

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

        private static IReadOnlyList<SegmentClassification> ApplyWindowVerticalRectangleCompletion(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            TierBThresholds thresholds,
            IReadOnlyList<SegmentFeatures> randLaWindowEvidenceAnchors,
            IReadOnlyList<SegmentClassification> classifications,
            IReadOnlyList<SegmentClassification> preBridgeClassifications)
        {
            if (randLaWindowEvidenceAnchors.Count == 0)
            {
                return classifications;
            }

            var resultByIndex = classifications.ToDictionary(classification => classification.SegmentIndex);
            var preBridgeByIndex = preBridgeClassifications.ToDictionary(
                classification => classification.SegmentIndex);
            var bridgePromotedSegmentIndexes = classifications
                .Where(IsWindowBridgePromotion)
                .Select(classification => classification.SegmentIndex)
                .ToHashSet();
            IReadOnlyList<SegmentFeatures> selectedSeedAnchors =
                SelectLargestWindowSeedPerPlaneCluster(randLaWindowEvidenceAnchors, thresholds);

            if (selectedSeedAnchors.Count == 0)
            {
                return classifications;
            }

            var completedSegmentIndexes = new HashSet<int>();
            var protectedBridgeSegmentIndexes = new HashSet<int>();
            var scopedBridgeSegmentIndexes = new HashSet<int>();
            bool hasProvenRectangle = false;
            foreach (SegmentFeatures seed in selectedSeedAnchors)
            {
                WindowSeedCorridor seedCorridor = BuildWindowSeedCorridor(
                    seed,
                    features,
                    resultByIndex,
                    thresholds);
                float seedWidth = seedCorridor.HorizontalMax - seedCorridor.HorizontalMin;
                float seedHeight = seedCorridor.Top - seedCorridor.Bottom;
                if (seedWidth <= 0.001f || seedHeight <= 0.001f)
                {
                    continue;
                }

                float maxGap = seedHeight * thresholds.WindowVerticalCompletionMaxGapHeightRatio;
                SegmentFeatures[] capCandidates = features
                    .Where(candidate =>
                        !seedCorridor.MemberSegmentIndexes.Contains(candidate.SegmentIndex) &&
                        IsWindowVerticalCapCandidate(candidate.SegmentIndex, tierBBySegment, resultByIndex) &&
                        IsVerticalWindowRectangleGeometry(candidate, thresholds) &&
                        IsSameWindowRectanglePlane(seedCorridor.Anchor, candidate, seedCorridor.Axis, thresholds) &&
                        HorizontalContainmentRatio(candidate, seedCorridor.Axis, seedCorridor.HorizontalMin, seedCorridor.HorizontalMax) >=
                            thresholds.WindowVerticalCompletionHorizontalContainmentRatio &&
                        candidate.MinZ >= seedCorridor.Top - thresholds.WindowVerticalCompletionContainmentToleranceM &&
                        Math.Max(0f, candidate.MinZ - seedCorridor.Top) <= maxGap)
                    .OrderBy(candidate => candidate.MinZ)
                    .ThenBy(candidate => candidate.SegmentIndex)
                    .ToArray();

                WindowCapBand? capBand = FindHighestQualifyingWindowCapBand(
                    capCandidates,
                    seedCorridor.Axis,
                    seedCorridor.HorizontalMin,
                    seedCorridor.HorizontalMax,
                    thresholds);
                if (capBand == null)
                {
                    continue;
                }

                hasProvenRectangle = true;
                float rectangleTop = capBand.Members.Max(member => member.MaxZ);
                string capIds = string.Join(",", capBand.Members
                    .Select(member => member.SegmentIndex)
                    .OrderBy(index => index)
                    .Select(index => $"segment_{index:D6}"));

                foreach (SegmentFeatures candidate in features.Where(candidate =>
                             bridgePromotedSegmentIndexes.Contains(candidate.SegmentIndex) &&
                             IsInWindowRectanglePlaneAndVerticalBand(
                                 candidate,
                                 seedCorridor,
                                 rectangleTop,
                                 thresholds)))
                {
                    scopedBridgeSegmentIndexes.Add(candidate.SegmentIndex);
                    if (IsInsideWindowRectangle(
                        candidate,
                        seedCorridor,
                        rectangleTop,
                        thresholds))
                    {
                        protectedBridgeSegmentIndexes.Add(candidate.SegmentIndex);
                    }
                }

                foreach (SegmentFeatures candidate in features)
                {
                    if (completedSegmentIndexes.Contains(candidate.SegmentIndex) ||
                        !resultByIndex.TryGetValue(candidate.SegmentIndex, out SegmentClassification? original) ||
                        original.Label == SegmentLabel.Window ||
                        !IsVerticalWindowRectangleGeometry(candidate, thresholds) ||
                        !IsSameWindowRectanglePlane(seedCorridor.Anchor, candidate, seedCorridor.Axis, thresholds))
                    {
                        continue;
                    }

                    float containmentRatio = HorizontalContainmentRatio(
                        candidate,
                        seedCorridor.Axis,
                        seedCorridor.HorizontalMin,
                        seedCorridor.HorizontalMax);
                    float tolerance = thresholds.WindowVerticalCompletionContainmentToleranceM;
                    if (containmentRatio < thresholds.WindowVerticalCompletionHorizontalContainmentRatio ||
                        candidate.MinZ < seedCorridor.Bottom - tolerance ||
                        candidate.MaxZ > rectangleTop + tolerance)
                    {
                        continue;
                    }

                    resultByIndex[candidate.SegmentIndex] = CompleteWindowRectangleClassification(
                        original,
                        seedCorridor,
                        capIds,
                        containmentRatio,
                        rectangleTop);
                    completedSegmentIndexes.Add(candidate.SegmentIndex);
                }
            }

            foreach (int segmentIndex in hasProvenRectangle
                         ? scopedBridgeSegmentIndexes.Except(protectedBridgeSegmentIndexes)
                         : Array.Empty<int>())
            {
                SegmentClassification preBridge = preBridgeByIndex[segmentIndex];
                resultByIndex[segmentIndex] = IsWindowBridgePromotion(preBridge)
                    ? RestoreTierBOutsideWindowRectangle(
                        preBridge,
                        tierBBySegment[segmentIndex])
                    : preBridge;
            }

            return classifications
                .Select(classification => resultByIndex[classification.SegmentIndex])
                .ToArray();
        }

        private static bool IsInsideWindowRectangle(
            SegmentFeatures candidate,
            WindowSeedCorridor seedCorridor,
            float rectangleTop,
            TierBThresholds thresholds)
        {
            float tolerance = thresholds.WindowVerticalCompletionContainmentToleranceM;
            return IsVerticalWindowRectangleGeometry(candidate, thresholds) &&
                   IsSameWindowRectanglePlane(seedCorridor.Anchor, candidate, seedCorridor.Axis, thresholds) &&
                   HorizontalContainmentRatio(
                       candidate,
                       seedCorridor.Axis,
                       seedCorridor.HorizontalMin,
                       seedCorridor.HorizontalMax) >=
                       thresholds.WindowVerticalCompletionHorizontalContainmentRatio &&
                   candidate.MinZ >= seedCorridor.Bottom - tolerance &&
                   candidate.MaxZ <= rectangleTop + tolerance;
        }

        private static bool IsInWindowRectanglePlaneAndVerticalBand(
            SegmentFeatures candidate,
            WindowSeedCorridor seedCorridor,
            float rectangleTop,
            TierBThresholds thresholds)
        {
            float tolerance = thresholds.WindowVerticalCompletionContainmentToleranceM;
            return IsVerticalWindowRectangleGeometry(candidate, thresholds) &&
                   IsSameWindowRectanglePlane(seedCorridor.Anchor, candidate, seedCorridor.Axis, thresholds) &&
                   candidate.MinZ >= seedCorridor.Bottom - tolerance &&
                   candidate.MaxZ <= rectangleTop + tolerance;
        }

        private static bool IsWindowBridgePromotion(SegmentClassification classification) =>
            string.Equals(
                classification.FusionOutcome,
                "geometry_window_bridge_between_window_segments",
                StringComparison.Ordinal) ||
            string.Equals(
                classification.FusionOutcome,
                "final_window_bridge_contagion",
                StringComparison.Ordinal);

        private static SegmentClassification RestoreTierBOutsideWindowRectangle(
            SegmentClassification bridgeClassification,
            SegmentClassification tierB) => new()
        {
            SegmentIndex = tierB.SegmentIndex,
            Label = tierB.Label,
            Confidence = tierB.Confidence,
            Source = "tier_b",
            DecisionTier = tierB.DecisionTier,
            FusionOutcome = "window_bridge_excluded_by_vertical_rectangle",
            ResidualReason = tierB.ResidualReason,
            PromotionStatus = tierB.PromotionStatus,
            MethodIds = tierB.MethodIds,
            ContextEvidence = tierB.ContextEvidence,
            LearnedEvidenceStatus = bridgeClassification.LearnedEvidenceStatus,
            LearnedCoverageRatio = bridgeClassification.LearnedCoverageRatio,
            LearnedWinningVoteRatio = bridgeClassification.LearnedWinningVoteRatio,
            LearnedMeanConfidence = bridgeClassification.LearnedMeanConfidence,
            LearnedWinningRawClassId = bridgeClassification.LearnedWinningRawClassId,
            LearnedWinningRawClassName = bridgeClassification.LearnedWinningRawClassName,
            LearnedMappedLabel = bridgeClassification.LearnedMappedLabel,
            LearnedTopCompetingClasses = bridgeClassification.LearnedTopCompetingClasses,
            GeometryPlausibilityStatus = tierB.GeometryPlausibilityStatus,
            FallbackReason = "window bridge promotion lies outside every proven vertical window rectangle",
            RandLaLabelSpace = bridgeClassification.RandLaLabelSpace,
            CheckpointArea = bridgeClassification.CheckpointArea,
            CheckpointSnapshot = bridgeClassification.CheckpointSnapshot,
            EvidenceSummary =
                $"window bridge excluded by vertical rectangle; restored_tier_b_label={tierB.Label}; " +
                $"bridge_outcome={bridgeClassification.FusionOutcome}"
        };

        private static WindowSeedCorridor BuildWindowSeedCorridor(
            SegmentFeatures seed,
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyDictionary<int, SegmentClassification> resultByIndex,
            TierBThresholds thresholds)
        {
            WindowRectangleAxis axis = InferWindowRectangleAxis(seed);
            var members = new List<SegmentFeatures> { seed };
            var memberIds = new HashSet<int> { seed.SegmentIndex };
            var pending = new Queue<SegmentFeatures>();
            pending.Enqueue(seed);

            while (pending.Count > 0)
            {
                SegmentFeatures current = pending.Dequeue();
                foreach (SegmentFeatures candidate in features)
                {
                    if (memberIds.Contains(candidate.SegmentIndex) ||
                        !resultByIndex.TryGetValue(candidate.SegmentIndex, out SegmentClassification? classification) ||
                        !IsWindowSeedCorridorMember(classification) ||
                        !IsVerticalWindowRectangleGeometry(candidate, thresholds) ||
                        !IsSameWindowRectanglePlane(seed, candidate, axis, thresholds) ||
                        !RangesOverlap(
                            candidate.MinZ,
                            candidate.MaxZ,
                            seed.MinZ,
                            seed.MaxZ,
                            thresholds.WindowVerticalCompletionContainmentToleranceM))
                    {
                        continue;
                    }

                    (float currentMin, float currentMax) = HorizontalBounds(current, axis);
                    (float candidateMin, float candidateMax) = HorizontalBounds(candidate, axis);
                    if (AxisGap(currentMin, currentMax, candidateMin, candidateMax) >
                        thresholds.WindowSecondaryBridgeMaxDistanceM)
                    {
                        continue;
                    }

                    memberIds.Add(candidate.SegmentIndex);
                    members.Add(candidate);
                    pending.Enqueue(candidate);
                }
            }

            (float horizontalMin, float horizontalMax) = HorizontalBounds(members[0], axis);
            foreach (SegmentFeatures member in members.Skip(1))
            {
                (float memberMin, float memberMax) = HorizontalBounds(member, axis);
                horizontalMin = Math.Min(horizontalMin, memberMin);
                horizontalMax = Math.Max(horizontalMax, memberMax);
            }

            return new WindowSeedCorridor(
                seed,
                members,
                axis,
                horizontalMin,
                horizontalMax,
                members.Min(member => member.MinZ),
                members.Max(member => member.MaxZ));
        }

        private static bool IsWindowSeedCorridorMember(SegmentClassification classification) =>
            classification.Label == SegmentLabel.Window &&
            (IsWindowBridgePromotion(classification) ||
             classification.LearnedMappedLabel == SegmentLabel.Window ||
             string.Equals(
                 classification.FusionOutcome,
                 "geometry_window_near_learned_window",
                 StringComparison.Ordinal));

        private static IReadOnlyList<SegmentFeatures> SelectLargestWindowSeedPerPlaneCluster(
            IReadOnlyList<SegmentFeatures> anchors,
            TierBThresholds thresholds)
        {
            SegmentFeatures[] eligible = anchors
                .Where(anchor => IsVerticalWindowRectangleGeometry(anchor, thresholds))
                .OrderBy(anchor => anchor.SegmentIndex)
                .ToArray();
            var visited = new HashSet<int>();
            var selected = new List<SegmentFeatures>();

            foreach (SegmentFeatures anchor in eligible)
            {
                if (!visited.Add(anchor.SegmentIndex))
                {
                    continue;
                }

                var cluster = new List<SegmentFeatures> { anchor };
                var pending = new Queue<SegmentFeatures>();
                pending.Enqueue(anchor);
                while (pending.Count > 0)
                {
                    SegmentFeatures current = pending.Dequeue();
                    foreach (SegmentFeatures candidate in eligible)
                    {
                        if (visited.Contains(candidate.SegmentIndex) ||
                            !WindowAnchorsShareCluster(current, candidate, thresholds))
                        {
                            continue;
                        }

                        visited.Add(candidate.SegmentIndex);
                        cluster.Add(candidate);
                        pending.Enqueue(candidate);
                    }
                }

                selected.Add(cluster
                    .OrderByDescending(WindowVerticalCompletionArea)
                    .ThenBy(candidate => candidate.SegmentIndex)
                    .First());
            }

            return selected
                .OrderByDescending(WindowVerticalCompletionArea)
                .ThenBy(seed => seed.SegmentIndex)
                .ToArray();
        }

        private static WindowCapBand? FindHighestQualifyingWindowCapBand(
            IReadOnlyList<SegmentFeatures> capCandidates,
            WindowRectangleAxis axis,
            float seedHorizontalMin,
            float seedHorizontalMax,
            TierBThresholds thresholds)
        {
            if (capCandidates.Count == 0)
            {
                return null;
            }

            var bands = new List<WindowCapBand>();
            foreach (SegmentFeatures candidate in capCandidates)
            {
                WindowCapBand? band = bands.FirstOrDefault(existing =>
                    existing.Members.Any(member =>
                        RangesOverlap(
                            member.MinZ,
                            member.MaxZ,
                            candidate.MinZ,
                            candidate.MaxZ,
                            thresholds.WindowVerticalCompletionContainmentToleranceM)));
                if (band == null)
                {
                    bands.Add(new WindowCapBand(candidate));
                }
                else
                {
                    band.Members.Add(candidate);
                }
            }

            float seedWidth = seedHorizontalMax - seedHorizontalMin;
            return bands
                .Select(band => new
                {
                    Band = band,
                    Coverage = HorizontalUnionCoverage(
                        band.Members,
                        axis,
                        seedHorizontalMin,
                        seedHorizontalMax) / seedWidth,
                    Top = band.Members.Max(member => member.MaxZ)
                })
                .Where(entry => entry.Coverage >= thresholds.WindowVerticalCompletionCapCoverageRatio)
                .OrderByDescending(entry => entry.Top)
                .ThenByDescending(entry => entry.Coverage)
                .Select(entry => entry.Band)
                .FirstOrDefault();
        }

        private static bool IsWindowVerticalCapCandidate(
            int segmentIndex,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            IReadOnlyDictionary<int, SegmentClassification> resultByIndex)
        {
            if (resultByIndex.TryGetValue(segmentIndex, out SegmentClassification? final) &&
                (final.Label == SegmentLabel.Window ||
                 IsOpeningReviewCandidate(final)))
            {
                return true;
            }

            return tierBBySegment.TryGetValue(segmentIndex, out SegmentClassification? tierB) &&
                   IsOpeningReviewCandidate(tierB);
        }

        private static bool IsOpeningReviewCandidate(SegmentClassification classification) =>
            classification.Label == SegmentLabel.ReviewRequired &&
            string.Equals(
                classification.ContextEvidence?.ReviewSubtype,
                "opening_review",
                StringComparison.OrdinalIgnoreCase);

        private static bool IsVerticalWindowRectangleGeometry(
            SegmentFeatures feature,
            TierBThresholds thresholds)
        {
            float thickness = Math.Min(Math.Max(0f, feature.SizeX), Math.Max(0f, feature.SizeY));
            return Math.Abs(feature.NormalZ) <= thresholds.WindowSecondarySmallFragmentMaxAbsNormalZ &&
                   thickness <= thresholds.WindowNeighborMaxFrameThicknessM;
        }

        private static bool WindowAnchorsShareCluster(
            SegmentFeatures first,
            SegmentFeatures second,
            TierBThresholds thresholds)
        {
            WindowRectangleAxis axis = InferWindowRectangleAxis(first);
            if (axis != InferWindowRectangleAxis(second) ||
                !IsSameWindowRectanglePlane(first, second, axis, thresholds))
            {
                return false;
            }

            (float firstMin, float firstMax) = HorizontalBounds(first, axis);
            (float secondMin, float secondMax) = HorizontalBounds(second, axis);
            return AxisGap(firstMin, firstMax, secondMin, secondMax) <=
                   thresholds.WindowSecondaryBridgeMaxDistanceM;
        }

        private static bool IsSameWindowRectanglePlane(
            SegmentFeatures seed,
            SegmentFeatures candidate,
            WindowRectangleAxis axis,
            TierBThresholds thresholds)
        {
            if (axis != InferWindowRectangleAxis(candidate))
            {
                return false;
            }

            (float seedMin, float seedMax) = PlaneBounds(seed, axis);
            (float candidateMin, float candidateMax) = PlaneBounds(candidate, axis);
            return AxisGap(seedMin, seedMax, candidateMin, candidateMax) <=
                   thresholds.WindowNeighborMaxPlaneOffsetM;
        }

        private static float HorizontalContainmentRatio(
            SegmentFeatures feature,
            WindowRectangleAxis axis,
            float rectangleMin,
            float rectangleMax)
        {
            (float featureMin, float featureMax) = HorizontalBounds(feature, axis);
            float featureWidth = featureMax - featureMin;
            if (featureWidth <= 0.001f)
            {
                return 0f;
            }

            float overlap = Math.Max(0f, Math.Min(featureMax, rectangleMax) - Math.Max(featureMin, rectangleMin));
            return Math.Clamp(overlap / featureWidth, 0f, 1f);
        }

        private static float HorizontalUnionCoverage(
            IReadOnlyList<SegmentFeatures> features,
            WindowRectangleAxis axis,
            float rectangleMin,
            float rectangleMax)
        {
            var intervals = features
                .Select(feature => HorizontalBounds(feature, axis))
                .Select(bounds => (
                    Min: Math.Max(bounds.Min, rectangleMin),
                    Max: Math.Min(bounds.Max, rectangleMax)))
                .Where(interval => interval.Max > interval.Min)
                .OrderBy(interval => interval.Min)
                .ToArray();
            if (intervals.Length == 0)
            {
                return 0f;
            }

            float union = 0f;
            float currentMin = intervals[0].Min;
            float currentMax = intervals[0].Max;
            for (int index = 1; index < intervals.Length; index++)
            {
                if (intervals[index].Min <= currentMax)
                {
                    currentMax = Math.Max(currentMax, intervals[index].Max);
                    continue;
                }

                union += currentMax - currentMin;
                currentMin = intervals[index].Min;
                currentMax = intervals[index].Max;
            }

            return union + currentMax - currentMin;
        }

        private static SegmentClassification CompleteWindowRectangleClassification(
            SegmentClassification original,
            WindowSeedCorridor seedCorridor,
            string capIds,
            float containmentRatio,
            float rectangleTop)
        {
            IReadOnlyList<string> methodIds = original.MethodIds
                .Concat(new[] { "classify.window_vertical_rectangle_completion" })
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            string originalOutcome = string.IsNullOrWhiteSpace(original.FusionOutcome)
                ? "not_evaluated"
                : original.FusionOutcome;
            string seedMemberIds = string.Join(",", seedCorridor.Members
                .Select(member => member.SegmentIndex)
                .OrderBy(index => index)
                .Select(index => $"segment_{index:D6}"));

            return new SegmentClassification
            {
                SegmentIndex = original.SegmentIndex,
                Label = SegmentLabel.Window,
                Confidence = Math.Max(original.Confidence, 0.62f),
                Source = "fusion",
                DecisionTier = original.DecisionTier,
                FusionOutcome = "window_vertical_rectangle_completion",
                ResidualReason = original.ResidualReason,
                PromotionStatus = original.PromotionStatus,
                MethodIds = methodIds,
                ContextEvidence = original.ContextEvidence,
                LearnedEvidenceStatus = original.LearnedEvidenceStatus,
                LearnedCoverageRatio = original.LearnedCoverageRatio,
                LearnedWinningVoteRatio = original.LearnedWinningVoteRatio,
                LearnedMeanConfidence = original.LearnedMeanConfidence,
                LearnedWinningRawClassId = original.LearnedWinningRawClassId,
                LearnedWinningRawClassName = original.LearnedWinningRawClassName,
                LearnedMappedLabel = original.LearnedMappedLabel,
                LearnedTopCompetingClasses = original.LearnedTopCompetingClasses,
                GeometryPlausibilityStatus = "plausible_window_vertical_rectangle_member",
                FallbackReason = original.FallbackReason,
                RandLaLabelSpace = original.RandLaLabelSpace,
                CheckpointArea = original.CheckpointArea,
                CheckpointSnapshot = original.CheckpointSnapshot,
                EvidenceSummary =
                    $"window vertical rectangle completion: anchor_id=segment_{seedCorridor.Anchor.SegmentIndex:D6}; " +
                    $"seed_member_ids={seedMemberIds}; " +
                    $"cap_ids={capIds}; containment_ratio={containmentRatio:F3}; " +
                    $"original_label={original.Label}; original_outcome={originalOutcome}; " +
                    $"rectangle_axis={seedCorridor.Axis}; " +
                    $"horizontal=[{seedCorridor.HorizontalMin:F3},{seedCorridor.HorizontalMax:F3}]; " +
                    $"vertical=[{seedCorridor.Bottom:F3},{rectangleTop:F3}]"
            };
        }

        private static float WindowVerticalCompletionArea(SegmentFeatures feature)
        {
            WindowRectangleAxis axis = InferWindowRectangleAxis(feature);
            (float horizontalMin, float horizontalMax) = HorizontalBounds(feature, axis);
            return Math.Max(0f, horizontalMax - horizontalMin) *
                   Math.Max(0f, feature.MaxZ - feature.MinZ);
        }

        private static WindowRectangleAxis InferWindowRectangleAxis(SegmentFeatures feature) =>
            feature.SizeX <= feature.SizeY
                ? WindowRectangleAxis.HorizontalY
                : WindowRectangleAxis.HorizontalX;

        private static (float Min, float Max) HorizontalBounds(
            SegmentFeatures feature,
            WindowRectangleAxis axis) =>
            axis == WindowRectangleAxis.HorizontalY
                ? (feature.MinY, feature.MaxY)
                : (feature.MinX, feature.MaxX);

        private static (float Min, float Max) PlaneBounds(
            SegmentFeatures feature,
            WindowRectangleAxis axis) =>
            axis == WindowRectangleAxis.HorizontalY
                ? (feature.MinX, feature.MaxX)
                : (feature.MinY, feature.MaxY);

        private enum WindowRectangleAxis
        {
            HorizontalX,
            HorizontalY
        }

        private sealed class WindowSeedCorridor
        {
            public WindowSeedCorridor(
                SegmentFeatures anchor,
                IReadOnlyList<SegmentFeatures> members,
                WindowRectangleAxis axis,
                float horizontalMin,
                float horizontalMax,
                float bottom,
                float top)
            {
                Anchor = anchor;
                Members = members;
                Axis = axis;
                HorizontalMin = horizontalMin;
                HorizontalMax = horizontalMax;
                Bottom = bottom;
                Top = top;
                MemberSegmentIndexes = members
                    .Select(member => member.SegmentIndex)
                    .ToHashSet();
            }

            public SegmentFeatures Anchor { get; }

            public IReadOnlyList<SegmentFeatures> Members { get; }

            public WindowRectangleAxis Axis { get; }

            public float HorizontalMin { get; }

            public float HorizontalMax { get; }

            public float Bottom { get; }

            public float Top { get; }

            public IReadOnlySet<int> MemberSegmentIndexes { get; }
        }

        private sealed class WindowCapBand
        {
            public WindowCapBand(SegmentFeatures member)
            {
                Members.Add(member);
            }

            public List<SegmentFeatures> Members { get; } = new();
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
            SemanticFieldArtifactWriter.WriteCandidateColoredXyz(
                xyzPath,
                context.Segments,
                classifications,
                context.SegmentFeatures,
                context.ReducedCloud);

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
