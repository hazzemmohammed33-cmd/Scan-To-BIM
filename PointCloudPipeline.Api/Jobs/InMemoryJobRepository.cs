using System.Collections.Concurrent;

namespace PointCloudPipeline.Api.Jobs
{
    public interface IJobRepository
    {
        Task CreateAsync(JobRecord job, CancellationToken cancellationToken);
        Task<JobRecord?> GetAsync(string id, CancellationToken cancellationToken);
        Task UpdateAsync(JobRecord job, CancellationToken cancellationToken);
    }

    public sealed class InMemoryJobRepository : IJobRepository
    {
        private readonly ConcurrentDictionary<string, JobRecord> _jobs = new(StringComparer.OrdinalIgnoreCase);

        public Task CreateAsync(JobRecord job, CancellationToken cancellationToken)
        {
            if (!_jobs.TryAdd(job.Id, job))
            {
                throw new InvalidOperationException($"Job id already exists: {job.Id}");
            }

            return Task.CompletedTask;
        }

        public Task<JobRecord?> GetAsync(string id, CancellationToken cancellationToken)
        {
            _jobs.TryGetValue(id, out JobRecord? job);
            return Task.FromResult(job);
        }

        public Task UpdateAsync(JobRecord job, CancellationToken cancellationToken)
        {
            _jobs[job.Id] = job;
            return Task.CompletedTask;
        }
    }
}
