using API.Schema.LibraryContext.LibraryConnectors;
using API.Schema;
using Microsoft.EntityFrameworkCore;

namespace API.Schema.LibraryContext;

public class LibraryContext(DbContextOptions<LibraryContext> options) : KenkuBaseContext<LibraryContext>(options)
{
    public DbSet<LibraryConnector> LibraryConnectors { get; set; }
}