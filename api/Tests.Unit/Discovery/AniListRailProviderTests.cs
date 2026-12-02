using API.Tests.Unit.JobRuntime;
using API.Catalog.Sources;
using API.Discovery;
using API.Metadata;
using Moq;
using Xunit;

namespace API.Tests.Unit.Discovery;

public class AniListRailProviderTests
{
    private static readonly FakeClock Clock = new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void DeclaresTheThreeMangaShelfRails_InOrder()
    {
        var provider = new AniListRailProvider(new Mock<IAniListClient>().Object, Clock);

        Assert.Equal(["manga-trending", "manga-new", "manga-top-rated"], provider.Rails.Select(r => r.Id));
        Assert.All(provider.Rails, r => Assert.Equal(ContentType.Manga, r.ContentType));
        // Orders are ascending so the aggregator can interleave other providers' rails deterministically.
        Assert.True(provider.Rails.Select(r => r.Order).SequenceEqual(provider.Rails.Select(r => r.Order).Order()));
    }

    [Fact]
    public async Task GetRailAsync_Trending_HitsTheTrendingShelf()
    {
        var aniList = new Mock<IAniListClient>();
        aniList.Setup(a => a.GetMangaListAsync(AniListShelf.Trending, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DiscoveryEntry("Berserk", "c", "u", "AniList", null)]);

        var entries = await new AniListRailProvider(aniList.Object, Clock).GetRailAsync("manga-trending", default);

        Assert.Equal("Berserk", Assert.Single(entries).Title);
    }

    [Fact]
    public async Task GetRailAsync_New_HitsTheNewThisYearShelfForTheClockYear()
    {
        var aniList = new Mock<IAniListClient>();
        aniList.Setup(a => a.GetMangaListAsync(AniListShelf.NewThisYear(2026), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DiscoveryEntry("Berserk", "c", "u", "AniList", null)]);

        var entries = await new AniListRailProvider(aniList.Object, Clock).GetRailAsync("manga-new", default);

        Assert.Equal("Berserk", Assert.Single(entries).Title);
    }

    [Fact]
    public async Task GetRailAsync_TopRated_HitsTheTopRatedShelf()
    {
        var aniList = new Mock<IAniListClient>();
        aniList.Setup(a => a.GetMangaListAsync(AniListShelf.TopRated, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new DiscoveryEntry("Berserk", "c", "u", "AniList", null)]);

        var entries = await new AniListRailProvider(aniList.Object, Clock).GetRailAsync("manga-top-rated", default);

        Assert.Equal("Berserk", Assert.Single(entries).Title);
    }
}
