using API.Schema.LibraryContext.LibraryConnectors;
using API.Library;
using API;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit;

public class LibraryServerRegistrationTests
{
    [Fact]
    public void AClientIsRegisteredForEveryLibraryServerType()
    {
        using ServiceProvider provider = new ServiceCollection().AddKenkuServices().BuildServiceProvider();

        Assert.Equal(Enum.GetValues<LibraryType>().Order(),
            provider.GetServices<ILibraryServerClient>().Select(c => c.Type).Order());
    }
}
