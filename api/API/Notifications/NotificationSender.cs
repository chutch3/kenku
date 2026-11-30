using System.Text;
using API.Schema.NotificationsContext.NotificationConnectors;
using log4net;

namespace API.Notifications;

/// <summary>
/// Sends a notification to a <see cref="NotificationConnector"/>: <c>%title</c> and <c>%text</c> are filled into
/// its URL, headers and body, and the request goes out with the connector's HTTP method. Returns whether the
/// connector accepted it, so the caller can report a failing connector.
/// </summary>
public class NotificationSender(HttpClient client)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(NotificationSender));

    public async Task<bool> SendAsync(NotificationConnector connector, string title, string text, CancellationToken ct)
    {
        using HttpRequestMessage request = new(HttpMethod.Parse(connector.HttpMethod), Fill(connector.Url, title, text))
        {
            Content = new StringContent(Fill(connector.Body, title, text), Encoding.UTF8, "application/json")
        };
        foreach ((string key, string value) in connector.Headers)
            request.Headers.Add(key, Fill(value, title, text));

        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return true;
            Log.WarnFormat("{0} rejected notification \"{1}\": {2}", connector, title, (int)response.StatusCode);
            return false;
        }
        catch (HttpRequestException e)
        {
            Log.WarnFormat("{0} is unreachable for notification \"{1}\": {2}", connector, title, e.Message);
            return false;
        }
    }

    private static string Fill(string template, string title, string text) =>
        template.Replace("%title", title).Replace("%text", text);
}
