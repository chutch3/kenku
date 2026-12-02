
namespace API.Platform.Jobs;

/// <summary>A job type and how to build its handler from the job's own DI scope. Registered by <c>AddJobHandler</c>.</summary>
public sealed record JobHandlerRegistration(string JobType, Func<IServiceProvider, IJobHandler> Create);
