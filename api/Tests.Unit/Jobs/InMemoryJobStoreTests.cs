using API.Schema.JobsContext;
using API.Jobs;
using Xunit;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Tests.Unit.Jobs;

public class InMemoryJobStoreTests
{
    [Fact]
    public async Task Delete_RemovesTheJob()
    {
        var store = new InMemoryJobStore();
        var job = await store.EnqueueAsync(new JobEntity("boom", "{}", DateTime.UtcNow));

        await store.DeleteAsync(job.Key);

        Assert.Null(await store.GetAsync(job.Key));
        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task PruneFinished_RemovesOnlySucceededAndCancelledJobsFinishedBeforeTheCutoff()
    {
        var store = new InMemoryJobStore();
        var cutoff = new DateTime(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
        var old = cutoff.AddDays(-1);
        var recent = cutoff.AddHours(1);
        JobEntity Finished(JobStatus status, DateTime finishedAt) =>
            new("done", "{}", old) { Status = status, FinishedAt = finishedAt };
        await store.EnqueueAsync(Finished(JobStatus.Succeeded, old));
        await store.EnqueueAsync(Finished(JobStatus.Cancelled, old));
        await store.EnqueueAsync(Finished(JobStatus.Succeeded, recent));
        await store.EnqueueAsync(Finished(JobStatus.Failed, old));
        await store.EnqueueAsync(Finished(JobStatus.NeedsAttention, old));
        await store.EnqueueAsync(new JobEntity("waiting", "{}", old));

        int removed = await store.PruneFinishedAsync(cutoff);

        Assert.Equal(2, removed);
        Assert.Equal(4, (await store.GetAllAsync()).Count);
        Assert.DoesNotContain(await store.GetAllAsync(), j => j.Status is JobStatus.Cancelled);
    }
}
