using FluentAssertions;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The default chart every company starts with (S1): the runtime seeding and the migration agree.</summary>
public class DefaultChartTests
{
    [Fact]
    public void DefaultChart_ContainsTheExpectedAccounts()
    {
        // ASSERT
        DefaultChart.Entries.Select(e => e.Code).Should().BeEquivalentTo(
            new[] { "1101", "1102", "1300", "2101", "2102", "3001", "4011", "5011" });

        DefaultChart.Entries.Single(e => e.Code == "1101").AccountType.Should().Be(AccountType.Asset);
        DefaultChart.Entries.Single(e => e.Code == "1102").AccountType.Should().Be(AccountType.Asset);
        DefaultChart.Entries.Single(e => e.Code == "1300").AccountType.Should().Be(AccountType.Asset);
        DefaultChart.Entries.Single(e => e.Code == "2101").AccountType.Should().Be(AccountType.Liability);
        DefaultChart.Entries.Single(e => e.Code == "2102").AccountType.Should().Be(AccountType.Liability);
        DefaultChart.Entries.Single(e => e.Code == "3001").AccountType.Should().Be(AccountType.Equity);
        DefaultChart.Entries.Single(e => e.Code == "4011").AccountType.Should().Be(AccountType.Income);
        DefaultChart.Entries.Single(e => e.Code == "5011").AccountType.Should().Be(AccountType.Expense);
    }

    [Fact]
    public void DefaultChart_CreateFor_MaterializesAnActivePostableAccountPerEntry()
    {
        // ACT
        var accounts = DefaultChart.CreateFor(Guid7TestValues.CompanyA, Guid7TestValues.UserA).ToList();

        // ASSERT
        accounts.Should().HaveCount(DefaultChart.Entries.Count);
        accounts.Should().OnlyContain(a => a.CompanyId == Guid7TestValues.CompanyA);
        accounts.Should().OnlyContain(a => a.IsActive && a.IsPostable);
        accounts.Should().OnlyContain(a => a.ParentId == null);
        accounts.Should().OnlyContain(a => a.CreatedBy == Guid7TestValues.UserA);
    }
}
