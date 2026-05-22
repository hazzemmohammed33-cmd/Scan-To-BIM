using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Classification
{
    public sealed class SemanticPredictionMerger
    {
        private const int SmallComponentPointThreshold = 50;
        private readonly DenseBimNetConfig _config;

        public SemanticPredictionMerger(DenseBimNetConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public DenseSemanticField Merge(
            PointCloud reducedCloud,
            IReadOnlyList<DenseBlockPrediction> predictions,
            long elapsedInferenceMs,
            ISet<int>? hvacLikePointIndices = null)
        {
            if (reducedCloud == null)
                throw new ArgumentNullException(nameof(reducedCloud));
            if (predictions == null)
                throw new ArgumentNullException(nameof(predictions));

            var field = new DenseSemanticField
            {
                VoxelSizeM = _config.VoxelSizeM,
                BlockSizeM = _config.BlockSizeM,
                StrideM = _config.StrideM,
                Statistics = new DenseMergeStatistics
                {
                    SuccessfulPredictions = predictions.Count,
                    ElapsedInferenceMs = elapsedInferenceMs
                }
            };

            Dictionary<int, PointVotes> votesByPoint = BuildPointVotes(reducedCloud, predictions);
            for (int pointIndex = 0; pointIndex < reducedCloud.Points.Count; pointIndex++)
            {
                Point3D point = reducedCloud.Points[pointIndex];
                if (!votesByPoint.TryGetValue(pointIndex, out PointVotes? votes) || votes.TotalVoteCount == 0)
                {
                    field.Points.Add(CreateResidualPoint(pointIndex, point, "Unknown", 0f, 0, DenseResidualReasons.Uncovered));
                    continue;
                }

                VoteBucket winner = votes.WinningBucket();
                string label = BimNetLabelMapper.ToDenseLabel(winner.ClassId, votes.ClassNames);
                float confidence = winner.AverageConfidence;

                var record = new DensePointSemanticRecord
                {
                    PointIndex = pointIndex,
                    X = point.X,
                    Y = point.Y,
                    Z = point.Z,
                    Label = label,
                    Confidence = confidence,
                    Source = "dense_bimnet",
                    VoteCount = votes.TotalVoteCount
                };

                if (hvacLikePointIndices != null && hvacLikePointIndices.Contains(pointIndex))
                {
                    record.IsResidual = true;
                    record.ResidualReason = DenseResidualReasons.HvacLike;
                }
                else if (!BimNetLabelMapper.TryMapDensePromotedLabel(label, out SegmentLabel segmentLabel))
                {
                    record.IsResidual = true;
                    record.ResidualReason = BimNetLabelMapper.IsDeferredDenseArchitecture(label)
                        ? DenseResidualReasons.DeferredArchitecture
                        : DenseResidualReasons.UnknownClass;
                }
                else if (confidence < _config.ConfidenceThreshold)
                {
                    record.IsResidual = true;
                    record.ResidualReason = DenseResidualReasons.LowConfidence;
                    record.SegmentLabel = segmentLabel;
                }
                else if (segmentLabel == SegmentLabel.Clutter)
                {
                    record.IsResidual = true;
                    record.ResidualReason = DenseResidualReasons.Clutter;
                    record.SegmentLabel = segmentLabel;
                }
                else
                {
                    record.SegmentLabel = segmentLabel;
                }

                field.Points.Add(record);
            }

            BuildSemanticCandidates(field);
            BuildResidualSummaries(field);
            field.Statistics.CoveredPointCount = field.Points.Count(p => p.VoteCount > 0);
            field.Statistics.MergedPointCount = field.Points.Count(p => !p.IsResidual);
            field.Statistics.ResidualPointCount = field.Points.Count(p => p.IsResidual);
            return field;
        }

        public DenseSemanticField CreateUnavailableField(PointCloud reducedCloud, string reason)
        {
            if (reducedCloud == null)
                throw new ArgumentNullException(nameof(reducedCloud));

            var field = new DenseSemanticField
            {
                VoxelSizeM = _config.VoxelSizeM,
                BlockSizeM = _config.BlockSizeM,
                StrideM = _config.StrideM
            };

            for (int i = 0; i < reducedCloud.Points.Count; i++)
            {
                Point3D point = reducedCloud.Points[i];
                field.Points.Add(CreateResidualPoint(i, point, "Unknown", 0f, 0, reason));
            }

            BuildResidualSummaries(field);
            field.Statistics.ResidualPointCount = reducedCloud.Points.Count;
            return field;
        }

        private static Dictionary<int, PointVotes> BuildPointVotes(
            PointCloud reducedCloud,
            IReadOnlyList<DenseBlockPrediction> predictions)
        {
            var votesByPoint = new Dictionary<int, PointVotes>();
            foreach (DenseBlockPrediction prediction in predictions)
            {
                DenseSceneBlock block = prediction.Block;
                foreach (int pointIndex in block.PointIndices)
                {
                    if (pointIndex < 0 || pointIndex >= reducedCloud.Points.Count)
                    {
                        continue;
                    }

                    Point3D point = reducedCloud.Points[pointIndex];
                    if (!block.TryGetVoxelIndex(point, out int x, out int y, out int z))
                    {
                        continue;
                    }

                    int classId = prediction.Labels[x][y][z];
                    float confidence = prediction.Confidences[x][y][z];
                    if (!float.IsFinite(confidence))
                    {
                        continue;
                    }

                    if (!votesByPoint.TryGetValue(pointIndex, out PointVotes? votes))
                    {
                    votes = new PointVotes(prediction.ClassNames);
                        votesByPoint[pointIndex] = votes;
                    }

                    votes.Add(classId, confidence);
                }
            }

            return votesByPoint;
        }

        private static DensePointSemanticRecord CreateResidualPoint(
            int pointIndex,
            Point3D point,
            string label,
            float confidence,
            int voteCount,
            string reason)
        {
            return new DensePointSemanticRecord
            {
                PointIndex = pointIndex,
                X = point.X,
                Y = point.Y,
                Z = point.Z,
                Label = label,
                Confidence = confidence,
                Source = "fallback",
                VoteCount = voteCount,
                IsResidual = true,
                ResidualReason = reason
            };
        }

        private void BuildSemanticCandidates(DenseSemanticField field)
        {
            foreach (string label in new[] { "FinishSurface", "Floor", "Ceiling" })
            {
                List<DensePointSemanticRecord> records = field.Points
                    .Where(p => !p.IsResidual && p.Label.Equals(label, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p.PointIndex)
                    .ToList();
                if (records.Count == 0)
                {
                    continue;
                }

                List<List<DensePointSemanticRecord>> components = BuildComponents(records, _config.VoxelSizeM);
                int largest = components.Count == 0 ? 0 : components.Max(c => c.Count);
                int small = components.Count(c => c.Count < SmallComponentPointThreshold);
                float fragmentationScore = records.Count == 0 ? 0f : (records.Count - largest) / (float)records.Count;
                var candidateIds = new List<string>();

                for (int i = 0; i < components.Count; i++)
                {
                    string candidateId = $"{label.ToLowerInvariant()}_{i + 1:D4}";
                    candidateIds.Add(candidateId);
                    foreach (DensePointSemanticRecord record in components[i])
                    {
                        record.CandidateId = candidateId;
                    }

                    string status = components.Count == 1
                        ? "coherent"
                        : (components[i].Count < SmallComponentPointThreshold ? "review_required" : "fragmented");

                    field.SemanticCandidates.Add(new SemanticArchitecturalCandidate
                    {
                        CandidateId = candidateId,
                        Label = label,
                        PointCount = components[i].Count,
                        ComponentCount = components.Count,
                        SmallComponentCount = small,
                        LargestComponentPointCount = largest,
                        FragmentationScore = fragmentationScore,
                        CoherenceStatus = status,
                        RecommendedPath = status == "coherent" ? "dense_architectural_candidate" : "reviewer_attention"
                    });
                }

                field.Fragmentation.Add(new DenseFragmentationRecord
                {
                    Label = label,
                    ComponentCount = components.Count,
                    SmallComponentCount = small,
                    LargestComponentPointCount = largest,
                    FragmentationScore = fragmentationScore,
                    CandidateIds = candidateIds
                });

                if (components.Count > 1)
                {
                    field.Warnings.Add($"{label} predictions fragmented across {components.Count} disconnected components.");
                }
            }
        }

        private static List<List<DensePointSemanticRecord>> BuildComponents(
            IReadOnlyList<DensePointSemanticRecord> records,
            float voxelSize)
        {
            var byCell = new Dictionary<CellKey, List<int>>();
            for (int i = 0; i < records.Count; i++)
            {
                CellKey key = CellKey.From(records[i].Point, voxelSize);
                if (!byCell.TryGetValue(key, out List<int>? indices))
                {
                    indices = new List<int>();
                    byCell[key] = indices;
                }

                indices.Add(i);
            }

            var components = new List<List<DensePointSemanticRecord>>();
            var visited = new bool[records.Count];
            for (int i = 0; i < records.Count; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                var component = new List<DensePointSemanticRecord>();
                var queue = new Queue<int>();
                visited[i] = true;
                queue.Enqueue(i);

                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    component.Add(records[current]);
                    CellKey currentKey = CellKey.From(records[current].Point, voxelSize);

                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                var neighborKey = new CellKey(currentKey.X + dx, currentKey.Y + dy, currentKey.Z + dz);
                                if (!byCell.TryGetValue(neighborKey, out List<int>? candidates))
                                {
                                    continue;
                                }

                                foreach (int candidate in candidates)
                                {
                                    if (!visited[candidate])
                                    {
                                        visited[candidate] = true;
                                        queue.Enqueue(candidate);
                                    }
                                }
                            }
                        }
                    }
                }

                components.Add(component);
            }

            return components.OrderByDescending(c => c.Count).ToList();
        }

        private static void BuildResidualSummaries(DenseSemanticField field)
        {
            field.Residuals.Clear();
            foreach (IGrouping<string, DensePointSemanticRecord> group in field.Points
                         .Where(p => p.IsResidual)
                         .GroupBy(p => p.ResidualReason ?? DenseResidualReasons.UnknownClass)
                         .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                field.Residuals.Add(new DenseResidualRegion
                {
                    Reason = group.Key,
                    PointCount = group.Count(),
                    RecommendedPath = RecommendedPathFor(group.Key)
                });
            }
        }

        private static string RecommendedPathFor(string reason)
        {
            return reason switch
            {
                DenseResidualReasons.HvacLike => "hvac_geometry",
                DenseResidualReasons.DeferredArchitecture => "reviewer_attention",
                _ => "tier_b_geometry"
            };
        }

        private sealed class PointVotes
        {
            private readonly Dictionary<int, VoteBucket> _buckets = new();

            public PointVotes(IReadOnlyDictionary<int, string>? classNames)
            {
                ClassNames = classNames;
            }

            public IReadOnlyDictionary<int, string>? ClassNames { get; }

            public int TotalVoteCount { get; private set; }

            public void Add(int classId, float confidence)
            {
                if (!_buckets.TryGetValue(classId, out VoteBucket? bucket))
                {
                    bucket = new VoteBucket(classId);
                    _buckets[classId] = bucket;
                }

                bucket.Add(confidence);
                TotalVoteCount++;
            }

            public VoteBucket WinningBucket()
            {
                return _buckets.Values
                    .OrderByDescending(b => b.ConfidenceSum)
                    .ThenBy(b => b.ClassId)
                    .First();
            }
        }

        private sealed class VoteBucket
        {
            public VoteBucket(int classId)
            {
                ClassId = classId;
            }

            public int ClassId { get; }
            public float ConfidenceSum { get; private set; }
            public int Count { get; private set; }
            public float AverageConfidence => Count == 0 ? 0f : ConfidenceSum / Count;

            public void Add(float confidence)
            {
                ConfidenceSum += Math.Clamp(confidence, 0f, 1f);
                Count++;
            }
        }

        private readonly struct CellKey : IEquatable<CellKey>
        {
            public CellKey(int x, int y, int z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public int X { get; }
            public int Y { get; }
            public int Z { get; }

            public static CellKey From(Point3D point, float voxelSize)
            {
                return new CellKey(
                    (int)Math.Floor(point.X / voxelSize),
                    (int)Math.Floor(point.Y / voxelSize),
                    (int)Math.Floor(point.Z / voxelSize));
            }

            public bool Equals(CellKey other) => X == other.X && Y == other.Y && Z == other.Z;
            public override bool Equals(object? obj) => obj is CellKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        }
    }
}
