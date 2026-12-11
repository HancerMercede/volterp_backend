using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Volterp.Tests.Infrastructure;
using Xunit;

namespace Volterp.Tests.Integration;

// The screen of the period of the front calls the readers of the reports of
// the DGII. One of them filtered a 'timestamp with time zone' column with a
// DateOnly, and Entity Framework sent the parameter with Kind=Unspecified:
// Npgsql refused it and the screen showed the red banner
// ("Cannot write DateTime with Kind=Unspecified to PostgreSQL type
// 'timestamp with time zone', only UTC is supported").
//
// This probe runs the readers against a real Postgres, because SQLite has no
// 'timestamp with time zone' and would not reproduce it.
public class DgiiReportRepositoryAgainstPostgresTests
{
    [PostgresFact]
    public async Task TheReadersOfThePeriodRunAgainstPostgresAndBringTheRowsOfThePeriod()
    {
        var databaseName = PostgresSettings.DisposableDatabaseName();

        await PostgresSettings.CreateDisposableDatabaseAsync(databaseName);

        try
        {
            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseNpgsql(PostgresSettings.ConnectionStringOf(databaseName))
                .Options;

            await using var context = new VolterpDbContext(options);

            await context.Database.MigrateAsync();

            var companyId = Guid.CreateVersion7();
            context.Companies.Add(NewCompany(companyId));

            // The sale of the period, on paper: the 607 takes it.
            var sale = NewSale(companyId, "V-0001", new DateOnly(2026, 11, 15));
            context.Sales.Add(sale);
            context.NormalFiscalDocuments.Add(NewPaperDocument(companyId, sale, "B0200000001"));

            // The purchase of the period: the 606 takes it.
            context.Purchases.Add(NewPurchase(companyId, "C-0001", new DateOnly(2026, 11, 15)));

            // The e-CF the taxpayer received in the period: the reader of the
            // documents that stayed out of the file filters it by the day it
            // was received, and that day is a 'timestamp with time zone'.
            context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 11, 14)),
                "E310000000001"));

            await context.SaveChangesAsync();

            var repository = new DgiiReportRepository(context);

            var from = new DateOnly(2026, 11, 1);
            var to = new DateOnly(2026, 11, 30);

            var sales607 = await repository.GetSales607SourcesAsync(companyId, from, to);
            var sales608 = await repository.GetSales608SourcesAsync(companyId, from, to);
            var sales606 = await repository.GetSales606SourcesAsync(companyId, from, to);
            var received = await repository.GetReceivedElectronicInvoiceSourcesAsync(companyId);
            var excludedPurchases = await repository.GetExcludedPurchasesAsync(companyId, from, to);
            var excludedReceived = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                companyId, from, to);

            sales607.Should().ContainSingle(
                "the paper document of the sale of the period is a row of the 607");
            sales607[0].DocumentNumber.Should().Be("B0200000001");

            sales608.Should().BeEmpty("nothing was annulled in the period");

            sales606.Should().ContainSingle(
                "the completed purchase of the period is a row of the 606");
            sales606[0].DocumentNumber.Should().Be("B0100000001");

            received.Should().ContainSingle("the e-CF the taxpayer received is read");

            excludedPurchases.Should().BeEmpty("the purchase of the period has its document");

            excludedReceived.Should().ContainSingle(
                "the e-CF that does not read stays out of the file, and the accountant has to know it");
            excludedReceived[0].DocumentNumber.Should().Be("E310000000001");
            excludedReceived[0].ReceivedDate.Should().Be(new DateOnly(2026, 11, 14),
                "the period of a document that stayed out is the month it was received");

            // The next period has nothing of this one: the filter is the day
            // the document was received.
            var nextPeriod = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                companyId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

            nextPeriod.Should().BeEmpty("the document was received in November, not in December");
        }
        finally
        {
            await PostgresSettings.DropDisposableDatabaseAsync(databaseName);
        }
    }

    // The edges of the period are the edges of its days: the last instant of
    // the last day is inside it, and the first instant of the next day is
    // outside it. Nothing said that before, so a filter that moved the bound
    // by a day (or that took the day before) passed the whole suite.
    [PostgresFact]
    public async Task TheEdgesOfThePeriodAreTheEdgesOfItsDays()
    {
        var databaseName = PostgresSettings.DisposableDatabaseName();

        await PostgresSettings.CreateDisposableDatabaseAsync(databaseName);

        try
        {
            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseNpgsql(PostgresSettings.ConnectionStringOf(databaseName))
                .Options;

            await using var context = new VolterpDbContext(options);

            await context.Database.MigrateAsync();

            var companyId = Guid.CreateVersion7();
            context.Companies.Add(NewCompany(companyId));

            // The last instant of the last day of the period: it is inside it.
            context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 11, 30)),
                "E310000000010",
                receivedAt: LastInstantOf(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc))));

            // The first instant of the day after the period: it is outside it.
            context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 12, 1)),
                "E310000000011",
                receivedAt: new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)));

            // The last instant of the day before the period: it is outside it.
            context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
                companyId,
                ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 10, 31)),
                "E310000000012",
                receivedAt: LastInstantOf(new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc))));

            await context.SaveChangesAsync();

            var repository = new DgiiReportRepository(context);

            var inside = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

            inside.Should().ContainSingle(
                "the last day of the period is inside it, and the days around it are not");
            inside[0].DocumentNumber.Should().Be("E310000000010");
            inside[0].ReceivedDate.Should().Be(new DateOnly(2026, 11, 30));

            // The first instant of the next period belongs to the next period.
            var next = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                companyId, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

            next.Should().ContainSingle(
                "the first instant of the day after the period is the first instant of the next period");
            next[0].DocumentNumber.Should().Be("E310000000011");
            next[0].ReceivedDate.Should().Be(new DateOnly(2026, 12, 1));

            // And the day before the period is not in it either.
            var previous = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
                companyId, new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31));

            previous.Should().ContainSingle(
                "the last instant of the day before the period belongs to the period before");
            previous[0].DocumentNumber.Should().Be("E310000000012");
            previous[0].ReceivedDate.Should().Be(new DateOnly(2026, 10, 31));
        }
        finally
        {
            await PostgresSettings.DropDisposableDatabaseAsync(databaseName);
        }
    }

    // The last instant of a day: the millisecond before the day changes.
    private static DateTime LastInstantOf(DateTime day)
        => day.AddDays(1).AddMilliseconds(-1);

    private static Company NewCompany(Guid companyId) => new()
    {
        Id = companyId,
        Name = "Distribuidora del Caribe",
        LegalName = "Distribuidora del Caribe S.R.L.",
        TaxId = "130862346",
        Address = "Av. 27 de Febrero No. 42",
        Email = "contacto@distcaribe.do",
        Phone = "809-555-0101",
        IsActive = true
    };

    private static Sale NewSale(Guid companyId, string code, DateOnly businessDate) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        Code = code,
        BusinessDate = businessDate,
        Status = SaleStatus.Completed,
        DocumentType = EcfDocumentType.Consumer,
        ClienteName = "Cliente de prueba",
        ReceptorTaxId = "101500099",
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
        IssuedAt = new DateTime(2026, 11, 15, 10, 30, 0, DateTimeKind.Utc)
    };

    private static Purchase NewPurchase(Guid companyId, string code, DateOnly businessDate)
    {
        var purchase = new Purchase
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Code = code,
            BusinessDate = businessDate,
            Status = EntityStatus.Completed,
            SupplierName = "Proveedor",
            SupplierTaxId = "130862346",
            Ncf = "B0100000001",
            PaymentMethod = PurchasePaymentMethod.Cash,
            PurchaseKind = PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale,
            Total = 1000m
        };

        purchase.AddItem(null, "Producto", 1, 1000m, TaxCode.ItbisTasa1, SupplyKind.Good);

        return purchase;
    }
}
