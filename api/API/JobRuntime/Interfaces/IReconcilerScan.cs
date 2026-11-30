namespace API.JobRuntime.Interfaces;

public interface IReconcilerScan
{
    Task ScanAsync(CancellationToken ct);
}
