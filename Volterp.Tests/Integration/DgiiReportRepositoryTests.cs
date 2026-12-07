using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Xunit;

namespace Volterp.Tests.Integration;

// The reader of the 607 takes the paper of the month. A sale whose paper
// document was replaced by an e-CF (the contingency) is not in it: the e-CF
// is the valid document and the DGII already has it, so reporting both would
// be a double report.
public class DgiiReportRepositoryTests
{
    [Fact]
    public async Task TheReaderOfTheMonth_TakesThePaperAndLeavesOutTheContingencyThatBecameElectronic()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();

        context.Companies.Add(new Company
        {
            Id = companyId,
            Name = "Test Company",
            TaxId = "130862346",
            Address = "1 A Street",
            LegalName = "Test Company Legal",
            Email = "a@company.test",
            Phone = "809-555-1234",
            IsActive = true
        });

        var paperSale = NewSale(companyId, "V-1");
        context.Sales.Add(paperSale);
        context.NormalFiscalDocuments.Add(NewPaperDocument(companyId, paperSale, "B0200000001"));

        var contingencySale = NewSale(companyId, "V-2");
        context.Sales.Add(contingencySale);
        context.NormalFiscalDocuments.Add(NewPaperDocument(companyId, contingencySale, "B0200000002"));
        context.ElectronicInvoices.Add(new ElectronicInvoice
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            SaleId = contingencySale.Id,
            ENCF = "E3200000001",
            DocumentType = EcfDocumentType.Consumer,
            IssuerTaxId = "130862346",
            Subtotal = 1000m,
            Itbis = 180m,
            Total = 1180m
        });

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales607SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0200000001",
            "the paper document that the e-CF replaced is not reported: the DGII already has the e-CF.");
    }

    private static Sale NewSale(Guid companyId, string code) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        Code = code,
        BusinessDate = new DateOnly(2026, 11, 15),
        Status = SaleStatus.Completed,
        DocumentType = EcfDocumentType.Consumer,
        Subtotal = 1000m,
        Itbis = 180m,
        Total = 1180m
    };

    private static NormalFiscalDocument NewPaperDocument(Guid companyId, Sale sale, string number) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        SaleId = sale.Id,
        Number = number,
        DocumentType = NormalFiscalDocumentType.Consumer,
        IssuerTaxId = "130862346",
        Subtotal = 1000m,
        Itbis = 180m,
        Total = 1180m,
        IssuedAt = DateTime.UtcNow
    };
}
