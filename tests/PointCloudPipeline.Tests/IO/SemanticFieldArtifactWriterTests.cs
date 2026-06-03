using PointCloudEngine.Classification;
using PointCloudEngine.IO;
using Xunit;

namespace PointCloudPipeline.Tests.IO;

public sealed class SemanticFieldArtifactWriterTests
{
    [Fact]
    public void CandidatePalette_AssignsDistinctColorsToBeamAndColumn()
    {
        (int beamR, int beamG, int beamB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Beam);
        (int columnR, int columnG, int columnB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Column);
        (int unknownR, int unknownG, int unknownB) = SemanticFieldArtifactWriter.ColorFor(SegmentLabel.Unknown);

        Assert.NotEqual((unknownR, unknownG, unknownB), (beamR, beamG, beamB));
        Assert.NotEqual((unknownR, unknownG, unknownB), (columnR, columnG, columnB));
        Assert.NotEqual((beamR, beamG, beamB), (columnR, columnG, columnB));
    }

    [Theory]
    [InlineData(SegmentLabel.Wall, SegmentLabel.FinishSurface)]
    [InlineData(SegmentLabel.FinishSurface, SegmentLabel.FinishSurfaceCandidate)]
    [InlineData(SegmentLabel.Floor, SegmentLabel.FloorCandidate)]
    [InlineData(SegmentLabel.Ceiling, SegmentLabel.CeilingCandidate)]
    public void CandidatePalette_UsesSameColorForSemanticVisualGroups(
        SegmentLabel authoritative,
        SegmentLabel candidate)
    {
        Assert.Equal(
            SemanticFieldArtifactWriter.ColorFor(authoritative),
            SemanticFieldArtifactWriter.ColorFor(candidate));
    }
}
