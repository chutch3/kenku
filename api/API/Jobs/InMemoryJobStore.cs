using API.Schema.JobsContext;

namespace API.Jobs;

/// <summary>
/// In-memory <see cref="IJobStore"/> for the dispatcher test harness. Uses the shared
/// <see cref="JobReadySelection"/> so it claims identically to the EF-backed store (DF1–DF7).
/// </summary>
public class InMemoryJobStore : IJobStore
{
    private readonly object _lock = new();
    private readonly List<Job> _jobs = new();

    public Task<Job> EnqueueAsync(Job job, CancellationToken ct = default, bool retryIfNeedsAttention = false)
    {
        lock (_lock)
        {
            if (job.DedupKey is { } dedup &&
                _jobs.FirstOrDefault(j => j.DedupKey == dedup && JobReadySelection.IsActive(j.Status)) is { } existing)
            {
                if (retryIfNeedsAttention && existing.Status == JobStatus.NeedsAttention)
                    existing.Retry(job.ScheduledFor);
                return Task.FromResult(existing);
            }

            _jobs.Add(job);
        }
        return Task.FromResult(job);
    }

    public Task<Job?> ClaimNextReadyAsync(DateTime now, TimeSpan leaseDuration, int globalCap, int perResourceCap,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (JobReadySelection.PickClaimable(_jobs, now, globalCap, perResourceCap) is not { } job)
                return Task.FromResult<Job?>(null);

            JobReadySelection.MarkClaimed(job, now, leaseDuration);
            return Task.FromResult<Job?>(job);
        }
    }

    public Task UpdateAsync(Job job, CancellationToken ct = default) => Task.CompletedTask;

    public Task<Job?> GetAsync(string key, CancellationToken ct = default)
    {
        lock (_lock)
            return Task.FromResult(_jobs.FirstOrDefault(j => j.Key == key));
    }

    public Task<IReadOnlyList<Job>> GetAllAsync(CancellationToken ct = default)
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<Job>>(_jobs.ToList());
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        lock (_lock)
            _jobs.RemoveAll(j => j.Key == key);
        return Task.CompletedTask;
    }

    public Task<int> PruneFinishedAsync(DateTime finishedBefore, CancellationToken ct = default)
    {
        lock (_lock)
            return Task.FromResult(_jobs.RemoveAll(j => (j.Status == JobStatus.Succeeded || j.Status == JobStatus.Cancelled)
                                                        && j.FinishedAt != null && j.FinishedAt < finishedBefore));
    }
}
