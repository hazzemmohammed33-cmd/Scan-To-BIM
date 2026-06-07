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
                    CandidateId = "candidate_1"
                }
            };

            string summary = RevitSourceMetadataService.BuildCommentsSummary(
                action,
                "1234567890abcdef");

            Assert.Contains("action_0001/create_wall", summary);
            Assert.Contains("candidate_1", summary);
            Assert.Contains("segment_1,segment_2", summary);
            Assert.Contains("0.951", summary);
            Assert.Contains("1234567890ab", summary);
        }

        [Fact]
        public void ValidateCommentsParameter_RejectsMissingParameter()
        {
            RevitMetadataException error = Assert.Throws<RevitMetadataException>(
                () => RevitSourceMetadataService.ValidateCommentsParameter(
                    parameterExists: false,
                    isReadOnly: false));

            Assert.Equal("comments_missing", error.Code);
        }

        [Fact]
        public void ValidateCommentsParameter_RejectsReadOnlyParameter()
        {
            RevitMetadataException error = Assert.Throws<RevitMetadataException>(
                () => RevitSourceMetadataService.ValidateCommentsParameter(
                    parameterExists: true,
                    isReadOnly: true));

            Assert.Equal("comments_read_only", error.Code);
        }

        [Fact]
        public void ValidateCommentsParameter_AcceptsWritableParameter()
        {
            RevitSourceMetadataService.ValidateCommentsParameter(
                parameterExists: true,
                isReadOnly: false);
        }

        [Fact]
        public void FormatConfidence_UsesInvariantDecimalText()
        {
            Assert.Equal(
                "0.95125",
                RevitSourceMetadataService.FormatConfidence(0.95125));
        }
    }
}

