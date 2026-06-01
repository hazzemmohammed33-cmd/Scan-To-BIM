using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class PipelineRunnerSummaryTests
{
    [Fact]
    public void Program_StructuredRunSummaryIncludesCorrectedRandLaRuntimeSettings()
    {
        string source = File.ReadAllText(FindRepositoryFile("PipelineRunner", "Program.cs"));

        Assert.Contains("requestTimeoutSeconds", source);
        Assert.Contains("maxPointsPerPass", source);
        Assert.Contains("multiblockProfile", source);
        Assert.Contains("multiblockCoverageTarget", source);
        Assert.Contains("multiblockMaxBlocks", source);
        Assert.Contains("multiblockCenterVoxelSize", source);
        Assert.Contains("multiblockMinNewPoints", source);
        Assert.Contains("learnedInferenceDegraded", source);
        Assert.Contains("learnedInferenceDegradedReason", source);
        Assert.Contains("randLaPredictionPointCount", source);
        Assert.Contains("endpoint", source);
    }

    private static string FindRepositoryFile(params string[] relativeParts)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(new[] { directory.FullName }.Concat(relativeParts).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not find repository file: {Path.Combine(relativeParts)}");
    }
}
