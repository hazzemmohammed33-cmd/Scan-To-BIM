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
                IPipelineStage stage = _stages[i];
                int inputPoints = context.GetCurrentPointCount();
                long memoryBeforeBytes = GC.GetTotalMemory(forceFullCollection: false);
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();

                context.Logger.Info($"[Stage {i + 1}] {stage.Name}");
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
    }
}
