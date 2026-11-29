using API.JobRuntime.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// A reconciler whose tick is a scoped <typeparamref name="TScan"/>: each tick resolves it from that
/// tick's fresh scope, so its scoped dependencies (DbContexts, job store) arrive by constructor and
/// never outlive the tick. Subclasses only choose the interval.
/// </summary>
public abstract class ScopedReconciler<TScan>(IServiceScopeFactory scopeFactory, IConfiguration configuration)
    : Reconciler(scopeFactory, configuration) where TScan : IReconcilerScan
{
    protected sealed override Task TickAsync(IServiceProvider scope, CancellationToken ct) =>
        scope.GetRequiredService<TScan>().ScanAsync(ct);
}
