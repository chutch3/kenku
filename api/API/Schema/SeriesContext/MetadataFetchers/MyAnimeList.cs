using System.Text.RegularExpressions;
using JikanDotNet;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using API.Schema.SeriesContext;

namespace API.Schema.SeriesContext.MetadataFetchers;

public class MyAnimeList : MetadataFetcher
{
    private readonly IJikan _jikan;
    private static readonly Regex GetIdFromUrl = new(@"https?:\/\/myanimelist\.net\/manga\/([0-9]+)\/?.*");

    public MyAnimeList(IJikan jikan) : base()
    {
        _jikan = jikan;
    }

    /// <summary>EF ONLY!!! Materialised instances never call the API (only DI instances do).</summary>
    internal MyAnimeList() : base()
    {
        _jikan = null!;
    }
    
    public override async Task<MetadataSearchResult[]> SearchMetadataEntry(Series manga)
    {
        if (manga.Links.Any(link => link.LinkProvider.Equals("MyAnimeList", StringComparison.InvariantCultureIgnoreCase)))
        {
            string url = manga.Links.First(link => link.LinkProvider.Equals("MyAnimeList", StringComparison.InvariantCultureIgnoreCase)).LinkUrl;
            Match m = GetIdFromUrl.Match(url);
            if (m.Success && m.Groups[1].Success)
            {
                long id = long.Parse(m.Groups[1].Value);
                JikanDotNet.Manga data = (await _jikan.GetMangaAsync(id)).Data;
                return [new MetadataSearchResult(id.ToString(), data.Titles.First().Title, data.Url, data.Synopsis)];
            }
        }

        return await SearchMetadataEntry(manga.Name);
    }

    public override async Task<MetadataSearchResult[]> SearchMetadataEntry(string searchTerm)
    {
        Log.DebugFormat("Searching '{0}'...", searchTerm);
        ICollection<JikanDotNet.Manga> resultData = (await _jikan.SearchMangaAsync(searchTerm)).Data;
        Log.DebugFormat("Found {0} results.", resultData.Count);
        if (resultData.Count < 1)
            return [];
        return resultData.Select(data =>
                new MetadataSearchResult(data.MalId.ToString(), data.Titles.First().Title, data.Url, data.Synopsis))
            .ToArray();
    }

    /// <summary>
    /// Updates the Series linked in the MetadataEntry
    /// </summary>
    /// <param name="metadataEntry"></param>
    /// <param name="dbContext"></param>
    /// <param name="token"></param>
    /// <exception cref="FormatException"></exception>
    /// <exception cref="DbUpdateException"></exception>
    public override async Task UpdateMetadata(MetadataEntry metadataEntry, SeriesContext dbContext, CancellationToken token)
    {
        Log.DebugFormat("Updating Metadata: {0}", metadataEntry.SeriesId);
        Series? dbSeries = metadataEntry.Series; //Might be null!
        if (dbSeries is null)
        {
            if (await dbContext.Series.FirstOrDefaultAsync(m => m.Key == metadataEntry.SeriesId, token) is not
                { } update)
                throw new DbUpdateException("Series not found");
            dbSeries = update;
        }

        // Load all collections (tags, links, authors)...
        foreach (CollectionEntry collectionEntry in dbContext.Entry(dbSeries).Collections)
        {
            if(!collectionEntry.IsLoaded)
                await collectionEntry.LoadAsync(token);
        }
        await dbContext.Entry(dbSeries).Reference(m => m.Library).LoadAsync(token);
        
        MangaFull resultData;
        try
        {
            long id = long.Parse(metadataEntry.Identifier);
            if (await _jikan.GetMangaFullDataAsync(id, token) is not { } response)
            {
                Log.ErrorFormat("Series Data not found: {0}", metadataEntry.SeriesId);
                return;
            }
            resultData = response.Data;
        }
        catch (Exception e)
        {
            Log.Error(e);
            return;
        }

        dbSeries.Name = resultData.Titles.First().Title;
        dbSeries.Description = resultData.Synopsis;
        dbSeries.AltTitles.Clear();
        dbSeries.AltTitles = resultData.Titles.Select(t => new AltTitle(t.Type, t.Title)).ToList();
        dbSeries.Authors.Clear();
        dbSeries.Authors = await dbContext.ResolveAuthorsAsync(resultData.Authors.Select(a => a.Name), token);
        // Provider-ranked backfill: fills only when no higher-ranked (connector/user) cover exists. This
        // rescues series whose connector page yields no cover URL (the Chainsaw Man / Berserk case).
        if (resultData.Images?.JPG?.ImageUrl is { Length: > 0 } imageUrl)
            dbSeries.SetCover(imageUrl, CoverSource.Provider);

        if (await dbContext.Sync(token, GetType(), "Update metadata") is { success: true })
        {
            Log.InfoFormat("Updated Metadata: {0}", metadataEntry.SeriesId);
        }
    }
    
}