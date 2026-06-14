using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class AreaRunnerCommandTests
{
    [Fact]
    public void RunAreaIntegrationScript_EmitsCorrectedPasteableRandLaCommandSettings()
    {
        string source = File.ReadAllText(FindRepositoryFile("execution", "run_area_integration.ps1"));

        Assert.Contains("[double]$VoxelSize = 0.02", source);
        Assert.Contains("[int]$NormalK = 14", source);
        Assert.Contains("[int]$SegmentK = 18", source);
        Assert.Contains("[double]$SegmentAngle = 2.0", source);
        Assert.Contains("[int]$SegmentMinSize = 30", source);
        Assert.Contains("[double]$CurvatureThreshold = 0.03", source);
        Assert.Contains("[double]$RandLaMinVote = 0.65", source);
        Assert.Contains("[string]$RandLaEndpoint = \"http://127.0.0.1:8000/predict_randla\"", source);
        Assert.Contains("[int]$RandLaRequestTimeoutSeconds = 180", source);
        Assert.Contains("--input-format", source);
        Assert.Contains("--run-segment-classification", source);
        Assert.Contains("--scan-quality-thresholds", source);
        Assert.Contains("--randla-endpoint", source);
        Assert.Contains("--randla-request-timeout", source);
        Assert.Contains("--randla-max-points-per-pass", source);
        Assert.Contains("--randla-min-vote", source);
        Assert.Contains("--normal-k", source);
        Assert.Contains("--segment-k", source);
        Assert.Contains("--segment-angle", source);
        Assert.Contains("--segment-min-size", source);
        Assert.Contains("--curvature-threshold", source);
        Assert.Contains("--segment-plane-boundary", source);
        Assert.Contains("--segment-plane-offset-threshold", source);
    }

    [Fact]
    public void RunClassificationModesScript_ExposesSegmentPlaneBoundaryOptions()
    {
        string source = File.ReadAllText(FindRepositoryFile("execution", "run_classification_modes.ps1"));

        Assert.Contains("[string]$ExportMode = \"revit\"", source);
        Assert.Contains("--export-mode", source);
        Assert.Contains("Export mode:", source);
        Assert.Contains("[int]$NormalK = 14", source);
        Assert.Contains("[int]$SegmentK = 18", source);
        Assert.Contains("[double]$SegmentAngle = 2.0", source);
        Assert.Contains("[int]$SegmentMinSize = 30", source);
        Assert.Contains("[double]$CurvatureThreshold = 0.03", source);
        Assert.Contains("[bool]$SegmentPlaneBoundary = $true", source);
        Assert.Contains("[double]$SegmentPlaneOffsetThreshold = 0.03", source);
        Assert.Contains("[int]$RandLaRequestTimeoutSeconds = 180", source);
        Assert.Contains("[int]$RandLaMaxPointsPerPass = 120000", source);
        Assert.Contains("[double]$RandLaMinCoverage = 0.50", source);
        Assert.Contains("[double]$RandLaMinVote = 0.65", source);
        Assert.Contains("[double]$RandLaMinConfidence = 0.60", source);
        Assert.Contains("[string]$CheckpointArea = \"\"", source);
        Assert.Contains("--normal-k", source);
        Assert.Contains("--segment-k", source);
        Assert.Contains("--segment-angle", source);
        Assert.Contains("--segment-min-size", source);
        Assert.Contains("--curvature-threshold", source);
        Assert.Contains("--segment-plane-boundary", source);
        Assert.Contains("--segment-plane-offset-threshold", source);
        Assert.Contains("--randla-request-timeout", source);
        Assert.Contains("--randla-checkpoint-area", source);
        Assert.Contains("Get-CheckpointArea", source);
        Assert.Contains("--randla-max-points-per-pass", source);
        Assert.Contains("--randla-min-coverage", source);
        Assert.Contains("--randla-min-vote", source);
        Assert.Contains("--randla-min-confidence", source);
        Assert.Contains("learned inference unavailable:", source);
        Assert.Contains("Write-ExistingWorkerDiagnostics", source);
        Assert.Contains("older than 12 hours", source);
        Assert.Contains("if ($Mode -eq \"geometry\")", source);
        Assert.Contains("Segment plane offset threshold:", source);

        string classifierSource = File.ReadAllText(
            FindRepositoryFile("PointCloudEngine", "Classification", "RandLaSceneClassifier.cs"));
        Assert.Contains("Timeout = System.Threading.Timeout.InfiniteTimeSpan", classifierSource);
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
