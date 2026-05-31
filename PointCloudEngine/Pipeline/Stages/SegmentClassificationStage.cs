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
                    context.LearnedInferenceDegraded = true;
                    context.LearnedInferenceDegradedReason = error;
                    context.Logger.Info($"  RandLA unavailable for this run: {error}");
                }
            }
            else
            {
                context.LearnedInferenceDegraded = true;
                context.LearnedInferenceDegradedReason = skipReason;
                context.Logger.Info($"  RandLA skipped: {skipReason}");
            }

            context.SegmentClassifications = BuildFinalClassifications(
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

        private static IReadOnlyList<SegmentClassification> BuildFinalClassifications(
            PipelineContext context,
            IReadOnlyDictionary<int, SegmentClassification> tierBBySegment,
            TierBThresholds thresholds,
            RandLaScenePrediction? prediction,
            IReadOnlyList<RandLaSegmentVote>? votes)
        {
            var results = new List<SegmentClassification>(context.SegmentFeatures!.Count);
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
                    vote.Accepted &&
                    vote.WinningLabel.HasValue)
                {
                    if (BoardCompletion.TryComplete(feature, vote, out BoardCompletionEvidence boardEvidence))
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

                    if (vote.WinningLabel.Value == SegmentLabel.Window)
                    {
                        bool agreesWithGeometry = tierB.Label == SegmentLabel.Window;
                        bool windowOverridesWallLikeGeometry = IsWallLikeGeometry(tierB.Label);
                        RandLaGeometryPlausibilityResult windowPlausibility =
                            RandLaGeometryPlausibility.Evaluate(SegmentLabel.Window, feature);
                        results.Add(new SegmentClassification
                        {
                            SegmentIndex = feature.SegmentIndex,
                            Label = SegmentLabel.Window,
                            Confidence = vote.MeanConfidence,
                            Source = "randla",
                            FusionOutcome = windowOverridesWallLikeGeometry
                                ? "learned_window_overrides_geometry_wall"
                                : agreesWithGeometry
                                ? "learned_and_geometry_agree"
                                : "randla_window_authority",
                            LearnedEvidenceStatus = vote.Status,
                            LearnedCoverageRatio = vote.CoverageRatio,
                            LearnedWinningVoteRatio = vote.WinningVoteRatio,
                            LearnedMeanConfidence = vote.MeanConfidence,
                            LearnedWinningRawClassId = vote.WinningRawClassId,
                            LearnedWinningRawClassName = vote.WinningRawClassName,
                            LearnedMappedLabel = vote.WinningLabel,
                            LearnedTopCompetingClasses = vote.TopCompetingClasses,
                            GeometryPlausibilityStatus = windowPlausibility.IsPlausible
                                ? windowPlausibility.Status
                                : "randla_window_authority",
                            RandLaLabelSpace = prediction?.LabelSpace,
                            CheckpointArea = prediction?.CheckpointArea,
                            CheckpointSnapshot = prediction?.CheckpointSnapshot,
                            EvidenceSummary = $"randla window authority: coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}"
                        });
                        continue;
                    }

                    RandLaGeometryPlausibilityResult plausibility =
                        RandLaGeometryPlausibility.Evaluate(vote.WinningLabel.Value, feature);
                    if (plausibility.IsPlausible)
                    {
                        bool agreesWithGeometry = tierB.Label == vote.WinningLabel.Value;
                        bool windowOverridesWallLikeGeometry =
                            vote.WinningLabel.Value == SegmentLabel.Window &&
                            IsWallLikeGeometry(tierB.Label);
                        results.Add(new SegmentClassification
                        {
                            SegmentIndex = feature.SegmentIndex,
                            Label = vote.WinningLabel.Value,
                            Confidence = vote.MeanConfidence,
                            Source = "randla",
                            FusionOutcome = windowOverridesWallLikeGeometry
                                ? "learned_window_overrides_geometry_wall"
                                : agreesWithGeometry
                                ? "learned_and_geometry_agree"
                                : "learned_accepted_after_geometry_check",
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
                            EvidenceSummary = $"accepted randla vote: coverage={vote.CoverageRatio:F2}; vote_ratio={vote.WinningVoteRatio:F2}; mean_confidence={vote.MeanConfidence:F2}; mapped_points={vote.MappedPredictionCount}/{vote.SegmentPointCount}"
                        });
                        continue;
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

            return results;
        }

        private static bool IsWallLikeGeometry(SegmentLabel label) =>
            label == SegmentLabel.Wall ||
            label == SegmentLabel.WallCandidate ||
            label == SegmentLabel.FinishSurface ||
            label == SegmentLabel.FinishSurfaceCandidate;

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
