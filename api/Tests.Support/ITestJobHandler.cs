using API.JobRuntime.Interfaces;

namespace API.Tests;

/// <summary>A test handler that names its own job type, so the test app can register it as that type's handler.</summary>
public interface ITestJobHandler : IJobHandler
{
    string JobType { get; }
}
