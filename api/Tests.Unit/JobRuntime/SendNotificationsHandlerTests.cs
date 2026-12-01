using System.Net;
using API.JobRuntime.Handlers;
using API.Notifications;
using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using API.Schema.NotificationsContext.NotificationConnectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

public class SendNotificationsHandlerTests
{
    private readonly List<string> _urls = [];
    private readonly string _db = Guid.NewGuid().ToString();
    private HttpStatusCode _status = HttpStatusCode.OK;

    private ServiceProvider Provider()
    {
        ServiceCollection services = new();
        services.AddDbContext<NotificationsContext>(o => o.UseInMemoryDatabase(_db));
        services.AddSingleton(new NotificationSender(new HttpClient(new FakeHttpMessageHandler(request =>
        {
            _urls.Add(request.RequestUri!.ToString());
            return new HttpResponseMessage(_status);
        }))));
        return services.BuildServiceProvider();
    }

    private static async Task Seed(ServiceProvider provider, params Notification[] notifications)
    {
        using IServiceScope scope = provider.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<NotificationsContext>();
        ctx.NotificationConnectors.Add(new NotificationConnector("a", "https://a.test/%title", [], "POST", "%text"));
        ctx.NotificationConnectors.Add(new NotificationConnector("b", "https://b.test/%title", [], "POST", "%text"));
        ctx.Notifications.AddRange(notifications);
        await ctx.SaveChangesAsync();
    }

    private static async Task<List<Notification>> Notifications(ServiceProvider provider)
    {
        using IServiceScope scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationsContext>().Notifications.ToListAsync();
    }

    private static async Task Run(ServiceProvider provider)
    {
        using IServiceScope scope = provider.CreateScope();
        await new SendNotificationsHandler(scope.ServiceProvider.GetRequiredService<NotificationsContext>(),
                scope.ServiceProvider.GetRequiredService<NotificationSender>())
            .ExecuteAsync(new Job(SendNotificationsHandler.Type, "{}", DateTime.UtcNow), default);
    }

    private static DateTime Settled => DateTime.UtcNow - Constants.NotificationSendInterval * 3;

    [Fact]
    public async Task ASettledGroup_GoesToEveryConnector_AndIsMarkedSent()
    {
        await using ServiceProvider provider = Provider();
        await Seed(provider, new Notification("Done", "x", date: Settled));

        await Run(provider);

        Assert.Equal(["https://a.test/Done", "https://b.test/Done"], _urls.Order());
        Assert.True(Assert.Single(await Notifications(provider)).IsSent);
    }

    [Fact]
    public async Task AGroupStillReceivingNotifications_IsHeldForBundling()
    {
        await using ServiceProvider provider = Provider();
        await Seed(provider, new Notification("Busy", "x", date: DateTime.UtcNow));

        await Run(provider);

        Assert.Empty(_urls);
        Assert.False(Assert.Single(await Notifications(provider)).IsSent);
    }

    [Fact]
    public async Task AFailedSend_IsNotRetriedForever_TheGroupIsStillMarkedSent()
    {
        _status = HttpStatusCode.InternalServerError;
        await using ServiceProvider provider = Provider();
        await Seed(provider, new Notification("Done", "x", date: Settled));

        await Run(provider);

        Assert.Equal(2, _urls.Count);
        Assert.True(Assert.Single(await Notifications(provider)).IsSent);
    }
}
