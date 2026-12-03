namespace API.Volumes;

/// <summary>What a chapter archive's cover looks like, as far as the colour heuristic cares.</summary>
public enum CoverColor
{
    Missing,
    NoImages,
    Color,
    Grayscale
}

/// <summary>Reads a chapter archive's cover and says whether it is a colour image. Throws if the archive is unreadable.</summary>
public interface ICoverColorDetector
{
    Task<CoverColor> DetectAsync(string archivePath, CancellationToken ct);
}
