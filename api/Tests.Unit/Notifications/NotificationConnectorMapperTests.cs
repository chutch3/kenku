using API.Notifications;
using NotificationConnectorDto = API.Notifications.Dtos.NotificationConnector;
using API.Schema.NotificationsContext.NotificationConnectors;

namespace API.Tests.Unit.Notifications;

public class NotificationConnectorMapperTests
{
    [Fact]
    public void ToDto_CarriesTheRequestDefinition()
    {
        NotificationConnector connector = new("ntfy", "https://ntfy.sh/topic",
            new Dictionary<string, string> { ["Authorization"] = "Bearer x" }, "POST", "%title: %text");

        NotificationConnectorDto dto = connector.ToDto();

        Assert.Equal("ntfy", dto.Name);
        Assert.Equal("https://ntfy.sh/topic", dto.Url);
        Assert.Equal("POST", dto.HttpMethod);
        Assert.Equal("%title: %text", dto.Body);
        Assert.Equal("Bearer x", dto.Headers["Authorization"]);
    }
}
