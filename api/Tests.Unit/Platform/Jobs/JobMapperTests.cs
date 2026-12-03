using System.Reflection;
using API.Platform.Jobs;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Tests.Unit.Platform.Jobs;

public class JobMapperTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToDto_CarriesTheJobsStateAndPayload()
    {
        JobEntity job = new("DownloadChapter", "{\"chapter\":\"c1\"}", Now, priority: 5, resourceKey: "series-1")
        {
            Progress = "3/10",
            Error = "boom"
        };

        API.Platform.Jobs.Dtos.QueuedJob dto = job.ToDto();

        Assert.Equal(job.Key, dto.Key);
        Assert.Equal("DownloadChapter", dto.Type);
        Assert.Equal("{\"chapter\":\"c1\"}", dto.Payload);
        Assert.Equal(job.Status, dto.Status);
        Assert.Equal(5, dto.Priority);
        Assert.Equal("series-1", dto.ResourceKey);
        Assert.Equal("3/10", dto.Progress);
        Assert.Equal("boom", dto.Error);
        Assert.Equal(Now, dto.ScheduledFor);
    }

    [Fact]
    public void ToDto_LeavesNoNullableDtoPropertyUnmappedForAFinishedJob()
    {
        JobEntity job = new("DownloadChapter", "{}", Now, resourceKey: "series-1")
        {
            Progress = "done",
            Error = "last error",
            StartedAt = Now,
            FinishedAt = Now
        };

        API.Platform.Jobs.Dtos.QueuedJob dto = job.ToDto();

        string[] unmapped = typeof(API.Platform.Jobs.Dtos.QueuedJob).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetValue(dto) is null)
            .Select(p => p.Name)
            .ToArray();
        Assert.Empty(unmapped);
    }
}
