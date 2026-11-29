using API.Schema.JobsContext;

namespace API.JobRuntime.Interfaces;

/// <summary>What an enqueue does when its dedup key matches a parked (NeedsAttention) job.</summary>
public enum OnParked
{
    /// <summary>Leave it parked for the user to retry or dismiss.</summary>
    Keep,
    /// <summary>Retry it as a fresh run, due when the new job would have been.</summary>
    Retry
}

/// <summary>
/// Persistence seam for the job queue. An in-memory implementation backs the dispatcher's unit tests
/// (DF1–DF7) under a fake clock; an EF-backed implementation backs production.
/// </summary>
public interface IJobStore
{
    /// <summary>
    /// Enqueues a job, coalescing on <see cref="Job.DedupKey"/>: if an active (Queued/Running/NeedsAttention)
    /// job already has the same dedup key, that existing job is returned instead of adding a duplicate (DF5).
    /// <paramref name="onParked"/> decides whether a parked (NeedsAttention) match is left for the user or retried.
    /// </summary>
    Task<Job> EnqueueAsync(Job job, CancellationToken ct = default, OnParked onParked = OnParked.Keep);

    /// <summary>
    /// Atomically claims the single highest-priority ready job, marking it Running and leasing it until
    /// <c>now + leaseDuration</c>. Ready = Queued and due (<c>ScheduledFor &lt;= now</c>), OR Running with an
    /// expired lease (a crashed worker, DF4). Respects the global concurrency cap and the per-resource cap
    /// (DF2 fairness, DF7) — a resource at its cap is skipped so other resources are not starved. Returns
    /// null when nothing is claimable.
    /// </summary>
    Task<Job?> ClaimNextReadyAsync(DateTime now, TimeSpan leaseDuration, int globalCap, int perResourceCap,
        CancellationToken ct = default);

    Task UpdateAsync(Job job, CancellationToken ct = default);

    Task<Job?> GetAsync(string key, CancellationToken ct = default);

    Task<IReadOnlyList<Job>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Removes a job from the queue — used to dismiss a job the user has acknowledged.</summary>
    Task DeleteAsync(string key, CancellationToken ct = default);
}
