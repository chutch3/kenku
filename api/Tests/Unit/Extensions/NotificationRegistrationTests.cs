using API.Extensions;
using API.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.Extensions;

public class NotificationRegistrationTests
{
    [Fact]
    public void NotificationSender_ResolvesFromTheRealContainer()
    {
        using ServiceProvider provider = new ServiceCollection().AddKenkuServices().BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<NotificationSender>());
    }
}
