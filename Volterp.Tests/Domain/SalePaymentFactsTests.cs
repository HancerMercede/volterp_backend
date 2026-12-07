using FluentAssertions;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Xunit;

namespace Volterp.Tests.Domain;

public class SalePaymentFactsTests
{
    [Fact]
    public void ANewSale_IsPaidInCashAndItsIncomeIsOperating()
    {
        // ARRANGE
        var sale = new Sale();

        // ASSERT
        sale.PaymentMethod.Should().Be(PaymentMethod.Cash,
            "the format 607 reports the sale in the payment casilla it was paid in, and cash is the one the counter uses.");
        sale.IncomeType.Should().Be(IncomeType.OperatingIncome,
            "the type of income of the format 607 is operating income unless the sale says another.");
    }
}
