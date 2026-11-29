using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Volterp.Api.Helpers;
using Xunit;

namespace Volterp.Tests.Services;

public class ConfigurationTests
{
    [Fact]
    public void ValidateRequiredSecrets_WithoutTheSecrets_SaysWhichOneIsMissing()
    {
        var configuration = ConfigurationOf(new Dictionary<string, string?>());

        var act = () => ServiceExtensions.ValidateRequiredSecrets(configuration);

        var message = act.Should().Throw<InvalidOperationException>().Which.Message;
        message.Should().ContainAll("Jwt:Key", "ConnectionStrings:DefaultConnection", "Encryption:MasterKey");
        message.Should().ContainAll("Jwt__Key", "ConnectionStrings__DefaultConnection", "Encryption__MasterKey");
    }

    [Fact]
    public void ValidateRequiredSecrets_WithoutTheJwtKey_SaysOnlyThatOne()
    {
        var configuration = ConfigurationOf(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=volterp;Username=volterp;Password=tests;Port=5432",
            ["Encryption:MasterKey"] = "Vm9sdGVycERldk1hc3RlcktleV8yMDI2XzMyYnl0ZXM="
        });

        var act = () => ServiceExtensions.ValidateRequiredSecrets(configuration);

        var message = act.Should().Throw<InvalidOperationException>().Which.Message;
        message.Should().Contain("Jwt:Key");
        message.Should().NotContain("Encryption:MasterKey");
    }

    [Fact]
    public void ValidateRequiredSecrets_WithAJwtKeyThatIsTooShort_SaysHowLongItHasToBe()
    {
        var configuration = ConfigurationOf(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "too-short",
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=volterp;Username=volterp;Password=tests;Port=5432",
            ["Encryption:MasterKey"] = "Vm9sdGVycERldk1hc3RlcktleV8yMDI2XzMyYnl0ZXM="
        });

        var act = () => ServiceExtensions.ValidateRequiredSecrets(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*32 characters*");
    }

    [Fact]
    public void ValidateRequiredSecrets_WithEverySecret_DoesNotThrow()
    {
        var configuration = ConfigurationOf(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "signing-key-of-the-test-suite-with-more-than-32-characters",
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=volterp;Username=volterp;Password=tests;Port=5432",
            ["Encryption:MasterKey"] = "Vm9sdGVycERldk1hc3RlcktleV8yMDI2XzMyYnl0ZXM="
        });

        var act = () => ServiceExtensions.ValidateRequiredSecrets(configuration);

        act.Should().NotThrow();
    }

    private static IConfiguration ConfigurationOf(Dictionary<string, string?> values)
        => new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
