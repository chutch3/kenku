namespace API.JobRuntime.Interfaces;

/// <summary>
/// One reconciler pass: compares what should be true with what is, and enqueues jobs for the difference.
/// Resolved from a fresh DI scope on every tick of its <see cref="Reconcilers.ReconcilerLoop{TReconciler}"/>,
/// so scoped dependencies arrive by constructor.
/// </summary>
public interface IReconciler
{
    /// <returns>The number of jobs enqueued.</returns>
    Task<int> ReconcileAsync(CancellationToken ct);
}
