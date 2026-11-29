namespace API.JobRuntime.Interfaces;

/// <summary>One reconciler pass, resolved from a fresh DI scope each tick by a <see cref="Reconcilers.ScopedReconciler{TScan}"/>.</summary>
public interface IReconcilerScan
{
    Task ScanAsync(CancellationToken ct);
}
