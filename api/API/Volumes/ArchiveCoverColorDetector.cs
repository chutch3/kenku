using System.IO.Compression;
using log4net;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace API.Volumes;

/// <summary>Looks at the first image of a .cbz (the cover, if one is named so) and measures how colourful it is.</summary>
public class ArchiveCoverColorDetector : ICoverColorDetector
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ArchiveCoverColorDetector));

    public async Task<CoverColor> DetectAsync(string archivePath, CancellationToken ct)
    {
        if (!File.Exists(archivePath))
            return CoverColor.Missing;

        using var archive = ZipFile.OpenRead(archivePath);
        var images = archive.Entries
            .Where(e => e.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => Path.GetFileNameWithoutExtension(e.FullName).Equals("cover", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(e => e.FullName)
            .ToList();

        if (images.Count == 0)
            return CoverColor.NoImages;

        using var stream = images[0].Open();
        using var image = await Image.LoadAsync<Rgb24>(stream, ct);
        image.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(200, 200), Mode = ResizeMode.Max }));

        long colorDiffSum = 0;
        int pixelCount = image.Width * image.Height;
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                Span<Rgb24> row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                {
                    ref Rgb24 pixel = ref row[x];
                    colorDiffSum += Math.Abs(pixel.R - pixel.G) +
                                    Math.Abs(pixel.G - pixel.B) +
                                    Math.Abs(pixel.B - pixel.R);
                }
            }
        });

        double avgDiff = (double)colorDiffSum / pixelCount;
        Log.Debug($"Cover of {Path.GetFileName(archivePath)}: avgDiff={avgDiff:F2}.");
        return avgDiff > 10 ? CoverColor.Color : CoverColor.Grayscale;
    }
}
