using System.Text.Json;
using PointCloudEngine.Pipeline;
using PointCloudPipeline.Api.Jobs;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class PipelineProgressTests
{
    [Fact]
    public async Task ExecuteAsync_ReportsStageStartAndCompletionInOrder()
    {
        var stages = new IPipelineStage[]
        {
            new RecordingStage("Read"),
            new RecordingStage("Classify"),
            new RecordingStage("Export")
        };
        var executor = new PipelineExecutor(stages);
        var context = new PipelineContext(CreateConfig(), new NullLogger());
        var updates = new List<PipelineStageProgress>();

        await executor.ExecuteAsync(context, update =>
        {
            updates.Add(update);
            return Task.CompletedTask;
        });

        Assert.Collection(
            updates,
            update => Assert.Equal((0, 3, "Read"), ToTuple(update)),
            update => Assert.Equal((1, 3, "Classify"), ToTuple(update)),
            update => Assert.Equal((2, 3, "Export"), ToTuple(update)),
            update => Assert.Equal((3, 3, "Export"), ToTuple(update)));
    }

    [Fact]
    public void ToStatusResponse_IncludesBackendOwnedProgress()
    {
        var job = JobRecord.CreateQueued(
            "job-1",
            "test",
            "input.xyz",
            "output",
            CreateConfig());
        job.Status = JobStatus.Running;
        job.Stage = JobStage.Pipeline;
        job.ProgressPercent = 64;
        job.ProgressStage = "Segment classification";
        job.RandLaStatus = "failed";
        job.RandLaDetail = "worker returned 409 Conflict";

        string json = JsonSerializer.Serialize(job.ToStatusResponse());

        Assert.Contains("\"progressPercent\":64", json);
        Assert.Contains("\"progressStage\":\"Segment classification\"", json);
        Assert.Contains("\"randLaStatus\":\"failed\"", json);
        Assert.Contains("\"randLaDetail\":\"worker returned 409 Conflict\"", json);
    }

    private static (int Completed, int Total, string Name) ToTuple(PipelineStageProgress progress)
    {
        return (progress.CompletedStages, progress.TotalStages, progress.StageName);
    }

    private static PipelineConfig CreateConfig()
    {
        return new PipelineConfig { InputFilePath = "input.xyz" };
    }

    private sealed class RecordingStage(string name) : IPipelineStage
    {
        public string Name { get; } = name;

        public void Execute(PipelineContext context)
        {
        }
    }

    private sealed class NullLogger : IPipelineLogger
    {
        public void Info(string message)
        {
        }
    }
}
