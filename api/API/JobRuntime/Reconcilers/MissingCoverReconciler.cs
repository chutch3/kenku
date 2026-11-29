using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>Periodically runs <see cref="MissingCoverScanner"/> so a series without a cached cover gets one.</summary>
public class MissingCoverReconciler(IServiceScopeFactory scopeFactory, IConfiguration configuration)
    : ScopedReconciler<MissingCoverScanner>(scopeFactory, configuration)
{
    protected override TimeSpan Interval => TimeSpan.FromHours(6);
}
