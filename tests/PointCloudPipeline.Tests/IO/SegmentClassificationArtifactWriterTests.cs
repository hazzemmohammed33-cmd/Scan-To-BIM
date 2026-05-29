using PointCloudEngine.Classification;
using PointCloudEngine.IO;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class SegmentClassificationArtifactWriterTests
{
    [Fact]
    public void WriteCsv_IncludesFusionProvenanceFields()
    {
        string path = Path.Combine(Path.GetTempPath(), $"segment_classifications_{Guid.NewGuid():N}.csv");
        try
        {
            SegmentClassificationArtifactWriter.WriteCsv(
                path,
                new[]
                {
                    new SegmentClassification
                    {
                        SegmentIndex = 7,
                        Label = SegmentLabel.Wall,
                        Confidence = 0.82f,
                        Source = "randla",
                        FusionOutcome = "learned_accepted_after_geometry_check",
                        LearnedEvidenceStatus = "accepted",
                        LearnedCoverageRatio = 0.75f,
                        LearnedWinningVoteRatio = 0.80f,
                        LearnedMeanConfidence = 0.82f,
                        LearnedWinningRawClassId = 2,
                        LearnedWinningRawClassName = "wall",
                        LearnedMappedLabel = SegmentLabel.Wall,
                        LearnedTopCompetingClasses = new[]
                        {
                            new RandLaCompetingClassSummary
                            {
                                RawClassId = 2,
                                RawClassName = "wall",
                                MappedLabel = SegmentLabel.Wall,
                                VoteCount = 8,
                                VoteRatio = 0.8f,
                                MeanConfidence = 0.82f
                            }
                        },
                        GeometryPlausibilityStatus = "plausible_wall",
                        FallbackReason = string.Empty,
                        RandLaLabelSpace = "s3dis13",
                        CheckpointArea = "Area_1",
                        CheckpointSnapshot = "snap-26001",
                        EvidenceSummary = "accepted"
                    }
                });

            string csv = File.ReadAllText(path);

            Assert.Contains("fusion_outcome", csv);
            Assert.Contains("learned_evidence_status", csv);
            Assert.Contains("learned_coverage_ratio", csv);
            Assert.Contains("geometry_plausibility_status", csv);
            Assert.Contains("checkpoint_snapshot", csv);
            Assert.Contains("learned_accepted_after_geometry_check", csv);
            Assert.Contains("snap-26001", csv);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
