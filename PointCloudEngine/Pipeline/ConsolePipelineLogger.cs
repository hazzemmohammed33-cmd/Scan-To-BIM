using System;

namespace PointCloudEngine.Pipeline
{
    public sealed class ConsolePipelineLogger : IPipelineLogger
    {
        public void Info(string message)
        {
            Console.WriteLine(message);
        }
    }
}
