using System.Net;
using API.Notifications;
using API.Schema.NotificationsContext.NotificationConnectors;
using Xunit;

namespace API.Tests.Unit.Notifications;

public class NotificationSenderTests
{
    private readonly List<(HttpRequestMessage request, string body)> _sent = [];

    private NotificationSender Sender(HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new FakeHttpMessageHandler(async (request, ct) =>
        {
            _sent.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status);
        })));

    private static NotificationConnector Connector() => new("ntfy", "https://ntfy.test/%title",
        new Dictionary<string, string> { ["X-Title"] = "%title", ["X-Priority"] = "3" }, "POST",
        "{\"message\":\"%text\"}");

    [Fact]
    public async Task FillsTheTitleAndTextIntoTheUrlHeadersAndBody_AndSendsWithTheConfiguredMethod()
    {
        bool ok = await Sender().SendAsync(Connector(), "Chapter", "One Piece 1100", default);

        Assert.True(ok);
        var (request, body) = Assert.Single(_sent);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://ntfy.test/Chapter", request.RequestUri!.ToString());
        Assert.Equal("Chapter", Assert.Single(request.Headers.GetValues("X-Title")));
        Assert.Equal("3", Assert.Single(request.Headers.GetValues("X-Priority")));
        Assert.Equal("{\"message\":\"One Piece 1100\"}", body);
        Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task ReportsARejectedSend()
    {
        Assert.False(await Sender(HttpStatusCode.Unauthorized).SendAsync(Connector(), "t", "x", default));
    }

    [Fact]
    public async Task ReportsAnUnreachableConnector()
    {
        var sender = new NotificationSender(new HttpClient(new FakeHttpMessageHandler(
            (HttpRequestMessage _) => throw new HttpRequestException("connection refused"))));

        Assert.False(await sender.SendAsync(Connector(), "t", "x", default));
    }
}
