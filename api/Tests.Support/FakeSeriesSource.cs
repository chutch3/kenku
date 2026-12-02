using API.Schema.SeriesContext;
using API;
using API.Catalog.Sources;
using API.Downloads;
using API.Platform.Http;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace API.Tests;

/// <summary>
/// A configurable stand-in connector: pick its name and acquisition kind, optionally give it a real
/// HTTP edge (for cover-cache tests) and a series-by-id answer. Every other connector method throws — tests that need behaviour use
/// Mock&lt;SeriesSource&gt; instead.
/// </summary>
public sealed class FakeSeriesSource : SeriesSource
{
    private readonly AcquisitionKind _kind;
    private readonly ContentType _contentType;
    private readonly Func<string, (Series, SourceId<Series>)?>? _seriesFromId;

    public FakeSeriesSource(string name, KenkuSettings settings,
        AcquisitionKind kind = AcquisitionKind.ImageList, IHttpRequester? httpRequester = null,
        ContentType contentType = ContentType.Manga, Func<string, (Series, SourceId<Series>)?>? seriesFromId = null)
        : base(name, ["en"], ["fake.test"], "icon", settings)
    {
        _kind = kind;
        _contentType = contentType;
        _seriesFromId = seriesFromId;
        if (httpRequester is not null)
            downloadClient = httpRequester;
    }

    public override AcquisitionKind Kind => _kind;
    public override ContentType ContentType => _contentType;
    public override Task<(Series, SourceId<Series>)[]> SearchSeries(string mangaSearchName) => throw new NotSupportedException();
    public override Task<(Series, SourceId<Series>)?> GetSeriesFromUrl(string url) => throw new NotSupportedException();
    public override Task<(Series, SourceId<Series>)?> GetSeriesFromId(string mangaIdOnSite) =>
        _seriesFromId is null ? throw new NotSupportedException() : Task.FromResult(_seriesFromId(mangaIdOnSite));
    public override Task<(Chapter, SourceId<Chapter>)[]> GetChapters(SourceId<Series> seriesId, string? language = null) => throw new NotSupportedException();
    internal override Task<string[]> GetChapterImageUrls(SourceId<Chapter> chapterId) => throw new NotSupportedException();
}

/// <summary>Shared tiny binary fixtures.</summary>
public static class TestImages
{
    /// <summary>A valid 400×600 JPEG — a plausible comic page (well above the acquirer's placeholder
    /// floor), real enough for ImageSharp.</summary>
    public static byte[] Jpeg()
    {
        using var image = new Image<Rgba32>(400, 600);
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    /// <summary>A tiny 80×104 image — the size of the "missing page" placeholder some sources serve
    /// with a 200. The acquirer must reject it as incomplete rather than save it as a page.</summary>
    public static byte[] Placeholder()
    {
        using var image = new Image<Rgba32>(80, 104);
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }
}
