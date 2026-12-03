using API.Platform.Jobs.Dtos;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Platform.Jobs;

public static class JobMapper
{
    public static QueuedJob ToDto(this JobEntity job) => new(job.Key, job.Type, job.Status, job.FailureKind, job.Attempts,
        job.MaxAttempts, job.ResourceKey, job.Error, job.CreatedAt, job.ScheduledFor, job.StartedAt, job.FinishedAt,
        job.Progress, job.Payload, job.Priority);
}
