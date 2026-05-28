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
        public SegmentLabel? WinningLabel { get; init; }
        public float WinningVoteRatio { get; init; }
        public float MeanConfidence { get; init; }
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

            var segmentPointCounts = new int[segments.Count];
            for (int i = 0; i < pointToSegmentAssignments.Count; i++)
            {
                int segmentIndex = pointToSegmentAssignments[i];
                if (segmentIndex >= 0 && segmentIndex < segmentPointCounts.Length)
                {
                    segmentPointCounts[segmentIndex]++;
                }
            }

            var matchedCounts = new int[segments.Count];
            var mappedCounts = new int[segments.Count];
            var labelCounts = new Dictionary<SegmentLabel, int>[segments.Count];
            var labelConfidenceSums = new Dictionary<SegmentLabel, double>[segments.Count];

            foreach (RandLaPointPrediction pointPrediction in prediction.Predictions)
            {
                if (pointPrediction.PointIndex < 0 || pointPrediction.PointIndex >= pointToSegmentAssignments.Count)
                {
                    continue;
                }

                int segmentIndex = pointToSegmentAssignments[pointPrediction.PointIndex];
                if (segmentIndex < 0 || segmentIndex >= segments.Count)
                {
                    continue;
                }

                matchedCounts[segmentIndex]++;

                if (!float.IsFinite(pointPrediction.Confidence) ||
                    pointPrediction.Confidence < 0f ||
                    pointPrediction.Confidence > 1f ||
                    !RandLaLabelMapper.TryMap(prediction.LabelSpace, pointPrediction.ClassId, out SegmentLabel mappedLabel))
                {
                    continue;
                }

                mappedCounts[segmentIndex]++;
                labelCounts[segmentIndex] ??= new Dictionary<SegmentLabel, int>();
                labelConfidenceSums[segmentIndex] ??= new Dictionary<SegmentLabel, double>();

                labelCounts[segmentIndex].TryGetValue(mappedLabel, out int labelCount);
                labelCounts[segmentIndex][mappedLabel] = labelCount + 1;

                labelConfidenceSums[segmentIndex].TryGetValue(mappedLabel, out double confidenceSum);
                labelConfidenceSums[segmentIndex][mappedLabel] = confidenceSum + pointPrediction.Confidence;
            }

            var votes = new List<RandLaSegmentVote>(segments.Count);
            for (int i = 0; i < segments.Count; i++)
            {
                int segmentPointCount = segmentPointCounts[i] > 0 ? segmentPointCounts[i] : segments[i].Count;
                int mappedPredictionCount = mappedCounts[i];
                float coverageRatio = segmentPointCount > 0 ? (float)mappedPredictionCount / segmentPointCount : 0f;

                SegmentLabel? winningLabel = null;
                int winningCount = 0;
                double winningConfidenceSum = 0d;

                if (labelCounts[i] != null)
                {
                    foreach (KeyValuePair<SegmentLabel, int> pair in labelCounts[i])
                    {
                        if (pair.Value > winningCount)
                        {
                            winningLabel = pair.Key;
                            winningCount = pair.Value;
                            winningConfidenceSum = labelConfidenceSums[i]![pair.Key];
                        }
                    }
                }

                float winningVoteRatio = mappedPredictionCount > 0 ? (float)winningCount / mappedPredictionCount : 0f;
                float meanConfidence = winningCount > 0 ? (float)(winningConfidenceSum / winningCount) : 0f;
                bool accepted = winningLabel.HasValue &&
                    coverageRatio >= _minimumCoverageRatio &&
                    winningVoteRatio >= _minimumWinningVoteRatio &&
                    meanConfidence >= _minimumMeanConfidence;

                votes.Add(new RandLaSegmentVote
                {
                    SegmentIndex = i,
                    SegmentPointCount = segmentPointCount,
                    MatchedPredictionCount = matchedCounts[i],
                    MappedPredictionCount = mappedPredictionCount,
                    CoverageRatio = coverageRatio,
                    WinningLabel = winningLabel,
                    WinningVoteRatio = winningVoteRatio,
                    MeanConfidence = meanConfidence,
                    Accepted = accepted,
                    RejectionReason = accepted
                        ? string.Empty
                        : BuildRejectionReason(segmentPointCount, mappedPredictionCount, winningLabel, coverageRatio, winningVoteRatio, meanConfidence)
                });
            }

            return votes;
        }

        private string BuildRejectionReason(
            int segmentPointCount,
            int mappedPredictionCount,
            SegmentLabel? winningLabel,
            float coverageRatio,
            float winningVoteRatio,
            float meanConfidence)
        {
            if (segmentPointCount <= 0)
            {
                return "segment has no assigned reduced-cloud points";
            }

            if (mappedPredictionCount <= 0 || !winningLabel.HasValue)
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
    }
}
