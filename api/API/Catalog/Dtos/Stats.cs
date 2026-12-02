namespace API.Catalog.Dtos;

public sealed record Stats(int NumberSeries, int NumberChapters, int MissingChapters, int DownloadedChapters, int SentNotifications, int ActionsTaken, int NumberAuthors, int NumberTags);