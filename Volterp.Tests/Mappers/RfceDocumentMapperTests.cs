using FluentAssertions;
using Volterp.Application.Mappers;
using Volterp.Domain.Entities;
using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Xml;
using Xunit;

namespace Volterp.Tests.Mappers;

// The summary of a consumption invoice below RD$250,000: the projection of
// the invoice it summarizes, with the security code of the signature of that
// invoice.
public class RfceDocumentMapperTests
{
    private const string SecurityCode = "BoXjC8";

    [Fact]
    public void Map_CarriesTheNumberAndTheIssuerOfTheInvoiceItSummarizes()
    {
        var summary = RfceDocumentMapper.Map(Invoice(), SecurityCode);

        summary.Identity.ENCF.Should().Be("E320000000001");
        summary.Identity.TypeIncome.Should().Be(EcfTypeIncome.Operations);
        summary.Identity.PaymentType.Should().Be(EcfPaymentType.Cash);

        summary.Issuer.TaxId.Should().Be("10100000101");
        summary.Issuer.BusinessName.Should().Be("Distribuidora del Norte SRL");
        summary.Issuer.IssuedAt.Should().Be(new DateTime(2026, 11, 4));
    }

    [Fact]
    public void Map_CarriesTheAmountsOfTheInvoice()
    {
        var summary = RfceDocumentMapper.Map(Invoice(), SecurityCode);

        summary.Totals.TaxableTotal.Should().Be(1500m);
        summary.Totals.TaxableAtRate1.Should().Be(1000m);
        summary.Totals.TaxableAtRate2.Should().Be(500m);
        summary.Totals.ExemptTotal.Should().Be(100m);
        summary.Totals.ItbisTotal.Should().Be(260m);
        summary.Totals.ItbisAtRate1.Should().Be(180m);
        summary.Totals.ItbisAtRate2.Should().Be(80m);
        summary.Totals.Total.Should().Be(1860m);
    }

    [Fact]
    public void Map_CarriesTheSecurityCodeOfTheInvoiceItSummarizes()
    {
        // The code of the summary cannot travel inside the summary: the tag
        // that carries it is part of what the signature of the summary
        // covers. The one that travels is the code of the invoice.
        var summary = RfceDocumentMapper.Map(Invoice(), SecurityCode);

        summary.SecurityCode.Should().Be(SecurityCode);
    }

    [Fact]
    public void Map_CarriesTheBuyerOfTheInvoice()
    {
        var invoice = Invoice() with
        {
            Buyer = new EcfBuyer { TaxId = "101010101", BusinessName = "Cliente de Prueba SRL" }
        };

        var summary = RfceDocumentMapper.Map(invoice, SecurityCode);

        summary.Buyer.Should().NotBeNull();
        summary.Buyer!.TaxId.Should().Be("101010101");
        summary.Buyer.BusinessName.Should().Be("Cliente de Prueba SRL");
    }

    [Fact]
    public void Map_LeavesTheBuyerOutWhenTheInvoiceHasNoIdentifiedBuyer()
    {
        // The buyer of a consumption invoice is not always identified, and
        // the area of the buyer is a conditional one.
        var invoice = Invoice() with { Buyer = new EcfBuyer() };

        var summary = RfceDocumentMapper.Map(invoice, SecurityCode);

        summary.Buyer.Should().BeNull();
    }

    [Fact]
    public void Map_LeavesTheAmountsThatDoNotApplyOut()
    {
        var summary = RfceDocumentMapper.Map(Invoice(), SecurityCode);

        summary.Totals.TaxableAtRate3.Should().BeNull();
        summary.Totals.ItbisAtRate3.Should().BeNull();
        summary.Totals.NonBillableTotal.Should().BeNull();
        summary.Totals.PeriodTotal.Should().BeNull();
    }

    [Fact]
    public void Map_RefusesADocumentThatIsNotAConsumptionInvoice()
    {
        var invoice = Invoice() with { DocumentType = EcfDocumentType.FiscalCredit };

        var act = () => RfceDocumentMapper.Map(invoice, SecurityCode);

        act.Should().Throw<InvalidOperationException>().WithMessage("*summary*");
    }

    [Fact]
    public void Map_RefusesADocumentWithoutTheSecurityCodeOfTheInvoice()
    {
        var act = () => RfceDocumentMapper.Map(Invoice(), " ");

        act.Should().Throw<ArgumentException>();
    }

    // The invoice a consumption invoice becomes: the summary is built from
    // it and not from the sale, so the two cannot say different amounts.
    private static EcfDocument Invoice()
    {
        var sale = new Sale
        {
            CompanyId = Guid.NewGuid(),
            DocumentType = EcfDocumentType.Consumer,
            CreatedAt = new DateTime(2026, 11, 4)
        };

        sale.AddItem(Guid.NewGuid(), "Café molido", 1, 1000m, TaxCode.ItbisTasa1);
        sale.AddItem(Guid.NewGuid(), "Licuadora", 1, 500m, TaxCode.ItbisTasa2);
        sale.AddItem(Guid.NewGuid(), "Pan integral", 1, 100m, TaxCode.Exento);

        var company = new Company
        {
            Id = sale.CompanyId,
            Name = "Distribuidora del Norte",
            LegalName = "Distribuidora del Norte SRL",
            TaxId = "10100000101",
            Address = "Calle Principal 1, Santo Domingo"
        };

        return SaleEcfDocumentMapper.Map(
            sale,
            company,
            new IssuerIdentity("10100000101", "Distribuidora del Norte SRL"),
            new EcfIssuance
            {
                ENCF = "E320000000001",
                SignedAt = new DateTime(2026, 11, 4, 10, 30, 0)
            });
    }
}
