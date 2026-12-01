using Npgsql;
using Testcontainers.PostgreSql;

namespace API.Tests.Integration;

/// <summary>
/// Manages per-test Postgres database lifecycle. Each test creates an isolated database
/// (kenku_test_&lt;guid&gt;) and drops it in teardown. All tests in the run share one throwaway
/// Postgres container, started on first use and removed by Testcontainers when the process exits.
/// Set TEST_POSTGRES_CONNECTION_STRING to use an existing server instead of starting a container.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private static readonly Lazy<Task<string>> Server = new(StartServerAsync);

    private static async Task<string> StartServerAsync()
    {
        string? existing = Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION_STRING");
        if (existing is not null)
            return existing;

        var container = new PostgreSqlBuilder("postgres:15-alpine").Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;

    public async Task<string> CreateDatabaseAsync()
    {
        string name = $"kenku_test_{Guid.NewGuid():N}";
        await using var conn = new NpgsqlConnection(await Server.Value);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"CREATE DATABASE \"{name}\"";
        await cmd.ExecuteNonQueryAsync();
        return name;
    }

    public async Task DropDatabaseAsync(string name)
    {
        await using var conn = new NpgsqlConnection(await Server.Value);
        await conn.OpenAsync();
        await using var kill = conn.CreateCommand();
        kill.CommandText = $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{name}'";
        await kill.ExecuteNonQueryAsync();
        await using var drop = conn.CreateCommand();
        drop.CommandText = $"DROP DATABASE IF EXISTS \"{name}\"";
        await drop.ExecuteNonQueryAsync();
    }

    public string GetConnectionString(string dbName)
    {
        var b = new NpgsqlConnectionStringBuilder(Server.Value.Result) { Database = dbName };
        return b.ToString();
    }
}
