using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitSourceMetadataServiceTests
    {
        [Fact]
        public void BuildCommentsSummary_ContainsReadableAuditLink()
        {
            var action = new AiRevitAction
            {
                ActionId = "action_0001",
                Action = "create_wall",
                SourceIds = new List<string> { "segment_1", "segment_2" },
                Confidence = 0.951,
                Parameters = new AiRevitParameters
                {
                    CandidateId = "candidate_1",
                    Provenance = "inferred",
                    HostKey = "wall:west"
                }
            };

            string summary = RevitSourceMetadataService.BuildCommentsSummary(
                action,
                "1234567890abcdef");

            Assert.Contains("action_0001/create_wall", summary);
            Assert.Contains("candidate_1", summary);
            Assert.Contains("segment_1,segment_2", summary);
            Assert.Contains("0.951", summary);
            Assert.Contains("provenance=inferred", summary);
            Assert.Contains("host=wall:west", summary);
            Assert.Contains("1234567890ab", summary);
        }

        [Fact]
        public void CanWriteCommentsParameter_ReturnsFalseForMissingParameter()
        {
            Assert.False(RevitSourceMetadataService.CanWriteCommentsParameter(
                parameterExists: false,
                isReadOnly: false));
        }

        [Fact]
        public void CanWriteCommentsParameter_ReturnsFalseForReadOnlyParameter()
        {
            Assert.False(RevitSourceMetadataService.CanWriteCommentsParameter(
                parameterExists: true,
                isReadOnly: true));
        }

        [Fact]
        public void CanWriteCommentsParameter_ReturnsTrueForWritableParameter()
        {
            Assert.True(RevitSourceMetadataService.CanWriteCommentsParameter(
                parameterExists: true,
                isReadOnly: false));
        }

        [Fact]
        public void FormatConfidence_UsesInvariantDecimalText()
        {
            Assert.Equal(
                "0.95125",
                RevitSourceMetadataService.FormatConfidence(0.95125));
        }

        [Fact]
        public void BuildDimensionAudit_ContainsOriginalRoundedAndActualValues()
        {
            AiRevitAction action = RoomShellPlanFixture.Column();
            action.Parameters.FamilyMatch.EstimatedDimensionsM =
                new List<double> { 0.28, 0.29 };
            action.Parameters.FamilyMatch.ActualDimensionsM =
                new List<double> { 0.30, 0.30 };

            string audit =
                RevitSourceMetadataService.BuildDimensionAudit(action);

            Assert.Contains("estimated=0.28,0.29", audit);
            Assert.Contains("rounded=0.3,0.3", audit);
            Assert.Contains("actual=0.3,0.3", audit);
            Assert.Contains("ScanToBIM_Column_300x300mm", audit);
        }
    }
}

