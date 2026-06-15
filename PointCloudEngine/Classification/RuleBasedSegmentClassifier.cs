using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using PointCloudEngine.Features;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Deterministic Tier-B classifier using scan-derived Z-bands and PCA geometry.
    /// </summary>
    public sealed class RuleBasedSegmentClassifier : ISegmentClassifier
    {
        private readonly ZBands _zBands;
        private readonly TierBThresholds _thresholds;

        public RuleBasedSegmentClassifier(ZBands zBands, TierBThresholds thresholds)
        {
            _zBands = zBands.Validate();
            _thresholds = thresholds.Validate();
        }

        public string Name => "tier-b-rule-based";

        public IReadOnlyList<SegmentClassification> Classify(IReadOnlyList<SegmentFeatures> features)
        {
            if (features == null)
                throw new ArgumentNullException(nameof(features));

            StructuralContext structuralContext = BuildStructuralContext(features);
            var results = new List<SegmentClassification>(features.Count);
            foreach (SegmentFeatures feature in features)
            {
                ClassificationDecision decision = ClassifyOne(feature, structuralContext);
                decision = SuppressReviewOutsideArchitecturalZBand(feature, structuralContext, decision);
                results.Add(new SegmentClassification
                {
                    SegmentIndex = feature.SegmentIndex,
                    Label = decision.Label,
                    Confidence = decision.Confidence,
                    Source = "geometric_rule",
                    DecisionTier = IsReviewOnly(decision.Label)
                        ? "review"
                        : "candidate",
                    ResidualReason = decision.Reason,
                    PromotionStatus = "review_only",
                    MethodIds = decision.MethodIds,
                    ContextEvidence = decision.ContextEvidence
                });
            }

            return NormalizeWindowInstances(features, results);
        }

        private IReadOnlyList<SegmentClassification> NormalizeWindowInstances(
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications)
        {
            var featureByIndex = features.ToDictionary(feature => feature.SegmentIndex);
            var candidates = classifications
                .Select(classification => featureByIndex.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature)
                    ? new WindowInstanceCandidate(feature, classification, WindowInstanceScore(feature, classification))
                    : null)
                .Where(candidate => candidate != null && IsWindowInstanceCandidate(candidate.Feature, candidate.Classification, candidate.Score))
                .Select(candidate => candidate!)
                .ToList();

            if (candidates.Count == 0)
            {
                return classifications;
            }

            List<List<WindowInstanceCandidate>> groups = BuildWindowInstanceGroups(candidates);
            List<WindowInstanceCandidate>? selectedGroup = SelectWindowInstanceGroup(groups);
            if (selectedGroup == null)
            {
                return classifications;
            }

            selectedGroup = ExpandWindowInstanceWithSecondaryFragments(selectedGroup, features, classifications);

            bool selectedGroupAlreadyHadWindow = selectedGroup.Any(candidate => candidate.Classification.Label == SegmentLabel.Window);
            IEnumerable<WindowInstanceCandidate> primaryPool = selectedGroupAlreadyHadWindow
                ? selectedGroup.Where(candidate => candidate.Classification.Label == SegmentLabel.Window)
                : selectedGroup;
            WindowInstanceCandidate primary = primaryPool
                .OrderByDescending(candidate => candidate.Score)
                .ThenBy(candidate => candidate.Feature.SegmentIndex)
                .First();
            string instanceId = $"window_instance_{primary.Feature.SegmentIndex:D6}";
            IReadOnlyList<string> memberIds = selectedGroup
                .Select(candidate => SegmentId(candidate.Feature.SegmentIndex))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToArray();
            var selectedIndexes = selectedGroup
                .Select(candidate => candidate.Feature.SegmentIndex)
                .ToHashSet();
            return classifications
                .Select(classification =>
                {
                    if (!featureByIndex.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature))
                    {
                        return classification;
                    }

                    if (classification.SegmentIndex == primary.Feature.SegmentIndex &&
                        (!selectedGroupAlreadyHadWindow || classification.Label == SegmentLabel.Window))
                    {
                        return WithWindowInstance(
                            classification,
                            feature,
                            SegmentLabel.Window,
                            Math.Max(classification.Confidence, 0.66f),
                            selectedGroupAlreadyHadWindow
                                ? classification.ResidualReason
                                : "window_instance_recovered_from_best_candidate",
                            instanceId,
                            "primary",
                            memberIds,
                            primary.Score,
                            selectedGroupAlreadyHadWindow
                                ? "window_instance_primary"
                                : "window_instance_promoted_primary");
                    }

                    if (selectedIndexes.Contains(classification.SegmentIndex) &&
                        classification.SegmentIndex != primary.Feature.SegmentIndex)
                    {
                        bool wasWindow = classification.Label == SegmentLabel.Window;
                        return WithWindowInstance(
                            classification,
                            feature,
                            SegmentLabel.Window,
                            Math.Max(classification.Confidence, wasWindow ? 0.62f : 0.60f),
                            wasWindow
                                ? classification.ResidualReason
                                : "window_instance_secondary_fragment_promoted",
                            instanceId,
                            "secondary_fragment",
                            memberIds,
                            WindowInstanceScore(feature, classification),
                            "window_instance_secondary_fragment");
                    }

                    if (classification.Label == SegmentLabel.Window)
                    {
                        return WithWindowInstance(
                            classification,
                            feature,
                            SegmentLabel.FinishSurfaceCandidate,
                            Math.Min(classification.Confidence, 0.60f),
                            "window_instance_outside_selected_group_consolidated",
                            instanceId,
                            "outside_selected_group",
                            memberIds,
                            WindowInstanceScore(feature, classification),
                            "window_instance_outside_selected_group");
                    }

                    return classification;
                })
                .ToArray();
        }

        private List<WindowInstanceCandidate> ExpandWindowInstanceWithSecondaryFragments(
            List<WindowInstanceCandidate> selectedGroup,
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications)
        {
            var selectedIndexes = selectedGroup
                .Select(candidate => candidate.Feature.SegmentIndex)
                .ToHashSet();
            var classificationsByIndex = classifications.ToDictionary(classification => classification.SegmentIndex);
            var expanded = new List<WindowInstanceCandidate>(selectedGroup);

            foreach (SegmentFeatures feature in features)
            {
                if (selectedIndexes.Contains(feature.SegmentIndex) ||
                    !classificationsByIndex.TryGetValue(feature.SegmentIndex, out SegmentClassification? classification))
                {
                    continue;
                }

                if (!IsWindowSecondaryFragmentCandidate(feature, classification, selectedGroup))
                {
                    continue;
                }

                var candidate = new WindowInstanceCandidate(
                    feature,
                    classification,
                    WindowInstanceScore(feature, classification));
                expanded.Add(candidate);
                selectedIndexes.Add(feature.SegmentIndex);
            }

            return expanded;
        }

        private List<List<WindowInstanceCandidate>> BuildWindowInstanceGroups(IReadOnlyList<WindowInstanceCandidate> candidates)
        {
            var groups = new List<List<WindowInstanceCandidate>>();
            var visited = new HashSet<int>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!visited.Add(i))
                {
                    continue;
                }

                var group = new List<WindowInstanceCandidate>();
                var queue = new Queue<int>();
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    group.Add(candidates[current]);
                    for (int next = 0; next < candidates.Count; next++)
                    {
                        if (visited.Contains(next) ||
                            !BelongsToSameWindowInstance(candidates[current].Feature, candidates[next].Feature))
                        {
                            continue;
                        }

                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }

                groups.Add(group);
            }

            return groups;
        }

        private List<WindowInstanceCandidate>? SelectWindowInstanceGroup(IReadOnlyList<List<WindowInstanceCandidate>> groups)
        {
            var existingWindowGroups = groups
                .Where(group => group.Any(candidate => candidate.Classification.Label == SegmentLabel.Window))
                .ToList();
            if (existingWindowGroups.Count > 0)
            {
                return existingWindowGroups
                    .OrderByDescending(group => group.Max(candidate => candidate.Score))
                    .ThenByDescending(group => group.Sum(candidate => candidate.Score))
                    .First();
            }

            List<WindowInstanceCandidate>? bestGroup = groups
                .OrderByDescending(group => group.Max(candidate => candidate.Score))
                .ThenByDescending(group => group.Sum(candidate => candidate.Score))
                .FirstOrDefault();
            return bestGroup != null && bestGroup.Max(candidate => candidate.Score) >= _thresholds.WindowInstanceMinPromoteScore
                ? bestGroup
                : null;
        }

        private bool BelongsToSameWindowInstance(SegmentFeatures a, SegmentFeatures b)
        {
            return BoundingBoxDistance(a, b) <= _thresholds.WindowInstanceGroupMaxGapM &&
                   RangesOverlap(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ, _thresholds.WindowInstanceGroupMaxGapM + 0.20f);
        }

        private bool IsWindowSecondaryFragmentCandidate(
            SegmentFeatures feature,
            SegmentClassification classification,
            IReadOnlyList<WindowInstanceCandidate> selectedGroup)
        {
            if (!_thresholds.EmitWindowCandidates ||
                feature.PointCount < 12 ||
                classification.Label == SegmentLabel.Door ||
                classification.Label == SegmentLabel.Floor ||
                classification.Label == SegmentLabel.FloorCandidate ||
                classification.Label == SegmentLabel.Ceiling ||
                classification.Label == SegmentLabel.CeilingCandidate)
            {
                return false;
            }

            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float thickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            bool smallAdjacentFragment = IsSmallWindowAdjacentFragment(feature, selectedGroup);
            bool bridgeFragment = IsSmallWindowBridgeFragment(feature, selectedGroup);
            if (smallAdjacentFragment)
            {
                return true;
            }

            if (bridgeFragment)
            {
                return true;
            }

            if (!feature.HasRgb)
            {
                return false;
            }

            float colorContrast = ColorContrast(feature);
            float red = Safe(feature.AverageRed);
            float green = Safe(feature.AverageGreen);
            float blue = Safe(feature.AverageBlue);
            float luminance = (red + green + blue) / 3f;
            float blueShift = blue - Math.Max(red, green);
            bool secondaryGlassAverage =
                luminance <= _thresholds.WindowStrongColorMaxLuminance - 20f ||
                blueShift >= _thresholds.WindowStrongColorMinBlueShift;
            bool enoughColorTexture =
                Safe(feature.RgbStdDev) >= _thresholds.WindowMinRgbStdDev * 0.75f ||
                Safe(feature.RgbRange) >= _thresholds.WindowMinRgbRange * 1.5f ||
                colorContrast >= _thresholds.WindowColorContrastMin;
            bool fragmentGeometry =
                height >= _thresholds.WindowNeighborMinHeightM &&
                width >= _thresholds.WindowNeighborMinWidthM &&
                area >= _thresholds.WindowNeighborMinAreaM2 &&
                area <= Math.Min(_thresholds.WindowMaxSegmentAreaM2, _thresholds.WindowNeighborMinAreaM2 * 2.75f) &&
                thickness <= _thresholds.WindowNeighborMaxFrameThicknessM;

            if (!fragmentGeometry || !secondaryGlassAverage || !enoughColorTexture)
            {
                return false;
            }

            float maxGap = _thresholds.WindowInstanceGroupMaxGapM + 0.25f;
            foreach (WindowInstanceCandidate anchor in selectedGroup)
            {
                SegmentFeatures anchorFeature = anchor.Feature;
                if (BoundingBoxDistance(feature, anchorFeature) > maxGap)
                {
                    continue;
                }

                bool verticalTouchOrOverlap = RangesOverlap(
                    feature.MinZ,
                    feature.MaxZ,
                    anchorFeature.MinZ,
                    anchorFeature.MaxZ,
                    maxGap);
                bool planTouchOrOverlap =
                    RangesOverlap(feature.MinX, feature.MaxX, anchorFeature.MinX, anchorFeature.MaxX, maxGap) &&
                    RangesOverlap(feature.MinY, feature.MaxY, anchorFeature.MinY, anchorFeature.MaxY, maxGap);
                if (verticalTouchOrOverlap && planTouchOrOverlap)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsSmallWindowBridgeFragment(
            SegmentFeatures feature,
            IReadOnlyList<WindowInstanceCandidate> selectedGroup)
        {
            if (feature.PointCount > _thresholds.WindowSecondaryBridgeMaxPointCount)
            {
                return false;
            }

            if (Math.Abs(Safe(feature.NormalZ)) > _thresholds.WindowSecondarySmallFragmentMaxAbsNormalZ)
            {
                return false;
            }

            var anchors = selectedGroup
                .Select(candidate => candidate.Feature)
                .Where(anchor => anchor.SegmentIndex != feature.SegmentIndex)
                .Where(anchor => BoundingBoxDistance(feature, anchor) <= _thresholds.WindowSecondaryBridgeMaxDistanceM)
                .ToList();

            if (anchors.Count < 2)
            {
                return false;
            }

            for (int i = 0; i < anchors.Count - 1; i++)
            {
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    if (IsCoplanarWindowBridge(
                        feature,
                        anchors[i],
                        anchors[j],
                        _thresholds.WindowSecondaryBridgeMaxDistanceM))
                    {
                        return true;
                    }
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
                Safe(feature.SizeX) <= Safe(feature.SizeY) &&
                Safe(a.SizeX) <= Safe(a.SizeY) &&
                Safe(b.SizeX) <= Safe(b.SizeY);

            float featurePlane = planeNormalX ? Safe(feature.CentroidX) : Safe(feature.CentroidY);
            float aPlane = planeNormalX ? Safe(a.CentroidX) : Safe(a.CentroidY);
            float bPlane = planeNormalX ? Safe(b.CentroidX) : Safe(b.CentroidY);
            bool coplanar =
                Math.Abs(featurePlane - aPlane) <= tolerance &&
                Math.Abs(featurePlane - bPlane) <= tolerance &&
                Math.Abs(aPlane - bPlane) <= tolerance;
            if (!coplanar)
            {
                return false;
            }

            float featureSpan = planeNormalX ? Safe(feature.CentroidY) : Safe(feature.CentroidX);
            float aSpan = planeNormalX ? Safe(a.CentroidY) : Safe(a.CentroidX);
            float bSpan = planeNormalX ? Safe(b.CentroidY) : Safe(b.CentroidX);
            bool betweenInPlane =
                IsBetween(featureSpan, aSpan, bSpan, tolerance) &&
                IsBetween(Safe(feature.CentroidZ), Safe(a.CentroidZ), Safe(b.CentroidZ), tolerance);
            bool verticallyBracketed =
                IsBetween(Safe(feature.CentroidZ), Safe(a.CentroidZ), Safe(b.CentroidZ), tolerance) &&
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

            return betweenInPlane || verticallyBracketed || horizontallyBracketed;
        }

        private static bool IsBetween(float value, float a, float b, float tolerance) =>
            value >= Math.Min(a, b) - tolerance &&
            value <= Math.Max(a, b) + tolerance;

        private bool IsSmallWindowAdjacentFragment(
            SegmentFeatures feature,
            IReadOnlyList<WindowInstanceCandidate> selectedGroup)
        {
            if (feature.PointCount > _thresholds.WindowSecondarySmallFragmentMaxPointCount)
            {
                return false;
            }

            if (Math.Abs(Safe(feature.NormalZ)) > _thresholds.WindowSecondarySmallFragmentMaxAbsNormalZ)
            {
                return false;
            }

            float maxGap = _thresholds.WindowSecondarySmallFragmentMaxDistanceM;
            foreach (WindowInstanceCandidate anchor in selectedGroup)
            {
                SegmentFeatures anchorFeature = anchor.Feature;
                if (BoundingBoxDistance(feature, anchorFeature) > maxGap)
                {
                    continue;
                }

                bool verticalTouchOrOverlap = RangesOverlap(
                    feature.MinZ,
                    feature.MaxZ,
                    anchorFeature.MinZ,
                    anchorFeature.MaxZ,
                    maxGap);
                bool planTouchOrOverlap =
                    RangesOverlap(feature.MinX, feature.MaxX, anchorFeature.MinX, anchorFeature.MaxX, maxGap) &&
                    RangesOverlap(feature.MinY, feature.MaxY, anchorFeature.MinY, anchorFeature.MaxY, maxGap);
                if (verticalTouchOrOverlap && planTouchOrOverlap)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsWindowInstanceCandidate(
            SegmentFeatures feature,
            SegmentClassification classification,
            float score)
        {
            if (!_thresholds.EmitWindowCandidates ||
                !feature.HasRgb ||
                feature.PointCount < 24)
            {
                return false;
            }

            if (classification.Label == SegmentLabel.Window)
            {
                return true;
            }

            if (IsSmallWindowBridgeInstanceCandidate(feature, classification, score))
            {
                return true;
            }

            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            bool enoughWindowColorSignal =
                HasStrongAverageWindowColor(feature, ColorContrast(feature)) &&
                (Safe(feature.RgbStdDev) >= _thresholds.WindowMinRgbStdDev * 0.90f ||
                 Safe(feature.RgbRange) >= _thresholds.WindowMinRgbRange + 45f ||
                 ColorContrast(feature) >= _thresholds.WindowColorContrastMin);
            bool geometryPlausible =
                absNormalZ <= _thresholds.StructuralWallRecoveryNormalZAbsMax + 0.08f &&
                height >= Math.Max(1.0f, _thresholds.WindowMinHeightM) &&
                height <= _thresholds.WindowStrongColorMaxHeightM &&
                width >= _thresholds.WindowMinWidthM &&
                width <= _thresholds.WindowMaxWidthM &&
                area >= _thresholds.WindowNeighborMinAreaM2 &&
                area <= _thresholds.WindowMaxSegmentAreaM2 &&
                zAboveFloor > _thresholds.OpeningMinSillHeightM - 0.10f &&
                zAboveFloor <= Math.Min(_thresholds.OpeningMaxSillHeightM, 1.05f);

            return geometryPlausible && enoughWindowColorSignal && score >= _thresholds.WindowInstanceMinPromoteScore * 0.70f;
        }

        private bool IsSmallWindowBridgeInstanceCandidate(
            SegmentFeatures feature,
            SegmentClassification classification,
            float score)
        {
            if (feature.PointCount > _thresholds.WindowSecondaryBridgeMaxPointCount ||
                !feature.HasRgb ||
                classification.Label == SegmentLabel.Door ||
                classification.Label == SegmentLabel.Floor ||
                classification.Label == SegmentLabel.FloorCandidate ||
                classification.Label == SegmentLabel.Ceiling ||
                classification.Label == SegmentLabel.CeilingCandidate)
            {
                return false;
            }

            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            bool geometryPlausible =
                absNormalZ <= _thresholds.StructuralWallRecoveryNormalZAbsMax + 0.10f &&
                height >= Math.Max(0.6f, _thresholds.WindowSecondarySmallFragmentMaxPointCount > 0 ? 0.6f : 0.6f) &&
                height <= _thresholds.WindowStrongColorMaxHeightM &&
                width >= Math.Max(0.15f, _thresholds.WindowNeighborMinWidthM * 0.35f) &&
                width <= _thresholds.WindowMaxWidthM &&
                area >= 0.08f &&
                area <= _thresholds.WindowMaxSegmentAreaM2 &&
                zAboveFloor > _thresholds.OpeningMinSillHeightM - 0.15f &&
                zAboveFloor <= Math.Min(_thresholds.OpeningMaxSillHeightM, 1.10f);

            float colorContrast = ColorContrast(feature);
            bool enoughWindowColorSignal =
                HasStrongAverageWindowColor(feature, colorContrast) &&
                (Safe(feature.RgbStdDev) >= _thresholds.WindowMinRgbStdDev * 0.75f ||
                 Safe(feature.RgbRange) >= _thresholds.WindowMinRgbRange * 0.85f ||
                 colorContrast >= _thresholds.WindowColorContrastMin * 0.80f);

            return geometryPlausible && enoughWindowColorSignal && score >= _thresholds.WindowInstanceMinPromoteScore * 0.40f;
        }

        private float WindowInstanceScore(SegmentFeatures feature, SegmentClassification classification)
        {
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            float planarity = Safe(feature.Planarity);
            float linearity = Safe(feature.Linearity);

            float score = 0f;
            score += Math.Min(rgbStdDev / 45f, 1f) * 20f;
            score += Math.Min(rgbRange / 230f, 1f) * 15f;
            score += Math.Max(0f, 1f - Math.Abs(zAboveFloor - 0.55f) / 0.80f) * 12f;
            score += Math.Max(0f, 1f - Math.Abs(height - 1.30f) / 1.30f) * 12f;
            score += Math.Max(0f, 1f - Math.Abs(width - 1.50f) / 1.50f) * 10f;
            score += Math.Min(planarity / 0.80f, 1f) * 10f;
            score += Math.Max(0f, 1f - linearity) * 8f;
            if (IsCoolOrDarkGlassColor(feature) && (rgbStdDev >= _thresholds.WindowMinRgbStdDev || rgbRange >= _thresholds.WindowMinRgbRange + 45f))
            {
                score += 8f;
            }

            if (height < 1.0f)
            {
                score -= 14f;
            }

            if (zAboveFloor > 1.05f)
            {
                score -= 16f;
            }

            if (classification.Label == SegmentLabel.Window)
            {
                score += 12f;
            }

            if (area > _thresholds.WindowMaxSegmentAreaM2)
            {
                score -= 20f;
            }

            return score;
        }

        private static SegmentClassification WithWindowInstance(
            SegmentClassification classification,
            SegmentFeatures feature,
            SegmentLabel label,
            float confidence,
            string reason,
            string instanceId,
            string role,
            IReadOnlyList<string> memberIds,
            float score,
            string outcome)
        {
            StructuralContextEvidence baseEvidence = classification.ContextEvidence ?? ContextFor(
                feature,
                "classify.window_instance_consolidation",
                outcome,
                colorContrast: ColorContrast(feature),
                rgbStdDev: Safe(feature.RgbStdDev),
                rgbRange: Safe(feature.RgbRange),
                openingOrientation: "vertical",
                orientation: "vertical",
                reviewSubtype: "opening_review");
            StructuralContextEvidence evidence = baseEvidence with
            {
                StructuralContextStage = "classify.window_instance_consolidation",
                RuleOutcome = outcome,
                ColorContrast = baseEvidence.ColorContrast ?? ColorContrast(feature),
                RgbStdDev = baseEvidence.RgbStdDev ?? Safe(feature.RgbStdDev),
                RgbRange = baseEvidence.RgbRange ?? Safe(feature.RgbRange),
                PlaneOffsetM = baseEvidence.PlaneOffsetM ?? 0f,
                OpeningOrientation = baseEvidence.OpeningOrientation ?? "vertical",
                WallPlaneAssociation = baseEvidence.WallPlaneAssociation ?? "window_instance_member",
                Orientation = baseEvidence.Orientation ?? "vertical",
                WindowInstanceId = instanceId,
                WindowInstanceRole = role,
                WindowInstanceMemberIds = memberIds,
                WindowInstanceScore = score,
                ReviewSubtype = baseEvidence.ReviewSubtype ?? "opening_review"
            };

            IReadOnlyList<string> methodIds = classification.MethodIds
                .Concat(["classify.window_instance_consolidation"])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new SegmentClassification
            {
                SegmentIndex = classification.SegmentIndex,
                Label = label,
                Confidence = confidence,
                Source = classification.Source,
                DecisionTier = IsReviewOnly(label) ? "review" : "candidate",
                ResidualReason = reason,
                PromotionStatus = classification.PromotionStatus,
                MethodIds = methodIds,
                ContextEvidence = evidence
            };
        }

        private ClassificationDecision SuppressReviewOutsideArchitecturalZBand(
            SegmentFeatures feature,
            StructuralContext context,
            ClassificationDecision decision)
        {
            if (decision.Label != SegmentLabel.ReviewRequired)
            {
                return decision;
            }

            float maxZ = Safe(feature.MaxZ);
            float minZ = Safe(feature.MinZ);
            float midZ = context.Bounds.MidZ;
            if (maxZ <= midZ)
            {
                return SuppressReviewAsClutter(
                    feature,
                    decision,
                    "review_required_suppressed_below_scene_mid_height",
                    "below_scene_mid_height");
            }

            if (minZ >= _zBands.Ceiling.Low)
            {
                return SuppressReviewAsClutter(
                    feature,
                    decision,
                    "review_required_suppressed_above_ceiling_band",
                    "above_ceiling_band");
            }

            return decision;
        }

        private ClassificationDecision SuppressReviewAsClutter(
            SegmentFeatures feature,
            ClassificationDecision decision,
            string reason,
            string zRelation)
        {
            StructuralContextEvidence evidence = (decision.ContextEvidence ?? ContextFor(
                feature,
                "classify.structural_context_pass",
                reason,
                zRelation: zRelation)) with
            {
                RuleOutcome = reason,
                ZBandRelation = zRelation,
                ReviewSubtype = null
            };

            return decision with
            {
                Label = SegmentLabel.Clutter,
                Reason = reason,
                ContextEvidence = evidence
            };
        }

        public static PreflightReport LoadPreflightReport(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Preflight report path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Preflight report not found: {path}", path);

            string json = File.ReadAllText(path);
            PreflightReport? report = JsonSerializer.Deserialize<PreflightReport>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (report == null)
                throw new InvalidOperationException($"Failed to parse preflight report: {path}");

            return report.Validate();
        }

        public static TierBThresholds LoadThresholds(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Tier-B threshold path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Tier-B threshold file not found: {path}", path);

            string yaml = File.ReadAllText(path);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            TierBThresholds? thresholds = deserializer.Deserialize<TierBThresholds>(yaml);
            if (thresholds == null)
                throw new InvalidOperationException($"Failed to parse Tier-B thresholds: {path}");

            return thresholds.Validate();
        }

        public static TierBThresholds LoadGeometricRuleThresholds(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Geometric rule path cannot be empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Geometric rule file not found: {path}", path);

            string yaml = File.ReadAllText(path);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            GeometricRuleConfig? rules = deserializer.Deserialize<GeometricRuleConfig>(yaml);
            if (rules == null)
                throw new InvalidOperationException($"Failed to parse geometric rule file: {path}");

            return rules.ToThresholds().Validate();
        }

        private ClassificationDecision ClassifyOne(SegmentFeatures f, StructuralContext context)
        {
            float absNormalZ = Math.Abs(Safe(f.NormalZ));
            float planarity = Safe(f.Planarity);
            float linearity = Safe(f.Linearity);
            float centroidZ = Safe(f.CentroidZ);
            float area = Math.Max(0f, Safe(f.AreaM2));
            bool horizontalPlane =
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.HorizontalPlaneReviewPlanarityMin;
            bool verticalPlane =
                absNormalZ < _thresholds.WallNormalZAbsMax &&
                planarity > _thresholds.WallPlanarityMin;
            bool verticalCeilingReject = IsVerticalCeilingRejectCandidate(f);

            if (_zBands.Floor.Contains(centroidZ) &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.FloorPlanarityMin &&
                area > _thresholds.MinFloorAreaM2)
            {
                return Candidate(f, SegmentLabel.Floor, ConfidenceFrom(planarity, _thresholds.FloorPlanarityMin), string.Empty);
            }

            if (TryMixedOrientationCeilingBlock(f, context, out ClassificationDecision? mixedCeilingDecision))
            {
                return mixedCeilingDecision!;
            }

            if (_zBands.Ceiling.Contains(centroidZ) &&
                !verticalCeilingReject &&
                absNormalZ > _thresholds.HorizontalNormalZMin &&
                planarity > _thresholds.CeilingPlanarityMin &&
                area > _thresholds.MinCeilingAreaM2)
            {
                return Candidate(f, SegmentLabel.Ceiling, ConfidenceFrom(planarity, _thresholds.CeilingPlanarityMin), string.Empty);
            }

            if (IsRecoveredFloorCandidate(f))
            {
                return Candidate(
                    f,
                    SegmentLabel.FloorCandidate,
                    0.67f,
                    "structural_context_recovered_floor_fragment",
                    ContextFor(f, "classify.structural_context_pass", "floor_recovered", zRelation: "floor_band"),
                    ["classify.structural_context_pass"]);
            }

            if (TryBeamCandidate(f, context, out ClassificationDecision? earlyBeamDecision))
            {
                return earlyBeamDecision!;
            }

            if (TryBoundarySupportedCeilingCandidate(f, context, out ClassificationDecision? ceilingSpanDecision))
            {
                return ceilingSpanDecision!;
            }

            if (IsRecoveredCeilingCandidate(f, context, out StructuralContextEvidence? ceilingEvidence))
            {
                return Candidate(
                    f,
                    SegmentLabel.CeilingCandidate,
                    0.67f,
                    "structural_context_recovered_ceiling_fragment",
                    ceilingEvidence,
                    ["classify.structural_context_pass"]);
            }

            if (_zBands.Floor.ContainsWithTolerance(centroidZ, _thresholds.ZBandToleranceM) &&
                horizontalPlane)
            {
                return Candidate(f, SegmentLabel.FloorCandidate, 0.62f, "horizontal_floor_fragment_below_final_area_threshold");
            }

            if (_zBands.Ceiling.ContainsWithTolerance(centroidZ, _thresholds.ZBandToleranceM) &&
                horizontalPlane &&
                !verticalCeilingReject &&
                !IsMixedOrientationCeilingCandidate(f, context, out _) &&
                !IsTinyOverheadFixtureCandidate(f, context))
            {
                return Candidate(f, SegmentLabel.CeilingCandidate, 0.62f, "horizontal_ceiling_fragment_below_final_area_threshold");
            }

            if (TryDoorPanelBoundaryReview(f, context, out ClassificationDecision? doorPanelBoundaryDecision))
            {
                return doorPanelBoundaryDecision!;
            }

            if (TryOpeningReview(f, context, out ClassificationDecision? openingDecision))
            {
                return openingDecision!;
            }

            if (TryWindowNeighborPromotion(f, context, out ClassificationDecision? windowNeighborDecision))
            {
                return windowNeighborDecision!;
            }

            if (TryStrongColorWindowSurface(f, out ClassificationDecision? strongColorWindowDecision))
            {
                return strongColorWindowDecision!;
            }

            if (TryColumnCandidate(f, context, out ClassificationDecision? columnDecision))
            {
                return columnDecision!;
            }

            StructuralAssembly? wallAssembly = context.WallAssemblyBySegmentIndex.TryGetValue(f.SegmentIndex, out StructuralAssembly? assembly)
                ? assembly
                : null;
            StructuralAssembly? supportedWallAssembly = wallAssembly?.IsValid == true ? wallAssembly : null;
            if (LooksLikeIsolatedFurnitureWallFragment(f, wallAssembly, context))
            {
                return Candidate(
                    f,
                    SegmentLabel.ReviewRequired,
                    0.54f,
                    "isolated_wall_like_fragment_failed_coplanar_assembly_support",
                    BuildAssemblyEvidence(f, wallAssembly, "isolated_wall_fragment_rejected_by_assembly_support"),
                    ["classify.structural_context_pass", "classify.coplanar_structural_assembly"]);
            }

            if (verticalPlane && f.SizeZ > _thresholds.MinWallHeightM)
            {
                StructuralContextEvidence? evidence = supportedWallAssembly == null
                    ? null
                    : BuildAssemblyEvidence(f, supportedWallAssembly, "wall_validated_by_coplanar_assembly");
                IReadOnlyList<string>? methods = supportedWallAssembly == null
                    ? null
                    : ["classify.structural_context_pass", "classify.coplanar_structural_assembly"];
                return Candidate(f, SegmentLabel.FinishSurface, ConfidenceFrom(planarity, _thresholds.WallPlanarityMin), string.Empty, evidence, methods);
            }

            if (verticalPlane && f.SizeZ >= _thresholds.PartialWallMinHeightM)
            {
                return Candidate(
                    f,
                    SegmentLabel.FinishSurfaceCandidate,
                    0.62f,
                    "vertical_finish_surface_fragment_below_final_height_threshold",
                    supportedWallAssembly == null ? null : BuildAssemblyEvidence(f, supportedWallAssembly, "finish_surface_fragment_supported_by_coplanar_assembly"),
                    supportedWallAssembly == null ? null : ["classify.structural_context_pass", "classify.coplanar_structural_assembly"]);
            }

            if (IsRecoveredWallCandidate(f))
            {
                return Candidate(
                    f,
                    SegmentLabel.FinishSurfaceCandidate,
                    0.66f,
                    "structural_context_recovered_finish_surface_fragment",
                    supportedWallAssembly == null
                        ? ContextFor(f, "classify.structural_context_pass", "finish_surface_recovered", orientation: OrientationFor(f))
                        : BuildAssemblyEvidence(f, supportedWallAssembly, "finish_surface_recovered_by_coplanar_assembly"),
                    supportedWallAssembly == null
                        ? ["classify.structural_context_pass"]
                        : ["classify.structural_context_pass", "classify.coplanar_structural_assembly"]);
            }

            if (IsAlignedWallFragmentCandidate(f, context, out StructuralContextEvidence? wallFragmentEvidence))
            {
                return Candidate(
                    f,
                    SegmentLabel.FinishSurfaceCandidate,
                    0.63f,
                    "structural_context_recovered_coplanar_finish_surface_fragment",
                    wallFragmentEvidence,
                    ["classify.structural_context_pass"]);
            }

            if (TryWallLineFragmentCandidate(f, context, out StructuralContextEvidence? wallLineEvidence))
            {
                return Candidate(
                    f,
                    SegmentLabel.FinishSurfaceCandidate,
                    0.64f,
                    "structural_context_recovered_finish_surface_line_fragment",
                    wallLineEvidence,
                    ["classify.structural_context_pass"]);
            }

            if (TrySmallCoplanarFinishPatch(f, context, out StructuralContextEvidence? smallFinishPatchEvidence))
            {
                return Candidate(
                    f,
                    SegmentLabel.FinishSurfaceCandidate,
                    0.61f,
                    "small_coplanar_finish_patch_recovered",
                    smallFinishPatchEvidence,
                    ["classify.structural_context_pass"]);
            }

            if (TryPostBeamWallRecovery(f, context, out ClassificationDecision? postBeamWallDecision))
            {
                return postBeamWallDecision!;
            }

            if (TryHorizontalFinishSurfaceAboveOpening(f, context, out ClassificationDecision? horizontalFinishDecision))
            {
                return horizontalFinishDecision!;
            }

            if (TryConnectedFinishSurfaceRecovery(f, context, out ClassificationDecision? connectedFinishDecision))
            {
                return connectedFinishDecision!;
            }

            if (TryBeamCandidate(f, context, out ClassificationDecision? beamDecision))
            {
                return beamDecision!;
            }

            if (horizontalPlane)
            {
                return Candidate(f, SegmentLabel.Clutter, 0.55f, "horizontal_plane_outside_floor_ceiling_bands");
            }

            if (LooksLikeLowHorizontalNonHvacSurface(f))
            {
                return Candidate(
                    f,
                    SegmentLabel.Clutter,
                    0.54f,
                    "low_horizontal_furniture_like_rejected_from_hvac",
                    ContextFor(
                        f,
                        "classify.structural_context_pass",
                        "low_horizontal_furniture_like_rejected_from_hvac",
                        zRelation: "near_floor_or_low_band"),
                    ["classify.structural_context_pass"]);
            }

            if (LooksLikeFlatHorizontalNonHvacSurface(f))
            {
                return Candidate(f, SegmentLabel.Clutter, 0.54f, "flat_horizontal_surface_rejected_from_hvac");
            }

            if (IsHvacCandidate(f, _thresholds))
            {
                StructuralContextEvidence evidence = BuildWallClearanceEvidence(f, context);
                float ceilingDistance = _zBands.Ceiling.Low - Safe(f.MaxZ);
                if (ceilingDistance > _thresholds.HvacMaxCeilingDistanceM)
                {
                    return Candidate(
                        f,
                        SegmentLabel.Clutter,
                        0.55f,
                        "hvac_candidate_rejected_below_ceiling_service_band",
                        evidence with
                        {
                            RuleOutcome = "hvac_candidate_rejected_below_ceiling_service_band",
                            CeilingDistanceM = ceilingDistance,
                            ZBandRelation = "below_ceiling_service_band"
                        },
                        ["classify.structural_context_pass", "classify.hvac_wall_clearance"]);
                }

                if (evidence.WallClearanceM.HasValue &&
                    evidence.WallClearanceM.Value <= _thresholds.HvacWallClearanceM)
                {
                    return Candidate(
                        f,
                        SegmentLabel.ReviewRequired,
                        0.56f,
                        "hvac_candidate_downgraded_near_wall_or_structural_plane",
                        evidence with { RuleOutcome = "hvac_downgraded_wall_clearance" },
                        ["classify.structural_context_pass", "classify.hvac_wall_clearance"]);
                }

                return Candidate(
                    f,
                    SegmentLabel.HvacCandidate,
                    Math.Clamp(linearity, 0f, 1f),
                    "mep_candidate_requires_fit_stage",
                    evidence with { RuleOutcome = "hvac_candidate_clear_of_wall_context" },
                    ["classify.structural_context_pass", "classify.hvac_wall_clearance"]);
            }

            return Candidate(f, SegmentLabel.Clutter, 0.5f, "unsupported_geometry");
        }

        private StructuralContext BuildStructuralContext(IReadOnlyList<SegmentFeatures> features)
        {
            SceneBounds bounds = SceneBounds.From(features);
            var walls = new List<SegmentFeatures>();
            var floors = new List<SegmentFeatures>();
            var ceilings = new List<SegmentFeatures>();

            foreach (SegmentFeatures feature in features)
            {
                float absNormalZ = Math.Abs(Safe(feature.NormalZ));
                float planarity = Safe(feature.Planarity);
                float area = Math.Max(0f, Safe(feature.AreaM2));

                if (absNormalZ < _thresholds.WallNormalZAbsMax &&
                    planarity >= _thresholds.WallPlanarityMin &&
                    feature.SizeZ >= _thresholds.PartialWallMinHeightM)
                {
                    walls.Add(feature);
                }
                else if (IsRecoveredWallCandidate(feature))
                {
                    walls.Add(feature);
                }
                else if (IsWallLineFragmentShape(feature) &&
                         RoomBoundarySupport(feature, bounds, _thresholds.WallLineBoundaryToleranceM) != "none")
                {
                    walls.Add(feature);
                }

                if (_zBands.Floor.ContainsWithTolerance(Safe(feature.CentroidZ), _thresholds.StructuralZBandRecoveryToleranceM) &&
                    absNormalZ >= _thresholds.StructuralHorizontalRecoveryNormalZMin &&
                    planarity >= _thresholds.StructuralFloorRecoveryPlanarityMin &&
                    area >= _thresholds.StructuralFloorRecoveryMinAreaM2)
                {
                    floors.Add(feature);
                }

                if (_zBands.Ceiling.ContainsWithTolerance(Safe(feature.CentroidZ), _thresholds.StructuralZBandRecoveryToleranceM) &&
                    absNormalZ >= _thresholds.StructuralHorizontalRecoveryNormalZMin &&
                    planarity >= _thresholds.StructuralCeilingRecoveryPlanarityMin &&
                    area >= _thresholds.StructuralCeilingRecoveryMinAreaM2 &&
                    !IsMixedOrientationCeilingCandidate(feature, new StructuralContext(features, walls, floors, ceilings, Array.Empty<StructuralAssembly>(), new Dictionary<int, StructuralAssembly>(), bounds, bounds.FootprintAreaM2), out _))
                {
                    ceilings.Add(feature);
                }
                else if (IsBoundarySupportedCeilingSpan(feature, bounds, out _, out _))
                {
                    ceilings.Add(feature);
                }
            }

            IReadOnlyList<StructuralAssembly> wallAssemblies = BuildWallAssemblies(walls);
            Dictionary<int, StructuralAssembly> wallAssemblyBySegment = wallAssemblies
                .SelectMany(a => a.Members.Select(m => new KeyValuePair<int, StructuralAssembly>(m.SegmentIndex, a)))
                .GroupBy(pair => pair.Key)
                .ToDictionary(group => group.Key, group => group.First().Value);

            return new StructuralContext(features, walls, floors, ceilings, wallAssemblies, wallAssemblyBySegment, bounds, bounds.FootprintAreaM2);
        }

        private IReadOnlyList<StructuralAssembly> BuildWallAssemblies(IReadOnlyList<SegmentFeatures> wallCandidates)
        {
            var assemblies = new List<StructuralAssembly>();
            var visited = new HashSet<int>();
            foreach (SegmentFeatures seed in wallCandidates.OrderBy(f => f.SegmentIndex))
            {
                if (!visited.Add(seed.SegmentIndex))
                {
                    continue;
                }

                var members = new List<SegmentFeatures> { seed };
                bool changed;
                do
                {
                    changed = false;
                    foreach (SegmentFeatures candidate in wallCandidates)
                    {
                        if (visited.Contains(candidate.SegmentIndex))
                        {
                            continue;
                        }

                        if (members.Any(member => AreCoplanarWallNeighbors(member, candidate)))
                        {
                            members.Add(candidate);
                            visited.Add(candidate.SegmentIndex);
                            changed = true;
                        }
                    }
                }
                while (changed);

                float area = members.Sum(m => Math.Max(0f, Safe(m.AreaM2)));
                bool valid = area >= _thresholds.WallAssemblyMinAreaM2 &&
                             members.Count >= _thresholds.WallAssemblyMinSupportCount;
                string id = $"wall_assembly_{assemblies.Count + 1:D4}";
                assemblies.Add(new StructuralAssembly(id, members, area, members.Count, valid));
            }

            return assemblies;
        }

        private bool AreCoplanarWallNeighbors(SegmentFeatures a, SegmentFeatures b)
        {
            bool aXPlane = Safe(a.SizeX) <= Safe(a.SizeY);
            bool bXPlane = Safe(b.SizeX) <= Safe(b.SizeY);
            if (aXPlane != bXPlane)
            {
                return false;
            }

            float planeDistance = aXPlane
                ? Math.Abs(Safe(a.CentroidX) - Safe(b.CentroidX))
                : Math.Abs(Safe(a.CentroidY) - Safe(b.CentroidY));
            if (planeDistance > _thresholds.WallAssemblyPlaneDistanceM)
            {
                return false;
            }

            bool majorOverlap = aXPlane
                ? RangesOverlap(a.MinY, a.MaxY, b.MinY, b.MaxY, _thresholds.WallAssemblyOverlapToleranceM)
                : RangesOverlap(a.MinX, a.MaxX, b.MinX, b.MaxX, _thresholds.WallAssemblyOverlapToleranceM);
            bool verticalOverlapOrTouch = RangesOverlap(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ, _thresholds.WallAssemblyOverlapToleranceM);

            return majorOverlap && verticalOverlapOrTouch;
        }

        private bool IsRecoveredWallCandidate(SegmentFeatures feature)
        {
            return Math.Abs(Safe(feature.NormalZ)) <= _thresholds.StructuralWallRecoveryNormalZAbsMax &&
                   Safe(feature.Planarity) >= _thresholds.StructuralWallRecoveryPlanarityMin &&
                   Safe(feature.SizeZ) >= _thresholds.StructuralWallRecoveryMinHeightM &&
                   Math.Max(0f, Safe(feature.AreaM2)) >= _thresholds.StructuralWallRecoveryMinAreaM2;
        }

        private bool IsAlignedWallFragmentCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out StructuralContextEvidence? evidence)
        {
            evidence = null;
            if (Math.Abs(Safe(feature.NormalZ)) > _thresholds.StructuralWallRecoveryNormalZAbsMax ||
                Safe(feature.Planarity) < _thresholds.StructuralWallFragmentPlanarityMin ||
                Safe(feature.SizeZ) < _thresholds.StructuralWallFragmentMinHeightM ||
                Math.Max(0f, Safe(feature.AreaM2)) < _thresholds.StructuralWallFragmentMinAreaM2)
            {
                return false;
            }

            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.StructuralWallFragmentPlaneDistanceM,
                _thresholds.StructuralWallFragmentOverlapToleranceM);

            if (!wallEvidence.WallClearanceM.HasValue ||
                wallEvidence.WallClearanceM.Value > _thresholds.StructuralWallFragmentPlaneDistanceM)
            {
                return false;
            }

            evidence = wallEvidence with
            {
                StructuralContextStage = "classify.structural_context_pass",
                WallPlaneAssociation = "aligned_coplanar_wall_fragment",
                ReviewSubtype = "generic_review",
                RuleOutcome = "wall_fragment_recovered_by_coplanar_context"
            };
            return true;
        }

        private bool IsRecoveredFloorCandidate(SegmentFeatures feature)
        {
            return _zBands.Floor.ContainsWithTolerance(Safe(feature.CentroidZ), _thresholds.StructuralZBandRecoveryToleranceM) &&
                   Math.Abs(Safe(feature.NormalZ)) >= _thresholds.StructuralHorizontalRecoveryNormalZMin &&
                   Safe(feature.Planarity) >= _thresholds.StructuralFloorRecoveryPlanarityMin &&
                   Math.Max(0f, Safe(feature.AreaM2)) >= _thresholds.StructuralFloorRecoveryMinAreaM2;
        }

        private bool IsRecoveredCeilingCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out StructuralContextEvidence? evidence)
        {
            evidence = null;
            if (IsMixedOrientationCeilingCandidate(feature, context, out _) ||
                IsTinyOverheadFixtureCandidate(feature, context) ||
                !_zBands.Ceiling.ContainsWithTolerance(Safe(feature.CentroidZ), _thresholds.StructuralZBandRecoveryToleranceM) ||
                Math.Abs(Safe(feature.NormalZ)) < _thresholds.StructuralHorizontalRecoveryNormalZMin ||
                Safe(feature.Planarity) < _thresholds.StructuralCeilingRecoveryPlanarityMin ||
                Math.Max(0f, Safe(feature.AreaM2)) < _thresholds.StructuralCeilingRecoveryMinAreaM2)
            {
                return false;
            }

            float footprintCoverage = FootprintCoverage(feature, context);
            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.CeilingSpanBoundaryToleranceM);
            evidence = ContextFor(
                feature,
                "classify.structural_context_pass",
                "ceiling_recovered",
                zRelation: "ceiling_band",
                footprintCoverage: footprintCoverage,
                roomBoundarySupport: boundarySupport);
            return true;
        }

        private bool TryBoundarySupportedCeilingCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (IsMixedOrientationCeilingCandidate(feature, context, out _) ||
                !IsBoundarySupportedCeilingSpan(feature, context.Bounds, out float footprintCoverage, out string boundarySupport) ||
                IsTinyOverheadFixtureCandidate(feature, context))
            {
                return false;
            }

            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.structural_context_pass",
                "ceiling_recovered_by_boundary_support",
                zRelation: Safe(feature.MaxZ) >= _zBands.Ceiling.Low - _thresholds.StructuralZBandRecoveryToleranceM
                    ? "ceiling_band"
                    : "near_ceiling_band",
                footprintCoverage: footprintCoverage,
                roomBoundarySupport: boundarySupport);

            decision = Candidate(
                feature,
                SegmentLabel.CeilingCandidate,
                Math.Clamp(0.64f + footprintCoverage * 0.25f, 0.64f, 0.86f),
                "structural_context_recovered_ceiling_span_by_room_boundary_support",
                evidence,
                ["classify.structural_context_pass"]);
            return true;
        }

        private bool IsBoundarySupportedCeilingSpan(
            SegmentFeatures feature,
            SceneBounds bounds,
            out float footprintCoverage,
            out string boundarySupport)
        {
            footprintCoverage = FootprintCoverage(feature, bounds.FootprintAreaM2);
            boundarySupport = RoomBoundarySupport(feature, bounds, _thresholds.CeilingSpanBoundaryToleranceM);
            if (IsVerticalCeilingRejectCandidate(feature))
            {
                return false;
            }

            bool reachesCeilingBand = Safe(feature.MaxZ) >= _zBands.Ceiling.Low - _thresholds.StructuralZBandRecoveryToleranceM;
            bool horizontalEnough = Math.Abs(Safe(feature.NormalZ)) >= _thresholds.StructuralHorizontalRecoveryNormalZMin;
            bool roomScale = Math.Max(0f, Safe(feature.AreaM2)) >= _thresholds.CeilingSpanMinAreaM2 &&
                             footprintCoverage >= _thresholds.CeilingSpanMinFootprintCoverage;
            bool boundaryAnchored = boundarySupport != "none" &&
                                    Math.Max(0f, Safe(feature.AreaM2)) >= _thresholds.CeilingSpanMinAreaM2;

            return reachesCeilingBand && horizontalEnough && (roomScale || boundaryAnchored);
        }

        private bool TryMixedOrientationCeilingBlock(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (!IsMixedOrientationCeilingCandidate(feature, context, out StructuralContextEvidence? evidence))
            {
                return false;
            }

            decision = Candidate(
                feature,
                SegmentLabel.ReviewRequired,
                0.57f,
                "mixed_orientation_ceiling_wall_shell_blocked_from_ceiling_candidate",
                evidence,
                ["classify.structural_context_pass", "classify.mixed_orientation_split"]);
            return true;
        }

        private bool IsMixedOrientationCeilingCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out StructuralContextEvidence? evidence)
        {
            evidence = null;
            float roomHeight = RoomHeight();
            float depthRatio = Math.Max(0f, Safe(feature.SizeZ)) / roomHeight;
            float ceilingBandThickness = Math.Max(0.01f, _zBands.Ceiling.High - _zBands.Ceiling.Low + _thresholds.StructuralZBandRecoveryToleranceM);
            float pointPurityProxy = Math.Clamp(ceilingBandThickness / Math.Max(0.01f, Safe(feature.SizeZ)), 0f, 1f);
            float footprintCoverage = FootprintCoverage(feature, context);
            bool reachesCeilingBand = Safe(feature.MaxZ) >= _zBands.Ceiling.Low - _thresholds.StructuralZBandRecoveryToleranceM;
            bool reachesFarBelowCeiling = Safe(feature.MinZ) < _zBands.Ceiling.Low - (roomHeight * _thresholds.CeilingMixedMaxDepthRatio);
            bool ceilingDominantNormal = Math.Abs(Safe(feature.NormalZ)) >= _thresholds.StructuralHorizontalRecoveryNormalZMin;
            bool mixedDepth = depthRatio >= _thresholds.CeilingMixedMaxDepthRatio;
            bool poorPurity = pointPurityProxy < _thresholds.CeilingMixedMinPointPurity;
            bool roomScale = footprintCoverage >= _thresholds.CeilingMixedMinFootprintCoverage;

            if (!reachesCeilingBand || !reachesFarBelowCeiling || !ceilingDominantNormal || !mixedDepth || !poorPurity || !roomScale)
            {
                return false;
            }

            evidence = ContextFor(
                feature,
                "classify.mixed_orientation_split",
                "mixed_orientation_ceiling_blocked",
                zRelation: "mixed_ceiling_wall_depth",
                footprintCoverage: footprintCoverage,
                roomBoundarySupport: RoomBoundarySupport(feature, context.Bounds, _thresholds.CeilingSpanBoundaryToleranceM),
                orientation: "mixed",
                mixedOrientationReason: "full_room_depth_with_ceiling_dominant_pca",
                ceilingVerticalDepthRatio: depthRatio,
                ceilingPointPurity: pointPurityProxy,
                colorContrast: ColorContrast(feature),
                rgbStdDev: Safe(feature.RgbStdDev),
                rgbRange: Safe(feature.RgbRange),
                reviewSubtype: Safe(feature.RgbRange) >= _thresholds.WindowMinRgbRange || IsCoolOrDarkGlassColor(feature)
                    ? "opening_review"
                    : "generic_review");
            return true;
        }

        private bool IsTinyOverheadFixtureCandidate(SegmentFeatures feature, StructuralContext context)
        {
            float footprintCoverage = FootprintCoverage(feature, context);
            bool nearCeiling = Safe(feature.MaxZ) >= _zBands.Ceiling.Low - _thresholds.StructuralZBandRecoveryToleranceM;
            bool smallFootprint = footprintCoverage <= _thresholds.CeilingFixtureMaxFootprintCoverage;
            bool smallArea = Math.Max(0f, Safe(feature.AreaM2)) <= _thresholds.CeilingFixtureMaxAreaM2;
            return nearCeiling && smallFootprint && smallArea;
        }

        private bool TryWallLineFragmentCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out StructuralContextEvidence? evidence)
        {
            evidence = null;
            if (!IsWallLineFragmentShape(feature))
            {
                return false;
            }

            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.WallLineBoundaryToleranceM);
            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.StructuralWallFragmentPlaneDistanceM,
                _thresholds.StructuralWallFragmentOverlapToleranceM);
            bool alignedWithKnownWall = wallEvidence.WallClearanceM.HasValue &&
                                        wallEvidence.WallClearanceM.Value <= _thresholds.StructuralWallFragmentPlaneDistanceM;

            if (boundarySupport == "none" && !alignedWithKnownWall)
            {
                return false;
            }

            string support = boundarySupport == "none" ? "aligned_wall_candidate_line" : "room_boundary_line";
            evidence = wallEvidence with
            {
                StructuralContextStage = "classify.structural_context_pass",
                RoomBoundarySupport = boundarySupport,
                WallLineSupport = support,
                WallPlaneAssociation = alignedWithKnownWall ? "aligned_coplanar_wall_fragment" : "room_boundary_wall_line",
                ReviewSubtype = "generic_review",
                RuleOutcome = "wall_fragment_recovered_by_wall_line_support"
            };
            return true;
        }

        private bool TrySmallCoplanarFinishPatch(
            SegmentFeatures feature,
            StructuralContext context,
            out StructuralContextEvidence? evidence)
        {
            evidence = null;
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float thickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float floorGap = Safe(feature.MinZ) - _zBands.Floor.High;
            float topAboveFloor = Safe(feature.MaxZ) - _zBands.Floor.High;

            if (Math.Abs(Safe(feature.NormalZ)) > _thresholds.SmallCoplanarFinishMaxAbsNormalZ ||
                height < _thresholds.SmallCoplanarFinishMinHeightM ||
                thickness > _thresholds.SmallCoplanarFinishMaxThicknessM ||
                area < _thresholds.SmallCoplanarFinishMinAreaM2)
            {
                return false;
            }

            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.WallLineBoundaryToleranceM);
            bool floorAdjacentLowFurnitureLike =
                floorGap <= _thresholds.SmallCoplanarFinishMaxFloorGapM &&
                topAboveFloor < _thresholds.SmallCoplanarFinishMinTopAboveFloorM;
            if (floorAdjacentLowFurnitureLike)
            {
                return false;
            }

            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.StructuralWallFragmentPlaneDistanceM,
                _thresholds.StructuralWallFragmentOverlapToleranceM);

            if (!wallEvidence.WallClearanceM.HasValue ||
                wallEvidence.WallClearanceM.Value > _thresholds.StructuralWallFragmentPlaneDistanceM)
            {
                return false;
            }

            evidence = wallEvidence with
            {
                StructuralContextStage = "classify.structural_context_pass",
                RoomBoundarySupport = boundarySupport,
                WallPlaneAssociation = "small_aligned_coplanar_finish_patch",
                Orientation = "vertical",
                ReviewSubtype = "generic_review",
                RuleOutcome = "small_coplanar_finish_patch_recovered"
            };
            return true;
        }

        private bool TryPostBeamWallRecovery(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float horizontalThickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float horizontalLength = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float zRatio = (Safe(feature.MinZ) - _zBands.Floor.High) / RoomHeight();

            if (Math.Abs(Safe(feature.NormalZ)) > _thresholds.WallLineFragmentNormalZAbsMax ||
                height < _thresholds.PostBeamWallMinHeightM ||
                horizontalThickness > _thresholds.PostBeamWallMaxThicknessM ||
                horizontalLength < _thresholds.PostBeamWallMinLongExtentM ||
                zRatio < _thresholds.PostBeamWallMinZRatio)
            {
                return false;
            }

            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.WallLineBoundaryToleranceM);
            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.StructuralWallFragmentPlaneDistanceM + _thresholds.BeamCeilingSideWallDistanceM,
                _thresholds.WallAssemblyOverlapToleranceM);
            IReadOnlyList<string> beamSourceIds = FindNearbyBeamLikeSourceIds(feature, context);
            bool hasWallSupport = wallEvidence.NearestWallCandidateIds.Count > 0 || boundarySupport != "none";

            if (!hasWallSupport || beamSourceIds.Count == 0)
            {
                return false;
            }

            StructuralContextEvidence evidence = wallEvidence with
            {
                StructuralContextStage = "classify.post_beam_wall_recovery",
                RoomBoundarySupport = boundarySupport,
                WallLineSupport = wallEvidence.NearestWallCandidateIds.Count > 0
                    ? "post_beam_aligned_lower_wall"
                    : "post_beam_room_boundary_line",
                Orientation = "vertical",
                PostBeamWallSourceIds = beamSourceIds,
                ReviewSubtype = "generic_review",
                RuleOutcome = "post_beam_wall_fragment_recovered"
            };

            decision = Candidate(
                feature,
                SegmentLabel.FinishSurfaceCandidate,
                0.63f,
                "upper_finish_surface_fragment_recovered_from_clutter",
                evidence,
                ["classify.structural_context_pass", "classify.post_beam_wall_recovery"]);
            return true;
        }

        private bool TryHorizontalFinishSurfaceAboveOpening(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            if (absNormalZ < 0.65f)
            {
                return false;
            }

            float heightAboveFloor = Safe(feature.CentroidZ) - _zBands.Floor.High;
            float ceilingClearance = _zBands.Ceiling.Low - Safe(feature.MaxZ);
            if (heightAboveFloor < 1.75f ||
                ceilingClearance < _thresholds.ZBandToleranceM ||
                ceilingClearance > _thresholds.BeamMaxCeilingDistanceM)
            {
                return false;
            }

            (float shortest, float middle, float longest) = SortedExtents(feature);
            if (longest < 0.45f ||
                middle < 0.08f ||
                Math.Max(0f, Safe(feature.AreaM2)) < 0.04f)
            {
                return false;
            }

            FinishSupport connectedSupport = FindConnectedFinishSupport(
                feature,
                context,
                _thresholds.ConnectedFinishSupportGapM);
            float aggregateArea = connectedSupport.AreaM2 + Math.Max(0f, Safe(feature.AreaM2));
            if (connectedSupport.Ids.Count == 0 ||
                (Safe(feature.Planarity) < 0.05f && aggregateArea < _thresholds.ConnectedFinishAssemblyMinAreaM2))
            {
                return false;
            }

            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.structural_context_pass",
                "horizontal_finish_surface_above_opening_recovered",
                nearestWallIds: connectedSupport.Ids,
                wallClearance: connectedSupport.MinDistanceM,
                orientation: "horizontal",
                ceilingDistance: ceilingClearance,
                beamDepthZ: Math.Max(0f, Safe(feature.SizeZ)),
                beamBottomHeight: Safe(feature.MinZ),
                beamSpanMode: "visible_finish_surface",
                spanWallIds: connectedSupport.Ids,
                assemblyAreaM2: aggregateArea,
                assemblySupportCount: connectedSupport.Count + 1);

            decision = Candidate(
                feature,
                SegmentLabel.FinishSurfaceCandidate,
                Math.Clamp(0.60f + Safe(feature.Planarity) * 0.18f, 0.60f, 0.78f),
                "horizontal_finish_surface_above_opening_recovered",
                evidence,
                ["classify.structural_context_pass", "classify.beam_span_ceiling_context"]);
            return true;
        }

        private bool TryConnectedFinishSurfaceRecovery(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (feature.PointCount < 32)
            {
                return false;
            }

            float area = Math.Max(0f, Safe(feature.AreaM2));
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            float zAboveFloor = Safe(feature.CentroidZ) - _zBands.Floor.High;
            float ceilingClearance = _zBands.Ceiling.Low - Safe(feature.MaxZ);
            (float shortest, float middle, float longest) = SortedExtents(feature);

            bool horizontalFinishFragment =
                absNormalZ >= _thresholds.ConnectedFinishHorizontalNormalZMin &&
                zAboveFloor >= _thresholds.ConnectedFinishHorizontalMinHeightAboveFloorM &&
                ceilingClearance >= _thresholds.ZBandToleranceM &&
                longest >= _thresholds.ConnectedFinishHorizontalMinLongExtentM &&
                middle >= _thresholds.ConnectedFinishHorizontalMinMiddleExtentM &&
                area >= _thresholds.ConnectedFinishMinAreaM2;

            bool thinVerticalFinishFragment =
                (absNormalZ <= _thresholds.ConnectedFinishVerticalMaxAbsNormalZ ||
                 IsVerticalDominantExtent(feature, longest)) &&
                Math.Max(0f, Safe(feature.SizeZ)) >= _thresholds.ConnectedFinishVerticalMinHeightM &&
                Safe(feature.MaxZ) - _zBands.Floor.High >= _thresholds.ConnectedFinishVerticalMinTopAboveFloorM &&
                shortest <= _thresholds.ConnectedFinishMaxThicknessM &&
                longest >= _thresholds.ConnectedFinishVerticalMinLongExtentM &&
                area >= _thresholds.ConnectedFinishMinAreaM2;

            if (!horizontalFinishFragment && !thinVerticalFinishFragment)
            {
                return false;
            }

            if (horizontalFinishFragment && LooksLikeLowHorizontalNonHvacSurface(feature))
            {
                return false;
            }

            FinishSupport connectedSupport = FindConnectedFinishSupport(
                feature,
                context,
                _thresholds.ConnectedFinishSupportGapM);
            float aggregateArea = connectedSupport.AreaM2 + area;
            if (connectedSupport.Count == 0 ||
                aggregateArea < _thresholds.ConnectedFinishAssemblyMinAreaM2)
            {
                return false;
            }

            string orientation = horizontalFinishFragment ? "horizontal" : "vertical";
            string outcome = horizontalFinishFragment
                ? "connected_horizontal_finish_surface_recovered"
                : "connected_thin_finish_surface_strip_recovered";
            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.connected_finish_surface_recovery",
                outcome,
                nearestWallIds: connectedSupport.Ids,
                wallClearance: connectedSupport.MinDistanceM,
                orientation: orientation,
                assemblyAreaM2: aggregateArea,
                assemblySupportCount: connectedSupport.Count + 1,
                reviewSubtype: "generic_review");

            decision = Candidate(
                feature,
                SegmentLabel.FinishSurfaceCandidate,
                horizontalFinishFragment ? 0.62f : 0.61f,
                outcome,
                evidence,
                ["classify.structural_context_pass"]);
            return true;
        }

        private bool TryWindowNeighborPromotion(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (!_thresholds.EnableDoorWindowColorReview ||
                !_thresholds.EmitWindowCandidates ||
                !feature.HasRgb ||
                feature.PointCount < 24)
            {
                return false;
            }

            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            if (height < _thresholds.WindowNeighborMinHeightM ||
                width < _thresholds.WindowNeighborMinWidthM ||
                area < _thresholds.WindowNeighborMinAreaM2 ||
                area > _thresholds.WindowMaxSegmentAreaM2 ||
                height > _thresholds.WindowMaxHeightM + 0.75f ||
                width > _thresholds.WindowMaxWidthM + 0.75f ||
                zAboveFloor <= _thresholds.OpeningMinSillHeightM)
            {
                return false;
            }

            float colorContrast = ColorContrast(feature);
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            bool localWindowEvidence =
                colorContrast >= _thresholds.DoorWindowColorDeltaMin ||
                rgbStdDev >= _thresholds.WindowMinRgbStdDev * 0.6f ||
                rgbRange >= _thresholds.WindowMinRgbRange * 0.5f ||
                IsCoolOrDarkGlassColor(feature);
            bool frameLikeShape =
                height >= _thresholds.WindowNeighborMinHeightM &&
                Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY))) <= _thresholds.WindowNeighborMaxFrameThicknessM;
            if (!localWindowEvidence && !frameLikeShape)
            {
                return false;
            }

            WindowSupport support = FindWindowNeighborSupport(feature, context);
            if (support.Ids.Count == 0)
            {
                return false;
            }

            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.window_neighbor_recovery",
                "window_neighbor_candidate_promoted",
                nearestWallIds: support.Ids,
                wallClearance: support.MinDistanceM,
                colorContrast: colorContrast,
                rgbStdDev: rgbStdDev,
                rgbRange: rgbRange,
                planeOffset: support.MinDistanceM,
                openingOrientation: "vertical",
                wallPlaneAssociation: "near_window_anchor",
                orientation: "vertical",
                reviewSubtype: "opening_review");

            decision = Candidate(
                feature,
                SegmentLabel.Window,
                0.63f,
                "window_neighbor_candidate_promoted",
                evidence,
                ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
            return true;
        }

        private FinishSupport FindConnectedFinishSupport(
            SegmentFeatures feature,
            StructuralContext context,
            float maxGap)
        {
            var supports = new List<(string Id, float AreaM2, float DistanceM)>();
            foreach (SegmentFeatures wall in context.WallCandidates)
            {
                if (wall.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                float planeDistance = DistanceToWallPlane(feature, wall, _thresholds.WallAssemblyOverlapToleranceM);
                float boxDistance = BoundingBoxDistance(feature, wall);
                float distance = Math.Min(
                    float.IsFinite(planeDistance) ? planeDistance : float.PositiveInfinity,
                    boxDistance);
                if (!float.IsFinite(distance) || distance > maxGap)
                {
                    continue;
                }

                bool verticalOverlap = RangesOverlap(
                    feature.MinZ,
                    feature.MaxZ,
                    wall.MinZ,
                    wall.MaxZ,
                    _thresholds.ConnectedFinishSupportGapM);
                bool planOverlap = RangesOverlap(
                    feature.MinX,
                    feature.MaxX,
                    wall.MinX,
                    wall.MaxX,
                    _thresholds.ConnectedFinishSupportGapM) ||
                    RangesOverlap(
                        feature.MinY,
                        feature.MaxY,
                        wall.MinY,
                        wall.MaxY,
                        _thresholds.ConnectedFinishSupportGapM);
                if (!verticalOverlap && !planOverlap)
                {
                    continue;
                }

                supports.Add((SegmentId(wall.SegmentIndex), Math.Max(0f, Safe(wall.AreaM2)), distance));
            }

            var ordered = supports
                .OrderBy(item => item.DistanceM)
                .ThenByDescending(item => item.AreaM2)
                .Take(6)
                .ToArray();
            return new FinishSupport(
                ordered.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray(),
                ordered.Sum(item => item.AreaM2),
                ordered.Length,
                ordered.Length == 0 ? null : ordered.Min(item => item.DistanceM));
        }

        private WindowSupport FindWindowNeighborSupport(SegmentFeatures feature, StructuralContext context)
        {
            var supports = new List<(string Id, float DistanceM)>();
            foreach (SegmentFeatures candidate in context.AllFeatures)
            {
                if (candidate.SegmentIndex == feature.SegmentIndex ||
                    !IsWindowAnchorCandidate(candidate, context))
                {
                    continue;
                }

                float distance = BoundingBoxDistance(feature, candidate);
                if (distance > _thresholds.WindowNeighborMaxDistanceM)
                {
                    continue;
                }

                bool zOverlap = RangesOverlap(
                    feature.MinZ,
                    feature.MaxZ,
                    candidate.MinZ,
                    candidate.MaxZ,
                    _thresholds.WindowNeighborMaxDistanceM);
                if (!zOverlap)
                {
                    continue;
                }

                supports.Add((SegmentId(candidate.SegmentIndex), distance));
            }

            var ordered = supports
                .OrderBy(item => item.DistanceM)
                .Take(4)
                .ToArray();
            return new WindowSupport(
                ordered.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray(),
                ordered.Length == 0 ? null : ordered.Min(item => item.DistanceM));
        }

        private bool IsWindowAnchorCandidate(SegmentFeatures feature, StructuralContext context)
        {
            if (!feature.HasRgb ||
                Math.Abs(Safe(feature.NormalZ)) > _thresholds.StructuralWallRecoveryNormalZAbsMax)
            {
                return false;
            }

            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            if (height < _thresholds.WindowMinHeightM ||
                height > _thresholds.WindowMaxHeightM ||
                width < _thresholds.WindowMinWidthM ||
                width > _thresholds.WindowMaxWidthM ||
                area > _thresholds.WindowMaxSegmentAreaM2 ||
                zAboveFloor <= _thresholds.OpeningMinSillHeightM ||
                zAboveFloor > _thresholds.OpeningMaxSillHeightM)
            {
                return false;
            }

            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.OpeningWallAssociationM + _thresholds.WindowNeighborMaxPlaneOffsetM,
                _thresholds.HvacWallOverlapToleranceM);
            if (!wallEvidence.WallClearanceM.HasValue)
            {
                return false;
            }

            float contrast = ColorContrast(feature);
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            return contrast >= _thresholds.WindowColorContrastMin ||
                   rgbStdDev >= _thresholds.WindowMinRgbStdDev ||
                   rgbRange >= _thresholds.WindowMinRgbRange ||
                   IsCoolOrDarkGlassColor(feature);
        }

        private IReadOnlyList<string> FindNearbyBeamLikeSourceIds(SegmentFeatures feature, StructuralContext context)
        {
            var ids = new List<string>();
            foreach (SegmentFeatures candidate in context.AllFeatures)
            {
                if (candidate.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                (float shortest, _, float longest) = SortedExtents(candidate);
                bool beamScale = longest >= _thresholds.BeamMinLengthM &&
                                 shortest <= _thresholds.BeamMaxCrossSectionM &&
                                 Math.Max(0f, Safe(candidate.SizeZ)) <= _thresholds.BeamMaxDepthZM;
                bool nearLowerEdge = Safe(candidate.MinZ) <= Safe(feature.MinZ) + _thresholds.BeamCeilingSideWallDistanceM &&
                                     Safe(candidate.MaxZ) >= Safe(feature.MinZ) - _thresholds.BeamCeilingSideWallDistanceM;
                bool planOverlap = RangesOverlap(feature.MinX, feature.MaxX, candidate.MinX, candidate.MaxX, _thresholds.BeamWallSpanToleranceM) ||
                                   RangesOverlap(feature.MinY, feature.MaxY, candidate.MinY, candidate.MaxY, _thresholds.BeamWallSpanToleranceM);

                if (beamScale && nearLowerEdge && planOverlap)
                {
                    ids.Add(SegmentId(candidate.SegmentIndex));
                }
            }

            return ids.Distinct(StringComparer.Ordinal).Take(4).ToArray();
        }

        private bool IsWallLineFragmentShape(SegmentFeatures feature)
        {
            float horizontalThickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float horizontalLength = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            return Math.Abs(Safe(feature.NormalZ)) <= _thresholds.WallLineFragmentNormalZAbsMax &&
                   Math.Max(0f, Safe(feature.SizeZ)) >= _thresholds.WallLineFragmentMinHeightM &&
                   Math.Max(0f, Safe(feature.AreaM2)) >= _thresholds.WallLineFragmentMinAreaM2 &&
                   horizontalThickness <= _thresholds.WallLineFragmentMaxThicknessM &&
                   horizontalLength >= _thresholds.WallLineFragmentMinLongExtentM;
        }

        private bool IsVerticalCeilingRejectCandidate(SegmentFeatures feature)
        {
            return Math.Abs(Safe(feature.NormalZ)) <= _thresholds.CeilingVerticalRejectNormalZAbsMax ||
                   IsVerticalDominantExtent(feature, SortedExtents(feature).Longest);
        }

        private bool LooksLikeIsolatedFurnitureWallFragment(
            SegmentFeatures feature,
            StructuralAssembly? assembly,
            StructuralContext context)
        {
            if (assembly?.IsValid == true)
            {
                return false;
            }

            bool smallWallLike =
                Math.Abs(Safe(feature.NormalZ)) <= _thresholds.StructuralWallRecoveryNormalZAbsMax &&
                Math.Max(0f, Safe(feature.AreaM2)) <= _thresholds.IsolatedWallFragmentMaxAreaM2 &&
                Math.Max(0f, Safe(feature.SizeZ)) <= _thresholds.IsolatedWallFragmentMaxHeightM;
            if (!smallWallLike)
            {
                return false;
            }

            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.WallLineBoundaryToleranceM);
            return assembly != null || boundarySupport == "none";
        }

        private StructuralContextEvidence BuildAssemblyEvidence(
            SegmentFeatures feature,
            StructuralAssembly? assembly,
            string outcome)
        {
            IReadOnlyList<string> neighborIds = assembly == null
                ? Array.Empty<string>()
                : assembly.Members
                    .Where(member => member.SegmentIndex != feature.SegmentIndex)
                    .Select(member => SegmentId(member.SegmentIndex))
                    .ToArray();

            return ContextFor(
                feature,
                "classify.structural_context_pass",
                outcome,
                orientation: OrientationFor(feature),
                coplanarAssemblyId: assembly?.Id,
                coplanarNeighborIds: neighborIds,
                assemblyAreaM2: assembly?.AreaM2,
                assemblySupportCount: assembly?.SupportCount);
        }

        private bool TryColumnCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float roomHeight = Math.Max(0.01f, _zBands.Ceiling.Low - _zBands.Floor.High);
            float spanRatio = height / roomHeight;
            float horizontalThickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float horizontalWidth = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));

            if (height < _thresholds.ColumnMinHeightM ||
                spanRatio < _thresholds.ColumnMinSpanRatio ||
                horizontalThickness > _thresholds.ColumnMaxThicknessM ||
                horizontalWidth > _thresholds.ColumnMaxThicknessM * 2.75f)
            {
                return false;
            }

            IReadOnlyList<string> supportingWalls = FindColumnSupportIds(feature, context);
            if (supportingWalls.Count < _thresholds.ColumnMinWallSupportCount)
            {
                return false;
            }

            int wallSupportCount = supportingWalls.Count(id => !id.StartsWith("room_boundary:", StringComparison.Ordinal));
            bool hasBoundarySupport = supportingWalls.Count > wallSupportCount;
            string supportMode = wallSupportCount >= 2
                ? "between_walls"
                : hasBoundarySupport
                    ? "room_boundary"
                    : "adjacent_walls";
            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.column_context_pass",
                "column_candidate_by_vertical_span_and_wall_support",
                nearestWallIds: supportingWalls,
                orientation: "vertical",
                columnSpanRatio: spanRatio,
                columnSupportMode: supportMode);

            bool completeEnough = spanRatio >= _thresholds.ColumnFinalMinSpanRatio &&
                                  supportingWalls.Count >= _thresholds.ColumnMinWallSupportCount;
            decision = Candidate(
                feature,
                completeEnough ? SegmentLabel.Column : SegmentLabel.ReviewRequired,
                completeEnough ? 0.64f : 0.58f,
                completeEnough
                    ? "column_candidate_by_vertical_span_and_wall_support"
                    : "column_like_vertical_candidate_requires_review",
                evidence,
                ["classify.structural_context_pass", "classify.column_context_pass"]);
            return true;
        }

        private bool TryBeamCandidate(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (feature.PointCount < _thresholds.BeamMinPointCount)
            {
                return false;
            }

            (float shortest, float middle, float longest) = SortedExtents(feature);
            if (longest < _thresholds.BeamMinLengthM ||
                shortest > _thresholds.BeamMaxCrossSectionM ||
                middle > _thresholds.BeamMaxCrossSectionM ||
                IsVerticalDominantExtent(feature, longest))
            {
                return false;
            }

            float beamDepthZ = Math.Max(0f, Safe(feature.SizeZ));
            float beamBottomHeight = Safe(feature.MinZ);
            float roomHeight = Math.Max(0.01f, _zBands.Ceiling.Low - _zBands.Floor.High);
            float bottomHeightRatio = (beamBottomHeight - _zBands.Floor.High) / roomHeight;
            if (beamDepthZ > _thresholds.BeamMaxDepthZM ||
                beamBottomHeight - _zBands.Floor.High < _thresholds.BeamMinBottomDistanceAboveFloorM ||
                bottomHeightRatio < _thresholds.BeamMinBottomHeightRatio)
            {
                return false;
            }

            float ceilingDistance = _zBands.Ceiling.Low - Safe(feature.MaxZ);
            if (ceilingDistance < -_thresholds.ZBandToleranceM ||
                ceilingDistance > _thresholds.BeamMaxCeilingDistanceM)
            {
                return false;
            }

            IReadOnlyList<string> spanWalls = FindSpanWallIds(feature, context);
            IReadOnlyList<string> ceilingSideWalls = FindCeilingSideWallLineIds(feature, context);
            string spanMode = spanWalls.Count >= 2
                ? "wall_to_wall"
                : ceilingSideWalls.Count > 0
                    ? "ceiling_side_wall_line"
                    : "missing_support";
            IReadOnlyList<string> evidenceWalls = spanWalls.Count >= 2 ? spanWalls : ceilingSideWalls;
            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.structural_context_pass",
                spanMode == "missing_support"
                    ? "beam_like_candidate_missing_finish_span_context"
                    : "beam_like_visible_finish_surface_candidate",
                ceilingDistance: ceilingDistance,
                beamDepthZ: beamDepthZ,
                beamBottomHeight: beamBottomHeight,
                beamSpanMode: spanMode,
                spanWallIds: evidenceWalls);

            if (spanMode != "missing_support")
            {
                decision = Candidate(
                    feature,
                    SegmentLabel.Beam,
                    Math.Clamp(0.60f + Safe(feature.Linearity) * 0.22f, 0.60f, 0.82f),
                    spanMode == "wall_to_wall"
                        ? "beam_candidate_with_wall_span_context"
                        : "beam_candidate_with_ceiling_side_wall_line",
                    evidence,
                    ["classify.structural_context_pass", "classify.beam_span_ceiling_context"]);
                return true;
            }

            if (middle <= _thresholds.BeamMaxCrossSectionM)
            {
                decision = Candidate(
                    feature,
                    SegmentLabel.Clutter,
                    0.57f,
                    "unsupported_elongated_near_ceiling_candidate_missing_finish_span_context",
                    evidence,
                    ["classify.structural_context_pass", "classify.beam_span_ceiling_context"]);
                return true;
            }

            return false;
        }

        private bool TryOpeningReview(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (!_thresholds.EnableDoorWindowColorReview || !feature.HasRgb)
            {
                return false;
            }

            bool verticalWallAssociatedSurface =
                Math.Abs(Safe(feature.NormalZ)) <= _thresholds.StructuralWallRecoveryNormalZAbsMax &&
                Safe(feature.SizeZ) >= _thresholds.OpeningMinVerticalHeightM;
            if (!verticalWallAssociatedSurface)
            {
                return false;
            }

            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.OpeningWallAssociationM,
                _thresholds.HvacWallOverlapToleranceM);
            if (!wallEvidence.WallClearanceM.HasValue ||
                wallEvidence.WallClearanceM.Value > _thresholds.OpeningWallAssociationM)
            {
                return false;
            }

            float width = Math.Max(Safe(feature.SizeX), Safe(feature.SizeY));
            float height = Safe(feature.SizeZ);
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float planeOffset = wallEvidence.WallClearanceM ?? 0f;
            float colorContrast = ColorContrast(feature);
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            bool doorPanelLike = IsDoorPanelLikeCandidate(feature);
            bool colorOrOffsetEvidence = HasOpeningColorOrOffsetEvidence(feature, colorContrast, rgbStdDev, rgbRange, planeOffset);
            bool rawStrongWindowColorEvidence =
                _thresholds.EmitWindowCandidates &&
                HasStrongWindowColorEvidence(feature, colorContrast, rgbStdDev, rgbRange);
            bool windowColorSurfaceShape = HasWindowColorSurfaceShape(feature);
            if (rawStrongWindowColorEvidence &&
                !windowColorSurfaceShape &&
                !doorPanelLike)
            {
                return false;
            }

            if (!doorPanelLike &&
                !colorOrOffsetEvidence)
            {
                return false;
            }

            StructuralContextEvidence evidence = wallEvidence with
            {
                StructuralContextStage = "classify.opening_color_depth_review",
                ColorContrast = colorContrast,
                RgbStdDev = rgbStdDev,
                RgbRange = rgbRange,
                PlaneOffsetM = planeOffset,
                OpeningOrientation = "vertical",
                WallPlaneAssociation = "wall_plane_associated",
                Orientation = "vertical",
                ReviewSubtype = "opening_review",
                ZBandRelation = zAboveFloor <= _thresholds.OpeningMinSillHeightM ? "near_floor_band" : "above_floor_band"
            };

            if (!_thresholds.ActiveCableTrayEnabled && doorPanelLike)
            {
                if (zAboveFloor > _thresholds.DoorPanelMaxFloorGapM)
                {
                    return false;
                }

                decision = Candidate(
                    feature,
                    SegmentLabel.Door,
                    0.60f,
                    "door_panel_like_vertical_candidate_reused_from_cabletray_features",
                    evidence with { RuleOutcome = "door_panel_candidate" },
                    ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
                return true;
            }

            if (height >= _thresholds.DoorMinHeightM &&
                width >= _thresholds.MinGapWidthM &&
                width <= _thresholds.MaxGapWidthM &&
                zAboveFloor <= _thresholds.OpeningMinSillHeightM)
            {
                decision = Candidate(
                    feature,
                    SegmentLabel.Door,
                    0.62f,
                    "door_color_or_plane_offset_evidence",
                    evidence with { RuleOutcome = "door_candidate" },
                    ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
                return true;
            }

            bool strongWindowEvidence =
                rawStrongWindowColorEvidence &&
                windowColorSurfaceShape &&
                planeOffset <= _thresholds.OpeningWallAssociationM;
            bool windowHeightAllowed =
                height <= _thresholds.WindowMaxHeightM ||
                (strongWindowEvidence && height <= _thresholds.WindowStrongColorMaxHeightM);

            if (height >= _thresholds.WindowMinHeightM &&
                windowHeightAllowed &&
                width >= _thresholds.WindowMinWidthM &&
                width <= _thresholds.WindowMaxWidthM &&
                Math.Max(0f, Safe(feature.AreaM2)) <= _thresholds.WindowMaxSegmentAreaM2 &&
                zAboveFloor > _thresholds.OpeningMinSillHeightM &&
                zAboveFloor <= _thresholds.OpeningMaxSillHeightM)
            {
                SegmentLabel label = strongWindowEvidence ? SegmentLabel.Window : SegmentLabel.ReviewRequired;
                decision = Candidate(
                    feature,
                    label,
                    strongWindowEvidence ? 0.66f : 0.61f,
                    strongWindowEvidence
                        ? "window_color_and_wall_plane_evidence"
                        : "window_opening_color_or_wall_plane_offset_evidence_requires_review",
                    evidence with
                    {
                        RuleOutcome = strongWindowEvidence
                            ? "window_color_plane_candidate"
                            : "window_opening_review"
                    },
                    ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
                return true;
            }

            return false;
        }

        private bool TryDoorPanelBoundaryReview(
            SegmentFeatures feature,
            StructuralContext context,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (!_thresholds.EnableDoorWindowColorReview ||
                !feature.HasRgb ||
                !IsDoorPanelLikeCandidate(feature))
            {
                return false;
            }

            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float colorContrast = ColorContrast(feature);
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            if (height < _thresholds.DoorMinHeightM ||
                width < _thresholds.MinGapWidthM ||
                width > _thresholds.DoorPanelMaxWidthM ||
                zAboveFloor > _thresholds.DoorPanelMaxFloorGapM ||
                !HasOpeningColorOrOffsetEvidence(feature, colorContrast, rgbStdDev, rgbRange, 0f))
            {
                return false;
            }

            StructuralContextEvidence wallEvidence = BuildWallEvidence(
                feature,
                context,
                _thresholds.OpeningWallAssociationM + _thresholds.StructuralWallFragmentPlaneDistanceM,
                _thresholds.HvacWallOverlapToleranceM);
            string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.WallLineBoundaryToleranceM);
            bool supported = boundarySupport != "none" ||
                             (wallEvidence.WallClearanceM.HasValue &&
                              wallEvidence.WallClearanceM.Value <= _thresholds.OpeningWallAssociationM + _thresholds.StructuralWallFragmentPlaneDistanceM);
            if (!supported)
            {
                return false;
            }

            StructuralContextEvidence evidence = wallEvidence with
            {
                StructuralContextStage = "classify.opening_color_depth_review",
                ColorContrast = colorContrast,
                RgbStdDev = rgbStdDev,
                RgbRange = rgbRange,
                PlaneOffsetM = wallEvidence.WallClearanceM,
                OpeningOrientation = "vertical",
                WallPlaneAssociation = boundarySupport != "none" ? "room_boundary_door_panel" : "near_finish_plane_door_panel",
                ZBandRelation = "floor_adjacent_door_panel",
                RoomBoundarySupport = boundarySupport,
                Orientation = "vertical",
                ReviewSubtype = "opening_review",
                RuleOutcome = "door_panel_boundary_color_review"
            };

            decision = Candidate(
                feature,
                SegmentLabel.Door,
                0.62f,
                "door_panel_color_boundary_evidence",
                evidence,
                ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
            return true;
        }

        private bool TryStrongColorWindowSurface(
            SegmentFeatures feature,
            out ClassificationDecision? decision)
        {
            decision = null;
            if (!_thresholds.EnableDoorWindowColorReview ||
                !_thresholds.EmitWindowCandidates ||
                !feature.HasRgb ||
                Math.Abs(Safe(feature.NormalZ)) > _thresholds.StructuralWallRecoveryNormalZAbsMax)
            {
                return false;
            }

            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float thickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float area = Math.Max(0f, Safe(feature.AreaM2));
            float zAboveFloor = Safe(feature.MinZ) - _zBands.Floor.High;
            float colorContrast = ColorContrast(feature);
            float rgbStdDev = Safe(feature.RgbStdDev);
            float rgbRange = Safe(feature.RgbRange);
            bool strongAverageGlassColor = HasStrongAverageWindowColor(feature, colorContrast);
            float allowedArea = strongAverageGlassColor
                ? _thresholds.WindowStrongColorMaxSegmentAreaM2
                : _thresholds.WindowMaxSegmentAreaM2;

            if (height < _thresholds.WindowMinHeightM ||
                height > _thresholds.WindowStrongColorMaxHeightM ||
                width < _thresholds.WindowMinWidthM ||
                width > _thresholds.WindowMaxWidthM ||
                area > allowedArea ||
                thickness > _thresholds.WindowNeighborMaxFrameThicknessM ||
                zAboveFloor <= _thresholds.OpeningMinSillHeightM ||
                zAboveFloor > _thresholds.OpeningMaxSillHeightM ||
                !HasWindowColorSurfaceShape(feature) ||
                !HasStrongWindowColorEvidence(feature, colorContrast, rgbStdDev, rgbRange) ||
                (area > _thresholds.WindowMaxSegmentAreaM2 && !strongAverageGlassColor))
            {
                return false;
            }

            StructuralContextEvidence evidence = ContextFor(
                feature,
                "classify.opening_color_depth_review",
                "window_color_vertical_surface_candidate",
                colorContrast: colorContrast,
                rgbStdDev: rgbStdDev,
                rgbRange: rgbRange,
                planeOffset: 0f,
                openingOrientation: "vertical",
                wallPlaneAssociation: area > _thresholds.WindowMaxSegmentAreaM2
                    ? "large_strong_color_vertical_surface"
                    : "strong_color_vertical_surface",
                orientation: "vertical",
                reviewSubtype: "opening_review");

            decision = Candidate(
                feature,
                SegmentLabel.Window,
                area > _thresholds.WindowMaxSegmentAreaM2 ? 0.68f : 0.66f,
                area > _thresholds.WindowMaxSegmentAreaM2
                    ? "large_window_color_vertical_surface_evidence"
                    : "window_color_vertical_surface_evidence",
                evidence,
                ["classify.structural_context_pass", "classify.opening_color_depth_review"]);
            return true;
        }

        private bool IsDoorPanelLikeCandidate(SegmentFeatures feature)
        {
            float height = Math.Max(0f, Safe(feature.SizeZ));
            float width = Math.Max(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            float thickness = Math.Min(Math.Max(0f, Safe(feature.SizeX)), Math.Max(0f, Safe(feature.SizeY)));
            return !_thresholds.ActiveCableTrayEnabled &&
                   Math.Abs(Safe(feature.NormalZ)) <= _thresholds.StructuralWallRecoveryNormalZAbsMax &&
                   height >= _thresholds.DoorPanelMinHeightM &&
                   width >= _thresholds.DoorPanelMinWidthM &&
                   width <= _thresholds.DoorPanelMaxWidthM &&
                   thickness <= _thresholds.DoorPanelMaxThicknessM;
        }

        private bool HasOpeningColorOrOffsetEvidence(
            SegmentFeatures feature,
            float colorContrast,
            float rgbStdDev,
            float rgbRange,
            float planeOffset)
        {
            return colorContrast >= _thresholds.OpeningColorContrastMin ||
                   colorContrast >= _thresholds.DoorWindowColorDeltaMin ||
                   rgbStdDev >= _thresholds.WindowMinRgbStdDev ||
                   rgbRange >= _thresholds.WindowMinRgbRange ||
                   planeOffset >= _thresholds.OpeningPlaneOffsetEvidenceMinM ||
                   IsCoolOrDarkGlassColor(feature);
        }

        private bool HasStrongWindowColorEvidence(
            SegmentFeatures feature,
            float colorContrast,
            float rgbStdDev,
            float rgbRange)
        {
            return rgbStdDev >= _thresholds.WindowMinRgbStdDev ||
                   rgbRange >= _thresholds.WindowMinRgbRange ||
                   colorContrast >= _thresholds.WindowColorContrastMin ||
                   IsCoolOrDarkGlassColor(feature);
        }

        private bool HasStrongAverageWindowColor(SegmentFeatures feature, float colorContrast)
        {
            float red = Safe(feature.AverageRed);
            float green = Safe(feature.AverageGreen);
            float blue = Safe(feature.AverageBlue);
            float luminance = (red + green + blue) / 3f;
            float blueShift = blue - Math.Max(red, green);
            return luminance <= _thresholds.WindowStrongColorMaxLuminance ||
                   blueShift >= _thresholds.WindowStrongColorMinBlueShift ||
                   colorContrast >= _thresholds.WindowStrongColorMinAverageContrast;
        }

        private bool HasWindowColorSurfaceShape(SegmentFeatures feature)
        {
            return Safe(feature.Planarity) >= _thresholds.WindowColorSurfaceMinPlanarity &&
                   Safe(feature.Linearity) <= _thresholds.WindowColorSurfaceMaxLinearity;
        }

        private static bool IsCoolOrDarkGlassColor(SegmentFeatures feature)
        {
            float red = Safe(feature.AverageRed);
            float green = Safe(feature.AverageGreen);
            float blue = Safe(feature.AverageBlue);
            float luminance = (red + green + blue) / 3f;
            return luminance <= 95f || blue >= red + 8f || blue >= green + 8f;
        }

        private StructuralContextEvidence BuildWallClearanceEvidence(SegmentFeatures feature, StructuralContext context)
        {
            return BuildWallEvidence(feature, context, _thresholds.HvacWallClearanceM, _thresholds.HvacWallOverlapToleranceM);
        }

        private StructuralContextEvidence BuildWallEvidence(
            SegmentFeatures feature,
            StructuralContext context,
            float maxDistance,
            float overlapTolerance)
        {
            float? nearestDistance = null;
            var nearestIds = new List<string>();

            foreach (SegmentFeatures wall in context.WallCandidates)
            {
                if (wall.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                float distance = DistanceToWallPlane(feature, wall, overlapTolerance);
                if (!float.IsFinite(distance))
                {
                    continue;
                }

                if (distance > maxDistance)
                {
                    continue;
                }

                if (!nearestDistance.HasValue || distance < nearestDistance.Value - 1e-4f)
                {
                    nearestDistance = distance;
                    nearestIds.Clear();
                    nearestIds.Add(SegmentId(wall.SegmentIndex));
                }
                else if (Math.Abs(distance - nearestDistance.Value) <= 1e-4f)
                {
                    nearestIds.Add(SegmentId(wall.SegmentIndex));
                }
            }

            return ContextFor(
                feature,
                "classify.structural_context_pass",
                nearestDistance.HasValue ? "wall_context_available" : "wall_context_unavailable",
                nearestWallIds: nearestIds,
                wallClearance: nearestDistance);
        }

        private float DistanceToWallPlane(SegmentFeatures feature, SegmentFeatures wall, float overlapTolerance)
        {
            bool xPlane = wall.SizeX <= wall.SizeY;
            if (xPlane)
            {
                if (!RangesOverlap(feature.MinY, feature.MaxY, wall.MinY, wall.MaxY, overlapTolerance) ||
                    !RangesOverlap(feature.MinZ, feature.MaxZ, wall.MinZ, wall.MaxZ, overlapTolerance))
                {
                    return float.PositiveInfinity;
                }

                return Math.Abs(Safe(feature.CentroidX) - Safe(wall.CentroidX));
            }

            if (!RangesOverlap(feature.MinX, feature.MaxX, wall.MinX, wall.MaxX, overlapTolerance) ||
                !RangesOverlap(feature.MinZ, feature.MaxZ, wall.MinZ, wall.MaxZ, overlapTolerance))
            {
                return float.PositiveInfinity;
            }

            return Math.Abs(Safe(feature.CentroidY) - Safe(wall.CentroidY));
        }

        private IReadOnlyList<string> FindSpanWallIds(SegmentFeatures feature, StructuralContext context)
        {
            bool xDominant = Safe(feature.SizeX) >= Safe(feature.SizeY);
            var ids = new List<string>();

            foreach (SegmentFeatures wall in context.WallCandidates)
            {
                bool wallCrossesNearEnd = xDominant
                    ? (Math.Abs(Safe(wall.CentroidX) - Safe(feature.MinX)) <= _thresholds.BeamWallSpanToleranceM ||
                       Math.Abs(Safe(wall.CentroidX) - Safe(feature.MaxX)) <= _thresholds.BeamWallSpanToleranceM) &&
                      RangesOverlap(feature.MinY, feature.MaxY, wall.MinY, wall.MaxY, _thresholds.BeamWallSpanToleranceM)
                    : (Math.Abs(Safe(wall.CentroidY) - Safe(feature.MinY)) <= _thresholds.BeamWallSpanToleranceM ||
                       Math.Abs(Safe(wall.CentroidY) - Safe(feature.MaxY)) <= _thresholds.BeamWallSpanToleranceM) &&
                      RangesOverlap(feature.MinX, feature.MaxX, wall.MinX, wall.MaxX, _thresholds.BeamWallSpanToleranceM);

                if (wallCrossesNearEnd)
                {
                    ids.Add(SegmentId(wall.SegmentIndex));
                }
            }

            return ids.Distinct(StringComparer.Ordinal).Take(2).ToArray();
        }

        private IReadOnlyList<string> FindNearbyWallSupportIds(
            SegmentFeatures feature,
            StructuralContext context,
            float maxDistance)
        {
            var ids = new List<string>();
            foreach (SegmentFeatures wall in context.WallCandidates)
            {
                if (wall.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                float distance = DistanceToWallPlane(feature, wall, _thresholds.WallAssemblyOverlapToleranceM);
                if (float.IsFinite(distance) && distance <= maxDistance)
                {
                    ids.Add(SegmentId(wall.SegmentIndex));
                }
            }

            return ids.Distinct(StringComparer.Ordinal).Take(4).ToArray();
        }

        private IReadOnlyList<string> FindColumnSupportIds(SegmentFeatures feature, StructuralContext context)
        {
            var ids = new List<string>(FindNearbyWallSupportIds(feature, context, _thresholds.ColumnWallSupportDistanceM));
            if (_thresholds.ColumnBoundarySupportEnabled)
            {
                string boundarySupport = RoomBoundarySupport(feature, context.Bounds, _thresholds.ColumnWallSupportDistanceM);
                if (boundarySupport != "none")
                {
                    foreach (string side in boundarySupport.Split('|', StringSplitOptions.RemoveEmptyEntries))
                    {
                        ids.Add($"room_boundary:{side}");
                    }
                }
            }

            return ids.Distinct(StringComparer.Ordinal).Take(4).ToArray();
        }

        private IReadOnlyList<string> FindCeilingSideWallLineIds(SegmentFeatures feature, StructuralContext context)
        {
            bool xDominant = Safe(feature.SizeX) >= Safe(feature.SizeY);
            var ids = new List<string>();

            foreach (SegmentFeatures wall in context.WallCandidates)
            {
                if (wall.SegmentIndex == feature.SegmentIndex)
                {
                    continue;
                }

                bool overlapsAlongRun = xDominant
                    ? RangesOverlap(feature.MinX, feature.MaxX, wall.MinX, wall.MaxX, _thresholds.BeamWallSpanToleranceM)
                    : RangesOverlap(feature.MinY, feature.MaxY, wall.MinY, wall.MaxY, _thresholds.BeamWallSpanToleranceM);
                bool closeToWallPlane = DistanceToWallPlane(
                    feature,
                    wall,
                    _thresholds.BeamWallSpanToleranceM) <= _thresholds.BeamCeilingSideWallDistanceM;

                if (overlapsAlongRun && closeToWallPlane)
                {
                    ids.Add(SegmentId(wall.SegmentIndex));
                }
            }

            return ids.Distinct(StringComparer.Ordinal).Take(2).ToArray();
        }

        private static bool RangesOverlap(float minA, float maxA, float minB, float maxB, float tolerance)
        {
            float safeTolerance = float.IsFinite(tolerance) && tolerance > 0f ? tolerance : 0f;
            return Math.Max(minA, minB) <= Math.Min(maxA, maxB) + safeTolerance;
        }

        private static float BoundingBoxDistance(SegmentFeatures a, SegmentFeatures b)
        {
            float dx = AxisGap(a.MinX, a.MaxX, b.MinX, b.MaxX);
            float dy = AxisGap(a.MinY, a.MaxY, b.MinY, b.MaxY);
            float dz = AxisGap(a.MinZ, a.MaxZ, b.MinZ, b.MaxZ);
            return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static float AxisGap(float minA, float maxA, float minB, float maxB)
        {
            if (maxA < minB)
            {
                return minB - maxA;
            }

            if (maxB < minA)
            {
                return minA - maxB;
            }

            return 0f;
        }

        private static float FootprintCoverage(SegmentFeatures feature, StructuralContext context)
        {
            return FootprintCoverage(feature, context.RoomFootprintAreaM2);
        }

        private static float FootprintCoverage(SegmentFeatures feature, float roomFootprintAreaM2)
        {
            float footprint = Math.Max(0f, Safe(feature.SizeX)) * Math.Max(0f, Safe(feature.SizeY));
            if (!float.IsFinite(roomFootprintAreaM2) || roomFootprintAreaM2 <= 1e-4f)
            {
                return 0f;
            }

            return Math.Clamp(footprint / roomFootprintAreaM2, 0f, 1f);
        }

        private float RoomHeight()
        {
            return Math.Max(0.01f, _zBands.Ceiling.Low - _zBands.Floor.High);
        }

        private static string RoomBoundarySupport(SegmentFeatures feature, SceneBounds bounds, float tolerance)
        {
            var sides = new List<string>(capacity: 4);
            float safeTolerance = float.IsFinite(tolerance) && tolerance > 0f ? tolerance : 0f;
            if (Math.Abs(Safe(feature.MinX) - bounds.MinX) <= safeTolerance)
            {
                sides.Add("min_x");
            }

            if (Math.Abs(Safe(feature.MaxX) - bounds.MaxX) <= safeTolerance)
            {
                sides.Add("max_x");
            }

            if (Math.Abs(Safe(feature.MinY) - bounds.MinY) <= safeTolerance)
            {
                sides.Add("min_y");
            }

            if (Math.Abs(Safe(feature.MaxY) - bounds.MaxY) <= safeTolerance)
            {
                sides.Add("max_y");
            }

            return sides.Count == 0 ? "none" : string.Join("|", sides);
        }

        private static string OrientationFor(SegmentFeatures feature)
        {
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            if (absNormalZ >= 0.65f)
            {
                return "horizontal";
            }

            if (absNormalZ <= 0.45f || IsVerticalDominantExtent(feature, SortedExtents(feature).Longest))
            {
                return "vertical";
            }

            return "unknown";
        }

        private static float ColorContrast(SegmentFeatures feature)
        {
            return Math.Max(feature.AverageRed, Math.Max(feature.AverageGreen, feature.AverageBlue)) -
                   Math.Min(feature.AverageRed, Math.Min(feature.AverageGreen, feature.AverageBlue));
        }

        private static ClassificationDecision Candidate(
            SegmentFeatures feature,
            SegmentLabel label,
            float confidence,
            string reason,
            StructuralContextEvidence? evidence = null,
            IReadOnlyList<string>? extraMethodIds = null)
        {
            string[] baseMethodIds =
            [
                "segment.adaptive_region_growing",
                "features.pca_normals",
                "features.color_rgb_intensity"
            ];

            IReadOnlyList<string> methodIds = extraMethodIds == null
                ? baseMethodIds
                : baseMethodIds.Concat(extraMethodIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            return new ClassificationDecision(label, confidence, reason, evidence, methodIds);
        }

        private static StructuralContextEvidence ContextFor(
            SegmentFeatures feature,
            string stage,
            string outcome,
            IReadOnlyList<string>? nearestWallIds = null,
            float? wallClearance = null,
            string? zRelation = null,
            float? ceilingDistance = null,
            float? beamDepthZ = null,
            float? beamBottomHeight = null,
            string? beamSpanMode = null,
            IReadOnlyList<string>? spanWallIds = null,
            float? colorContrast = null,
            float? rgbStdDev = null,
            float? rgbRange = null,
            float? planeOffset = null,
            string? openingOrientation = null,
            string? wallPlaneAssociation = null,
            float? footprintCoverage = null,
            string? roomBoundarySupport = null,
            string? wallLineSupport = null,
            string? orientation = null,
            string? coplanarAssemblyId = null,
            IReadOnlyList<string>? coplanarNeighborIds = null,
            float? assemblyAreaM2 = null,
            int? assemblySupportCount = null,
            string? mixedOrientationReason = null,
            float? ceilingVerticalDepthRatio = null,
            float? ceilingPointPurity = null,
            float? columnSpanRatio = null,
            string? columnSupportMode = null,
            IReadOnlyList<string>? postBeamWallSourceIds = null,
            string? reviewSubtype = null)
        {
            return new StructuralContextEvidence
            {
                StructuralContextStage = stage,
                NearestWallCandidateIds = nearestWallIds ?? Array.Empty<string>(),
                WallClearanceM = wallClearance,
                ZBandRelation = zRelation,
                CeilingDistanceM = ceilingDistance,
                BeamDepthZM = beamDepthZ,
                BeamBottomHeightM = beamBottomHeight,
                BeamSpanMode = beamSpanMode,
                SpanWallCandidateIds = spanWallIds ?? Array.Empty<string>(),
                ColorContrast = colorContrast,
                RgbStdDev = rgbStdDev,
                RgbRange = rgbRange,
                PlaneOffsetM = planeOffset,
                OpeningOrientation = openingOrientation,
                WallPlaneAssociation = wallPlaneAssociation,
                FootprintCoverageRatio = footprintCoverage,
                RoomBoundarySupport = roomBoundarySupport,
                WallLineSupport = wallLineSupport,
                Orientation = orientation,
                CoplanarAssemblyId = coplanarAssemblyId,
                CoplanarNeighborIds = coplanarNeighborIds ?? Array.Empty<string>(),
                AssemblyAreaM2 = assemblyAreaM2,
                AssemblySupportCount = assemblySupportCount,
                MixedOrientationReason = mixedOrientationReason,
                CeilingVerticalDepthRatio = ceilingVerticalDepthRatio,
                CeilingPointPurity = ceilingPointPurity,
                ColumnSpanRatio = columnSpanRatio,
                ColumnSupportMode = columnSupportMode,
                PostBeamWallSourceIds = postBeamWallSourceIds ?? Array.Empty<string>(),
                ReviewSubtype = reviewSubtype,
                RuleOutcome = outcome
            };
        }

        private static string SegmentId(int segmentIndex) => $"segment_{segmentIndex:D6}";

        private static float Safe(float value)
        {
            return float.IsFinite(value) ? value : 0f;
        }

        private static bool IsReviewOnly(SegmentLabel label)
        {
            return label is SegmentLabel.Clutter or
                SegmentLabel.ReviewRequired;
        }

        public static bool IsHvacCandidate(SegmentFeatures feature, TierBThresholds thresholds)
        {
            if (feature.PointCount < thresholds.HvacMinPointCount)
            {
                return false;
            }

            float linearity = Safe(feature.Linearity);
            float sphericity = Safe(feature.Sphericity);
            float planarity = Safe(feature.Planarity);
            float absNormalZ = Math.Abs(Safe(feature.NormalZ));
            float aspect = Math.Max(1f, Safe(feature.AABBAspectRatio));
            (float shortest, float middle, float longest) = SortedExtents(feature);
            if (absNormalZ >= Math.Min(0.65f, thresholds.HorizontalNormalZMin) &&
                Math.Max(0f, Safe(feature.SizeZ)) <= thresholds.LowHorizontalHvacMaxThicknessM &&
                longest <= thresholds.LowHorizontalHvacMaxLengthM &&
                Math.Max(0f, Safe(feature.AreaM2)) <= thresholds.LowHorizontalHvacMaxAreaM2)
            {
                return false;
            }

            bool ductOrPipeScale =
                longest >= Math.Max(1.2f, thresholds.HvacMinLengthM) &&
                middle <= Math.Max(0.2f, thresholds.HvacMaxCrossSectionM) &&
                shortest <= Math.Max(0.2f, thresholds.HvacMaxCrossSectionM) &&
                aspect >= Math.Max(3.0f, thresholds.DuctAspectMin);

            if (!ductOrPipeScale || (!thresholds.HvacAllowVerticalRuns && IsVerticalDominantExtent(feature, longest)))
            {
                return false;
            }

            return (linearity > thresholds.CylinderLinearityMin &&
                    sphericity < thresholds.CylinderSphericityMax) ||
                   (planarity > thresholds.DuctPlanarityMin &&
                    linearity > thresholds.DuctLinearityMin);
        }

        private static (float Shortest, float Middle, float Longest) SortedExtents(SegmentFeatures feature)
        {
            Span<float> sizes = stackalloc[]
            {
                Math.Max(0f, Safe(feature.SizeX)),
                Math.Max(0f, Safe(feature.SizeY)),
                Math.Max(0f, Safe(feature.SizeZ))
            };
            sizes.Sort();
            return (sizes[0], sizes[1], sizes[2]);
        }

        private static bool IsVerticalDominantExtent(SegmentFeatures feature, float longest)
        {
            const float epsilon = 1e-4f;
            return Math.Abs(Math.Max(0f, Safe(feature.SizeZ)) - longest) <= epsilon;
        }

        private bool LooksLikeFlatHorizontalNonHvacSurface(SegmentFeatures feature)
        {
            return Math.Abs(Safe(feature.NormalZ)) >= Math.Min(0.65f, _thresholds.HorizontalNormalZMin) &&
                   Safe(feature.Planarity) >= Math.Min(0.2f, _thresholds.HorizontalPlaneReviewPlanarityMin) &&
                   Safe(feature.SizeZ) <= Math.Max(0.12f, _thresholds.HvacMaxCrossSectionM);
        }

        private bool LooksLikeLowHorizontalNonHvacSurface(SegmentFeatures feature)
        {
            (float shortest, _, float longest) = SortedExtents(feature);
            float zAboveFloor = Safe(feature.CentroidZ) - _zBands.Floor.High;
            return Math.Abs(Safe(feature.NormalZ)) >= _thresholds.LowHorizontalHvacNormalZMin &&
                   zAboveFloor <= _thresholds.LowHorizontalHvacMaxCentroidHeightM &&
                   shortest <= _thresholds.LowHorizontalHvacMaxThicknessM &&
                   longest <= _thresholds.LowHorizontalHvacMaxLengthM &&
                   Math.Max(0f, Safe(feature.AreaM2)) <= _thresholds.LowHorizontalHvacMaxAreaM2;
        }

        private static bool LooksLikeDoorCandidate(SegmentFeatures feature, TierBThresholds thresholds)
        {
            if (!thresholds.EnableDoorWindowColorReview || !feature.HasRgb)
            {
                return false;
            }

            float colorSpread = Math.Max(feature.AverageRed, Math.Max(feature.AverageGreen, feature.AverageBlue)) -
                                Math.Min(feature.AverageRed, Math.Min(feature.AverageGreen, feature.AverageBlue));
            return colorSpread >= thresholds.DoorWindowColorDeltaMin &&
                   feature.SizeZ >= 1.6f &&
                   feature.SizeX >= thresholds.MinGapWidthM &&
                   feature.SizeX <= thresholds.MaxGapWidthM;
        }

        private static float ConfidenceFrom(float observed, float threshold)
        {
            if (threshold <= 0f)
            {
                return Math.Clamp(observed, 0f, 1f);
            }

            return Math.Clamp(0.55f + ((observed - threshold) / Math.Max(threshold, 1e-6f)) * 0.3f, 0.55f, 0.95f);
        }

        private sealed record StructuralContext(
            IReadOnlyList<SegmentFeatures> AllFeatures,
            IReadOnlyList<SegmentFeatures> WallCandidates,
            IReadOnlyList<SegmentFeatures> FloorCandidates,
            IReadOnlyList<SegmentFeatures> CeilingCandidates,
            IReadOnlyList<StructuralAssembly> WallAssemblies,
            IReadOnlyDictionary<int, StructuralAssembly> WallAssemblyBySegmentIndex,
            SceneBounds Bounds,
            float RoomFootprintAreaM2);

        private sealed record StructuralAssembly(
            string Id,
            IReadOnlyList<SegmentFeatures> Members,
            float AreaM2,
            int SupportCount,
            bool IsValid);

        private sealed record FinishSupport(
            IReadOnlyList<string> Ids,
            float AreaM2,
            int Count,
            float? MinDistanceM);

        private sealed record WindowSupport(
            IReadOnlyList<string> Ids,
            float? MinDistanceM);

        private sealed record SceneBounds(float MinX, float MaxX, float MinY, float MaxY, float MinZ, float MaxZ)
        {
            public float FootprintAreaM2 => Math.Max(0.01f, (MaxX - MinX) * (MaxY - MinY));
            public float MidZ => MinZ + ((MaxZ - MinZ) * 0.5f);

            public static SceneBounds From(IReadOnlyList<SegmentFeatures> features)
            {
                if (features.Count == 0)
                {
                    return new SceneBounds(0f, 1f, 0f, 1f, 0f, 1f);
                }

                float minX = features.Min(f => Safe(f.MinX));
                float maxX = features.Max(f => Safe(f.MaxX));
                float minY = features.Min(f => Safe(f.MinY));
                float maxY = features.Max(f => Safe(f.MaxY));
                float minZ = features.Min(f => Safe(f.MinZ));
                float maxZ = features.Max(f => Safe(f.MaxZ));

                if (maxX <= minX)
                {
                    maxX = minX + 1f;
                }

                if (maxY <= minY)
                {
                    maxY = minY + 1f;
                }

                if (maxZ <= minZ)
                {
                    maxZ = minZ + 1f;
                }

                return new SceneBounds(minX, maxX, minY, maxY, minZ, maxZ);
            }
        }

        private sealed record ClassificationDecision(
            SegmentLabel Label,
            float Confidence,
            string Reason,
            StructuralContextEvidence? ContextEvidence,
            IReadOnlyList<string> MethodIds);

        private sealed record WindowInstanceCandidate(
            SegmentFeatures Feature,
            SegmentClassification Classification,
            float Score);
    }

    public sealed class PreflightReport
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = string.Empty;

        [JsonPropertyName("z_bands")]
        public ZBands ZBands { get; set; } = new();

        [JsonPropertyName("passes")]
        public PreflightPasses Passes { get; set; } = new();

        public PreflightReport Validate()
        {
            if (!string.Equals(SchemaVersion, "1.0", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Unsupported preflight schema_version '{SchemaVersion}'.");
            }

            ZBands = ZBands.Validate();
            if (!Passes.PdP10AboveThreshold || !Passes.DocP10AboveThreshold)
            {
                throw new InvalidOperationException("Preflight report indicates scan-quality gates failed.");
            }

            return this;
        }
    }

    public sealed class PreflightPasses
    {
        [JsonPropertyName("pd_p10_above_threshold")]
        public bool PdP10AboveThreshold { get; set; }

        [JsonPropertyName("doc_p10_above_threshold")]
        public bool DocP10AboveThreshold { get; set; }
    }

    public sealed class ZBands
    {
        [JsonPropertyName("floor")]
        public ZBand Floor { get; set; } = new();

        [JsonPropertyName("ceiling")]
        public ZBand Ceiling { get; set; } = new();

        public ZBands Validate()
        {
            Floor = Floor.Validate(nameof(Floor));
            Ceiling = Ceiling.Validate(nameof(Ceiling));
            if (Ceiling.Center - Floor.Center < 2.0f)
            {
                throw new InvalidOperationException("Floor and ceiling Z-bands must be at least 2 meters apart.");
            }

            if (Floor.High >= Ceiling.Low)
            {
                throw new InvalidOperationException("Floor Z-band must be below ceiling Z-band.");
            }

            return this;
        }
    }

    public sealed class ZBand
    {
        [JsonPropertyName("low")]
        public float Low { get; set; }

        [JsonPropertyName("high")]
        public float High { get; set; }

        [JsonIgnore]
        public float Center => (Low + High) * 0.5f;

        public bool Contains(float z) => z >= Low && z <= High;

        public bool ContainsWithTolerance(float z, float tolerance)
        {
            float safeTolerance = float.IsFinite(tolerance) && tolerance > 0f ? tolerance : 0f;
            return z >= Low - safeTolerance && z <= High + safeTolerance;
        }

        public ZBand Validate(string name)
        {
            if (!float.IsFinite(Low) || !float.IsFinite(High) || Low > High)
            {
                throw new InvalidOperationException($"{name} Z-band must have finite low <= high values.");
            }

            return this;
        }
    }

    public sealed class TierBThresholds
    {
        public float MinFloorAreaM2 { get; set; } = 4.0f;
        public float MinCeilingAreaM2 { get; set; } = 4.0f;
        public float MinWallHeightM { get; set; } = 1.5f;
        public float HorizontalNormalZMin { get; set; } = 0.85f;
        public float WallNormalZAbsMax { get; set; } = 0.2f;
        public float FloorPlanarityMin { get; set; } = 0.4f;
        public float CeilingPlanarityMin { get; set; } = 0.4f;
        public float WallPlanarityMin { get; set; } = 0.5f;
        public float CylinderLinearityMin { get; set; } = 0.7f;
        public float CylinderSphericityMax { get; set; } = 0.05f;
        public float DuctPlanarityMin { get; set; } = 0.5f;
        public float DuctLinearityMin { get; set; } = 0.4f;
        public float DuctAspectMin { get; set; } = 4.0f;
        public int HvacMinPointCount { get; set; } = 96;
        public float HvacMinLengthM { get; set; } = 1.2f;
        public float HvacMaxCrossSectionM { get; set; } = 0.6f;
        public float HvacMaxCeilingDistanceM { get; set; } = 0.75f;
        public bool HvacAllowVerticalRuns { get; set; }
        public float PartialWallMinHeightM { get; set; } = 0.6f;
        public float HorizontalPlaneReviewPlanarityMin { get; set; } = 0.3f;
        public float ZBandToleranceM { get; set; } = 0.25f;
        public bool EnableDoorWindowColorReview { get; set; } = true;
        public float DoorWindowColorDeltaMin { get; set; } = 20.0f;
        public float MinGapWidthM { get; set; } = 0.6f;
        public float MaxGapWidthM { get; set; } = 2.4f;
        public float StructuralWallRecoveryPlanarityMin { get; set; } = 0.25f;
        public float StructuralWallRecoveryMinHeightM { get; set; } = 1.0f;
        public float StructuralWallRecoveryMinAreaM2 { get; set; } = 1.5f;
        public float StructuralWallRecoveryNormalZAbsMax { get; set; } = 0.35f;
        public float StructuralWallFragmentPlanarityMin { get; set; } = 0.2f;
        public float StructuralWallFragmentMinHeightM { get; set; } = 0.6f;
        public float StructuralWallFragmentMinAreaM2 { get; set; } = 0.35f;
        public float StructuralWallFragmentPlaneDistanceM { get; set; } = 0.18f;
        public float StructuralWallFragmentOverlapToleranceM { get; set; } = 0.3f;
        public float StructuralHorizontalRecoveryNormalZMin { get; set; } = 0.65f;
        public float StructuralFloorRecoveryPlanarityMin { get; set; } = 0.2f;
        public float StructuralFloorRecoveryMinAreaM2 { get; set; } = 1.0f;
        public float StructuralCeilingRecoveryPlanarityMin { get; set; } = 0.2f;
        public float StructuralCeilingRecoveryMinAreaM2 { get; set; } = 1.0f;
        public float StructuralZBandRecoveryToleranceM { get; set; } = 0.35f;
        public float CeilingSpanMinAreaM2 { get; set; } = 4.0f;
        public float CeilingSpanMinFootprintCoverage { get; set; } = 0.45f;
        public float CeilingSpanBoundaryToleranceM { get; set; } = 0.45f;
        public float CeilingFixtureMaxAreaM2 { get; set; } = 0.4f;
        public float CeilingFixtureMaxFootprintCoverage { get; set; } = 0.08f;
        public float WallLineFragmentMinHeightM { get; set; } = 0.75f;
        public float WallLineFragmentMinAreaM2 { get; set; } = 0.5f;
        public float WallLineFragmentNormalZAbsMax { get; set; } = 0.35f;
        public float WallLineFragmentMaxThicknessM { get; set; } = 0.35f;
        public float WallLineFragmentMinLongExtentM { get; set; } = 0.9f;
        public float WallLineBoundaryToleranceM { get; set; } = 0.45f;
        public float SmallCoplanarFinishMinHeightM { get; set; } = 0.45f;
        public float SmallCoplanarFinishMinAreaM2 { get; set; } = 0.05f;
        public float SmallCoplanarFinishMaxThicknessM { get; set; } = 0.12f;
        public float SmallCoplanarFinishMaxAbsNormalZ { get; set; } = 0.35f;
        public float SmallCoplanarFinishMaxFloorGapM { get; set; } = 0.20f;
        public float SmallCoplanarFinishMinTopAboveFloorM { get; set; } = 1.00f;
        public float LowHorizontalHvacMaxCentroidHeightM { get; set; } = 1.2f;
        public float LowHorizontalHvacMaxThicknessM { get; set; } = 0.18f;
        public float LowHorizontalHvacNormalZMin { get; set; } = 0.65f;
        public float LowHorizontalHvacMaxLengthM { get; set; } = 2.5f;
        public float LowHorizontalHvacMaxAreaM2 { get; set; } = 2.0f;
        public float CeilingVerticalRejectNormalZAbsMax { get; set; } = 0.45f;
        public float CeilingMixedMaxDepthRatio { get; set; } = 0.45f;
        public float CeilingMixedMinPointPurity { get; set; } = 0.35f;
        public float CeilingMixedMinFootprintCoverage { get; set; } = 0.25f;
        public float WallAssemblyPlaneDistanceM { get; set; } = 0.25f;
        public float WallAssemblyOverlapToleranceM { get; set; } = 0.45f;
        public float WallAssemblyMinAreaM2 { get; set; } = 4.0f;
        public int WallAssemblyMinSupportCount { get; set; } = 2;
        public float IsolatedWallFragmentMaxAreaM2 { get; set; } = 1.0f;
        public float IsolatedWallFragmentMaxHeightM { get; set; } = 1.2f;
        public bool ActiveCableTrayEnabled { get; set; }
        public float DoorPanelMinHeightM { get; set; } = 1.4f;
        public float DoorPanelMinWidthM { get; set; } = 0.25f;
        public float DoorPanelMaxWidthM { get; set; } = 1.4f;
        public float DoorPanelMaxThicknessM { get; set; } = 0.35f;
        public float DoorPanelMaxFloorGapM { get; set; } = 0.2f;
        public float ColumnMinHeightM { get; set; } = 1.6f;
        public float ColumnMinSpanRatio { get; set; } = 0.65f;
        public float ColumnFinalMinSpanRatio { get; set; } = 0.82f;
        public float ColumnMaxThicknessM { get; set; } = 0.55f;
        public int ColumnMinWallSupportCount { get; set; } = 1;
        public float ColumnWallSupportDistanceM { get; set; } = 0.55f;
        public bool ColumnBoundarySupportEnabled { get; set; } = true;
        public float PostBeamWallMinHeightM { get; set; } = 0.35f;
        public float PostBeamWallMinLongExtentM { get; set; } = 0.9f;
        public float PostBeamWallMaxThicknessM { get; set; } = 0.4f;
        public float PostBeamWallMinZRatio { get; set; } = 0.62f;
        public float ConnectedFinishAssemblyMinAreaM2 { get; set; } = 4.0f;
        public float ConnectedFinishSupportGapM { get; set; } = 0.30f;
        public float ConnectedFinishMinAreaM2 { get; set; } = 0.04f;
        public float ConnectedFinishMaxThicknessM { get; set; } = 0.35f;
        public float ConnectedFinishHorizontalNormalZMin { get; set; } = 0.65f;
        public float ConnectedFinishHorizontalMinHeightAboveFloorM { get; set; } = 1.55f;
        public float ConnectedFinishHorizontalMinLongExtentM { get; set; } = 0.45f;
        public float ConnectedFinishHorizontalMinMiddleExtentM { get; set; } = 0.08f;
        public float ConnectedFinishVerticalMaxAbsNormalZ { get; set; } = 0.45f;
        public float ConnectedFinishVerticalMinHeightM { get; set; } = 0.35f;
        public float ConnectedFinishVerticalMinTopAboveFloorM { get; set; } = 1.0f;
        public float ConnectedFinishVerticalMinLongExtentM { get; set; } = 0.75f;
        public float HvacWallClearanceM { get; set; } = 0.35f;
        public float HvacWallOverlapToleranceM { get; set; } = 0.2f;
        public float BeamMaxCeilingDistanceM { get; set; } = 0.75f;
        public float BeamMinLengthM { get; set; } = 1.2f;
        public float BeamMaxCrossSectionM { get; set; } = 0.65f;
        public float BeamWallSpanToleranceM { get; set; } = 0.35f;
        public float BeamMaxDepthZM { get; set; } = 0.6f;
        public float BeamMinBottomHeightRatio { get; set; } = 0.6f;
        public float BeamMinBottomDistanceAboveFloorM { get; set; } = 1.6f;
        public float BeamCeilingSideWallDistanceM { get; set; } = 0.45f;
        public int BeamMinPointCount { get; set; } = 200;
        public float OpeningColorContrastMin { get; set; } = 25.0f;
        public bool EmitWindowCandidates { get; set; } = true;
        public float WindowColorContrastMin { get; set; } = 35.0f;
        public float WindowMinRgbStdDev { get; set; } = 18.0f;
        public float WindowMinRgbRange { get; set; } = 70.0f;
        public float WindowMinWidthM { get; set; } = 0.5f;
        public float WindowMaxWidthM { get; set; } = 3.0f;
        public float WindowMinHeightM { get; set; } = 0.4f;
        public float WindowMaxHeightM { get; set; } = 2.0f;
        public float WindowStrongColorMaxHeightM { get; set; } = 2.4f;
        public float WindowMaxSegmentAreaM2 { get; set; } = 5.0f;
        public float WindowStrongColorMaxSegmentAreaM2 { get; set; } = 7.0f;
        public float WindowStrongColorMaxLuminance { get; set; } = 130.0f;
        public float WindowStrongColorMinBlueShift { get; set; } = 8.0f;
        public float WindowStrongColorMinAverageContrast { get; set; } = 35.0f;
        public float WindowColorSurfaceMinPlanarity { get; set; } = 0.5f;
        public float WindowColorSurfaceMaxLinearity { get; set; } = 0.5f;
        public float DoorMinHeightM { get; set; } = 1.7f;
        public float OpeningWallAssociationM { get; set; } = 0.15f;
        public float OpeningPlaneOffsetEvidenceMinM { get; set; } = 0.025f;
        public float OpeningMinSillHeightM { get; set; } = 0.4f;
        public float OpeningMaxSillHeightM { get; set; } = 1.25f;
        public float OpeningMinVerticalHeightM { get; set; } = 0.4f;
        public float WindowNeighborMaxDistanceM { get; set; } = 0.25f;
        public float WindowNeighborMaxPlaneOffsetM { get; set; } = 0.12f;
        public float WindowNeighborMinHeightM { get; set; } = 0.25f;
        public float WindowNeighborMinWidthM { get; set; } = 0.4f;
        public float WindowNeighborMinAreaM2 { get; set; } = 0.5f;
        public float WindowNeighborMaxFrameThicknessM { get; set; } = 0.22f;
        public float WindowInstanceGroupMaxGapM { get; set; } = 0.35f;
        public float WindowInstanceMinPromoteScore { get; set; } = 45.0f;
        public int WindowSecondarySmallFragmentMaxPointCount { get; set; } = 200;
        public float WindowSecondarySmallFragmentMaxDistanceM { get; set; } = 0.15f;
        public float WindowSecondarySmallFragmentMaxAbsNormalZ { get; set; } = 0.45f;
        public int WindowSecondaryBridgeMaxPointCount { get; set; } = 500;
        public float WindowSecondaryBridgeMaxDistanceM { get; set; } = 0.30f;
        public float WindowVerticalCompletionHorizontalContainmentRatio { get; set; } = 0.80f;
        public float WindowVerticalCompletionMaxGapHeightRatio { get; set; } = 0.50f;
        public float WindowVerticalCompletionCapCoverageRatio { get; set; } = 0.50f;
        public float WindowVerticalCompletionContainmentToleranceM { get; set; } = 0.05f;

        public TierBThresholds Validate()
        {
            RequirePositive(MinFloorAreaM2, nameof(MinFloorAreaM2));
            RequirePositive(MinCeilingAreaM2, nameof(MinCeilingAreaM2));
            RequirePositive(MinWallHeightM, nameof(MinWallHeightM));
            RequireFinite(HorizontalNormalZMin, nameof(HorizontalNormalZMin));
            RequireFinite(WallNormalZAbsMax, nameof(WallNormalZAbsMax));
            RequireFinite(FloorPlanarityMin, nameof(FloorPlanarityMin));
            RequireFinite(CeilingPlanarityMin, nameof(CeilingPlanarityMin));
            RequireFinite(WallPlanarityMin, nameof(WallPlanarityMin));
            RequireFinite(CylinderLinearityMin, nameof(CylinderLinearityMin));
            RequireFinite(CylinderSphericityMax, nameof(CylinderSphericityMax));
            RequireFinite(DuctPlanarityMin, nameof(DuctPlanarityMin));
            RequireFinite(DuctLinearityMin, nameof(DuctLinearityMin));
            if (!float.IsFinite(DuctAspectMin) || DuctAspectMin < 1f)
                throw new InvalidOperationException($"{nameof(DuctAspectMin)} must be finite and >= 1.");
            if (HvacMinPointCount <= 0)
                throw new InvalidOperationException($"{nameof(HvacMinPointCount)} must be > 0.");
            RequirePositive(HvacMinLengthM, nameof(HvacMinLengthM));
            RequirePositive(HvacMaxCrossSectionM, nameof(HvacMaxCrossSectionM));
            RequirePositive(HvacMaxCeilingDistanceM, nameof(HvacMaxCeilingDistanceM));
            RequirePositive(PartialWallMinHeightM, nameof(PartialWallMinHeightM));
            if (PartialWallMinHeightM > MinWallHeightM)
                throw new InvalidOperationException($"{nameof(PartialWallMinHeightM)} must be <= {nameof(MinWallHeightM)}.");
            RequireFinite(HorizontalPlaneReviewPlanarityMin, nameof(HorizontalPlaneReviewPlanarityMin));
            RequireFinite(ZBandToleranceM, nameof(ZBandToleranceM));
            RequireFinite(DoorWindowColorDeltaMin, nameof(DoorWindowColorDeltaMin));
            RequirePositive(MinGapWidthM, nameof(MinGapWidthM));
            if (!float.IsFinite(MaxGapWidthM) || MaxGapWidthM < MinGapWidthM)
                throw new InvalidOperationException($"{nameof(MaxGapWidthM)} must be finite and >= {nameof(MinGapWidthM)}.");
            RequireFinite(StructuralWallRecoveryPlanarityMin, nameof(StructuralWallRecoveryPlanarityMin));
            RequirePositive(StructuralWallRecoveryMinHeightM, nameof(StructuralWallRecoveryMinHeightM));
            RequirePositive(StructuralWallRecoveryMinAreaM2, nameof(StructuralWallRecoveryMinAreaM2));
            RequireFinite(StructuralWallRecoveryNormalZAbsMax, nameof(StructuralWallRecoveryNormalZAbsMax));
            RequireFinite(StructuralWallFragmentPlanarityMin, nameof(StructuralWallFragmentPlanarityMin));
            RequirePositive(StructuralWallFragmentMinHeightM, nameof(StructuralWallFragmentMinHeightM));
            RequirePositive(StructuralWallFragmentMinAreaM2, nameof(StructuralWallFragmentMinAreaM2));
            RequirePositive(StructuralWallFragmentPlaneDistanceM, nameof(StructuralWallFragmentPlaneDistanceM));
            RequirePositive(StructuralWallFragmentOverlapToleranceM, nameof(StructuralWallFragmentOverlapToleranceM));
            RequireFinite(StructuralHorizontalRecoveryNormalZMin, nameof(StructuralHorizontalRecoveryNormalZMin));
            RequireFinite(StructuralFloorRecoveryPlanarityMin, nameof(StructuralFloorRecoveryPlanarityMin));
            RequirePositive(StructuralFloorRecoveryMinAreaM2, nameof(StructuralFloorRecoveryMinAreaM2));
            RequireFinite(StructuralCeilingRecoveryPlanarityMin, nameof(StructuralCeilingRecoveryPlanarityMin));
            RequirePositive(StructuralCeilingRecoveryMinAreaM2, nameof(StructuralCeilingRecoveryMinAreaM2));
            RequireFinite(StructuralZBandRecoveryToleranceM, nameof(StructuralZBandRecoveryToleranceM));
            RequirePositive(CeilingSpanMinAreaM2, nameof(CeilingSpanMinAreaM2));
            RequireUnitInterval(CeilingSpanMinFootprintCoverage, nameof(CeilingSpanMinFootprintCoverage));
            RequirePositive(CeilingSpanBoundaryToleranceM, nameof(CeilingSpanBoundaryToleranceM));
            RequirePositive(CeilingFixtureMaxAreaM2, nameof(CeilingFixtureMaxAreaM2));
            RequireUnitInterval(CeilingFixtureMaxFootprintCoverage, nameof(CeilingFixtureMaxFootprintCoverage));
            RequirePositive(WallLineFragmentMinHeightM, nameof(WallLineFragmentMinHeightM));
            RequirePositive(WallLineFragmentMinAreaM2, nameof(WallLineFragmentMinAreaM2));
            RequireFinite(WallLineFragmentNormalZAbsMax, nameof(WallLineFragmentNormalZAbsMax));
            RequirePositive(WallLineFragmentMaxThicknessM, nameof(WallLineFragmentMaxThicknessM));
            RequirePositive(WallLineFragmentMinLongExtentM, nameof(WallLineFragmentMinLongExtentM));
            RequirePositive(WallLineBoundaryToleranceM, nameof(WallLineBoundaryToleranceM));
            RequirePositive(SmallCoplanarFinishMinHeightM, nameof(SmallCoplanarFinishMinHeightM));
            RequirePositive(SmallCoplanarFinishMinAreaM2, nameof(SmallCoplanarFinishMinAreaM2));
            RequirePositive(SmallCoplanarFinishMaxThicknessM, nameof(SmallCoplanarFinishMaxThicknessM));
            RequireFinite(SmallCoplanarFinishMaxAbsNormalZ, nameof(SmallCoplanarFinishMaxAbsNormalZ));
            RequireFinite(SmallCoplanarFinishMaxFloorGapM, nameof(SmallCoplanarFinishMaxFloorGapM));
            RequirePositive(SmallCoplanarFinishMinTopAboveFloorM, nameof(SmallCoplanarFinishMinTopAboveFloorM));
            RequirePositive(LowHorizontalHvacMaxCentroidHeightM, nameof(LowHorizontalHvacMaxCentroidHeightM));
            RequirePositive(LowHorizontalHvacMaxThicknessM, nameof(LowHorizontalHvacMaxThicknessM));
            RequireFinite(LowHorizontalHvacNormalZMin, nameof(LowHorizontalHvacNormalZMin));
            RequirePositive(LowHorizontalHvacMaxLengthM, nameof(LowHorizontalHvacMaxLengthM));
            RequirePositive(LowHorizontalHvacMaxAreaM2, nameof(LowHorizontalHvacMaxAreaM2));
            RequireFinite(CeilingVerticalRejectNormalZAbsMax, nameof(CeilingVerticalRejectNormalZAbsMax));
            RequireUnitInterval(CeilingMixedMaxDepthRatio, nameof(CeilingMixedMaxDepthRatio));
            RequireUnitInterval(CeilingMixedMinPointPurity, nameof(CeilingMixedMinPointPurity));
            RequireUnitInterval(CeilingMixedMinFootprintCoverage, nameof(CeilingMixedMinFootprintCoverage));
            RequirePositive(WallAssemblyPlaneDistanceM, nameof(WallAssemblyPlaneDistanceM));
            RequirePositive(WallAssemblyOverlapToleranceM, nameof(WallAssemblyOverlapToleranceM));
            RequirePositive(WallAssemblyMinAreaM2, nameof(WallAssemblyMinAreaM2));
            if (WallAssemblyMinSupportCount <= 0)
                throw new InvalidOperationException($"{nameof(WallAssemblyMinSupportCount)} must be > 0.");
            RequirePositive(IsolatedWallFragmentMaxAreaM2, nameof(IsolatedWallFragmentMaxAreaM2));
            RequirePositive(IsolatedWallFragmentMaxHeightM, nameof(IsolatedWallFragmentMaxHeightM));
            RequirePositive(DoorPanelMinHeightM, nameof(DoorPanelMinHeightM));
            RequirePositive(DoorPanelMinWidthM, nameof(DoorPanelMinWidthM));
            if (!float.IsFinite(DoorPanelMaxWidthM) || DoorPanelMaxWidthM < DoorPanelMinWidthM)
                throw new InvalidOperationException($"{nameof(DoorPanelMaxWidthM)} must be finite and >= {nameof(DoorPanelMinWidthM)}.");
            RequirePositive(DoorPanelMaxThicknessM, nameof(DoorPanelMaxThicknessM));
            RequirePositive(DoorPanelMaxFloorGapM, nameof(DoorPanelMaxFloorGapM));
            RequirePositive(ColumnMinHeightM, nameof(ColumnMinHeightM));
            RequireUnitInterval(ColumnMinSpanRatio, nameof(ColumnMinSpanRatio));
            RequireUnitInterval(ColumnFinalMinSpanRatio, nameof(ColumnFinalMinSpanRatio));
            RequirePositive(ColumnMaxThicknessM, nameof(ColumnMaxThicknessM));
            if (ColumnMinWallSupportCount <= 0)
                throw new InvalidOperationException($"{nameof(ColumnMinWallSupportCount)} must be > 0.");
            RequirePositive(ColumnWallSupportDistanceM, nameof(ColumnWallSupportDistanceM));
            RequirePositive(PostBeamWallMinHeightM, nameof(PostBeamWallMinHeightM));
            RequirePositive(PostBeamWallMinLongExtentM, nameof(PostBeamWallMinLongExtentM));
            RequirePositive(PostBeamWallMaxThicknessM, nameof(PostBeamWallMaxThicknessM));
            RequireUnitInterval(PostBeamWallMinZRatio, nameof(PostBeamWallMinZRatio));
            RequirePositive(ConnectedFinishAssemblyMinAreaM2, nameof(ConnectedFinishAssemblyMinAreaM2));
            RequirePositive(ConnectedFinishSupportGapM, nameof(ConnectedFinishSupportGapM));
            RequirePositive(ConnectedFinishMinAreaM2, nameof(ConnectedFinishMinAreaM2));
            RequirePositive(ConnectedFinishMaxThicknessM, nameof(ConnectedFinishMaxThicknessM));
            RequireFinite(ConnectedFinishHorizontalNormalZMin, nameof(ConnectedFinishHorizontalNormalZMin));
            RequirePositive(ConnectedFinishHorizontalMinHeightAboveFloorM, nameof(ConnectedFinishHorizontalMinHeightAboveFloorM));
            RequirePositive(ConnectedFinishHorizontalMinLongExtentM, nameof(ConnectedFinishHorizontalMinLongExtentM));
            RequirePositive(ConnectedFinishHorizontalMinMiddleExtentM, nameof(ConnectedFinishHorizontalMinMiddleExtentM));
            RequireFinite(ConnectedFinishVerticalMaxAbsNormalZ, nameof(ConnectedFinishVerticalMaxAbsNormalZ));
            RequirePositive(ConnectedFinishVerticalMinHeightM, nameof(ConnectedFinishVerticalMinHeightM));
            RequirePositive(ConnectedFinishVerticalMinTopAboveFloorM, nameof(ConnectedFinishVerticalMinTopAboveFloorM));
            RequirePositive(ConnectedFinishVerticalMinLongExtentM, nameof(ConnectedFinishVerticalMinLongExtentM));
            RequirePositive(HvacWallClearanceM, nameof(HvacWallClearanceM));
            RequirePositive(HvacWallOverlapToleranceM, nameof(HvacWallOverlapToleranceM));
            RequirePositive(BeamMaxCeilingDistanceM, nameof(BeamMaxCeilingDistanceM));
            RequirePositive(BeamMinLengthM, nameof(BeamMinLengthM));
            RequirePositive(BeamMaxCrossSectionM, nameof(BeamMaxCrossSectionM));
            RequirePositive(BeamWallSpanToleranceM, nameof(BeamWallSpanToleranceM));
            RequirePositive(BeamMaxDepthZM, nameof(BeamMaxDepthZM));
            if (BeamMinPointCount <= 0)
                throw new InvalidOperationException($"{nameof(BeamMinPointCount)} must be > 0.");
            if (!float.IsFinite(BeamMinBottomHeightRatio) || BeamMinBottomHeightRatio < 0f || BeamMinBottomHeightRatio > 1f)
                throw new InvalidOperationException($"{nameof(BeamMinBottomHeightRatio)} must be finite and between 0 and 1.");
            RequirePositive(BeamMinBottomDistanceAboveFloorM, nameof(BeamMinBottomDistanceAboveFloorM));
            RequirePositive(BeamCeilingSideWallDistanceM, nameof(BeamCeilingSideWallDistanceM));
            RequireFinite(OpeningColorContrastMin, nameof(OpeningColorContrastMin));
            RequireFinite(WindowColorContrastMin, nameof(WindowColorContrastMin));
            RequireFinite(WindowMinRgbStdDev, nameof(WindowMinRgbStdDev));
            RequireFinite(WindowMinRgbRange, nameof(WindowMinRgbRange));
            RequirePositive(WindowMinWidthM, nameof(WindowMinWidthM));
            if (!float.IsFinite(WindowMaxWidthM) || WindowMaxWidthM < WindowMinWidthM)
                throw new InvalidOperationException($"{nameof(WindowMaxWidthM)} must be finite and >= {nameof(WindowMinWidthM)}.");
            RequirePositive(WindowMinHeightM, nameof(WindowMinHeightM));
            if (!float.IsFinite(WindowMaxHeightM) || WindowMaxHeightM < WindowMinHeightM)
                throw new InvalidOperationException($"{nameof(WindowMaxHeightM)} must be finite and >= {nameof(WindowMinHeightM)}.");
            if (!float.IsFinite(WindowStrongColorMaxHeightM) || WindowStrongColorMaxHeightM < WindowMaxHeightM)
                throw new InvalidOperationException($"{nameof(WindowStrongColorMaxHeightM)} must be finite and >= {nameof(WindowMaxHeightM)}.");
            RequirePositive(WindowMaxSegmentAreaM2, nameof(WindowMaxSegmentAreaM2));
            if (!float.IsFinite(WindowStrongColorMaxSegmentAreaM2) || WindowStrongColorMaxSegmentAreaM2 < WindowMaxSegmentAreaM2)
                throw new InvalidOperationException($"{nameof(WindowStrongColorMaxSegmentAreaM2)} must be finite and >= {nameof(WindowMaxSegmentAreaM2)}.");
            RequireFinite(WindowStrongColorMaxLuminance, nameof(WindowStrongColorMaxLuminance));
            RequireFinite(WindowStrongColorMinBlueShift, nameof(WindowStrongColorMinBlueShift));
            RequireFinite(WindowStrongColorMinAverageContrast, nameof(WindowStrongColorMinAverageContrast));
            RequireUnitInterval(WindowColorSurfaceMinPlanarity, nameof(WindowColorSurfaceMinPlanarity));
            RequireUnitInterval(WindowColorSurfaceMaxLinearity, nameof(WindowColorSurfaceMaxLinearity));
            RequirePositive(DoorMinHeightM, nameof(DoorMinHeightM));
            RequirePositive(OpeningWallAssociationM, nameof(OpeningWallAssociationM));
            RequireFinite(OpeningPlaneOffsetEvidenceMinM, nameof(OpeningPlaneOffsetEvidenceMinM));
            RequireFinite(OpeningMinSillHeightM, nameof(OpeningMinSillHeightM));
            if (!float.IsFinite(OpeningMaxSillHeightM) || OpeningMaxSillHeightM < OpeningMinSillHeightM)
                throw new InvalidOperationException($"{nameof(OpeningMaxSillHeightM)} must be finite and >= {nameof(OpeningMinSillHeightM)}.");
            RequirePositive(OpeningMinVerticalHeightM, nameof(OpeningMinVerticalHeightM));
            RequirePositive(WindowNeighborMaxDistanceM, nameof(WindowNeighborMaxDistanceM));
            RequirePositive(WindowNeighborMaxPlaneOffsetM, nameof(WindowNeighborMaxPlaneOffsetM));
            RequirePositive(WindowNeighborMinHeightM, nameof(WindowNeighborMinHeightM));
            RequirePositive(WindowNeighborMinWidthM, nameof(WindowNeighborMinWidthM));
            RequirePositive(WindowNeighborMinAreaM2, nameof(WindowNeighborMinAreaM2));
            RequirePositive(WindowNeighborMaxFrameThicknessM, nameof(WindowNeighborMaxFrameThicknessM));
            RequirePositive(WindowInstanceGroupMaxGapM, nameof(WindowInstanceGroupMaxGapM));
            RequirePositive(WindowInstanceMinPromoteScore, nameof(WindowInstanceMinPromoteScore));
            if (WindowSecondarySmallFragmentMaxPointCount <= 0)
                throw new InvalidOperationException($"{nameof(WindowSecondarySmallFragmentMaxPointCount)} must be > 0.");
            RequirePositive(WindowSecondarySmallFragmentMaxDistanceM, nameof(WindowSecondarySmallFragmentMaxDistanceM));
            RequireFinite(WindowSecondarySmallFragmentMaxAbsNormalZ, nameof(WindowSecondarySmallFragmentMaxAbsNormalZ));
            if (WindowSecondaryBridgeMaxPointCount <= 0)
                throw new InvalidOperationException($"{nameof(WindowSecondaryBridgeMaxPointCount)} must be > 0.");
            RequirePositive(WindowSecondaryBridgeMaxDistanceM, nameof(WindowSecondaryBridgeMaxDistanceM));
            RequireUnitInterval(
                WindowVerticalCompletionHorizontalContainmentRatio,
                nameof(WindowVerticalCompletionHorizontalContainmentRatio));
            RequireUnitInterval(
                WindowVerticalCompletionMaxGapHeightRatio,
                nameof(WindowVerticalCompletionMaxGapHeightRatio));
            RequireUnitInterval(
                WindowVerticalCompletionCapCoverageRatio,
                nameof(WindowVerticalCompletionCapCoverageRatio));
            RequirePositive(
                WindowVerticalCompletionContainmentToleranceM,
                nameof(WindowVerticalCompletionContainmentToleranceM));

            return this;
        }

        private static void RequirePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new InvalidOperationException($"{name} must be finite and > 0.");
        }

        private static void RequireFinite(float value, string name)
        {
            if (!float.IsFinite(value))
                throw new InvalidOperationException($"{name} must be finite.");
        }

        private static void RequireUnitInterval(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0f || value > 1f)
                throw new InvalidOperationException($"{name} must be finite and between 0 and 1.");
        }
    }

    public sealed class GeometricRuleConfig
    {
        public string SchemaVersion { get; set; } = "1.0";
        public GeometricClassificationConfig Classification { get; set; } = new();

        public TierBThresholds ToThresholds()
        {
            return new TierBThresholds
            {
                MinFloorAreaM2 = Classification.Floor.MinAreaM2,
                MinCeilingAreaM2 = Classification.Ceiling.MinAreaM2,
                MinWallHeightM = Classification.Wall.MinHeightM,
                HorizontalNormalZMin = Math.Min(Classification.Floor.MinNormalZ, Classification.Ceiling.MinNormalZ),
                WallNormalZAbsMax = Classification.Wall.MaxAbsNormalZ,
                FloorPlanarityMin = Classification.Floor.MinPlanarity,
                CeilingPlanarityMin = Classification.Ceiling.MinPlanarity,
                WallPlanarityMin = Classification.Wall.MinPlanarity,
                PartialWallMinHeightM = Classification.Wall.PartialMinHeightM,
                HorizontalPlaneReviewPlanarityMin = Math.Min(Classification.Floor.ReviewMinPlanarity, Classification.Ceiling.ReviewMinPlanarity),
                ZBandToleranceM = Math.Max(Classification.Floor.ZBandToleranceM, Classification.Ceiling.ZBandToleranceM),
                CylinderLinearityMin = Classification.HvacCandidate.CylinderLinearityMin,
                CylinderSphericityMax = Classification.HvacCandidate.CylinderSphericityMax,
                DuctPlanarityMin = Classification.HvacCandidate.DuctPlanarityMin,
                DuctLinearityMin = Classification.HvacCandidate.DuctLinearityMin,
                DuctAspectMin = Classification.HvacCandidate.DuctAspectMin,
                HvacMinPointCount = Classification.HvacCandidate.MinPointCount,
                HvacMinLengthM = Classification.HvacCandidate.MinLengthM,
                HvacMaxCrossSectionM = Classification.HvacCandidate.MaxCrossSectionM,
                HvacMaxCeilingDistanceM = Classification.HvacCandidate.MaxCeilingDistanceM,
                HvacAllowVerticalRuns = Classification.HvacCandidate.AllowVerticalRuns,
                HvacWallClearanceM = Classification.HvacCandidate.WallClearanceM,
                HvacWallOverlapToleranceM = Classification.HvacCandidate.WallOverlapToleranceM,
                EnableDoorWindowColorReview = Classification.DoorWindowReview.EnableColorEvidence,
                DoorWindowColorDeltaMin = Classification.DoorWindowReview.MinColorDelta,
                MinGapWidthM = Classification.DoorWindowReview.MinGapWidthM,
                MaxGapWidthM = Classification.DoorWindowReview.MaxGapWidthM,
                StructuralWallRecoveryPlanarityMin = Classification.StructuralContext.WallRecoveryMinPlanarity,
                StructuralWallRecoveryMinHeightM = Classification.StructuralContext.WallRecoveryMinHeightM,
                StructuralWallRecoveryMinAreaM2 = Classification.StructuralContext.WallRecoveryMinAreaM2,
                StructuralWallRecoveryNormalZAbsMax = Classification.StructuralContext.WallRecoveryMaxAbsNormalZ,
                StructuralWallFragmentPlanarityMin = Classification.StructuralContext.WallFragmentMinPlanarity,
                StructuralWallFragmentMinHeightM = Classification.StructuralContext.WallFragmentMinHeightM,
                StructuralWallFragmentMinAreaM2 = Classification.StructuralContext.WallFragmentMinAreaM2,
                StructuralWallFragmentPlaneDistanceM = Classification.StructuralContext.WallFragmentPlaneDistanceM,
                StructuralWallFragmentOverlapToleranceM = Classification.StructuralContext.WallFragmentOverlapToleranceM,
                StructuralHorizontalRecoveryNormalZMin = Classification.StructuralContext.HorizontalRecoveryMinNormalZ,
                StructuralFloorRecoveryPlanarityMin = Classification.StructuralContext.FloorRecoveryMinPlanarity,
                StructuralFloorRecoveryMinAreaM2 = Classification.StructuralContext.FloorRecoveryMinAreaM2,
                StructuralCeilingRecoveryPlanarityMin = Classification.StructuralContext.CeilingRecoveryMinPlanarity,
                StructuralCeilingRecoveryMinAreaM2 = Classification.StructuralContext.CeilingRecoveryMinAreaM2,
                StructuralZBandRecoveryToleranceM = Classification.StructuralContext.ZBandRecoveryToleranceM,
                CeilingSpanMinAreaM2 = Classification.StructuralContext.CeilingSpanMinAreaM2,
                CeilingSpanMinFootprintCoverage = Classification.StructuralContext.CeilingSpanMinFootprintCoverage,
                CeilingSpanBoundaryToleranceM = Classification.StructuralContext.CeilingSpanBoundaryToleranceM,
                CeilingFixtureMaxAreaM2 = Classification.StructuralContext.CeilingFixtureMaxAreaM2,
                CeilingFixtureMaxFootprintCoverage = Classification.StructuralContext.CeilingFixtureMaxFootprintCoverage,
                WallLineFragmentMinHeightM = Classification.StructuralContext.WallLineFragmentMinHeightM,
                WallLineFragmentMinAreaM2 = Classification.StructuralContext.WallLineFragmentMinAreaM2,
                WallLineFragmentNormalZAbsMax = Classification.StructuralContext.WallLineFragmentMaxAbsNormalZ,
                WallLineFragmentMaxThicknessM = Classification.StructuralContext.WallLineFragmentMaxThicknessM,
                WallLineFragmentMinLongExtentM = Classification.StructuralContext.WallLineFragmentMinLongExtentM,
                WallLineBoundaryToleranceM = Classification.StructuralContext.WallLineBoundaryToleranceM,
                SmallCoplanarFinishMinHeightM = Classification.StructuralContext.SmallCoplanarFinishMinHeightM,
                SmallCoplanarFinishMinAreaM2 = Classification.StructuralContext.SmallCoplanarFinishMinAreaM2,
                SmallCoplanarFinishMaxThicknessM = Classification.StructuralContext.SmallCoplanarFinishMaxThicknessM,
                SmallCoplanarFinishMaxAbsNormalZ = Classification.StructuralContext.SmallCoplanarFinishMaxAbsNormalZ,
                SmallCoplanarFinishMaxFloorGapM = Classification.StructuralContext.SmallCoplanarFinishMaxFloorGapM,
                SmallCoplanarFinishMinTopAboveFloorM = Classification.StructuralContext.SmallCoplanarFinishMinTopAboveFloorM,
                LowHorizontalHvacMaxCentroidHeightM = Classification.StructuralContext.LowHorizontalHvacMaxCentroidHeightM,
                LowHorizontalHvacMaxThicknessM = Classification.StructuralContext.LowHorizontalHvacMaxThicknessM,
                LowHorizontalHvacNormalZMin = Classification.StructuralContext.LowHorizontalHvacMinNormalZ,
                LowHorizontalHvacMaxLengthM = Classification.StructuralContext.LowHorizontalHvacMaxLengthM,
                LowHorizontalHvacMaxAreaM2 = Classification.StructuralContext.LowHorizontalHvacMaxAreaM2,
                CeilingVerticalRejectNormalZAbsMax = Classification.StructuralContext.CeilingVerticalRejectAbsNormalZ,
                CeilingMixedMaxDepthRatio = Classification.StructuralContext.CeilingMixedMaxDepthRatio,
                CeilingMixedMinPointPurity = Classification.StructuralContext.CeilingMixedMinPointPurity,
                CeilingMixedMinFootprintCoverage = Classification.StructuralContext.CeilingMixedMinFootprintCoverage,
                WallAssemblyPlaneDistanceM = Classification.StructuralContext.WallAssemblyPlaneDistanceM,
                WallAssemblyOverlapToleranceM = Classification.StructuralContext.WallAssemblyOverlapToleranceM,
                WallAssemblyMinAreaM2 = Classification.StructuralContext.WallAssemblyMinAreaM2,
                WallAssemblyMinSupportCount = Classification.StructuralContext.WallAssemblyMinSupportCount,
                IsolatedWallFragmentMaxAreaM2 = Classification.StructuralContext.IsolatedWallFragmentMaxAreaM2,
                IsolatedWallFragmentMaxHeightM = Classification.StructuralContext.IsolatedWallFragmentMaxHeightM,
                ActiveCableTrayEnabled = Classification.StructuralContext.ActiveCableTrayEnabled,
                DoorPanelMinHeightM = Classification.StructuralContext.DoorPanelMinHeightM,
                DoorPanelMinWidthM = Classification.StructuralContext.DoorPanelMinWidthM,
                DoorPanelMaxWidthM = Classification.StructuralContext.DoorPanelMaxWidthM,
                DoorPanelMaxThicknessM = Classification.StructuralContext.DoorPanelMaxThicknessM,
                DoorPanelMaxFloorGapM = Classification.StructuralContext.DoorPanelMaxFloorGapM,
                ColumnMinHeightM = Classification.StructuralContext.ColumnMinHeightM,
                ColumnMinSpanRatio = Classification.StructuralContext.ColumnMinSpanRatio,
                ColumnFinalMinSpanRatio = Classification.StructuralContext.ColumnFinalMinSpanRatio,
                ColumnMaxThicknessM = Classification.StructuralContext.ColumnMaxThicknessM,
                ColumnMinWallSupportCount = Classification.StructuralContext.ColumnMinWallSupportCount,
                ColumnWallSupportDistanceM = Classification.StructuralContext.ColumnWallSupportDistanceM,
                ColumnBoundarySupportEnabled = Classification.StructuralContext.ColumnBoundarySupportEnabled,
                PostBeamWallMinHeightM = Classification.StructuralContext.PostBeamWallMinHeightM,
                PostBeamWallMinLongExtentM = Classification.StructuralContext.PostBeamWallMinLongExtentM,
                PostBeamWallMaxThicknessM = Classification.StructuralContext.PostBeamWallMaxThicknessM,
                PostBeamWallMinZRatio = Classification.StructuralContext.PostBeamWallMinZRatio,
                ConnectedFinishAssemblyMinAreaM2 = Classification.StructuralContext.ConnectedFinishAssemblyMinAreaM2,
                ConnectedFinishSupportGapM = Classification.StructuralContext.ConnectedFinishSupportGapM,
                ConnectedFinishMinAreaM2 = Classification.StructuralContext.ConnectedFinishMinAreaM2,
                ConnectedFinishMaxThicknessM = Classification.StructuralContext.ConnectedFinishMaxThicknessM,
                ConnectedFinishHorizontalNormalZMin = Classification.StructuralContext.ConnectedFinishHorizontalMinNormalZ,
                ConnectedFinishHorizontalMinHeightAboveFloorM = Classification.StructuralContext.ConnectedFinishHorizontalMinHeightAboveFloorM,
                ConnectedFinishHorizontalMinLongExtentM = Classification.StructuralContext.ConnectedFinishHorizontalMinLongExtentM,
                ConnectedFinishHorizontalMinMiddleExtentM = Classification.StructuralContext.ConnectedFinishHorizontalMinMiddleExtentM,
                ConnectedFinishVerticalMaxAbsNormalZ = Classification.StructuralContext.ConnectedFinishVerticalMaxAbsNormalZ,
                ConnectedFinishVerticalMinHeightM = Classification.StructuralContext.ConnectedFinishVerticalMinHeightM,
                ConnectedFinishVerticalMinTopAboveFloorM = Classification.StructuralContext.ConnectedFinishVerticalMinTopAboveFloorM,
                ConnectedFinishVerticalMinLongExtentM = Classification.StructuralContext.ConnectedFinishVerticalMinLongExtentM,
                BeamMaxCeilingDistanceM = Classification.Beam.MaxCeilingDistanceM,
                BeamMinLengthM = Classification.Beam.MinLengthM,
                BeamMaxCrossSectionM = Classification.Beam.MaxCrossSectionM,
                BeamWallSpanToleranceM = Classification.Beam.WallSpanToleranceM,
                BeamMaxDepthZM = Classification.Beam.MaxDepthZM,
                BeamMinBottomHeightRatio = Classification.Beam.MinBottomHeightRatio,
                BeamMinBottomDistanceAboveFloorM = Classification.Beam.MinBottomDistanceAboveFloorM,
                BeamCeilingSideWallDistanceM = Classification.Beam.CeilingSideWallDistanceM,
                BeamMinPointCount = Classification.Beam.MinPointCount,
                OpeningColorContrastMin = Classification.DoorWindowReview.OpeningColorContrastMin,
                EmitWindowCandidates = Classification.DoorWindowReview.EmitWindowCandidates,
                WindowColorContrastMin = Classification.DoorWindowReview.WindowColorContrastMin,
                WindowMinRgbStdDev = Classification.DoorWindowReview.WindowMinRgbStdDev,
                WindowMinRgbRange = Classification.DoorWindowReview.WindowMinRgbRange,
                WindowMinWidthM = Classification.DoorWindowReview.WindowMinWidthM,
                WindowMaxWidthM = Classification.DoorWindowReview.WindowMaxWidthM,
                WindowMinHeightM = Classification.DoorWindowReview.WindowMinHeightM,
                WindowMaxHeightM = Classification.DoorWindowReview.WindowMaxHeightM,
                WindowStrongColorMaxHeightM = Classification.DoorWindowReview.WindowStrongColorMaxHeightM,
                WindowMaxSegmentAreaM2 = Classification.DoorWindowReview.WindowMaxSegmentAreaM2,
                WindowStrongColorMaxSegmentAreaM2 = Classification.DoorWindowReview.WindowStrongColorMaxSegmentAreaM2,
                WindowStrongColorMaxLuminance = Classification.DoorWindowReview.WindowStrongColorMaxLuminance,
                WindowStrongColorMinBlueShift = Classification.DoorWindowReview.WindowStrongColorMinBlueShift,
                WindowStrongColorMinAverageContrast = Classification.DoorWindowReview.WindowStrongColorMinAverageContrast,
                WindowColorSurfaceMinPlanarity = Classification.DoorWindowReview.WindowColorSurfaceMinPlanarity,
                WindowColorSurfaceMaxLinearity = Classification.DoorWindowReview.WindowColorSurfaceMaxLinearity,
                DoorMinHeightM = Classification.DoorWindowReview.DoorMinHeightM,
                OpeningWallAssociationM = Classification.DoorWindowReview.OpeningWallAssociationM,
                OpeningPlaneOffsetEvidenceMinM = Classification.DoorWindowReview.OpeningPlaneOffsetEvidenceMinM,
                OpeningMinSillHeightM = Classification.DoorWindowReview.OpeningMinSillHeightM,
                OpeningMaxSillHeightM = Classification.DoorWindowReview.OpeningMaxSillHeightM,
                OpeningMinVerticalHeightM = Classification.DoorWindowReview.MinVerticalHeightM,
                WindowNeighborMaxDistanceM = Classification.DoorWindowReview.WindowNeighborMaxDistanceM,
                WindowNeighborMaxPlaneOffsetM = Classification.DoorWindowReview.WindowNeighborMaxPlaneOffsetM,
                WindowNeighborMinHeightM = Classification.DoorWindowReview.WindowNeighborMinHeightM,
                WindowNeighborMinWidthM = Classification.DoorWindowReview.WindowNeighborMinWidthM,
                WindowNeighborMinAreaM2 = Classification.DoorWindowReview.WindowNeighborMinAreaM2,
                WindowNeighborMaxFrameThicknessM = Classification.DoorWindowReview.WindowNeighborMaxFrameThicknessM,
                WindowInstanceGroupMaxGapM = Classification.DoorWindowReview.WindowInstanceGroupMaxGapM,
                WindowInstanceMinPromoteScore = Classification.DoorWindowReview.WindowInstanceMinPromoteScore,
                WindowSecondarySmallFragmentMaxPointCount = Classification.DoorWindowReview.WindowSecondarySmallFragmentMaxPointCount,
                WindowSecondarySmallFragmentMaxDistanceM = Classification.DoorWindowReview.WindowSecondarySmallFragmentMaxDistanceM,
                WindowSecondarySmallFragmentMaxAbsNormalZ = Classification.DoorWindowReview.WindowSecondarySmallFragmentMaxAbsNormalZ,
                WindowSecondaryBridgeMaxPointCount = Classification.DoorWindowReview.WindowSecondaryBridgeMaxPointCount,
                WindowSecondaryBridgeMaxDistanceM = Classification.DoorWindowReview.WindowSecondaryBridgeMaxDistanceM,
                WindowVerticalCompletionHorizontalContainmentRatio = Classification.DoorWindowReview.WindowVerticalCompletionHorizontalContainmentRatio,
                WindowVerticalCompletionMaxGapHeightRatio = Classification.DoorWindowReview.WindowVerticalCompletionMaxGapHeightRatio,
                WindowVerticalCompletionCapCoverageRatio = Classification.DoorWindowReview.WindowVerticalCompletionCapCoverageRatio,
                WindowVerticalCompletionContainmentToleranceM = Classification.DoorWindowReview.WindowVerticalCompletionContainmentToleranceM
            };
        }
    }

    public sealed class GeometricClassificationConfig
    {
        public WallRuleConfig Wall { get; set; } = new();
        public HorizontalRuleConfig Floor { get; set; } = new();
        public HorizontalRuleConfig Ceiling { get; set; } = new();
        public DoorWindowReviewConfig DoorWindowReview { get; set; } = new();
        public HvacCandidateRuleConfig HvacCandidate { get; set; } = new();
        public StructuralContextRuleConfig StructuralContext { get; set; } = new();
        public BeamRuleConfig Beam { get; set; } = new();
    }

    public sealed class WallRuleConfig
    {
        public float MinHeightM { get; set; } = 1.5f;
        public float PartialMinHeightM { get; set; } = 0.6f;
        public float MaxAbsNormalZ { get; set; } = 0.2f;
        public float MinPlanarity { get; set; } = 0.5f;
    }

    public sealed class HorizontalRuleConfig
    {
        public float MinAreaM2 { get; set; } = 4.0f;
        public float MinNormalZ { get; set; } = 0.85f;
        public float MinPlanarity { get; set; } = 0.4f;
        public float ReviewMinPlanarity { get; set; } = 0.3f;
        public float ZBandToleranceM { get; set; } = 0.25f;
    }

    public sealed class DoorWindowReviewConfig
    {
        public bool EnableColorEvidence { get; set; } = true;
        public float MinColorDelta { get; set; } = 20.0f;
        public float MinGapWidthM { get; set; } = 0.6f;
        public float MaxGapWidthM { get; set; } = 2.4f;
        public float OpeningColorContrastMin { get; set; } = 25.0f;
        public bool EmitWindowCandidates { get; set; } = true;
        public float WindowColorContrastMin { get; set; } = 35.0f;
        public float WindowMinRgbStdDev { get; set; } = 18.0f;
        public float WindowMinRgbRange { get; set; } = 70.0f;
        public float WindowMinWidthM { get; set; } = 0.5f;
        public float WindowMaxWidthM { get; set; } = 3.0f;
        public float WindowMinHeightM { get; set; } = 0.4f;
        public float WindowMaxHeightM { get; set; } = 2.0f;
        public float WindowStrongColorMaxHeightM { get; set; } = 2.4f;
        public float WindowMaxSegmentAreaM2 { get; set; } = 5.0f;
        public float WindowStrongColorMaxSegmentAreaM2 { get; set; } = 7.0f;
        public float WindowStrongColorMaxLuminance { get; set; } = 130.0f;
        public float WindowStrongColorMinBlueShift { get; set; } = 8.0f;
        public float WindowStrongColorMinAverageContrast { get; set; } = 35.0f;
        public float WindowColorSurfaceMinPlanarity { get; set; } = 0.5f;
        public float WindowColorSurfaceMaxLinearity { get; set; } = 0.5f;
        public float DoorMinHeightM { get; set; } = 1.7f;
        public float OpeningWallAssociationM { get; set; } = 0.15f;
        public float OpeningPlaneOffsetEvidenceMinM { get; set; } = 0.025f;
        public float OpeningMinSillHeightM { get; set; } = 0.4f;
        public float OpeningMaxSillHeightM { get; set; } = 1.25f;
        public float MinVerticalHeightM { get; set; } = 0.4f;
        public float WindowNeighborMaxDistanceM { get; set; } = 0.25f;
        public float WindowNeighborMaxPlaneOffsetM { get; set; } = 0.12f;
        public float WindowNeighborMinHeightM { get; set; } = 0.25f;
        public float WindowNeighborMinWidthM { get; set; } = 0.4f;
        public float WindowNeighborMinAreaM2 { get; set; } = 0.5f;
        public float WindowNeighborMaxFrameThicknessM { get; set; } = 0.22f;
        public float WindowInstanceGroupMaxGapM { get; set; } = 0.35f;
        public float WindowInstanceMinPromoteScore { get; set; } = 45.0f;
        public int WindowSecondarySmallFragmentMaxPointCount { get; set; } = 200;
        public float WindowSecondarySmallFragmentMaxDistanceM { get; set; } = 0.15f;
        public float WindowSecondarySmallFragmentMaxAbsNormalZ { get; set; } = 0.45f;
        public int WindowSecondaryBridgeMaxPointCount { get; set; } = 500;
        public float WindowSecondaryBridgeMaxDistanceM { get; set; } = 0.30f;
        public float WindowVerticalCompletionHorizontalContainmentRatio { get; set; } = 0.80f;
        public float WindowVerticalCompletionMaxGapHeightRatio { get; set; } = 0.50f;
        public float WindowVerticalCompletionCapCoverageRatio { get; set; } = 0.50f;
        public float WindowVerticalCompletionContainmentToleranceM { get; set; } = 0.05f;
    }

    public sealed class HvacCandidateRuleConfig
    {
        public int MinPointCount { get; set; } = 96;
        public float MinLengthM { get; set; } = 1.2f;
        public float MaxCrossSectionM { get; set; } = 0.6f;
        public float MaxCeilingDistanceM { get; set; } = 0.75f;
        public float WallClearanceM { get; set; } = 0.35f;
        public float WallOverlapToleranceM { get; set; } = 0.2f;
        public bool AllowVerticalRuns { get; set; }
        public float CylinderLinearityMin { get; set; } = 0.7f;
        public float CylinderSphericityMax { get; set; } = 0.05f;
        public float DuctPlanarityMin { get; set; } = 0.5f;
        public float DuctLinearityMin { get; set; } = 0.4f;
        public float DuctAspectMin { get; set; } = 4.0f;
    }

    public sealed class StructuralContextRuleConfig
    {
        public float WallRecoveryMinPlanarity { get; set; } = 0.25f;
        public float WallRecoveryMinHeightM { get; set; } = 1.0f;
        public float WallRecoveryMinAreaM2 { get; set; } = 1.5f;
        public float WallRecoveryMaxAbsNormalZ { get; set; } = 0.35f;
        public float WallFragmentMinPlanarity { get; set; } = 0.2f;
        public float WallFragmentMinHeightM { get; set; } = 0.6f;
        public float WallFragmentMinAreaM2 { get; set; } = 0.35f;
        public float WallFragmentPlaneDistanceM { get; set; } = 0.18f;
        public float WallFragmentOverlapToleranceM { get; set; } = 0.3f;
        public float HorizontalRecoveryMinNormalZ { get; set; } = 0.65f;
        public float FloorRecoveryMinPlanarity { get; set; } = 0.2f;
        public float FloorRecoveryMinAreaM2 { get; set; } = 1.0f;
        public float CeilingRecoveryMinPlanarity { get; set; } = 0.2f;
        public float CeilingRecoveryMinAreaM2 { get; set; } = 1.0f;
        public float ZBandRecoveryToleranceM { get; set; } = 0.35f;
        public float CeilingSpanMinAreaM2 { get; set; } = 4.0f;
        public float CeilingSpanMinFootprintCoverage { get; set; } = 0.45f;
        public float CeilingSpanBoundaryToleranceM { get; set; } = 0.45f;
        public float CeilingFixtureMaxAreaM2 { get; set; } = 0.4f;
        public float CeilingFixtureMaxFootprintCoverage { get; set; } = 0.08f;
        public float WallLineFragmentMinHeightM { get; set; } = 0.75f;
        public float WallLineFragmentMinAreaM2 { get; set; } = 0.5f;
        public float WallLineFragmentMaxAbsNormalZ { get; set; } = 0.35f;
        public float WallLineFragmentMaxThicknessM { get; set; } = 0.35f;
        public float WallLineFragmentMinLongExtentM { get; set; } = 0.9f;
        public float WallLineBoundaryToleranceM { get; set; } = 0.45f;
        public float SmallCoplanarFinishMinHeightM { get; set; } = 0.45f;
        public float SmallCoplanarFinishMinAreaM2 { get; set; } = 0.05f;
        public float SmallCoplanarFinishMaxThicknessM { get; set; } = 0.12f;
        public float SmallCoplanarFinishMaxAbsNormalZ { get; set; } = 0.35f;
        public float SmallCoplanarFinishMaxFloorGapM { get; set; } = 0.20f;
        public float SmallCoplanarFinishMinTopAboveFloorM { get; set; } = 1.00f;
        public float LowHorizontalHvacMaxCentroidHeightM { get; set; } = 1.2f;
        public float LowHorizontalHvacMaxThicknessM { get; set; } = 0.18f;
        public float LowHorizontalHvacMinNormalZ { get; set; } = 0.65f;
        public float LowHorizontalHvacMaxLengthM { get; set; } = 2.5f;
        public float LowHorizontalHvacMaxAreaM2 { get; set; } = 2.0f;
        public float CeilingVerticalRejectAbsNormalZ { get; set; } = 0.45f;
        public float CeilingMixedMaxDepthRatio { get; set; } = 0.45f;
        public float CeilingMixedMinPointPurity { get; set; } = 0.35f;
        public float CeilingMixedMinFootprintCoverage { get; set; } = 0.25f;
        public float WallAssemblyPlaneDistanceM { get; set; } = 0.25f;
        public float WallAssemblyOverlapToleranceM { get; set; } = 0.45f;
        public float WallAssemblyMinAreaM2 { get; set; } = 4.0f;
        public int WallAssemblyMinSupportCount { get; set; } = 2;
        public float IsolatedWallFragmentMaxAreaM2 { get; set; } = 1.0f;
        public float IsolatedWallFragmentMaxHeightM { get; set; } = 1.2f;
        public bool ActiveCableTrayEnabled { get; set; }
        public float DoorPanelMinHeightM { get; set; } = 1.4f;
        public float DoorPanelMinWidthM { get; set; } = 0.25f;
        public float DoorPanelMaxWidthM { get; set; } = 1.4f;
        public float DoorPanelMaxThicknessM { get; set; } = 0.35f;
        public float DoorPanelMaxFloorGapM { get; set; } = 0.2f;
        public float ColumnMinHeightM { get; set; } = 1.6f;
        public float ColumnMinSpanRatio { get; set; } = 0.65f;
        public float ColumnFinalMinSpanRatio { get; set; } = 0.82f;
        public float ColumnMaxThicknessM { get; set; } = 0.55f;
        public int ColumnMinWallSupportCount { get; set; } = 1;
        public float ColumnWallSupportDistanceM { get; set; } = 0.55f;
        public bool ColumnBoundarySupportEnabled { get; set; } = true;
        public float PostBeamWallMinHeightM { get; set; } = 0.35f;
        public float PostBeamWallMinLongExtentM { get; set; } = 0.9f;
        public float PostBeamWallMaxThicknessM { get; set; } = 0.4f;
        public float PostBeamWallMinZRatio { get; set; } = 0.62f;
        public float ConnectedFinishAssemblyMinAreaM2 { get; set; } = 4.0f;
        public float ConnectedFinishSupportGapM { get; set; } = 0.30f;
        public float ConnectedFinishMinAreaM2 { get; set; } = 0.04f;
        public float ConnectedFinishMaxThicknessM { get; set; } = 0.35f;
        public float ConnectedFinishHorizontalMinNormalZ { get; set; } = 0.65f;
        public float ConnectedFinishHorizontalMinHeightAboveFloorM { get; set; } = 1.55f;
        public float ConnectedFinishHorizontalMinLongExtentM { get; set; } = 0.45f;
        public float ConnectedFinishHorizontalMinMiddleExtentM { get; set; } = 0.08f;
        public float ConnectedFinishVerticalMaxAbsNormalZ { get; set; } = 0.45f;
        public float ConnectedFinishVerticalMinHeightM { get; set; } = 0.35f;
        public float ConnectedFinishVerticalMinTopAboveFloorM { get; set; } = 1.0f;
        public float ConnectedFinishVerticalMinLongExtentM { get; set; } = 0.75f;
    }

    public sealed class BeamRuleConfig
    {
        public float MaxCeilingDistanceM { get; set; } = 0.75f;
        public float MinLengthM { get; set; } = 1.2f;
        public float MaxCrossSectionM { get; set; } = 0.65f;
        public float WallSpanToleranceM { get; set; } = 0.35f;
        public float MaxDepthZM { get; set; } = 0.6f;
        public float MinBottomHeightRatio { get; set; } = 0.6f;
        public float MinBottomDistanceAboveFloorM { get; set; } = 1.6f;
        public float CeilingSideWallDistanceM { get; set; } = 0.45f;
        public int MinPointCount { get; set; } = 200;
    }
}
