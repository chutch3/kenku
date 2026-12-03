using API.Notifications.Dtos;
using NotificationConnectorEntity = API.Schema.NotificationsContext.NotificationConnectors.NotificationConnector;

namespace API.Notifications;

public static class NotificationConnectorMapper
{
    public static NotificationConnector ToDto(this NotificationConnectorEntity n) =>
        new(n.Name, n.Url, n.HttpMethod, n.Body, n.Headers);
}
