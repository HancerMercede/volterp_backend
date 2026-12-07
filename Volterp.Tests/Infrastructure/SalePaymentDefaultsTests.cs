using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Infrastructure;

// The two facts the format 607 needs have a default in the model: the
// migration seeds the sales that are already there with it, and a sale that
// does not name them keeps it. A default that is not in the model leaves
// those sales with a value that belongs to no form of payment.
public class SalePaymentDefaultsTests
{
    private static VolterpDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseNpgsql("Host=localhost;Database=volterp;Username=volterp;Password=temppassword123;Port=5432")
            .Options;

        return new VolterpDbContext(options);
    }

    [Fact]
    public void ThePaymentMethodOfTheSaleDefaultsToCash()
    {
        using var context = Context();

        var property = context.Model.FindEntityType(typeof(Sale))!
            .FindProperty(nameof(Sale.PaymentMethod))!;

        Convert.ToInt32(property.GetDefaultValue()).Should().Be((int)PaymentMethod.Cash,
            "the sales that are already there have to stay reportable: the format 607 needs the form they were paid in.");
        property.IsNullable.Should().BeFalse();
        property.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the form of payment: the value the operator chose has to reach the database.");
    }

    [Fact]
    public void TheIncomeTypeOfTheSaleDefaultsToOperatingIncome()
    {
        using var context = Context();

        var property = context.Model.FindEntityType(typeof(Sale))!
            .FindProperty(nameof(Sale.IncomeType))!;

        Convert.ToInt32(property.GetDefaultValue()).Should().Be((int)IncomeType.OperatingIncome,
            "the sales that are already there have to stay reportable: the format 607 needs the type of income they are.");
        property.IsNullable.Should().BeFalse();
        property.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the type of income: the value the operator chose has to reach the database.");
    }

    [Fact]
    public void EveryFormOfPaymentAndEveryTypeOfIncomeIsACasillaOfThe607()
    {
        Enum.GetValues<PaymentMethod>().Select(value => (int)value).OrderBy(value => value)
            .Should().BeEquivalentTo(new[] { 17, 18, 19, 20, 21, 22, 23 },
                "the values are the casillas of the format 607: the seven forms of payment go in 17 to 23.");
        Enum.GetValues<IncomeType>().Select(value => (int)value).OrderBy(value => value)
            .Should().BeEquivalentTo(new[] { 1, 2, 3, 4, 5, 6 },
                "the values are the casillas of the format 607: the six types of income go in 1 to 6.");
    }
}
