using API.JobRuntime.Interfaces;

namespace API.JobRuntime;

/// <summary>
/// Maps a job type to its handler. This is the trust boundary for triggers (AF6b): only registered types
/// can be enqueued or run — a user-supplied type is never executed unless it resolves to a known handler.
/// </summary>
public class HandlerRegistry(IEnumerable<JobHandlerRegistration> registrations)
{
    private readonly IReadOnlyDictionary<string, JobHandlerRegistration> _registrations =
        registrations.ToDictionary(r => r.JobType);

    public bool IsRegistered(string jobType) => _registrations.ContainsKey(jobType);

    /// <summary>Builds the handler for <paramref name="jobType"/> from <paramref name="scope"/>, or null if none is registered.</summary>
    public IJobHandler? Create(string jobType, IServiceProvider scope) =>
        _registrations.TryGetValue(jobType, out JobHandlerRegistration? registration) ? registration.Create(scope) : null;

    public IReadOnlyCollection<string> JobTypes => _registrations.Keys.ToArray();
}
