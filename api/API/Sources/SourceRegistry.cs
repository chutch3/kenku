namespace API.Sources;

public class SourceRegistry(IEnumerable<SeriesSource> sources)
{
    private readonly SeriesSource[] _sources = sources.ToArray();

    public IReadOnlyList<SeriesSource> All => _sources;

    public SeriesSource? Find(string name) =>
        _sources.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public bool Contains(string name) => Find(name) is not null;
}
