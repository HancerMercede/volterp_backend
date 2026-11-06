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
        // ASSERT — S1's default chart, the one the owner may replace.
        DefaultChart.Entries.Select(e => (e.Code, e.Name, e.AccountType)).Should().BeEquivalentTo(new[]
        {
            ("1101", "Efectivo y equivalentes", AccountType.Asset),
            ("1102", "Cuentas por cobrar", AccountType.Asset),
            ("1300", "Compras de mercaderías", AccountType.Asset),
            ("2101", "Cuentas por pagar", AccountType.Liability),
            ("2102", "ITBIS por pagar", AccountType.Liability),
            ("3001", "Utilidades retenidas", AccountType.Equity),
            ("4011", "Ventas de mercaderías", AccountType.Income),
            ("5011", "Costo de ventas", AccountType.Expense)
        });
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
