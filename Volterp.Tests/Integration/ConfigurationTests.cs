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
    public void TheAppsettingsOfTheRepository_CarryNoSecret()
    {
        var appsettings = JsonDocument.Parse(RepositoryFile("Volterp.Api", "appsettings.json")).RootElement;

        appsettings.TryGetProperty("ConnectionStrings", out _)
            .Should().BeFalse("the password of the database is not in the repository");
        appsettings.TryGetProperty("Encryption", out _)
            .Should().BeFalse("the master key of the certificates is not in the repository");
        appsettings.GetProperty("Jwt").TryGetProperty("Key", out _)
            .Should().BeFalse("the signing key is not in the repository");
    }

    [Fact]
    public void TheProductionAppsettings_NameTheEnvironmentVariablesThatCarryTheSecrets()
    {
        var production = RepositoryFile("Volterp.Api", "appsettings.Production.json");

        production.Should().ContainAll("Jwt__Key", "ConnectionStrings__DefaultConnection", "Encryption__MasterKey");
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
