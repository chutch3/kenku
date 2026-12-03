using API.Schema.SeriesContext;
using log4net;

namespace API.Volumes;

/// <summary>
/// Guesses volume boundaries from cover art when no exact source knows them: a colour cover opens a new
/// volume and the grayscale chapters that follow belong to it. It gives up rather than invent a volume when
/// the pattern breaks (no colour cover to start from, two colour covers in a row, or a run too long to be
/// one real volume). Reading the cover is the detector's job, so the rules here need no real archives.
/// </summary>
public class ColorVolumeHeuristic(ICoverColorDetector detector)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ColorVolumeHeuristic));

    // No real tankōbon volume holds anywhere near this many chapters. If the heuristic groups
    // more than this without finding a new color cover, it has lost the volume boundary (e.g. a
    // long run of black-and-white covers) and must not fabricate a giant trailing volume.
    public const int MaxPlausibleVolumeChapters = 40;

    public async Task ApplyAsync(List<Chapter> chapters, int startVolume, CancellationToken ct)
    {
        int currentVolume = startVolume;
        bool isFirstChapter = true;
        bool prevWasColor = false;

        // Chapters are buffered into the current volume and only committed once that volume is
        // closed by the next color cover (or, for the trailing volume, at the end of the list).
        // This lets us discard an implausibly large group instead of dumping every unresolved
        // chapter into one bogus volume.
        var pendingVolumeChapters = new List<Chapter>();

        void CommitPending()
        {
            foreach (var c in pendingVolumeChapters)
                c.AssignVolume(currentVolume, MetadataConfidence.Heuristic);
            pendingVolumeChapters.Clear();
        }

        foreach (var chapter in chapters)
        {
            string? filePath = chapter.FullArchiveFilePath;
            if (string.IsNullOrEmpty(filePath))
            {
                Log.Warn($"File not found for chapter {chapter.ChapterNumber}, skipping.");
                continue;
            }

            try
            {
                CoverColor cover = await detector.DetectAsync(filePath, ct);
                if (cover == CoverColor.Missing)
                {
                    Log.Warn($"File not found for chapter {chapter.ChapterNumber}, skipping.");
                    continue;
                }

                if (cover == CoverColor.NoImages)
                    continue;

                bool isColor = cover == CoverColor.Color;

                if (isFirstChapter)
                {
                    isFirstChapter = false;
                    if (!isColor && currentVolume == 0)
                    {
                        Log.Info($"First chapter ({chapter.ChapterNumber}) has no color cover. Aborting heuristic.");
                        break;
                    }
                }
                else if (isColor && prevWasColor)
                {
                    Log.Info($"Consecutive color covers at chapter {chapter.ChapterNumber}. Aborting heuristic.");
                    break;
                }

                prevWasColor = isColor;

                if (isColor)
                {
                    // A new color cover closes the previous volume — commit it, then open the next.
                    CommitPending();
                    currentVolume++;
                    Log.Debug($"Color cover on chapter {chapter.ChapterNumber}. Starting volume {currentVolume}.");
                }

                if (currentVolume > 0)
                {
                    pendingVolumeChapters.Add(chapter);
                    if (pendingVolumeChapters.Count > MaxPlausibleVolumeChapters)
                    {
                        Log.Info($"Heuristic volume {currentVolume} exceeded {MaxPlausibleVolumeChapters} chapters without a new color cover; aborting to avoid a bogus volume.");
                        pendingVolumeChapters.Clear();
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Error in color heuristic for chapter {chapter.ChapterNumber}: {ex.Message}");
                if (currentVolume > 0)
                    pendingVolumeChapters.Add(chapter);
            }
        }

        // Commit the trailing volume. The size guard above guarantees it is plausibly sized.
        CommitPending();
    }
}
