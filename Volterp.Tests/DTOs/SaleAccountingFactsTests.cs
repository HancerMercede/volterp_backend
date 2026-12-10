using FluentAssertions;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Xunit;

namespace Volterp.Tests.DTOs;

// The accounting facts of the sale: the form it was paid in, the type of
// income and the annulment of the document. They are for the reports of the
// DGII and for the screen of the accounting module; the screens of the
// business do not show them, but the DTO of the sale carries them so the
// accounting module can read them.
public class SaleAccountingFactsTests
{
    [Fact]
    public void TheDtoOfTheSale_CarriesTheAccountingFactsOfTheDocument()
    {
        // ARRANGE
        var sale = new Sale
        {
            Id = Guid.NewGuid(),
            PaymentMethod = PaymentMethod.CreditSale,
            IncomeType = IncomeType.FinancialIncome,
            AnnulmentType = AnnulmentType.ProductReturn,
            AnnulmentDate = new DateOnly(2026, 12, 10)
        };

        // ACT
        var dto = new SaleDto();
        dto.MapFrom(sale);

        // ASSERT
        dto.PaymentMethod.Should().Be(PaymentMethod.CreditSale);
        dto.IncomeType.Should().Be(IncomeType.FinancialIncome);
        dto.AnnulmentType.Should().Be(AnnulmentType.ProductReturn);
        dto.AnnulmentDate.Should().Be(new DateOnly(2026, 12, 10));
    }
}
