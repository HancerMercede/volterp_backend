using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace Volterp.Tests.Integration;

[Collection("VolterpApiFactory")]
public class ConfigurationTests
{
    // The files of the repository carry comments (the production one names the
    // variable of every secret), and the parser has to skip them.
    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip };

    [Fact]
    public async Task TheRaisedInstance_AnswersHealth()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().Should().Be("healthy");
    }

    [Fact]
    public void TheAppsettingsOfTheRepository_CarryTheLocalValues()
    {
        var appsettings = JsonDocument.Parse(RepositoryFile("Volterp.Api", "appsettings.json"), Options).RootElement;

        appsettings.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString()
            .Should().Contain("Host=localhost", "the database of the developer is the one the local instance reads");
        appsettings.GetProperty("Jwt").GetProperty("Key").GetString()
            .Should().NotBeNullOrWhiteSpace("the signing key of the local instance is in the file");
        appsettings.GetProperty("Encryption").GetProperty("MasterKey").GetString()
            .Should().NotBeNullOrWhiteSpace("the master key of the certificates is in the file");
    }

    [Fact]
    public void TheProductionAppsettings_NameTheEnvironmentVariablesThatCarryTheSecrets()
    {
        var production = RepositoryFile("Volterp.Api", "appsettings.Production.json");

        production.Should().ContainAll("Jwt__Key", "ConnectionStrings__DefaultConnection", "Encryption__MasterKey");
    }

    [Fact]
    public void TheProductionAppsettings_LeaveTheSecretsEmptySoTheEnvironmentHasToCarryThem()
    {
        var production = JsonDocument.Parse(RepositoryFile("Volterp.Api", "appsettings.Production.json"), Options).RootElement;

        production.GetProperty("Jwt").GetProperty("Key").GetString().Should().BeEmpty();
        production.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString().Should().BeEmpty();
        production.GetProperty("Encryption").GetProperty("MasterKey").GetString().Should().BeEmpty();
    }

    private static string RepositoryFile(string project, string file)
    {
        // The build can leave the test outside the repository (the output in
        // another disk), so the root of the repository travels with the
        // assembly.
        var root = typeof(ConfigurationTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RepositoryRoot")?.Value;

        var directory = new DirectoryInfo(root ?? Directory.GetCurrentDirectory());

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Volterp.slnx")))
            directory = directory.Parent;

        return File.ReadAllText(Path.Combine(directory!.FullName, project, file));
    }
}
