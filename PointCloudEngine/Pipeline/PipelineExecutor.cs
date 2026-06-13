using System;
using System.Collections.Generic;

namespace PointCloudEngine.Pipeline
{
    public sealed class PipelineExecutor
    {
        private readonly IReadOnlyList<IPipelineStage> _stages;

        public PipelineExecutor(IReadOnlyList<IPipelineStage> stages)
        {
            _stages = stages ?? throw new ArgumentNullException(nameof(stages));
        }

        public void Execute(PipelineContext context)
        {
            for (int i = 0; i < _stages.Count; i++)
            {
                ExecuteStage(context, _stages[i], i);
            }
        }

        public async Task ExecuteAsync(
            PipelineContext context,
            Func<PipelineStageProgress, Task> onStageCompleted)
        {
            ArgumentNullException.ThrowIfNull(onStageCompleted);

            for (int i = 0; i < _stages.Count; i++)
            {
                IPipelineStage stage = _stages[i];
                if (i == 0)
                {
                    await onStageCompleted(new PipelineStageProgress(
                        0,
                        _stages.Count,
                        stage.Name));
                }
                ExecuteStage(context, stage, i);
                await onStageCompleted(new PipelineStageProgress(
                    i + 1,
                    _stages.Count,
                    i + 1 < _stages.Count ? _stages[i + 1].Name : stage.Name));
            }
        }

        private void ExecuteStage(PipelineContext context, IPipelineStage stage, int stageIndex)
        {
            int inputPoints = context.GetCurrentPointCount();
            long memoryBeforeBytes = GC.GetTotalMemory(forceFullCollection: false);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            context.Logger.Info($"[Stage {stageIndex + 1}] {stage.Name}");
            stage.Execute(context);
            stopwatch.Stop();

            int outputPoints = context.GetCurrentPointCount();
            long memoryAfterBytes = GC.GetTotalMemory(forceFullCollection: false);
            long memoryDeltaBytes = memoryAfterBytes - memoryBeforeBytes;

            context.StageMetrics.Add(new PipelineContext.StageExecutionMetric
            {
                StageName = stage.Name,
                DurationMs = stopwatch.ElapsedMilliseconds,
                InputPoints = inputPoints,
                OutputPoints = outputPoints,
                MemoryBeforeBytes = memoryBeforeBytes,
                MemoryAfterBytes = memoryAfterBytes
            });

            context.Logger.Info($"  Stage metrics: duration={stopwatch.ElapsedMilliseconds} ms, points {inputPoints:N0}->{outputPoints:N0}, memory delta={memoryDeltaBytes / 1024.0 / 1024.0:F2} MB");
            context.Logger.Info(string.Empty);
        }
    }

    public sealed record PipelineStageProgress(
        int CompletedStages,
        int TotalStages,
        string StageName);
}
