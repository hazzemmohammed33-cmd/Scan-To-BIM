using System.Threading.Channels;

namespace PointCloudPipeline.Api.Jobs
{
    public interface IJobQueue
    {
        ValueTask EnqueueAsync(string jobId, CancellationToken cancellationToken);
        ValueTask<string> DequeueAsync(CancellationToken cancellationToken);
    }

    public sealed class InMemoryJobQueue : IJobQueue
    {
        private readonly Channel<string> _channel = Channel.CreateUnbounded<string>();

        public ValueTask EnqueueAsync(string jobId, CancellationToken cancellationToken)
        {
            return _channel.Writer.WriteAsync(jobId, cancellationToken);
        }

        public ValueTask<string> DequeueAsync(CancellationToken cancellationToken)
        {
            return _channel.Reader.ReadAsync(cancellationToken);
        }
    }
}
