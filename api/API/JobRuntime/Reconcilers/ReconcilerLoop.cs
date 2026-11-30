using API.JobRuntime.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// The hosted loop for a scoped <typeparamref name="TReconciler"/>: each tick resolves it from that tick's
/// fresh scope, so its scoped dependencies (DbContexts, job store) arrive by constructor and never
/// outlive the tick. Registered with <c>AddReconciler&lt;TReconciler&gt;(interval)</c>.
/// </summary>
public sealed class ReconcilerLoop<TReconciler>(IServiceScopeFactory scopeFactory, IConfiguration configuration, TimeSpan interval)
    : Reconciler(scopeFactory, configuration) where TReconciler : IReconciler
{
    protected override TimeSpan Interval => interval;

    protected override Task TickAsync(IServiceProvider scope, CancellationToken ct) =>
        scope.GetRequiredService<TReconciler>().ReconcileAsync(ct);
}
