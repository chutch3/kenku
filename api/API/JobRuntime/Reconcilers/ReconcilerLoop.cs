using API.JobRuntime.Interfaces;
using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// The hosted loop behind every reconciler, registered with <c>AddReconciler&lt;TReconciler&gt;(interval)</c>.
/// Each tick resolves <typeparamref name="TReconciler"/> from a fresh DI scope, so its scoped dependencies
/// (DbContexts, job store) arrive by constructor and never outlive the tick. A failing tick is logged and the
/// loop carries on; the loop does not run at all under test (<c>Kenku:RunStartup=false</c>).
/// </summary>
public sealed class ReconcilerLoop<TReconciler>(IServiceScopeFactory scopeFactory, IConfiguration configuration, TimeSpan interval)
    : BackgroundService where TReconciler : IReconciler
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(TReconciler));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Kenku:RunStartup", true))
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<TReconciler>().ReconcileAsync(stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e) { Log.Error($"{typeof(TReconciler).Name} error", e); }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
