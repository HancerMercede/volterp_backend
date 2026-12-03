using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Swashbuckle.AspNetCore.Swagger;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>
/// The document of the API: it has to be generated even with the endpoints that
/// receive a file, because Swashbuckle cannot describe an IFormFile on its own
/// and the whole document falls with it.
///
/// The Swagger middleware only runs in Development, so the document is asked
/// for to the generator itself and not through the route.
/// </summary>
[Collection("VolterpApiFactory")]
public class SwaggerDocumentTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public SwaggerDocumentTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public void TheDocumentIsGenerated()
    {
        var document = Document();

        document.Should().NotBeNull();
    }

    [Fact]
    public void TheDocumentHasTheEndpointsOfTheApi()
    {
        var document = Document();

        document.Paths.Keys.Should().Contain(path => path.Contains("journal-entries"));
    }

    [Fact]
    public void TheReceptionEndpointsAreNotInTheDocument()
    {
        // Swashbuckle cannot describe an IFormFile: while the reception
        // endpoints of the DGII are in the explorer the whole document falls and
        // the Swagger UI does not load.
        var document = Document();

        document.Paths.Keys.Should().NotContain(path => path.Contains("recepcion/api/ecf"));
    }

    private Microsoft.OpenApi.Models.OpenApiDocument Document()
    {
        using var scope = _factory.Services.CreateScope();

        var provider = scope.ServiceProvider.GetRequiredService<ISwaggerProvider>();

        return provider.GetSwagger("v1");
    }
}
