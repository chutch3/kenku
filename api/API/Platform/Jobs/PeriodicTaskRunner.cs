using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using API;

namespace API.Platform.Jobs;

/// <summary>
/// The one hosted service behind every reconciler and scheduled job: runs each registered
/// <see cref="PeriodicTask"/> in its own loop, each tick in a fresh DI scope so scoped dependencies (DbContexts,
/// job store) never outlive it. A failing tick is logged and that task carries on; the other tasks are
/// unaffected. Nothing runs under test (<c>Kenku:RunStartup=false</c>).
/// </summary>
public sealed class PeriodicTaskRunner(IEnumerable<PeriodicTask> tasks, IServiceScopeFactory scopeFactory,
    IConfiguration configuration) : BackgroundService
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(PeriodicTaskRunner));

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        configuration.GetValue("Kenku:RunStartup", true)
            ? Task.WhenAll(tasks.Select(task => RunAsync(task, stoppingToken)))
            : Task.CompletedTask;

    private async Task RunAsync(PeriodicTask task, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = scopeFactory.CreateScope();
                await task.Tick(scope.ServiceProvider, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e) { Log.Error($"{task.Name} error", e); }

            try { await Task.Delay(task.Interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
