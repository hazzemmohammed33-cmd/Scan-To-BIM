using PointCloudEngine.Pipeline;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

[Collection("RuntimeConfig working directory")]
public sealed class PipelineConfigTests
{
    [Fact]
    public void RandLaInferenceConfig_Uses007FusionDefaults()
    {
        var config = new RandLaInferenceConfig();

        Assert.Equal(0.50f, config.MinimumCoverageRatio);
        Assert.Equal(0.65f, config.MinimumWinningVoteRatio);
        Assert.Equal(0.60f, config.MinimumMeanConfidence);
        Assert.Equal(180, config.RequestTimeoutSeconds);
    }

    [Fact]
    public void SidecarConfig_Uses008FullCoverageMultiblockDefaults()
    {
        var config = new SidecarConfig();

        Assert.Equal("balanced", config.RandLaMultiblockProfile);
        Assert.Equal(1.0f, config.RandLaMultiblockCoverageTarget);
        Assert.Equal(64, config.RandLaMultiblockMaxBlocks);
        Assert.Equal(0.75f, config.RandLaMultiblockCenterVoxelSize);
        Assert.Equal(1, config.RandLaMultiblockMinNewPoints);
    }

    [Fact]
    public void FromArgs_LoadsRuntimeThresholdDefaults()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              randla_min_coverage_ratio: 0.50
              randla_min_winning_vote_ratio: 0.55
              randla_min_mean_confidence: 0.60
            """);

        PipelineConfig config = PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath);

        Assert.Equal(0.50f, config.RandLa.MinimumCoverageRatio);
        Assert.Equal(0.55f, config.RandLa.MinimumWinningVoteRatio);
        Assert.Equal(0.60f, config.RandLa.MinimumMeanConfidence);
    }

    [Fact]
    public void FromArgs_LoadsRuntimeMultiblockDefaults()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            sidecar:
              randla_multiblock_profile: deep
              randla_multiblock_coverage_target: 1.0
              randla_multiblock_max_blocks: 80
              randla_multiblock_center_voxel_size: 0.5
              randla_multiblock_min_new_points: 2
            """);

        PipelineConfig config = PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath);

        Assert.Equal("deep", config.Sidecar.RandLaMultiblockProfile);
        Assert.Equal(1.0f, config.Sidecar.RandLaMultiblockCoverageTarget);
        Assert.Equal(80, config.Sidecar.RandLaMultiblockMaxBlocks);
        Assert.Equal(0.5f, config.Sidecar.RandLaMultiblockCenterVoxelSize);
        Assert.Equal(2, config.Sidecar.RandLaMultiblockMinNewPoints);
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
    public void FromArgs_ParsesSegmentOrientationBoundaryOptions()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[]
            {
                "--segment-orientation-boundary",
                "false",
                "--segment-horizontal-normal-z-min",
                "0.75",
                "--segment-vertical-normal-z-max",
                "0.35"
            },
            workspace.RoomPath);

        Assert.False(config.RegionGrowing.EnableOrientationBoundary);
        Assert.Equal(0.75f, config.RegionGrowing.OrientationHorizontalNormalZMin);
        Assert.Equal(0.35f, config.RegionGrowing.OrientationVerticalNormalZMax);
    }

    [Fact]
    public void FromArgs_ParsesSegmentPlaneBoundaryOptions()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[]
            {
                "--segment-plane-boundary",
                "false",
                "--segment-plane-offset-threshold",
                "0.08"
            },
            workspace.RoomPath);

        Assert.False(config.RegionGrowing.EnablePlaneBoundary);
        Assert.Equal(0.08f, config.RegionGrowing.PlaneOffsetThreshold);
    }

    [Fact]
    public void FromArgs_UsesSegmentPlaneBoundaryDefaults()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath);

        Assert.True(config.RegionGrowing.EnablePlaneBoundary);
        Assert.Equal(0.03f, config.RegionGrowing.PlaneOffsetThreshold);
    }

    [Fact]
    public void FromArgs_UsesTunedIntegratedSegmentationDefaults()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath);

        Assert.Equal(14, config.NormalEstimation.KNeighbors);
        Assert.Equal(18, config.RegionGrowing.KNeighbors);
        Assert.Equal(2.0f, config.RegionGrowing.AngleThresholdDegrees);
        Assert.Equal(30, config.RegionGrowing.MinClusterSize);
        Assert.Equal(0.03f, config.RegionGrowing.CurvatureThreshold);
        Assert.Equal(0.03f, config.RegionGrowing.PlaneOffsetThreshold);
    }

    [Fact]
    public void FromArgs_ParsesProjectContextPath()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--project-context", "config/custom_project_context.json" },
            workspace.RoomPath);

        Assert.Equal("config/custom_project_context.json", config.BimExport.ProjectContextPath);
    }

    [Theory]
    [InlineData("integration", ClassificationMode.Integration)]
    [InlineData("geo", ClassificationMode.Geometry)]
    [InlineData("geometrical", ClassificationMode.Geometry)]
    [InlineData("model", ClassificationMode.Model)]
    [InlineData("randla", ClassificationMode.Model)]
    public void FromArgs_ClassificationModeEnablesClassificationAndParsesAliases(
        string mode,
        ClassificationMode expected)
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--classification-mode", mode },
            workspace.RoomPath);

        Assert.True(config.FeatureExtraction.RunSegmentClassification);
        Assert.Equal(expected, config.FeatureExtraction.ClassificationMode);
    }

    [Fact]
    public void ShouldAttemptRandLa_IsFalseForGeometryMode()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--classification-mode", "geometry" },
            workspace.RoomPath);

        Assert.False(config.ShouldAttemptRandLa);
    }

    [Fact]
    public void ShouldAttemptRandLa_IsTrueForModelMode()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--classification-mode", "model" },
            workspace.RoomPath);

        Assert.True(config.ShouldAttemptRandLa);
    }

    [Fact]
    public void FromArgs_TierAThresholdDoesNotOverrideRandLaMeanConfidence()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              tier_a_confidence_threshold: 0.35
              randla_min_mean_confidence: 0.60
            """);

        PipelineConfig config = PipelineConfig.FromArgs(
            new[] { "--tier-a-threshold", "0.25" },
            workspace.RoomPath);

        Assert.Equal(0.25f, config.TierAConfidenceThreshold);
        Assert.Equal(0.60f, config.RandLa.MinimumMeanConfidence);
    }

    [Theory]
    [InlineData("--randla-min-coverage", "NaN")]
    [InlineData("--randla-min-vote", "Infinity")]
    [InlineData("--randla-min-confidence", "-Infinity")]
    [InlineData("--randla-min-confidence", "1.01")]
    [InlineData("--segment-horizontal-normal-z-min", "1.01")]
    [InlineData("--segment-vertical-normal-z-max", "-0.01")]
    public void FromArgs_RejectsInvalidRandLaThresholds(string option, string value)
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => PipelineConfig.FromArgs(new[] { option, value }, workspace.RoomPath));

        Assert.Contains("range [0, 1]", ex.Message);
    }

    [Fact]
    public void FromArgs_RejectsInvalidSegmentPlaneOffsetThreshold()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => PipelineConfig.FromArgs(new[] { "--segment-plane-offset-threshold", "0" }, workspace.RoomPath));

        Assert.Contains("must be greater than 0", ex.Message);
    }

    [Fact]
    public void FromArgs_RejectsInvalidSegmentOrientationBoundaryOrder()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("classification: {}\n");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => PipelineConfig.FromArgs(
                new[] { "--segment-horizontal-normal-z-min", "0.40", "--segment-vertical-normal-z-max", "0.45" },
                workspace.RoomPath));

        Assert.Contains("must be greater than", ex.Message);
    }

    [Fact]
    public void FromArgs_RejectsInvalidMultiblockCoverageTarget()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            sidecar:
              randla_multiblock_coverage_target: 0
            """);

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => PipelineConfig.FromArgs(Array.Empty<string>(), workspace.RoomPath));

        Assert.Contains("sidecar.randla_multiblock_coverage_target", ex.Message);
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
