using API.Tests.Unit.JobRuntime;
using API.Downloads;
using API.Integrations.Torznab;
using System.Net;
using System.Text;
using Xunit;

namespace API.Tests.Unit.Indexers;

public class TorznabIndexerTests
{
    // Minimal Torznab (RSS + torznab namespace) response with two items.
    private const string SampleTorznab = """
    <?xml version="1.0" encoding="UTF-8"?>
    <rss version="2.0" xmlns:torznab="http://torznab.com/schemas/2015/feed">
      <channel>
        <item>
          <title>Saga 060 (2024) (Digital) (Zone-Empire)</title>
          <size>52428800</size>
          <link>https://tracker.test/download/saga60.torrent</link>
          <enclosure url="https://tracker.test/download/saga60.torrent" type="application/x-bittorrent" />
          <torznab:attr name="seeders" value="47" />
          <torznab:attr name="size" value="52428800" />
        </item>
        <item>
          <title>Saga 060 (2024)</title>
          <size>51200000</size>
          <enclosure url="magnet:?xt=urn:btih:DEADBEEF&amp;dn=saga60" type="application/x-bittorrent" />
          <torznab:attr name="seeders" value="12" />
        </item>
      </channel>
    </rss>
    """;

    private static HttpClient FakeHttp(Func<HttpRequestMessage, HttpResponseMessage> handler) =>
        new(new FakeHttpMessageHandler(handler));

    [Fact]
    public async Task Search_ParsesTorznabXmlIntoResults()
    {
        var http = FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(SampleTorznab, Encoding.UTF8, "application/xml")
        });
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/1/api", "key", [8000]);

        var results = await indexer.Search(new IndexerQuery("Saga", "60"), CancellationToken.None);

        Assert.Equal(2, results.Length);
        Assert.Equal("Saga 060 (2024) (Digital) (Zone-Empire)", results[0].Title);
        Assert.Equal("https://tracker.test/download/saga60.torrent", results[0].DownloadUrl);
        Assert.Equal(52428800, results[0].SizeBytes);
        Assert.Equal(47, results[0].Seeders);
        Assert.Equal("MyTracker", results[0].IndexerName);
        // Second item has no <link>; falls back to the magnet enclosure.
        Assert.StartsWith("magnet:?", results[1].DownloadUrl);
        Assert.Equal(12, results[1].Seeders);
    }

    [Fact]
    public async Task Search_BuildsTorznabQueryWithApiKeyCategoriesAndTerm()
    {
        HttpRequestMessage? captured = null;
        var http = FakeHttp(req =>
        {
            captured = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<rss><channel></channel></rss>", Encoding.UTF8, "application/xml")
            };
        });
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/3/api", "secret", [8000, 8020]);

        await indexer.Search(new IndexerQuery("Saga", "60"), CancellationToken.None);

        Assert.NotNull(captured);
        string url = captured!.RequestUri!.ToString();
        Assert.Contains("t=search", url);
        Assert.Contains("apikey=secret", url);
        Assert.Contains("cat=8000,8020", url);
        Assert.Contains("q=Saga", url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("60", url); // issue number folded into the query term
    }

    [Fact]
    public async Task Search_PrefersIndexerCategoriesOverQueryCategories()
    {
        // Prowlarr syncs each indexer with the comic-category mapping for that specific tracker.
        // Those must win over the caller's global fallback categories — otherwise a global guess
        // (e.g. 8000) filters out comics on trackers that tag them under a different ID.
        HttpRequestMessage? captured = null;
        var http = FakeHttp(req =>
        {
            captured = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<rss><channel></channel></rss>", Encoding.UTF8, "application/xml")
            };
        });
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/3/api", "secret", [7030]);

        await indexer.Search(new IndexerQuery("The Boys", Categories: [8000]), CancellationToken.None);

        string url = captured!.RequestUri!.ToString();
        Assert.Contains("cat=7030", url);
        Assert.DoesNotContain("8000", url);
    }

    [Fact]
    public async Task Search_FallsBackToQueryCategories_WhenIndexerHasNone()
    {
        // An indexer configured without categories defers to the caller's fallback filter.
        HttpRequestMessage? captured = null;
        var http = FakeHttp(req =>
        {
            captured = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<rss><channel></channel></rss>", Encoding.UTF8, "application/xml")
            };
        });
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/3/api", "secret", []);

        await indexer.Search(new IndexerQuery("The Boys", Categories: [8000]), CancellationToken.None);

        Assert.Contains("cat=8000", captured!.RequestUri!.ToString());
    }

    [Fact]
    public async Task Search_OmitsCategoryParam_WhenNeitherIndexerNorQueryHasCategories()
    {
        HttpRequestMessage? captured = null;
        var http = FakeHttp(req =>
        {
            captured = req;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<rss><channel></channel></rss>", Encoding.UTF8, "application/xml")
            };
        });
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/3/api", "secret", []);

        await indexer.Search(new IndexerQuery("The Boys"), CancellationToken.None);

        Assert.DoesNotContain("cat=", captured!.RequestUri!.ToString());
    }

    [Fact]
    public async Task Search_ReturnsEmpty_OnNonSuccess()
    {
        var http = FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var indexer = new TorznabIndexer(http, "MyTracker", "http://prowlarr:9696/1/api", "key", [8000]);

        var results = await indexer.Search(new IndexerQuery("Saga"), CancellationToken.None);

        Assert.Empty(results);
    }
    [Fact]
    public async Task Search_OnHttp429_CoolsTheIndexerDown_AndSkipsFurtherSearchesUntilTheWindowElapses()
    {
        int calls = 0;
        var http = FakeHttp(_ =>
        {
            calls++;
            var r = new HttpResponseMessage((HttpStatusCode)429);
            r.Headers.TryAddWithoutValidation("Retry-After", "60");
            return r;
        });
        var clock = new FakeClock();
        var cooldown = new IndexerCooldown(clock);
        var indexer = new TorznabIndexer(http, "Busy", "http://prowlarr:9696/1/api", "key", [8000], cooldown);

        Assert.Empty(await indexer.Search(new IndexerQuery("Saga"), CancellationToken.None)); // hits 429, records cooldown
        Assert.Empty(await indexer.Search(new IndexerQuery("Saga"), CancellationToken.None)); // within window: short-circuits

        Assert.Equal(1, calls); // the second search never touched the network
        Assert.True(cooldown.IsCoolingDown("Busy"));

        clock.Advance(TimeSpan.FromSeconds(61));
        Assert.False(cooldown.IsCoolingDown("Busy"));
        await indexer.Search(new IndexerQuery("Saga"), CancellationToken.None); // window elapsed: searches again
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Search_WithoutACooldown_StillWorks_BackwardsCompatible()
    {
        var http = FakeHttp(_ => new HttpResponseMessage((HttpStatusCode)429));
        var indexer = new TorznabIndexer(http, "Busy", "http://prowlarr:9696/1/api", "key", [8000]);

        Assert.Empty(await indexer.Search(new IndexerQuery("Saga"), CancellationToken.None));
    }
}
