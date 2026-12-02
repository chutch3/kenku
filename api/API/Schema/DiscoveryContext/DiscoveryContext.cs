using Microsoft.EntityFrameworkCore;
using API.Schema;

namespace API.Schema.DiscoveryContext;

public class DiscoveryContext(DbContextOptions<DiscoveryContext> options) : KenkuBaseContext<DiscoveryContext>(options)
{
    public DbSet<DiscoveryPost> Posts { get; set; }
}
