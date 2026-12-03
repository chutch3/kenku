using System.Text.Json;
using API.Library;
using API.Schema.LibraryContext.LibraryConnectors;
using API.Schema.SeriesContext;

namespace API.Tests.Unit.Library;

public class LibraryMapperTests
{
    [Fact]
    public void LibraryConnector_NeverExposesItsCredentials()
    {
        LibraryConnector connector = new(LibraryType.Komga, "http://komga:25600/", "super-secret-api-key");

        API.Library.Dtos.LibraryConnector dto = connector.ToDto();

        Assert.DoesNotContain("super-secret-api-key", JsonSerializer.Serialize(dto));
        Assert.Equal(LibraryType.Komga, dto.Type);
        Assert.Equal("http://komga:25600", dto.BaseUrl);
        Assert.Equal(connector.Key, dto.Key);
    }

    [Fact]
    public void FileLibrary_CarriesPathAndName()
    {
        FileLibrary library = new("/data/manga", "Manga");

        API.Library.Dtos.FileLibrary dto = library.ToDto();

        Assert.Equal(library.Key, dto.Key);
        Assert.Equal("/data/manga", dto.BasePath);
        Assert.Equal("Manga", dto.LibraryName);
    }
}
