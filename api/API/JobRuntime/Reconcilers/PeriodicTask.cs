namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Something <see cref="PeriodicTaskRunner"/> runs immediately and then every <paramref name="Interval"/>; each
/// <paramref name="Tick"/> gets a fresh DI scope. Registered by <c>AddReconciler</c> and <c>AddSchedule</c>.
/// </summary>
public sealed record PeriodicTask(string Name, TimeSpan Interval, Func<IServiceProvider, CancellationToken, Task> Tick);
