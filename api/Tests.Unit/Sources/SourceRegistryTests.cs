using Xunit;
using API;
using API.Sources;

namespace API.Tests.Unit.Sources;

/// <summary>
/// The one place that answers "which source is called X". Names compare case-insensitively because
/// source names reach us from stored source ids, query strings and the UI in whatever case they were typed.
/// </summary>
public class SourceRegistryTests
{
    private static readonly KenkuSettings Settings = new();

    private static FakeSeriesSource Source(string name) => new(name, Settings);

    [Fact]
    public void Find_ReturnsTheSourceWithThatName()
    {
        FakeSeriesSource mangaDex = Source("MangaDex");
        var registry = new SourceRegistry([Source("GetComics"), mangaDex]);

        Assert.Same(mangaDex, registry.Find("MangaDex"));
    }

    [Theory]
    [InlineData("mangadex")]
    [InlineData("MANGADEX")]
    [InlineData("MangaDex")]
    public void Find_IgnoresCase(string name)
    {
        FakeSeriesSource mangaDex = Source("MangaDex");
        var registry = new SourceRegistry([mangaDex]);

        Assert.Same(mangaDex, registry.Find(name));
    }

    [Theory]
    [InlineData("Nope")]
    [InlineData("")]
    [InlineData("MangaDex ")]
    public void Find_ReturnsNullForAnUnknownName(string name)
    {
        var registry = new SourceRegistry([Source("MangaDex")]);

        Assert.Null(registry.Find(name));
    }

    [Fact]
    public void Contains_ReportsWhetherANameIsRegistered()
    {
        var registry = new SourceRegistry([Source("MangaDex")]);

        Assert.True(registry.Contains("mangadex"));
        Assert.False(registry.Contains("Nope"));
    }

    [Fact]
    public void All_ListsEverySourceInRegistrationOrder()
    {
        FakeSeriesSource first = Source("Global");
        FakeSeriesSource second = Source("MangaDex");
        var registry = new SourceRegistry([first, second]);

        Assert.Equal([first, second], registry.All);
    }

    [Fact]
    public void Find_OnAnEmptyRegistry_ReturnsNull()
    {
        Assert.Null(new SourceRegistry([]).Find("MangaDex"));
    }
}
