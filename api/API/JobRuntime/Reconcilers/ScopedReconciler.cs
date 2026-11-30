using API.JobRuntime.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// The hosted loop for a scoped <typeparamref name="TScan"/>: each tick resolves it from that tick's
/// fresh scope, so its scoped dependencies (DbContexts, job store) arrive by constructor and never
/// outlive the tick. Registered with <c>AddReconciler&lt;TScan&gt;(interval)</c>.
/// </summary>
public sealed class ScopedReconciler<TScan>(IServiceScopeFactory scopeFactory, IConfiguration configuration, TimeSpan interval)
    : Reconciler(scopeFactory, configuration) where TScan : IReconcilerScan
{
    protected override TimeSpan Interval => interval;

    protected override Task TickAsync(IServiceProvider scope, CancellationToken ct) =>
        scope.GetRequiredService<TScan>().ScanAsync(ct);
}
