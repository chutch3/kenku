using API.LibraryServers.Interfaces;
using API.Controllers;
using API.Controllers.Requests;
using API.LibraryServers;
using API.Schema.LibraryContext;
using API.Schema.LibraryContext.LibraryConnectors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Unit.Controllers;

public class LibraryConnectorControllerTests
{
    private sealed class FixedClient(LibraryType type, bool accepts) : ILibraryServerClient
    {
        public LibraryType Type => type;
        public Task ScanLibrariesAsync(LibraryConnector connector, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> TestAsync(LibraryConnector connector, CancellationToken ct) => Task.FromResult(accepts);
    }

    private readonly LibraryContext _context = new(new DbContextOptionsBuilder<LibraryContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private LibraryConnectorController Controller(bool accepts) =>
        new(_context, [new FixedClient(LibraryType.Kavita, accepts), new FixedClient(LibraryType.Komga, accepts)])
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    [Fact]
    public async Task CreateKavita_SavesTheConnector_WhenKavitaAcceptsTheKey()
    {
        var result = await Controller(accepts: true).CreateKavita(new CreateKavitaRecord { Url = "http://kavita.test", ApiKey = "k" });

        Assert.IsType<Created<string>>(result.Result);
        Assert.Equal(LibraryType.Kavita, (await _context.LibraryConnectors.SingleAsync()).LibraryType);
    }

    [Fact]
    public async Task CreateKomga_IsUnauthorized_AndSavesNothing_WhenKomgaRejectsTheKey()
    {
        var result = await Controller(accepts: false).CreateKomga(new CreateKomgaRecord { Url = "http://komga.test", ApiKey = "bad" });

        Assert.IsType<UnauthorizedHttpResult>(result.Result);
        Assert.Empty(await _context.LibraryConnectors.ToListAsync());
    }
}
