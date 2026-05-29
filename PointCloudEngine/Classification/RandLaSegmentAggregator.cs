using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Classification
{
    public sealed class RandLaSegmentVote
    {
        public int SegmentIndex { get; init; }
        public int SegmentPointCount { get; init; }
        public int MatchedPredictionCount { get; init; }
        public int MappedPredictionCount { get; init; }
        public float CoverageRatio { get; init; }
        public int? WinningRawClassId { get; init; }
        public string? WinningRawClassName { get; init; }
        public SegmentLabel? WinningLabel { get; init; }
        public float WinningVoteRatio { get; init; }
        public float MeanConfidence { get; init; }
        public IReadOnlyList<RandLaCompetingClassSummary> TopCompetingClasses { get; init; } =
            Array.Empty<RandLaCompetingClassSummary>();
        public string LabelSpace { get; init; } = string.Empty;
        public string CheckpointArea { get; init; } = string.Empty;
        public string CheckpointSnapshot { get; init; } = string.Empty;
        public string Status { get; init; } = "unavailable";
        public bool Accepted { get; init; }
        public string RejectionReason { get; init; } = string.Empty;
    }

    public sealed class RandLaSegmentAggregator
    {
        private readonly float _minimumCoverageRatio;
        private readonly float _minimumWinningVoteRatio;
        private readonly float _minimumMeanConfidence;

        public RandLaSegmentAggregator(
            float minimumCoverageRatio,
            float minimumWinningVoteRatio,
            float minimumMeanConfidence)
        {
            _minimumCoverageRatio = minimumCoverageRatio;
            _minimumWinningVoteRatio = minimumWinningVoteRatio;
            _minimumMeanConfidence = minimumMeanConfidence;
        }

        public IReadOnlyList<RandLaSegmentVote> Aggregate(
            IReadOnlyList<SegmentCluster> segments,
            IReadOnlyList<int> pointToSegmentAssignments,
            RandLaScenePrediction prediction)
        {
            if (segments == null)
                throw new ArgumentNullException(nameof(segments));
            if (pointToSegmentAssignments == null)
                throw new ArgumentNullException(nameof(pointToSegmentAssignments));
            if (prediction == null)
                throw new ArgumentNullException(nameof(prediction));

            RandLaScenePredictionValidationResult validation = prediction.Validate(pointToSegmentAssignments.Count);
            if (!validation.IsValid)
            {
                throw new ArgumentException($"Invalid RandLA scene prediction: {validation.Error}", nameof(prediction));
            }

            var segmentPointCounts = new int[segments.Count];
            for (int i = 0; i < pointToSegmentAssignments.Count; i++)
            {
                int segmentIndex = pointToSegmentAssignments[i];
                if (segmentIndex >= segments.Count)
                {
                    throw new ArgumentException(
                        $"Reduced point {i} references segment {segmentIndex}, but only {segments.Count} segments exist.",
                        nameof(pointToSegmentAssignments));
                }

                if (segmentIndex >= 0 && segmentIndex < segmentPointCounts.Length)
                {
                    segmentPointCounts[segmentIndex]++;
                }
            }

            var matchedCounts = new int[segments.Count];
            var mappedCounts = new int[segments.Count];
            var rawClassCounts = new Dictionary<int, int>[segments.Count];
            var rawClassConfidenceSums = new Dictionary<int, double>[segments.Count];

            foreach (RandLaPointPrediction pointPrediction in prediction.Predictions)
            {
                int segmentIndex = pointToSegmentAssignments[pointPrediction.PointIndex];
                if (segmentIndex < 0 || segmentIndex >= segments.Count)
                {
                    continue;
                }

                matchedCounts[segmentIndex]++;
                rawClassCounts[segmentIndex] ??= new Dictionary<int, int>();
                rawClassConfidenceSums[segmentIndex] ??= new Dictionary<int, double>();

                rawClassCounts[segmentIndex].TryGetValue(pointPrediction.ClassId, out int rawCount);
                rawClassCounts[segmentIndex][pointPrediction.ClassId] = rawCount + 1;

                rawClassConfidenceSums[segmentIndex].TryGetValue(pointPrediction.ClassId, out double confidenceSum);
                rawClassConfidenceSums[segmentIndex][pointPrediction.ClassId] = confidenceSum + pointPrediction.Confidence;

                if (RandLaLabelMapper.TryMap(prediction.LabelSpace, pointPrediction.ClassId, out _))
                {
                    mappedCounts[segmentIndex]++;
                }
            }

            var votes = new List<RandLaSegmentVote>(segments.Count);
            for (int i = 0; i < segments.Count; i++)
            {
                int segmentPointCount = segmentPointCounts[i] > 0 ? segmentPointCounts[i] : segments[i].Count;
                int matchedPredictionCount = matchedCounts[i];
                float coverageRatio = segmentPointCount > 0 ? (float)matchedPredictionCount / segmentPointCount : 0f;

                SegmentLabel? winningLabel = null;
                int? winningRawClassId = null;
                int winningCount = 0;
                double winningConfidenceSum = 0d;

                if (rawClassCounts[i] != null)
                {
                    foreach (KeyValuePair<int, int> pair in rawClassCounts[i])
                    {
                        if (pair.Value > winningCount ||
                            (pair.Value == winningCount && (!winningRawClassId.HasValue || pair.Key < winningRawClassId.Value)))
                        {
                            winningRawClassId = pair.Key;
                            winningCount = pair.Value;
                            winningConfidenceSum = rawClassConfidenceSums[i]![pair.Key];
                        }
                    }
                }

                if (winningRawClassId.HasValue &&
                    RandLaLabelMapper.TryMap(prediction.LabelSpace, winningRawClassId.Value, out SegmentLabel mappedWinningLabel))
                {
                    winningLabel = mappedWinningLabel;
                }

                float winningVoteRatio = matchedPredictionCount > 0 ? (float)winningCount / matchedPredictionCount : 0f;
                float meanConfidence = winningCount > 0 ? (float)(winningConfidenceSum / winningCount) : 0f;
                bool accepted = winningLabel.HasValue &&
                    coverageRatio >= _minimumCoverageRatio &&
                    winningVoteRatio >= _minimumWinningVoteRatio &&
                    meanConfidence >= _minimumMeanConfidence;
                string status = BuildStatus(matchedPredictionCount, winningLabel, accepted, coverageRatio, winningVoteRatio, meanConfidence);

                votes.Add(new RandLaSegmentVote
                {
                    SegmentIndex = i,
                    SegmentPointCount = segmentPointCount,
                    MatchedPredictionCount = matchedPredictionCount,
                    MappedPredictionCount = mappedCounts[i],
                    CoverageRatio = coverageRatio,
                    WinningRawClassId = winningRawClassId,
                    WinningRawClassName = winningRawClassId.HasValue
                        ? GetRawClassName(prediction.LabelSpace, winningRawClassId.Value)
                        : null,
                    WinningLabel = winningLabel,
                    WinningVoteRatio = winningVoteRatio,
                    MeanConfidence = meanConfidence,
                    TopCompetingClasses = BuildTopCompetingClasses(
                        prediction.LabelSpace,
                        rawClassCounts[i],
                        rawClassConfidenceSums[i],
                        matchedPredictionCount),
                    LabelSpace = prediction.LabelSpace,
                    CheckpointArea = prediction.CheckpointArea,
                    CheckpointSnapshot = prediction.CheckpointSnapshot,
                    Status = status,
                    Accepted = accepted,
                    RejectionReason = accepted
                        ? string.Empty
                        : BuildRejectionReason(segmentPointCount, matchedPredictionCount, winningLabel, coverageRatio, winningVoteRatio, meanConfidence)
                });
            }

            return votes;
        }

        private string BuildRejectionReason(
            int segmentPointCount,
            int matchedPredictionCount,
            SegmentLabel? winningLabel,
            float coverageRatio,
            float winningVoteRatio,
            float meanConfidence)
        {
            if (segmentPointCount <= 0)
            {
                return "segment has no assigned reduced-cloud points";
            }

            if (matchedPredictionCount <= 0)
            {
                return "no learned predictions matched segment points";
            }

            if (!winningLabel.HasValue)
            {
                return "no accepted learned evidence after label mapping";
            }

            if (coverageRatio < _minimumCoverageRatio)
            {
                return $"coverage {coverageRatio:F2} below {_minimumCoverageRatio:F2}";
            }

            if (winningVoteRatio < _minimumWinningVoteRatio)
            {
                return $"winning vote ratio {winningVoteRatio:F2} below {_minimumWinningVoteRatio:F2}";
            }

            if (meanConfidence < _minimumMeanConfidence)
            {
                return $"mean confidence {meanConfidence:F2} below {_minimumMeanConfidence:F2}";
            }

            return "rejected learned evidence";
        }

        private string BuildStatus(
            int matchedPredictionCount,
            SegmentLabel? winningLabel,
            bool accepted,
            float coverageRatio,
            float winningVoteRatio,
            float meanConfidence)
        {
            if (matchedPredictionCount <= 0)
            {
                return "unavailable";
            }

            if (!winningLabel.HasValue)
            {
                return "unmappable";
            }

            if (!accepted)
            {
                return "below_threshold";
            }

            return "accepted";
        }

        private IReadOnlyList<RandLaCompetingClassSummary> BuildTopCompetingClasses(
            string labelSpace,
            Dictionary<int, int>? classCounts,
            Dictionary<int, double>? confidenceSums,
            int matchedPredictionCount)
        {
            if (classCounts == null || confidenceSums == null || matchedPredictionCount <= 0)
            {
                return Array.Empty<RandLaCompetingClassSummary>();
            }

            var summaries = new List<RandLaCompetingClassSummary>();
            foreach (KeyValuePair<int, int> pair in classCounts)
            {
                SegmentLabel? mappedLabel = RandLaLabelMapper.TryMap(labelSpace, pair.Key, out SegmentLabel label)
                    ? label
                    : null;
                summaries.Add(new RandLaCompetingClassSummary
                {
                    RawClassId = pair.Key,
                    RawClassName = GetRawClassName(labelSpace, pair.Key),
                    MappedLabel = mappedLabel,
                    VoteCount = pair.Value,
                    VoteRatio = (float)pair.Value / matchedPredictionCount,
                    MeanConfidence = (float)(confidenceSums[pair.Key] / pair.Value)
                });
            }

            summaries.Sort((left, right) =>
            {
                int countCompare = right.VoteCount.CompareTo(left.VoteCount);
                return countCompare != 0 ? countCompare : left.RawClassId.CompareTo(right.RawClassId);
            });
            return summaries;
        }

        private static string GetRawClassName(string labelSpace, int classId)
        {
            if (!string.Equals(labelSpace, "s3dis13", StringComparison.OrdinalIgnoreCase))
            {
                return classId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return classId switch
            {
                0 => "ceiling",
                1 => "floor",
                2 => "wall",
                3 => "beam",
                4 => "column",
                5 => "window",
                6 => "door",
                7 => "table",
                8 => "chair",
                9 => "sofa",
                10 => "bookcase",
                11 => "board",
                12 => "clutter",
                _ => $"unknown_{classId.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            };
        }
    }
}
