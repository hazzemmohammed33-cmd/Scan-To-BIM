using PointCloudEngine.Pipeline;
using PointCloudPipeline.Api.Jobs;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

[Collection("RuntimeConfig working directory")]
public sealed class ApiCreateJobRequestTests
{
    [Fact]
    public void ToProcessingDirectives_PreservesPreferredPlanningModel()
    {
        var request = new CreateJobRequest
        {
            UserDirectiveOriginalInstruction = "Process the entire scene",
            UserDirectiveIsFullScene = true,
            UserDirectivePreferredPlanningModel = "qwen3:1.7b"
        };

        var directives = request.ToProcessingDirectives();

        Assert.Equal("qwen3:1.7b", directives.PreferredPlanningModel);
    }

    [Fact]
    public void ToPipelineConfig_UsesTunedApiDefaultsForStudioIntegratedUploads()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              randla_endpoint: http://127.0.0.1:8002/predict_randla
              randla_min_coverage_ratio: 0.40
              randla_min_winning_vote_ratio: 0.55
              randla_min_mean_confidence: 0.80
            """);

        var request = new CreateJobRequest
        {
            RunSegmentClassification = true,
            WriteFeatureCsv = true,
            ClassificationMode = "integration"
        };

        PipelineConfig config = request.ToPipelineConfig(workspace.RoomPath, workspace.OutputPath);

        Assert.True(config.FeatureExtraction.RunSegmentClassification);
        Assert.Equal(ClassificationMode.Integration, config.FeatureExtraction.ClassificationMode);
        Assert.True(config.ShouldAttemptRandLa);
        Assert.Equal(14, config.NormalEstimation.KNeighbors);
        Assert.Equal(18, config.RegionGrowing.KNeighbors);
        Assert.Equal(2.0f, config.RegionGrowing.AngleThresholdDegrees);
        Assert.Equal(30, config.RegionGrowing.MinClusterSize);
        Assert.Equal(0.03f, config.RegionGrowing.CurvatureThreshold);
        Assert.Equal(0.03f, config.RegionGrowing.PlaneOffsetThreshold);
        Assert.Equal(new Uri("http://127.0.0.1:8002/predict_randla"), config.RandLaEndpoint);
        Assert.Equal(0.40f, config.RandLa.MinimumCoverageRatio);
        Assert.Equal(0.65f, config.RandLa.MinimumWinningVoteRatio);
        Assert.Equal(0.80f, config.RandLa.MinimumMeanConfidence);
        Assert.True(config.OutputArtifacts.WriteFeatureCsv);
    }

    [Fact]
    public void ToPipelineConfig_AppliesStudioIntegratedModeOverrides()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig("""
            classification:
              randla_endpoint: http://localhost:8000/predict_randla
              randla_min_coverage_ratio: 0.50
              randla_min_winning_vote_ratio: 0.55
              randla_min_mean_confidence: 0.60
            """);

        var request = new CreateJobRequest
        {
            InputFormat = "txt",
            RunSegmentClassification = true,
            WriteFeatureCsv = true,
            ClassificationMode = "integration",
            ExportMode = "revit",
            ProjectContextPath = "config/project_context.json",
            NormalK = 16,
            SegmentK = 22,
            SegmentAngleDegrees = 3.0f,
            SegmentMinSize = 40,
            CurvatureThreshold = 0.04f,
            SegmentPlaneBoundary = true,
            SegmentPlaneOffsetThreshold = 0.04f,
            ScanQualityThresholdsPath = @".\config\scan_quality_thresholds_evaluation.yaml",
            RandLaEndpoint = "http://127.0.0.1:8002/predict_randla",
            RandLaMinCoverage = 0.45f,
            RandLaMinVote = 0.60f,
            RandLaMinConfidence = 0.82f
        };

        PipelineConfig config = request.ToPipelineConfig(workspace.RoomPath, workspace.OutputPath);

        Assert.Equal(ClassificationMode.Integration, config.FeatureExtraction.ClassificationMode);
        Assert.Equal(PointCloudInputFormat.Txt, config.InputFormat);
        Assert.Equal(ExportMode.Revit, config.ExportMode);
        Assert.Equal("config/project_context.json", config.BimExport.ProjectContextPath);
        Assert.Equal(16, config.NormalEstimation.KNeighbors);
        Assert.Equal(22, config.RegionGrowing.KNeighbors);
        Assert.Equal(3.0f, config.RegionGrowing.AngleThresholdDegrees);
        Assert.Equal(40, config.RegionGrowing.MinClusterSize);
        Assert.Equal(0.04f, config.RegionGrowing.CurvatureThreshold);
        Assert.True(config.RegionGrowing.EnablePlaneBoundary);
        Assert.Equal(0.04f, config.RegionGrowing.PlaneOffsetThreshold);
        Assert.Equal(@".\config\scan_quality_thresholds_evaluation.yaml", config.Preflight.ScanQualityThresholdsPath);
        Assert.Equal(new Uri("http://127.0.0.1:8002/predict_randla"), config.RandLaEndpoint);
        Assert.Equal(0.45f, config.RandLa.MinimumCoverageRatio);
        Assert.Equal(0.60f, config.RandLa.MinimumWinningVoteRatio);
        Assert.Equal(0.82f, config.RandLa.MinimumMeanConfidence);
    }

    [Fact]
    public void ToPipelineConfig_UsesConfiguredPythonExecutableForPreflight()
    {
        using var workspace = TestWorkspace.WithRuntimeConfig(string.Empty);
        string pythonExecutable = System.IO.Path.Combine(
            workspace.Path,
            ".venv",
            "Scripts",
            "python.exe");
        var request = new CreateJobRequest();

        PipelineConfig config = request.ToPipelineConfig(
            workspace.RoomPath,
            workspace.OutputPath,
            pythonExecutable);

        Assert.Equal(pythonExecutable, config.Preflight.PythonExecutable);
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

        public string OutputPath => System.IO.Path.Combine(Path, "output");

        public static TestWorkspace WithRuntimeConfig(string yaml)
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "pointcloud-pipeline-api-tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(System.IO.Path.Combine(path, "config"));
            File.WriteAllText(System.IO.Path.Combine(path, "config", "pipeline_runtime.yaml"), yaml);
            File.WriteAllText(System.IO.Path.Combine(path, "room.xyz"), "0 0 0 0 0 0");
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
