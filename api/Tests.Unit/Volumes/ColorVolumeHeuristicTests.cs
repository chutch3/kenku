using API.Schema.SeriesContext;
using API.Volumes;
using Xunit;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaFileLibrary = API.Schema.SeriesContext.FileLibrary;
using SchemaSeries = API.Schema.SeriesContext.Series;

namespace API.Tests.Unit.Volumes;

/// <summary>
/// The colour-cover volume guess, driven by a fake cover reader so the boundary rules are tested without
/// real archives or images: a colour cover opens a new volume, grayscale chapters continue it.
/// </summary>
public class ColorVolumeHeuristicTests
{
    private sealed class FakeDetector(Dictionary<string, object> byFileName) : ICoverColorDetector
    {
        public Task<CoverColor> DetectAsync(string archivePath, CancellationToken ct) =>
            byFileName[Path.GetFileName(archivePath)] switch
            {
                Exception e => throw e,
                CoverColor color => Task.FromResult(color),
                _ => throw new InvalidOperationException()
            };
    }

    private static readonly SchemaFileLibrary Library = new("/library", "Library");

    private static (List<SchemaChapter> chapters, ColorVolumeHeuristic heuristic) Setup(params object[] covers)
    {
        var series = new SchemaSeries("Berserk", "", "", SeriesReleaseStatus.Continuing, [], [], [], [], Library);
        var detections = new Dictionary<string, object>();
        var chapters = new List<SchemaChapter>();
        for (int i = 0; i < covers.Length; i++)
        {
            var chapter = new SchemaChapter(series, (i + 1).ToString(), null) { FileName = $"c{i + 1}.cbz", Downloaded = true };
            detections[chapter.FileName] = covers[i];
            chapters.Add(chapter);
        }
        return (chapters, new ColorVolumeHeuristic(new FakeDetector(detections)));
    }

    private static readonly CoverColor C = CoverColor.Color;
    private static readonly CoverColor G = CoverColor.Grayscale;

    private static int?[] Volumes(List<SchemaChapter> chapters) => chapters.Select(c => c.VolumeNumber).ToArray();

    [Fact]
    public async Task AColorCoverOpensAVolume_AndGrayscaleChaptersContinueIt()
    {
        var (chapters, heuristic) = Setup(C, G, G, C, G);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.Equal([1, 1, 1, 2, 2], Volumes(chapters));
        Assert.All(chapters, c => Assert.Equal(MetadataConfidence.Heuristic, c.MetadataConfidence));
    }

    [Fact]
    public async Task WhenTheFirstChapterIsNotColorAndNoVolumeExists_ItAbortsAndAssignsNothing()
    {
        var (chapters, heuristic) = Setup(G, C, G);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.All(chapters, c => Assert.Null(c.VolumeNumber));
    }

    [Fact]
    public async Task WhenVolumesAlreadyExist_GrayscaleChaptersContinueTheLastOne()
    {
        var (chapters, heuristic) = Setup(G, G, C, G);

        await heuristic.ApplyAsync(chapters, startVolume: 3, CancellationToken.None);

        Assert.Equal([3, 3, 4, 4], Volumes(chapters));
    }

    [Fact]
    public async Task TwoConsecutiveColorCovers_AbortTheRunKeepingWhatWasClosed()
    {
        var (chapters, heuristic) = Setup(C, G, C, C, G);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.Equal([1, 1, 2, null, null], Volumes(chapters));
    }

    [Fact]
    public async Task AMissingFileOrAnArchiveWithoutImages_IsSkippedAndTheNextChapterCountsAsTheFirst()
    {
        var (chapters, heuristic) = Setup(CoverColor.Missing, CoverColor.NoImages, C, G);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.Equal([null, null, 1, 1], Volumes(chapters));
    }

    [Fact]
    public async Task AnUnreadableArchive_JoinsTheCurrentVolume_OnlyOnceAVolumeIsOpen()
    {
        var (chapters, heuristic) = Setup(new InvalidDataException("corrupt"), C, new InvalidDataException("corrupt"), G);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.Equal([null, 1, 1, 1], Volumes(chapters));
    }

    [Fact]
    public async Task AVolumeLargerThanAnyRealOne_IsNotCommitted()
    {
        object[] covers = [C, .. Enumerable.Repeat<object>(G, ColorVolumeHeuristic.MaxPlausibleVolumeChapters)];
        var (chapters, heuristic) = Setup(covers);

        await heuristic.ApplyAsync(chapters, startVolume: 0, CancellationToken.None);

        Assert.All(chapters, c => Assert.Null(c.VolumeNumber));
    }
}
