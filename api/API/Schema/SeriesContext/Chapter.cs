using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Soenneker.Utils.String.NeedlemanWunsch;
using API;
using API.Schema;

namespace API.Schema.SeriesContext;

[PrimaryKey("Key")]
public class Chapter : Identifiable, IComparable<Chapter>
{
    [StringLength(64)] public string ParentSeriesId { get; init; } = null!;
    public Series ParentSeries = null!;

    [NotMapped] public Dictionary<string, string> IdsOnSeriesSources =>
        SourceIds.ToDictionary(id => id.SeriesSourceName, id => id.IdOnConnectorSite);
    public ICollection<SourceId<Chapter>> SourceIds = null!;

    public int? VolumeNumber { get; internal set; }
    [StringLength(10)] public string ChapterNumber { get; private set; }

    [StringLength(256)] public string? Title { get; internal set; }

    [StringLength(256)] public string? FileName { get; internal set; }

    public bool Downloaded { get; internal set; }

    public MetadataConfidence? MetadataConfidence { get; internal set; }

    public bool IsBundled { get; internal set; }

    /// <summary>How many of the chapter's pages the source couldn't deliver (placeholder/undownloadable),
    /// dropped at download time. 0 = complete; &gt;0 = saved-but-incomplete, eligible for a force re-download
    /// once the source is fixed.</summary>
    public int MissingPageCount { get; internal set; }

    /// <exception cref="DirectoryNotFoundException">Library for Series not loaded</exception>
    [NotMapped]
    public string? FullArchiveFilePath => GetFullFilepath(null);

    private static readonly Regex ChapterNumberRegex = new(@"(?:\d+\.)*\d+", RegexOptions.Compiled);
    public Chapter(Series parentSeries, string chapterNumber,
        int? volumeNumber, string? title = null)
        : base(TokenGen.CreateToken(typeof(Chapter), parentSeries.Key, chapterNumber))
    {
        if(ChapterNumberRegex.Match(chapterNumber) is not { Success: true } match || !match.Value.Equals(chapterNumber))
            throw new ArgumentException($"Invalid chapter number: {chapterNumber}");
        chapterNumber = string.Join('.', chapterNumber.Split('.').Select(p => int.Parse(p).ToString()));
        this.ChapterNumber = chapterNumber;
        this.ParentSeries = parentSeries;
        this.SourceIds = [];
        this.VolumeNumber = volumeNumber;
        this.Title = title;
        this.Downloaded = false;
        this.SourceIds = [];
    }

    /// <summary>
    /// EF ONLY!!!
    /// </summary>
    internal Chapter(string key, int? volumeNumber, string chapterNumber, string? title, string? fileName, bool downloaded, MetadataConfidence? metadataConfidence = null, bool isBundled = false, int missingPageCount = 0)
        : base(key)
    {
        this.VolumeNumber = volumeNumber;
        this.ChapterNumber = chapterNumber;
        this.Title = title;
        this.FileName = fileName;
        this.Downloaded = downloaded;
        this.MetadataConfidence = metadataConfidence;
        this.IsBundled = isBundled;
        this.MissingPageCount = missingPageCount;
    }

    /// <summary>Sets the chapter's volume together with how it was decided; they are always set as a pair.</summary>
    internal void AssignVolume(int? volumeNumber, MetadataConfidence? confidence)
    {
        VolumeNumber = volumeNumber;
        MetadataConfidence = confidence;
    }

    public int CompareTo(Chapter? other)
    {
        if (other is not { } otherChapter)
            throw new ArgumentException($"{other} can not be compared to {this}");
        return VolumeNumber?.CompareTo(otherChapter.VolumeNumber) switch
        {
            < 0 => -1,
            > 0 => 1,
            _ => CompareChapterNumbers(ChapterNumber, otherChapter.ChapterNumber)
        };
    }


    private static readonly Regex ChRex = new Regex(@"C(?:(?:h?\.?)|(?:hapter\.?))?.?([0-9]+)", RegexOptions.Compiled);
    /// <summary>
    /// Checks the filesystem if an archive at the ArchiveFilePath exists
    /// </summary>
    /// <param name="context"></param>
    /// <param name="token"></param>
    /// <returns>True if archive exists on disk</returns>
    /// <exception cref="KeyNotFoundException">Unable to load Chapter, Parent or Library</exception>
    public async Task<bool> CheckDownloaded(SeriesContext context, string namingScheme, bool? exactMatch = null, CancellationToken? token = null)
    {
        if(await context.Chapters
               .Include(c => c.ParentSeries)
               .ThenInclude(p => p.Library)
               .FirstOrDefaultAsync(c => c.Key == this.Key, token??CancellationToken.None) is not { } chapter)
            throw new KeyNotFoundException("Unable to find chapter");

        // A bundled chapter's content is inside its Vol N.cbz; the individual file was deleted on
        // bundling, so don't look for it (that would flip Downloaded=false and trigger a re-download).
        if (chapter.IsBundled)
        {
            this.Downloaded = true;
            return true;
        }

        bool useExactMatch = exactMatch ?? Constants.DownloadedChaptersCheckMatchExactName;
        if (chapter.ParentSeries.Library is null)
        {
            this.Downloaded = false;
            this.FileName = null;
            return false;
        }

        string? chapterFullPath = chapter.GetFullFilepath(namingScheme);
        if (File.Exists(chapterFullPath))
        {
            this.Downloaded = true;
            this.FileName = Path.GetRelativePath(chapter.ParentSeries.FullDirectoryPath, chapterFullPath!);
        }else if (useExactMatch)
        {
            this.Downloaded = false;
            this.FileName = null;
        }else
        {
            string directoryPath = chapter.ParentSeries.FullDirectoryPath;
            if (!Directory.Exists(directoryPath))
            {
                this.Downloaded = false;
                return false;
            }

            string? existingFile = Directory.EnumerateFiles(directoryPath, "*", SearchOption.AllDirectories).FirstOrDefault(path =>
            {
                string file = new FileInfo(path).Name;
                double similarity = NeedlemanWunschStringUtil.CalculateSimilarityPercentage(file, this.FileName ?? GetArchiveFileName(namingScheme));
                if (similarity > 90)
                    return true;

                Match chMatch = ChRex.Match(file);
                if (!chMatch.Groups[1].Success)
                    return false;
                return chMatch.Groups[1].Value == this.ChapterNumber;
            });
            this.Downloaded = existingFile is not null;
            this.FileName = existingFile is not null ? Path.GetRelativePath(chapter.ParentSeries.FullDirectoryPath, existingFile) : null;
        }

        await context.Sync(token??CancellationToken.None, GetType(), $"CheckDownloaded {this} {this.Downloaded}");
        return this.Downloaded;
    }

    /// Placeholders:
    /// %M Obj Name
    /// %V Volume
    /// %C Chapter
    /// %T Title
    /// %A Author (first in list)
    /// %I Chapter Internal ID
    /// %i Obj Internal ID
    /// %Y Year (Obj)
    private static readonly Regex NullableRex = new(@"\?([a-zA-Z])\(([^\)]*)\)|(.+?)");
    private static readonly Regex ReplaceRexx = new(@"%([a-zA-Z])|(.+?)");
    /// <summary>
    /// Returns the formatted Filename of the Archive for this chapter. Formatting is done according to <see cref="KenkuSettings.ChapterNamingScheme"/>
    /// </summary>
    /// <returns>A filename</returns>
    public string GetArchiveFileName(string namingScheme)
    {
        StringBuilder stringBuilder = new();
        foreach (Match nullable in NullableRex.Matches(namingScheme))
        {
            if (nullable.Groups[3].Success)
            {
                stringBuilder.Append(nullable.Groups[3].Value);
                continue;
            }

            char placeholder = nullable.Groups[1].Value[0];
            bool isNull = placeholder switch
            {
                'M' => ParentSeries?.Name is null,
                'V' => VolumeNumber is null,
                'C' => ChapterNumber is null,
                'T' => Title is null,
                'A' => ParentSeries?.Authors?.FirstOrDefault()?.AuthorName is null,
                'Y' => ParentSeries?.Year is null,
                _ => true
            };
            if(!isNull)
                stringBuilder.Append(nullable.Groups[2].Value);
        }

        string checkedString = stringBuilder.ToString();
        stringBuilder = new();

        foreach (Match replace in ReplaceRexx.Matches(checkedString))
        {
            if (replace.Groups[2].Success)
            {
                stringBuilder.Append(replace.Groups[2].Value);
                continue;
            }

            char placeholder = replace.Groups[1].Value[0];
            string? value = placeholder switch
            {
                'M' => ParentSeries?.Name,
                'V' => VolumeNumber?.ToString() ?? (Constants.ZeroVolumeInFilenameIfNull ? "0" : null),
                'C' => ChapterNumber,
                'T' => Title,
                'A' => ParentSeries?.Authors?.FirstOrDefault()?.AuthorName,
                'Y' => ParentSeries?.Year.ToString(),
                _ => null
            };
            stringBuilder.Append(value?.CleanNameForWindows());
        }

        stringBuilder.Append(".cbz");

        return stringBuilder.ToString();
    }

    internal string? GetFullFilepath(string? namingScheme)
    {
        try
        {
            string archiveName = this.FileName ?? (namingScheme is not null ? GetArchiveFileName(namingScheme) : null) ?? string.Empty;
            return Path.Join(ParentSeries.FullDirectoryPath, archiveName);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public class ChapterComparer : IComparer<Chapter>
    {
        public int Compare(Chapter? x, Chapter? y)
        {
            if (x is null && y is null)
                return 0;
            if(x is null)
                return -1;
            if (y is null)
                return 1;
            return CompareChapterNumbers(x.ChapterNumber, y.ChapterNumber);
        }
    }

    private static int CompareChapterNumbers(string ch1, string ch2)
    {
        int[] ch1Arr = ch1.Split('.').Select(c => int.TryParse(c, out int result) ? result : -1).ToArray();
        int[] ch2Arr = ch2.Split('.').Select(c => int.TryParse(c, out int result) ? result : -1).ToArray();

        if (ch1Arr.Contains(-1) || ch2Arr.Contains(-1))
            throw new ArgumentException("Chapter number is not in correct format");

        int i = 0, j = 0;

        while (i < ch1Arr.Length && j < ch2Arr.Length)
        {
            if (ch1Arr[i] < ch2Arr[j])
                return -1;
            if (ch1Arr[i] > ch2Arr[j])
                return 1;
            i++;
            j++;
        }

        return 0;
    }

    internal string GetComicInfoXmlString()
    {
        XElement comicInfo = new("ComicInfo",
            new XElement("Number", ChapterNumber)
        );
        if(Title is not null)
            comicInfo.Add(new XElement("Title", Title));
        if(ParentSeries.SeriesTags.Count > 0)
            comicInfo.Add(new XElement("Tags", string.Join(',', ParentSeries.SeriesTags.Select(tag => tag.Tag))));
        if(VolumeNumber is not null)
            comicInfo.Add(new XElement("Volume", VolumeNumber));
        if(ParentSeries.Authors.Count > 0)
            comicInfo.Add(new XElement("Writer", string.Join(',', ParentSeries.Authors.Select(author => author.AuthorName))));
        if(ParentSeries.OriginalLanguage is not null)
            comicInfo.Add(new XElement("LanguageISO", ParentSeries.OriginalLanguage));
        if(ParentSeries.Description != string.Empty)
            comicInfo.Add(new XElement("Summary", ParentSeries.Description));
        return comicInfo.ToString();
    }

    public override string ToString() => $"{base.ToString()} Vol.{VolumeNumber} Ch.{ChapterNumber} - {Title}";
}

public enum MetadataConfidence
{
    Exact,
    Heuristic,
    Manual
}
