using API.Controllers;
using API.Controllers.DTOs;
using API.Controllers.Requests;
using API.JobRuntime;
using API.JobRuntime.Interfaces;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using Xunit;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Tests.Unit.Controllers;

/// <summary>The runtime job queue surface: what the Activity page sees and triggers.</summary>
public class JobQueueControllerTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IJobStore> _store = new();

    private JobQueueController CreateController()
    {
        var handler = new Mock<IJobHandler>();
        handler.SetupGet(h => h.JobType).Returns("DownloadChapter");
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(Now);
        return new JobQueueController(_store.Object, new HandlerRegistry([handler.Object]), clock.Object,
            new RunningJobRegistry());
    }

    [Fact]
    public async Task GetAll_ReportsEachJobsPriority_SoTheQueueCanShowRunOrder()
    {
        _store.Setup(s => s.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new JobEntity("DownloadChapter", "{}", Now, priority: 5),
            new JobEntity("DownloadChapter", "{}", Now),
        ]);

        var ok = await CreateController().GetAll();

        Assert.Equal([5, 0], ok.Value!.Select(j => j.Priority));
    }

    [Fact]
    public async Task Enqueue_EchoesTheRequestedPriority()
    {
        _store.Setup(s => s.EnqueueAsync(It.IsAny<JobEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JobEntity j, CancellationToken _) => j);

        var result = await CreateController().Enqueue(new EnqueueJobRequest { Type = "DownloadChapter", Priority = 7 });

        var created = Assert.IsType<Created<QueuedJob>>(result.Result);
        Assert.Equal(7, created.Value!.Priority);
        Assert.Equal(Now, created.Value.CreatedAt);
    }
}
