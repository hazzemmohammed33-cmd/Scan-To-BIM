using PointCloudEngine.Pipeline;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class PipelineConfigTests
{
    [Fact]
    public void RandLaInferenceConfig_Uses007FusionDefaults()
    {
        var config = new RandLaInferenceConfig();

        Assert.Equal(0.50f, config.MinimumCoverageRatio);
        Assert.Equal(0.60f, config.MinimumWinningVoteRatio);
        Assert.Equal(0.70f, config.MinimumMeanConfidence);
        Assert.Equal(180, config.RequestTimeoutSeconds);
    }

    [Fact]
    public void FromArgs_LoadsRuntimeThresholdDefaults()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              randla_min_coverage_ratio: 0.50
              randla_min_winning_vote_ratio: 0.60
              randla_min_mean_confidence: 0.70
            """);

        PipelineConfig config = PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath);

        Assert.Equal(0.50f, config.RandLa.MinimumCoverageRatio);
        Assert.Equal(0.60f, config.RandLa.MinimumWinningVoteRatio);
        Assert.Equal(0.70f, config.RandLa.MinimumMeanConfidence);
    }

    [Fact]
    public void FromArgs_CliRandLaThresholdsOverrideRuntimeConfig()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              randla_min_coverage_ratio: 0.10
              randla_min_winning_vote_ratio: 0.20
              randla_min_mean_confidence: 0.30
            """);

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--randla-min-coverage", "0.40", "--randla-min-vote", "0.55", "--randla-min-confidence", "0.80" },
            workspace.RoomPath);

        Assert.Equal(0.40f, config.RandLa.MinimumCoverageRatio);
        Assert.Equal(0.55f, config.RandLa.MinimumWinningVoteRatio);
        Assert.Equal(0.80f, config.RandLa.MinimumMeanConfidence);
    }

    [Fact]
    public void FromArgs_TierAThresholdDoesNotOverrideRandLaMeanConfidence()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              tier_a_confidence_threshold: 0.35
              randla_min_mean_confidence: 0.70
            """);

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--tier-a-threshold", "0.25" },
            workspace.RoomPath);

        Assert.Equal(0.25f, config.TierAConfidenceThreshold);
        Assert.Equal(0.70f, config.RandLa.MinimumMeanConfidence);
    }

    [Theory]
    [InlineData("--randla-min-coverage", "NaN")]
    [InlineData("--randla-min-vote", "Infinity")]
    [InlineData("--randla-min-confidence", "-Infinity")]
    [InlineData("--randla-min-confidence", "1.01")]
    public void FromArgs_RejectsInvalidRandLaThresholds(string option, string value)
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => PipelineConfig.FromArgs(new[] { option, value }, workspace.RoomPath));

        Assert.Contains("range [0, 1]", ex.Message);
    }

    private sealed class TestWorkspace : IDisposable
    {
        private readonly string _previousDirectory;

        private TestWorkspace(string path)
        {
            Path = path;
            _previousDirectory = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(path);
        }

        public string Path { get; }
        public string RoomPath => System.IO.Path.Combine(Path, "room.xyz");

        public static TestWorkspace WithRuntimeConfig(string yaml)
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "pointcloud-pipeline-tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(System.IO.Path.Combine(path, "config"));
            File.WriteAllText(System.IO.Path.Combine(path, "config", "pipeline_runtime.yaml"), yaml);
            File.WriteAllText(System.IO.Path.Combine(path, "room.xyz"), string.Empty);
            return new TestWorkspace(path);
        }

        public void Dispose()
        {
            Directory.SetCurrentDirectory(_previousDirectory);
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
