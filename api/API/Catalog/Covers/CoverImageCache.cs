using System.Security.Cryptography;
using System.Text.RegularExpressions;
using API.Schema.SeriesContext;
using API;
using API.Platform.Http;
using log4net;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace API.Catalog.Covers;

/// <summary>
/// Fetches a series cover and writes the original plus the three resized variants into the cover
/// cache. Owns the image pipeline that used to live on the SeriesSource base class — connectors
/// delegate here, supplying their own HTTP edge.
/// </summary>
public static class CoverImageCache
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CoverImageCache));

    /// <summary>Downloads the cover and caches it under a name that includes a hash of the image, so a different
    /// image always gets a different name (and cover URL) and browsers never show a stale copy.</summary>
    public static async Task<string?> SaveAsync(KenkuSettings settings, IHttpRequester http, SourceId<Series> seriesId, int retries = 3)
    {
        if (retries < 0)
            return null;

        Regex urlRex = new(@"https?:\/\/((?:[a-zA-Z0-9-]+\.)+[a-zA-Z0-9]+)\/(?:.+\/)*(.+\.([a-zA-Z]+))");
        //https?:\/\/[a-zA-Z0-9-]+\.([a-zA-Z0-9-]+\.[a-zA-Z0-9]+)\/(?:.+\/)*(.+\.([a-zA-Z]+)) for only second level domains
        Match match = urlRex.Match(seriesId.Obj.CoverUrl);
        using HttpResponseMessage coverResult = await http.MakeRequest(seriesId.Obj.CoverUrl, RequestType.SeriesCover, $"https://{match.Groups[1].Value}");
        if ((int)coverResult.StatusCode < 200 || (int)coverResult.StatusCode >= 300)
            return await SaveAsync(settings, http, seriesId, retries - 1);

        using MemoryStream ms = new();
        await (await coverResult.Content.ReadAsStreamAsync()).CopyToAsync(ms);
        string hash = Convert.ToHexStringLower(SHA256.HashData(ms.ToArray()))[..12];
        string filename = $"{match.Groups[1].Value}-{seriesId.ObjId}.{seriesId.SeriesSourceName}.{hash}.{match.Groups[3].Value}".CleanNameForWindows();
        string saveImagePath = Path.Join(settings.CoverImageCacheOriginal, filename);

        try
        {
            ms.Position = 0;
            Directory.CreateDirectory(settings.CoverImageCacheOriginal);
            File.WriteAllBytes(saveImagePath, ms.ToArray());

            using Image image = await Image.LoadAsync(ms); // Use stream for async load
            Directory.CreateDirectory(settings.CoverImageCacheLarge);
            using Image large = image.Clone(x => x.Resize(new ResizeOptions
                { Size = Constants.ImageLgSize, Mode = ResizeMode.Max }));
            large.SaveAsJpeg(Path.Join(settings.CoverImageCacheLarge, filename), new (){ Quality = 40 });

            Directory.CreateDirectory(settings.CoverImageCacheMedium);
            using Image medium = image.Clone(x => x.Resize(new ResizeOptions
                { Size = Constants.ImageMdSize, Mode = ResizeMode.Max }));
            medium.SaveAsJpeg(Path.Join(settings.CoverImageCacheMedium, filename), new (){ Quality = 40 });

            Directory.CreateDirectory(settings.CoverImageCacheSmall);
            using Image small = image.Clone(x => x.Resize(new ResizeOptions
                { Size = Constants.ImageSmSize, Mode = ResizeMode.Max }));
            small.SaveAsJpeg(Path.Join(settings.CoverImageCacheSmall, filename), new (){ Quality = 40 });
        }
        catch (Exception e)
        {
            Log.Error(e);
        }

        return filename;
    }

    /// <summary>Deletes cached cover files, in every size variant, that no series references.</summary>
    public static void RemoveUnreferenced(SeriesContext context, KenkuSettings settings)
    {
        Log.Info("Removing stale cover files...");
        string[] usedFiles = context.Series.Where(m => m.CoverFileNameInCache != null)
            .Select(m => m.CoverFileNameInCache!).ToArray();
        foreach (string cache in new[]
                 {
                     settings.CoverImageCacheOriginal, settings.CoverImageCacheLarge,
                     settings.CoverImageCacheMedium, settings.CoverImageCacheSmall
                 })
            DeleteExtraneous(usedFiles, cache);
    }

    private static void DeleteExtraneous(string[] retainFilenames, string imageCachePath)
    {
        DirectoryInfo directory = new(imageCachePath);
        if (!directory.Exists)
            return;
        foreach (string path in directory.GetFiles().Where(f => !retainFilenames.Contains(f.Name)).Select(f => f.FullName))
        {
            Log.InfoFormat("Deleting {0}", path);
            File.Delete(path);
        }
    }
}
