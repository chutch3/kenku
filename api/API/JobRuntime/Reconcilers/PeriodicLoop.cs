using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// The one hosted loop behind every reconciler (<c>AddReconciler</c>) and scheduled job (<c>AddSchedule</c>).
/// Runs <see cref="TickAsync"/> immediately and then every <see cref="Interval"/>; each tick gets a fresh DI
/// scope, so scoped dependencies (DbContexts, job store) never outlive it. A failing tick is logged and the
/// loop carries on; the loop does not run at all under test (<c>Kenku:RunStartup=false</c>).
/// </summary>
public sealed class PeriodicLoop(IServiceScopeFactory scopeFactory, IConfiguration configuration, string name,
    TimeSpan interval, Func<IServiceProvider, CancellationToken, Task> tick) : BackgroundService
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(PeriodicLoop));

    public string Name => name;
    public TimeSpan Interval => interval;

    public async Task TickAsync(CancellationToken ct)
    {
        using IServiceScope scope = scopeFactory.CreateScope();
        await tick(scope.ServiceProvider, ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Kenku:RunStartup", true))
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try { await TickAsync(stoppingToken); }
            catch (OperationCanceledException) { break; }
            catch (Exception e) { Log.Error($"{name} error", e); }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
