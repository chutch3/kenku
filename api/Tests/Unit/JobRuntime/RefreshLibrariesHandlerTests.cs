using API.LibraryServers.Interfaces;
using API.JobRuntime.Handlers;
using API.LibraryServers;
using API.Schema.JobsContext;
using API.Schema.LibraryContext;
using API.Schema.LibraryContext.LibraryConnectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

public class RefreshLibrariesHandlerTests
{
    private sealed class RecordingClient(LibraryType type, List<string> scanned) : ILibraryServerClient
    {
        public LibraryType Type => type;
        public Task ScanLibrariesAsync(LibraryConnector connector, CancellationToken ct)
        {
            scanned.Add($"{type}:{connector.BaseUrl}");
            return Task.CompletedTask;
        }
        public Task<bool> TestAsync(LibraryConnector connector, CancellationToken ct) => Task.FromResult(true);
    }

    [Fact]
    public async Task EveryConnector_IsScannedByTheClientForItsServerType()
    {
        List<string> scanned = [];
        string db = Guid.NewGuid().ToString();
        ServiceCollection services = new();
        services.AddDbContext<LibraryContext>(o => o.UseInMemoryDatabase(db));
        services.AddSingleton<ILibraryServerClient>(new RecordingClient(LibraryType.Kavita, scanned));
        services.AddSingleton<ILibraryServerClient>(new RecordingClient(LibraryType.Komga, scanned));
        await using ServiceProvider provider = services.BuildServiceProvider();
        using (IServiceScope seed = provider.CreateScope())
        {
            var ctx = seed.ServiceProvider.GetRequiredService<LibraryContext>();
            ctx.LibraryConnectors.Add(new LibraryConnector(LibraryType.Kavita, "http://kavita.test", "k"));
            ctx.LibraryConnectors.Add(new LibraryConnector(LibraryType.Komga, "http://komga.test", "k"));
            await ctx.SaveChangesAsync();
        }

        using (IServiceScope run = provider.CreateScope())
            await new RefreshLibrariesHandler(run.ServiceProvider.GetRequiredService<LibraryContext>(),
                    run.ServiceProvider.GetServices<ILibraryServerClient>())
                .ExecuteAsync(new Job(RefreshLibrariesHandler.Type, "{}", DateTime.UtcNow), default);

        Assert.Equal(["Kavita:http://kavita.test", "Komga:http://komga.test"], scanned.Order());
    }
}
